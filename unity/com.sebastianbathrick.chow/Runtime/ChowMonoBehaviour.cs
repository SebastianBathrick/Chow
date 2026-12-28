using System;
using Chow.Interpreter.Exceptions;
using Chow.Unity.Internal;
using UnityEngine;

namespace Chow.Unity
{
    /// <summary>
    /// Runs a Chow class as a component: the class's <c>awake</c>, <c>start</c>, <c>update</c> and
    /// other event methods are called when Unity calls its own. See <see cref="ChowEventNames"/> for
    /// all of them. A class defines only the ones it wants.
    /// <para>
    /// Add it as it is and give it a class with <see cref="SetClass"/> or <see cref="ClassName"/>, or
    /// derive from it to write part of the component in C#. A derived class adds its own code to an
    /// event by overriding that event's <c>Begin…</c> or <c>End…</c> method, which run before and
    /// after the Chow method, and still run when there is no Chow class at all.
    /// </para>
    /// <para>
    /// One instance of the class is made for each component. Its <c>__init__</c> takes no arguments,
    /// and its <c>game_object</c> attribute is set as soon as <c>__init__</c> returns, so
    /// <c>awake</c> is the first method that can use it.
    /// </para>
    /// </summary>
    [RequireComponent(typeof(ChowGameObject))]
    [AddComponentMenu("Chow/Chow Mono Behaviour")]
    public class ChowMonoBehaviour : MonoBehaviour, IChowBehaviour
    {
        /// <summary>The attribute of the Chow instance that holds its GameObject.</summary>
        public const string GameObjectAttributeName = "game_object";

        const string ConstructorName = "__init__";
        const string MissingAttributeErrorName = "AttributeError";

        static readonly ChowObject[] NoArguments = new ChowObject[0];

        [SerializeField]
        [Tooltip("The Chow class to run, written as Name, module.Name or package.module.Name. " +
            "It is looked up in the scope this object's Chow Game Object is attached to.")]
        string _className;

        [NonSerialized] ChowGameObject _chowGameObject;
        [NonSerialized] ChowObject _class = ChowObject.None;
        [NonSerialized] ChowObject _instance = ChowObject.None;

        [NonSerialized] ChowObject _awake = ChowObject.None;
        [NonSerialized] ChowObject _onEnable = ChowObject.None;
        [NonSerialized] ChowObject _start = ChowObject.None;
        [NonSerialized] ChowObject _update = ChowObject.None;
        [NonSerialized] ChowObject _fixedUpdate = ChowObject.None;
        [NonSerialized] ChowObject _lateUpdate = ChowObject.None;
        [NonSerialized] ChowObject _onGui = ChowObject.None;
        [NonSerialized] ChowObject _onDisable = ChowObject.None;
        [NonSerialized] ChowObject _onDestroy = ChowObject.None;

        // What Unity has done to the component so far.
        [NonSerialized] bool _isAwake;
        [NonSerialized] bool _isEnabled;

        // What the Chow instance has been told. It can lag behind, because the class can be chosen
        // after Unity's own Awake and OnEnable have already run.
        [NonSerialized] bool _hasRunAwake;
        [NonSerialized] bool _hasRunOnEnable;
        [NonSerialized] bool _hasRunStart;

        /// <summary>
        /// The name of the Chow class to run, written as <c>Name</c>, <c>module.Name</c> or
        /// <c>package.module.Name</c>. It is looked up in the scope the <see cref="ChowGameObject"/>
        /// is attached to: straight away if there is one, and otherwise when
        /// <see cref="Chow.Unity.ChowGameObject.Attach"/> is called.
        /// <para>
        /// Only the lookup happens. Nothing is imported or run to find the class, so a class in a
        /// module can be found only once a script has imported that module. A class that isn't found
        /// is logged as an error, and looked for again the next time the scope is attached.
        /// </para>
        /// </summary>
        /// <exception cref="InvalidOperationException">The component already has a class.</exception>
        public string ClassName
        {
            get => _className;
            set
            {
                ThrowIfHasClass();
                _className = value;
                FindClassByName();
            }
        }

        /// <summary>The Chow class this component runs, or the Chow <c>None</c> object.</summary>
        public ChowObject Class => _class;

        /// <summary>
        /// This component's instance of <see cref="Class"/>, or the Chow <c>None</c> object.
        /// </summary>
        public ChowObject Instance => _instance;

