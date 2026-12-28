using System;
using UnityEngine;

namespace Chow.Unity
{
    /// <summary>
    /// Marks a GameObject as one that Chow scripts are allowed to see, and connects it to the
    /// <see cref="ChowScope"/> its scripts live in. A GameObject without it stays out of scripts'
    /// reach.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Chow/Chow Game Object")]
    public sealed class ChowGameObject : MonoBehaviour
    {
        ChowScope _scope;
        ChowObject _handle;

        /// <summary>
        /// The scope this GameObject's scripts live in, or <see langword="null"/> until
        /// <see cref="Attach"/> is called.
        /// </summary>
        public ChowScope Scope => _scope;

        /// <summary>
        /// The Chow object that stands for this GameObject in scripts. It is created once, so a
        /// script always gets the same object for the same GameObject.
        /// </summary>
        public ChowObject Handle
        {
            get
            {
                if (_handle is null)
                {
                    _handle = ChowObject.Create(this);
                }

                return _handle;
            }
        }

        /// <summary>
        /// Connects this GameObject to the scope its scripts live in, and starts every
        /// <see cref="ChowMonoBehaviour"/> on it that was waiting for one to find its class by name.
        /// <para>
        /// Run or import the scripts first. Nothing here runs code in <paramref name="scope"/>: classes
        /// are only looked up in it, so the settings of your own runs stay as you set them.
        /// </para>
        /// </summary>
        /// <param name="scope">The scope to connect to. It stays yours to create, fill and keep.</param>
        /// <exception cref="ArgumentNullException"><paramref name="scope"/> is <see langword="null"/>.</exception>
        /// <exception cref="InvalidOperationException">
        /// This GameObject is already attached to another scope.
        /// </exception>
        public void Attach(ChowScope scope)
        {
            if (scope == null)
            {
                throw new ArgumentNullException(nameof(scope));
            }

            if (_scope != null && !IsSameScope(_scope, scope))
            {
                throw new InvalidOperationException(
                    $"'{name}' is already attached to another scope. A GameObject can't change scopes.");
            }

            _scope = scope;

            foreach (var behaviour in GetComponents<ChowMonoBehaviour>())
            {
                behaviour.OnScopeAttached();
            }
        }

        // Two ChowScope objects can wrap the same scope, so they are compared by what they wrap.
        static bool IsSameScope(ChowScope left, ChowScope right)
        {
            return ReferenceEquals(left, right) || ((ChowObject)left).Equals((ChowObject)right);
        }
    }
}