        /// <summary>The marker of the GameObject this component is on.</summary>
        public ChowGameObject ChowGameObject
        {
            get
            {
                if (_chowGameObject == null)
                {
                    _chowGameObject = GetComponent<ChowGameObject>();
                }

                return _chowGameObject;
            }
        }

        ChowGameObject IChowComponent.GameObject => ChowGameObject;

        string IChowComponent.Tag => tag;

        bool IChowBehaviour.Enabled
        {
            get => enabled;
            set => enabled = value;
        }

        bool IChowBehaviour.IsActiveAndEnabled => isActiveAndEnabled;

        /// <summary>
        /// Gives the component the Chow class to run and makes its instance. The class can come from
        /// anywhere: a scope, a module, or the result of a run.
        /// <para>
        /// If Unity has already called <c>Awake</c> and <c>OnEnable</c> on the component, the
        /// instance's <c>awake</c> and <c>on_enable</c> are called before this returns, and its
        /// <c>start</c> before its first <c>update</c>, so a class never misses the start of its life.
        /// </para>
        /// <para>
        /// If <c>__init__</c> raises, the error goes to <see cref="OnScriptError"/> and the component
        /// is left without a class.
        /// </para>
        /// </summary>
        /// <param name="chowClass">The class to run.</param>
        /// <exception cref="ArgumentNullException"><paramref name="chowClass"/> is <c>null</c>.</exception>
        /// <exception cref="ArgumentException"><paramref name="chowClass"/> isn't a Chow class.</exception>
        /// <exception cref="InvalidOperationException">The component already has a class.</exception>
        public void SetClass(ChowObject chowClass)
        {
            if (chowClass is null)
            {
                throw new ArgumentNullException(nameof(chowClass));
            }

            if (!chowClass.IsClass)
            {
                throw new ArgumentException($"'{chowClass}' is not a Chow class.", nameof(chowClass));
            }

            ThrowIfHasClass();
            CreateInstance(chowClass);
        }

        // Called by ChowGameObject.Attach.
        internal void OnScopeAttached()
        {
            FindClassByName();
        }

        #region Unity events

        /// <summary>Unity's Awake. Override <see cref="BeginAwake"/> or <see cref="EndAwake"/>.</summary>
        protected void Awake()
        {
            _isAwake = true;
            BeginAwake();

            try
            {
                RunAwake();
            }
            finally
            {
                EndAwake();
            }
        }

        /// <summary>
        /// Unity's OnEnable. Override <see cref="BeginOnEnable"/> or <see cref="EndOnEnable"/>.
        /// </summary>
        protected void OnEnable()
        {
            _isEnabled = true;
            BeginOnEnable();

            try
            {
                RunOnEnable();
            }
            finally
            {
                EndOnEnable();
            }
        }

        /// <summary>Unity's Start. Override <see cref="BeginStart"/> or <see cref="EndStart"/>.</summary>
        protected void Start()
        {
            BeginStart();

            try
            {
                RunStart();
            }
            finally
            {
                EndStart();
            }
        }

        /// <summary>
        /// Unity's Update. Override <see cref="BeginUpdate"/> or <see cref="EndUpdate"/>.
        /// </summary>
        protected void Update()
        {
            BeginUpdate();

            try
            {
                RunFrameEvent(_update, ChowEventNames.Update);
            }
            finally
            {
                EndUpdate();
            }
        }

        /// <summary>
        /// Unity's FixedUpdate. Override <see cref="BeginFixedUpdate"/> or <see cref="EndFixedUpdate"/>.
        /// </summary>
        protected void FixedUpdate()
        {
            BeginFixedUpdate();

            try
            {
                RunFrameEvent(_fixedUpdate, ChowEventNames.FixedUpdate);
            }
            finally
            {
                EndFixedUpdate();
            }
        }

        /// <summary>
        /// Unity's LateUpdate. Override <see cref="BeginLateUpdate"/> or <see cref="EndLateUpdate"/>.
        /// </summary>
        protected void LateUpdate()
        {
            BeginLateUpdate();

            try
            {
                RunFrameEvent(_lateUpdate, ChowEventNames.LateUpdate);
            }
            finally
            {
                EndLateUpdate();
            }
        }

        /// <summary>
        /// Unity's OnGUI, which Unity can call several times a frame. Override
        /// <see cref="BeginOnGUI"/> or <see cref="EndOnGUI"/>.
        /// </summary>
        protected void OnGUI()
        {
            BeginOnGUI();

            try
            {
                RunFrameEvent(_onGui, ChowEventNames.OnGui);
            }
            finally
            {
                EndOnGUI();
            }
        }

        /// <summary>
        /// Unity's OnDisable. Override <see cref="BeginOnDisable"/> or <see cref="EndOnDisable"/>.
        /// </summary>
        protected void OnDisable()
        {
            _isEnabled = false;
            BeginOnDisable();

            try
            {
                if (_hasRunOnEnable)
                {
                    _hasRunOnEnable = false;
                    Call(_onDisable, ChowEventNames.OnDisable);
                }
            }
            finally
            {
                EndOnDisable();
            }
        }

        /// <summary>
        /// Unity's OnDestroy. Override <see cref="BeginOnDestroy"/> or <see cref="EndOnDestroy"/>.
        /// </summary>
        protected void OnDestroy()
        {
            BeginOnDestroy();

            try
            {
                if (_hasRunAwake)
                {
                    Call(_onDestroy, ChowEventNames.OnDestroy);
                }
            }
            finally
            {
                EndOnDestroy();
            }
        }

        #endregion

        #region Hooks

        /// <summary>Runs at the start of Unity's Awake, before the Chow <c>awake</c>.</summary>
        protected virtual void BeginAwake()
        {
        }

        /// <summary>Runs at the end of Unity's Awake, even if the Chow <c>awake</c> raised.</summary>
        protected virtual void EndAwake()
        {
        }

        /// <summary>Runs at the start of Unity's OnEnable, before the Chow <c>on_enable</c>.</summary>
        protected virtual void BeginOnEnable()
        {
        }

        /// <summary>Runs at the end of Unity's OnEnable, even if the Chow <c>on_enable</c> raised.</summary>
        protected virtual void EndOnEnable()
        {
        }

        /// <summary>Runs at the start of Unity's Start, before the Chow <c>start</c>.</summary>
        protected virtual void BeginStart()
        {
        }

        /// <summary>Runs at the end of Unity's Start, even if the Chow <c>start</c> raised.</summary>
        protected virtual void EndStart()
        {
        }

        /// <summary>Runs at the start of Unity's Update, before the Chow <c>update</c>.</summary>
        protected virtual void BeginUpdate()
        {
        }

        /// <summary>Runs at the end of Unity's Update, even if the Chow <c>update</c> raised.</summary>
        protected virtual void EndUpdate()
        {
        }

        /// <summary>Runs at the start of Unity's FixedUpdate, before the Chow <c>fixed_update</c>.</summary>
        protected virtual void BeginFixedUpdate()
        {
        }

        /// <summary>
        /// Runs at the end of Unity's FixedUpdate, even if the Chow <c>fixed_update</c> raised.
        /// </summary>
        protected virtual void EndFixedUpdate()
        {
        }

        /// <summary>Runs at the start of Unity's LateUpdate, before the Chow <c>late_update</c>.</summary>
        protected virtual void BeginLateUpdate()
        {
        }

        /// <summary>
        /// Runs at the end of Unity's LateUpdate, even if the Chow <c>late_update</c> raised.
        /// </summary>
        protected virtual void EndLateUpdate()
        {
        }

        /// <summary>Runs at the start of each Unity OnGUI call, before the Chow <c>on_gui</c>.</summary>
        protected virtual void BeginOnGUI()
        {
        }

        /// <summary>Runs at the end of each Unity OnGUI call, even if the Chow <c>on_gui</c> raised.</summary>
        protected virtual void EndOnGUI()
        {
        }

        /// <summary>Runs at the start of Unity's OnDisable, before the Chow <c>on_disable</c>.</summary>
        protected virtual void BeginOnDisable()
        {
        }

        /// <summary>
        /// Runs at the end of Unity's OnDisable, even if the Chow <c>on_disable</c> raised.
        /// </summary>
        protected virtual void EndOnDisable()
        {
        }

        /// <summary>Runs at the start of Unity's OnDestroy, before the Chow <c>on_destroy</c>.</summary>
        protected virtual void BeginOnDestroy()
        {
        }

        /// <summary>
        /// Runs at the end of Unity's OnDestroy, even if the Chow <c>on_destroy</c> raised.
        /// </summary>
        protected virtual void EndOnDestroy()
        {
        }

        #endregion

        /// <summary>
        /// Called when the Chow class raises an error. By default the error is logged to Unity's
        /// console, with this component as its context, and the component carries on: the next event
        /// is called as usual. Override it to do something else, such as disabling the component.
        /// <para>
        /// Only errors raised by Chow code come here. An exception thrown by a C# function that the
        /// class called is not caught, and reaches Unity like any other.
        /// </para>
        /// </summary>
        /// <param name="error">The error, whose message includes the line of Chow code it came from.</param>
        /// <param name="eventName">
        /// The method that was running: one of <see cref="ChowEventNames"/>, or <c>__init__</c>.
        /// </param>
        protected virtual void OnScriptError(ChowException error, string eventName)
        {
            Debug.LogError($"Chow error in {DescribeClass(_class)}.{eventName}: {error.Message}", this);
        }

        void ThrowIfHasClass()
        {
            if (!_class.IsNone)
            {
                throw new InvalidOperationException(
                    $"'{name}' already runs the Chow class {DescribeClass(_class)}. To run another, " +
                    "destroy this component and add a new one.");
            }
        }

        void FindClassByName()
        {
            if (!_class.IsNone || string.IsNullOrWhiteSpace(_className))
            {
                return;
            }

            var scope = ChowGameObject.Scope;

            // Not an error: the name waits for ChowGameObject.Attach.
            if (scope == null)
            {
                return;
            }

            if (ClassPath.TryFind(scope, _className, out var chowClass, out var error))
            {
                CreateInstance(chowClass);
            }
            else
            {
                Debug.LogError($"Chow class '{_className}' wasn't found for '{name}'. {error}", this);
            }
        }

        void CreateInstance(ChowObject chowClass)
        {
            ChowObject instance;

            _class = chowClass;

            try
            {
                instance = chowClass.CallSelf(NoArguments);
            }
            catch (ChowException error)
            {
                try
                {
                    OnScriptError(error, ConstructorName);
                }
                finally
                {
                    _class = ChowObject.None;
                }

                return;
            }

            instance.SetAttribute(GameObjectAttributeName, ChowGameObject.Handle);
            _instance = instance;

            _awake = FindMethod(ChowEventNames.Awake);
            _onEnable = FindMethod(ChowEventNames.OnEnable);
            _start = FindMethod(ChowEventNames.Start);
            _update = FindMethod(ChowEventNames.Update);
            _fixedUpdate = FindMethod(ChowEventNames.FixedUpdate);
            _lateUpdate = FindMethod(ChowEventNames.LateUpdate);
            _onGui = FindMethod(ChowEventNames.OnGui);
            _onDisable = FindMethod(ChowEventNames.OnDisable);
            _onDestroy = FindMethod(ChowEventNames.OnDestroy);

            // Unity may have called Awake and OnEnable before there was a class to tell.
            if (_isAwake)
            {
                RunAwake();
            }

            if (_isEnabled)
            {
                RunOnEnable();
            }
        }

        // The instance's method, bound to it and ready to call, or None if the class doesn't define
        // it. Chow has no way to ask whether an attribute exists, so a missing one is found by its
        // error. This is the one place that does it.
        ChowObject FindMethod(string methodName)
        {
            try
            {
                return _instance.GetAttribute(methodName);
            }
            catch (RuntimeException error) when (error.ErrorName == MissingAttributeErrorName)
            {
                return ChowObject.None;
            }
        }

        void RunAwake()
        {
            if (_instance.IsNone || _hasRunAwake)
            {
                return;
            }

            _hasRunAwake = true;
            Call(_awake, ChowEventNames.Awake);
        }

        void RunOnEnable()
        {
            if (!_hasRunAwake || _hasRunOnEnable)
            {
                return;
            }

            _hasRunOnEnable = true;
            Call(_onEnable, ChowEventNames.OnEnable);
        }

        void RunStart()
        {
            if (!_hasRunOnEnable || _hasRunStart)
            {
                return;
            }

            _hasRunStart = true;
            Call(_start, ChowEventNames.Start);
        }

        void RunFrameEvent(ChowObject method, string eventName)
        {
            // Unity's Start ran before there was a class, so the instance's start runs now, ahead
            // of its first frame.
            if (!_hasRunStart)
            {
                RunStart();
            }

            Call(method, eventName);
        }

        void Call(ChowObject method, string eventName)
        {
            if (method.IsNone)
            {
                return;
            }

            try
            {
                method.CallSelf(NoArguments);
            }
            catch (ChowException error)
            {
                OnScriptError(error, eventName);
            }
        }

        static string DescribeClass(ChowObject chowClass)
        {
            return chowClass.IsNone ? "(no class)" : chowClass.ClassName;
        }
    }
}
