using System;
using System.Collections;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Chow.Unity.Tests
{
    /// <summary>A Chow class running as a component inside Unity.</summary>
    [TestFixture]
    public class ChowMonoBehaviourTests : BridgeTestBase
    {
        static readonly string[] FrameEvents = { "update", "late_update" };

        #region Event order

        [UnityTest]
        public IEnumerator Events_ClassSetBeforeTheObjectIsActive_FollowUnitysOrder()
        {
            var scope = NewScope(RecorderClass);
            var gameObject = NewObject(active: false);
            var behaviour = gameObject.AddComponent<ChowMonoBehaviour>();

            behaviour.SetClass(scope["Recorder"]);
            Assert.That(Log, Is.EqualTo(new[] { "init" }));

            gameObject.SetActive(true);
            Assert.That(Log, Is.EqualTo(new[] { "init", "awake", "on_enable" }));

            yield return Frames(3);

            AssertStartedOnceThenRan();
        }

        [UnityTest]
        public IEnumerator Events_ClassSetRightAfterAddComponent_StartWithAwakeAndOnEnable()
        {
            var scope = NewScope(RecorderClass);
            var behaviour = NewObject().AddComponent<ChowMonoBehaviour>();

            behaviour.SetClass(scope["Recorder"]);
            Assert.That(Log, Is.EqualTo(new[] { "init", "awake", "on_enable" }));

            yield return Frames(3);

            AssertStartedOnceThenRan();
        }

        [UnityTest]
        public IEnumerator Events_ClassSetAfterUnitysStart_StillBeginWithAwakeOnEnableAndStart()
        {
            var scope = NewScope(RecorderClass);
            var behaviour = NewObject().AddComponent<ChowMonoBehaviour>();

            yield return Frames(3);

            behaviour.SetClass(scope["Recorder"]);
            Assert.That(Log, Is.EqualTo(new[] { "init", "awake", "on_enable" }));

            yield return Frames(3);

            AssertStartedOnceThenRan();
        }

        [UnityTest]
        public IEnumerator Events_ClassSetWhileDisabled_WaitForTheComponentToBeEnabled()
        {
            var scope = NewScope(RecorderClass);
            var behaviour = NewObject().AddComponent<ChowMonoBehaviour>();
            behaviour.enabled = false;

            behaviour.SetClass(scope["Recorder"]);
            yield return Frames(3);

            Assert.That(Log, Is.EqualTo(new[] { "init", "awake" }));

            behaviour.enabled = true;
            yield return Frames(3);

            AssertStartedOnceThenRan();
        }

        [UnityTest]
        public IEnumerator Events_DisabledThenEnabled_StopAndResumeWithoutASecondStart()
        {
            var scope = NewScope(RecorderClass);
            var behaviour = NewObject().AddComponent<ChowMonoBehaviour>();
            behaviour.SetClass(scope["Recorder"]);
            yield return Frames(3);

            behaviour.enabled = false;
            Assert.That(Log.Last(), Is.EqualTo("on_disable"));

            var countWhenDisabled = Log.Count;
            yield return Frames(3);
            Assert.That(Log.Count, Is.EqualTo(countWhenDisabled));

            behaviour.enabled = true;
            Assert.That(Log.Last(), Is.EqualTo("on_enable"));

            yield return Frames(3);

            Assert.That(FrameEvents, Does.Contain(Log.Last()));
            Assert.That(CountOf("start"), Is.EqualTo(1));
            Assert.That(CountOf("awake"), Is.EqualTo(1));
            Assert.That(CountOf("on_enable"), Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator Events_ObjectDestroyed_EndWithOnDisableThenOnDestroy()
        {
            var scope = NewScope(RecorderClass);
            var gameObject = NewObject();
            gameObject.AddComponent<ChowMonoBehaviour>().SetClass(scope["Recorder"]);
            yield return Frames(2);

            UnityEngine.Object.Destroy(gameObject);
            yield return Frames(2);

            Assert.That(Log.Skip(Log.Count - 2), Is.EqualTo(new[] { "on_disable", "on_destroy" }));
            Assert.That(CountOf("on_destroy"), Is.EqualTo(1));
        }

        [Test]
        public void Events_ObjectThatWasNeverActive_AreNeverSent()
        {
            var scope = NewScope(RecorderClass);
            var gameObject = NewObject(active: false);
            gameObject.AddComponent<ChowMonoBehaviour>().SetClass(scope["Recorder"]);

            UnityEngine.Object.DestroyImmediate(gameObject);

            Assert.That(Log, Is.EqualTo(new[] { "init" }));
        }

        [UnityTest]
        public IEnumerator Events_ClassDefinesOnlySome_TheRestAreSkipped()
        {
            var scope = NewScope("class OnlyUpdate:\n    def update(self):\n        log('update')\nclass Nothing:\n    pass");
            var gameObject = NewObject();
            gameObject.AddComponent<ChowMonoBehaviour>().SetClass(scope["OnlyUpdate"]);
            gameObject.AddComponent<ChowMonoBehaviour>().SetClass(scope["Nothing"]);

            yield return Frames(3);
            yield return new WaitForFixedUpdate();

            Assert.That(Log, Is.Not.Empty);
            Assert.That(Log, Is.All.EqualTo("update"));
        }

        [UnityTest]
        public IEnumerator Events_FixedUpdate_IsSentOnPhysicsSteps()
        {
            var scope = NewScope("class Physics:\n    def start(self):\n        log('start')\n    def fixed_update(self):\n        log('fixed_update')");
            NewObject().AddComponent<ChowMonoBehaviour>().SetClass(scope["Physics"]);

            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();

            Assert.That(Log.First(), Is.EqualTo("start"));
            Assert.That(CountOf("fixed_update"), Is.GreaterThan(0));
        }

        void AssertStartedOnceThenRan()
        {
            Assert.That(Log.Take(4), Is.EqualTo(new[] { "init", "awake", "on_enable", "start" }));
            Assert.That(Log.Skip(4).Distinct(), Is.SubsetOf(FrameEvents));
            Assert.That(Log, Does.Contain("update").And.Contain("late_update"));
        }

        #endregion

        #region The instance

        [Test]
        public void SetClass_Class_MakesOneInstanceOfIt()
        {
            var scope = NewScope(RecorderClass);
            var behaviour = NewObject().AddComponent<ChowMonoBehaviour>();

            behaviour.SetClass(scope["Recorder"]);

            Assert.That(behaviour.Class == scope["Recorder"], Is.True);
            Assert.That(behaviour.Instance.IsClassInstance, Is.True);
            Assert.That(behaviour.Instance.ClassName, Is.EqualTo("Recorder"));
            Assert.That(CountOf("init"), Is.EqualTo(1));
        }

        [Test]
        public void Instance_BeforeAClassIsSet_IsNone()
        {
            var behaviour = NewObject().AddComponent<ChowMonoBehaviour>();

            Assert.That(behaviour.Class.IsNone, Is.True);
            Assert.That(behaviour.Instance.IsNone, Is.True);
        }

        [Test]
        public void SetClass_ClassWithNoScopeAttached_StillRuns()
        {
            var scope = NewScope(RecorderClass);
            var behaviour = NewObject().AddComponent<ChowMonoBehaviour>();

            behaviour.SetClass(scope["Recorder"]);

            Assert.That(behaviour.ChowGameObject.Scope, Is.Null);
            Assert.That(Log, Is.EqualTo(new[] { "init", "awake", "on_enable" }));
        }

        [Test]
        public void SetClass_SecondClass_Throws()
        {
            var scope = NewScope(RecorderClass);
            var behaviour = NewObject().AddComponent<ChowMonoBehaviour>();
            behaviour.SetClass(scope["Recorder"]);

            Assert.Throws<InvalidOperationException>(() => behaviour.SetClass(scope["Recorder"]));
        }

        [Test]
        public void SetClass_Null_Throws()
        {
            var behaviour = NewObject().AddComponent<ChowMonoBehaviour>();

            Assert.Throws<ArgumentNullException>(() => behaviour.SetClass(null));
        }

        [Test]
        public void SetClass_ValueThatIsNotAClass_Throws()
        {
            var scope = NewScope(RecorderClass + "\ninstance = Recorder()\ndef function():\n    pass");
            var behaviour = NewObject().AddComponent<ChowMonoBehaviour>();

            Assert.Throws<ArgumentException>(() => behaviour.SetClass(scope["instance"]));
            Assert.Throws<ArgumentException>(() => behaviour.SetClass(scope["function"]));
            Assert.Throws<ArgumentException>(() => behaviour.SetClass(5L));
            Assert.Throws<ArgumentException>(() => behaviour.SetClass(ChowObject.None));
            Assert.That(behaviour.Class.IsNone, Is.True);
        }

        [UnityTest]
        public IEnumerator SetClass_OnTwoComponents_GivesEachItsOwnState()
        {
            var scope = NewScope("class Counter:\n    def __init__(self):\n        self.count = 0\n    def update(self):\n        self.count = self.count + 1");
            var first = NewObject().AddComponent<ChowMonoBehaviour>();
            var second = NewObject().AddComponent<ChowMonoBehaviour>();
            first.SetClass(scope["Counter"]);
            second.SetClass(scope["Counter"]);
            second.enabled = false;

            yield return Frames(4);

            Assert.That(first.Instance == second.Instance, Is.False);
            Assert.That((long)first.Instance.GetAttribute("count"), Is.GreaterThan(1));
            Assert.That((long)second.Instance.GetAttribute("count"), Is.Zero);
        }

        [UnityTest]
        public IEnumerator SetClass_ClassesFromTwoScopes_EachSeesOnlyItsOwnScope()
        {
            const string source = "frames = 0\nclass Mod:\n    def update(self):\n        global frames\n        frames = frames + step";
            var slow = NewScope("step = 1\n" + source);
            var fast = NewScope("step = 100\n" + source);
            NewObject().AddComponent<ChowMonoBehaviour>().SetClass(slow["Mod"]);
            NewObject().AddComponent<ChowMonoBehaviour>().SetClass(fast["Mod"]);

            yield return Frames(4);

            var frames = (long)slow["frames"];

            Assert.That(frames, Is.GreaterThan(1));
            Assert.That((long)fast["frames"], Is.EqualTo(frames * 100));
        }

        #endregion

        #region game_object

        [Test]
        public void GameObjectAttribute_PassedToAHostFunction_IsTheObjectsOwnMarker()
        {
            ChowGameObject received = null;
            var scope = NewScope("class Reporter:\n    def awake(self):\n        report(self.game_object)");
            scope.AddFunction("report", gameObject => { received = gameObject.As<ChowGameObject>(); });
            var behaviour = NewObject().AddComponent<ChowMonoBehaviour>();

            behaviour.SetClass(scope["Reporter"]);

            Assert.That(received, Is.Not.Null);
            Assert.That(received, Is.SameAs(behaviour.GetComponent<ChowGameObject>()));
        }

        [Test]
        public void GameObjectAttribute_OfTwoComponentsOnOneObject_IsTheSame()
        {
            var scope = NewScope("class Empty:\n    pass");
            var gameObject = NewObject();
            var first = gameObject.AddComponent<ChowMonoBehaviour>();
            var second = gameObject.AddComponent<ChowMonoBehaviour>();
            var elsewhere = NewObject().AddComponent<ChowMonoBehaviour>();
            first.SetClass(scope["Empty"]);
            second.SetClass(scope["Empty"]);
            elsewhere.SetClass(scope["Empty"]);

            var attribute = first.Instance.GetAttribute(ChowMonoBehaviour.GameObjectAttributeName);

            Assert.That(attribute == second.Instance.GetAttribute(ChowMonoBehaviour.GameObjectAttributeName), Is.True);
            Assert.That(attribute == elsewhere.Instance.GetAttribute(ChowMonoBehaviour.GameObjectAttributeName), Is.False);
        }

        [Test]
        public void GameObjectAttribute_InsideInit_IsNotSetYet()
        {
            var scope = NewScope("class Eager:\n    def __init__(self):\n        self.owner = self.game_object");
            var behaviour = NewObject().AddComponent<ChowMonoBehaviour>();
            LogAssert.Expect(LogType.Error, new Regex(@"Chow error in Eager\.__init__: AttributeError"));

            behaviour.SetClass(scope["Eager"]);

            Assert.That(behaviour.Instance.IsNone, Is.True);
        }

        #endregion

        #region ClassName

        [Test]
        public void AddComponent_ToAnObjectWithoutTheMarker_AddsTheMarker()
        {
            var behaviour = NewObject().AddComponent<ChowMonoBehaviour>();

            Assert.That(behaviour.GetComponent<ChowGameObject>(), Is.Not.Null);
            Assert.That(behaviour.ChowGameObject, Is.SameAs(behaviour.GetComponent<ChowGameObject>()));
        }

        [Test]
        public void ClassName_SetOnAnAttachedObject_FindsTheClassStraightAway()
        {
            var scope = NewScope(RecorderClass);
            var behaviour = NewObject().AddComponent<ChowMonoBehaviour>();
            behaviour.ChowGameObject.Attach(scope);

            behaviour.ClassName = "Recorder";

            Assert.That(behaviour.Class == scope["Recorder"], Is.True);
            Assert.That(Log, Is.EqualTo(new[] { "init", "awake", "on_enable" }));
        }

        [Test]
        public void ClassName_SetBeforeAttach_WaitsForTheScope()
        {
            var scope = NewScope(RecorderClass);
            var behaviour = NewObject().AddComponent<ChowMonoBehaviour>();

            behaviour.ClassName = "Recorder";
            Assert.That(behaviour.Instance.IsNone, Is.True);

            behaviour.ChowGameObject.Attach(scope);
            Assert.That(behaviour.Instance.ClassName, Is.EqualTo("Recorder"));
        }

        [TestCase("Recorder")]
        [TestCase("mods.Recorder")]
        [TestCase("game.mods.Recorder")]
        [TestCase("  game.mods.Recorder ")]
        public void ClassName_InTheScopeAModuleOrAPackage_IsFound(string className)
        {
            var scope = NewScope(RecorderClass);
            scope["mods"] = new ChowModule { ["Recorder"] = scope["Recorder"] };
            scope["game"] = new ChowPackage("game") { ["mods"] = new ChowModule { ["Recorder"] = scope["Recorder"] } };
            var behaviour = NewObject().AddComponent<ChowMonoBehaviour>();
            behaviour.ChowGameObject.Attach(scope);

            behaviour.ClassName = className;

            Assert.That(behaviour.Instance.ClassName, Is.EqualTo("Recorder"));
        }

        [UnityTest]
        public IEnumerator ClassName_ClassThatIsNotThere_LogsAnErrorAndRunsNothing()
        {
            var scope = NewScope(RecorderClass);
            var behaviour = NewObject().AddComponent<ChowMonoBehaviour>();
            behaviour.ChowGameObject.Attach(scope);
            LogAssert.Expect(LogType.Error, new Regex("Chow class 'Missing' wasn't found for 'Test Object'.*no 'Missing'"));

            behaviour.ClassName = "Missing";
            yield return Frames(3);

            Assert.That(behaviour.Class.IsNone, Is.True);
            Assert.That(Log, Is.Empty);
        }

        [Test]
        public void ClassName_ThatIsNotAName_LogsAnErrorAndRunsNothing()
        {
            var scope = NewScope(RecorderClass);
            var behaviour = NewObject().AddComponent<ChowMonoBehaviour>();
            behaviour.ChowGameObject.Attach(scope);
            LogAssert.Expect(LogType.Error, new Regex("not a class name"));

            behaviour.ClassName = "Recorder()";

            Assert.That(Log, Is.Empty);
        }

        [Test]
        public void ClassName_InAModuleNoScriptHasImported_IsFoundOnceItIsAndTheScopeIsAttachedAgain()
        {
            var scope = NewScope("pass");
            var mods = new ChowModule(ChowEngine.Compile(RecorderClass));
            mods.AddFunction("log", text => Log.Add(text.ToString()));
            scope["mods"] = mods;
            var behaviour = NewObject().AddComponent<ChowMonoBehaviour>();
            behaviour.ChowGameObject.Attach(scope);
            LogAssert.Expect(LogType.Error, new Regex("wasn't found.*imported"));

            behaviour.ClassName = "mods.Recorder";
            Assert.That(behaviour.Instance.IsNone, Is.True);

            ChowEngine.Run("import mods", scope);
            behaviour.ChowGameObject.Attach(scope);

            Assert.That(behaviour.Instance.ClassName, Is.EqualTo("Recorder"));
        }

        [Test]
        public void ClassName_OnceAClassIsRunning_Throws()
        {
            var scope = NewScope(RecorderClass);
            var behaviour = NewObject().AddComponent<ChowMonoBehaviour>();
            behaviour.SetClass(scope["Recorder"]);

            Assert.Throws<InvalidOperationException>(() => behaviour.ClassName = "Other");
        }

        [Test]
        public void ClassName_NullOrEmpty_LeavesTheComponentWithoutAClass()
        {
            var behaviour = NewObject().AddComponent<ChowMonoBehaviour>();
            behaviour.ChowGameObject.Attach(NewScope(RecorderClass));

            behaviour.ClassName = null;
            behaviour.ClassName = "  ";

            Assert.That(behaviour.Class.IsNone, Is.True);
        }

        [Test]
        public void Instantiate_ObjectWithAClassName_CopyKeepsTheNameAndMakesItsOwnInstance()
        {
            var scope = NewScope(RecorderClass);
            var original = NewObject().AddComponent<ChowMonoBehaviour>();
            original.ChowGameObject.Attach(scope);
            original.ClassName = "Recorder";

            var copy = Track(UnityEngine.Object.Instantiate(original.gameObject)).GetComponent<ChowMonoBehaviour>();

            Assert.That(copy.ClassName, Is.EqualTo("Recorder"));
            Assert.That(copy.Instance.IsNone, Is.True);

            copy.ChowGameObject.Attach(scope);

            Assert.That(copy.Instance.ClassName, Is.EqualTo("Recorder"));
            Assert.That(copy.Instance == original.Instance, Is.False);
            Assert.That(CountOf("awake"), Is.EqualTo(2));
        }

        #endregion

        #region Errors

        const string FaultyClass =
            "class Faulty:\n" +
            "    def __init__(self):\n" +
            "        self.frames = 0\n" +
            "    def update(self):\n" +
            "        self.frames = self.frames + 1\n" +
            "        if self.frames == 1:\n" +
            "            missing_function()\n";

        [UnityTest]
        public IEnumerator Error_RaisedByAnEvent_IsLoggedWithItsLineAndTheNextEventStillRuns()
        {
            var scope = NewScope(FaultyClass);
            var behaviour = NewObject().AddComponent<ChowMonoBehaviour>();
            LogAssert.Expect(LogType.Error, new Regex(@"^Chow error in Faulty\.update: NameError: .*missing_function.* on line 7$"));

            behaviour.SetClass(scope["Faulty"]);
            yield return Frames(4);

            Assert.That((long)behaviour.Instance.GetAttribute("frames"), Is.GreaterThan(1));
            Assert.That(behaviour.enabled, Is.True);
        }

        [UnityTest]
        public IEnumerator OnScriptError_Overridden_IsGivenTheErrorAndTheEvent()
        {
            var scope = NewScope(FaultyClass);
            var collector = NewObject().AddComponent<ErrorCollector>();

            collector.SetClass(scope["Faulty"]);
            yield return Frames(4);

            Assert.That(collector.Errors, Has.Count.EqualTo(1));
            Assert.That(collector.Errors[0].ErrorName, Is.EqualTo("NameError"));
            Assert.That(collector.Errors[0].LineNumber, Is.EqualTo(7));
            Assert.That(collector.EventNames, Is.EqualTo(new[] { ChowEventNames.Update }));
        }

        [Test]
        public void Error_RaisedByInit_IsReportedAndLeavesTheComponentWithoutAClass()
        {
            var scope = NewScope(RecorderClass + "\nclass Broken:\n    def __init__(self):\n        missing_function()");
            var collector = NewObject().AddComponent<ErrorCollector>();

            collector.SetClass(scope["Broken"]);

            Assert.That(collector.EventNames, Is.EqualTo(new[] { "__init__" }));
            Assert.That(collector.Class.IsNone, Is.True);
            Assert.That(collector.Instance.IsNone, Is.True);

            collector.SetClass(scope["Recorder"]);

            Assert.That(collector.Instance.ClassName, Is.EqualTo("Recorder"));
        }

        [Test]
        public void Error_InitThatNeedsArguments_IsReported()
        {
            var scope = NewScope("class Needy:\n    def __init__(self, speed):\n        self.speed = speed");
            var collector = NewObject().AddComponent<ErrorCollector>();

            collector.SetClass(scope["Needy"]);

            Assert.That(collector.EventNames, Is.EqualTo(new[] { "__init__" }));
            Assert.That(collector.Errors[0].ErrorName, Is.EqualTo("TypeError"));
        }

        [Test]
        public void Error_RaisedByAwake_DoesNotStopOnEnable()
        {
            var scope = NewScope("class Shaky:\n    def awake(self):\n        missing_function()\n    def on_enable(self):\n        log('on_enable')");
            var collector = NewObject().AddComponent<ErrorCollector>();

            collector.SetClass(scope["Shaky"]);

            Assert.That(collector.EventNames, Is.EqualTo(new[] { ChowEventNames.Awake }));
            Assert.That(Log, Is.EqualTo(new[] { "on_enable" }));
        }

        #endregion

        #region Hooks

        [UnityTest]
        public IEnumerator Hooks_ComponentWithNoChowClass_AllRunInPairs()
        {
            var gameObject = NewObject();
            var recorder = gameObject.AddComponent<HookRecorder>();

            Assert.That(recorder.Calls, Is.EqualTo(new[] { "BeginAwake", "EndAwake", "BeginOnEnable", "EndOnEnable" }));

            yield return Frames(3);
            yield return new WaitForFixedUpdate();

            var calls = recorder.Calls;
            UnityEngine.Object.Destroy(gameObject);
            yield return Frames(2);

            Assert.That(calls.Skip(4).Take(2), Is.EqualTo(new[] { "BeginStart", "EndStart" }));
            Assert.That(calls.Count(call => call == "BeginStart"), Is.EqualTo(1));
            Assert.That(calls, Does.Contain("BeginUpdate").And.Contain("BeginLateUpdate").And.Contain("BeginFixedUpdate"));
            Assert.That(calls.Skip(calls.Count - 4), Is.EqualTo(new[] { "BeginOnDisable", "EndOnDisable", "BeginOnDestroy", "EndOnDestroy" }));

            for (var i = 0; i < calls.Count; i += 2)
            {
                Assert.That(calls[i], Does.StartWith("Begin"));
                Assert.That(calls[i + 1], Is.EqualTo("End" + calls[i].Substring("Begin".Length)));
            }
        }

        [UnityTest]
        public IEnumerator Hooks_ComponentWithAChowClass_RunAroundEachEvent()
        {
            var scope = NewScope(RecorderClass);
            var gameObject = NewObject(active: false);
            var recorder = gameObject.AddComponent<HookRecorder>();
            recorder.Calls = Log;
            recorder.SetClass(scope["Recorder"]);

            gameObject.SetActive(true);
            yield return Frames(3);
            UnityEngine.Object.Destroy(gameObject);
            yield return Frames(2);

            Assert.That(Log.Take(10), Is.EqualTo(new[]
            {
                "init",
                "BeginAwake", "awake", "EndAwake",
                "BeginOnEnable", "on_enable", "EndOnEnable",
                "BeginStart", "start", "EndStart",
            }));
            Assert.That(string.Join(" ", Log), Does.Contain("BeginUpdate update EndUpdate"));
            Assert.That(string.Join(" ", Log), Does.Contain("BeginLateUpdate late_update EndLateUpdate"));
            Assert.That(string.Join(" ", Log), Does.EndWith(
                "BeginOnDisable on_disable EndOnDisable BeginOnDestroy on_destroy EndOnDestroy"));
        }

        [UnityTest]
        public IEnumerator Hooks_ClassSetAfterUnitysEvents_AreNotRunASecondTime()
        {
            var scope = NewScope(RecorderClass);
            var recorder = NewObject().AddComponent<HookRecorder>();
            yield return Frames(3);

            recorder.SetClass(scope["Recorder"]);
            yield return Frames(3);

            Assert.That(recorder.Calls.Count(call => call == "BeginAwake"), Is.EqualTo(1));
            Assert.That(recorder.Calls.Count(call => call == "BeginOnEnable"), Is.EqualTo(1));
            Assert.That(recorder.Calls.Count(call => call == "BeginStart"), Is.EqualTo(1));
            Assert.That(CountOf("start"), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator EndHook_ChowEventRaises_StillRuns()
        {
            var scope = NewScope("class Faulty:\n    def update(self):\n        log('update')\n        missing_function()");
            var gameObject = NewObject(active: false);
            var recorder = gameObject.AddComponent<HookRecorder>();
            recorder.Calls = Log;
            recorder.SetClass(scope["Faulty"]);
            LogAssert.ignoreFailingMessages = true;

            gameObject.SetActive(true);
            yield return Frames(3);
            gameObject.SetActive(false);
            LogAssert.ignoreFailingMessages = false;

            Assert.That(string.Join(" ", Log), Does.Contain("BeginUpdate update EndUpdate"));
        }

        [UnityTest]
        public IEnumerator EndHook_HostFunctionThrows_StillRunsAndUnityGetsTheException()
        {
            var hasThrown = false;
            var scope = NewScope("class Caller:\n    def update(self):\n        fail()\n        log('after')");
            scope.AddFunction("fail", () =>
            {
                if (!hasThrown)
                {
                    hasThrown = true;
                    throw new InvalidOperationException("host failure");
                }
            });
            var gameObject = NewObject(active: false);
            var recorder = gameObject.AddComponent<HookRecorder>();
            recorder.Calls = Log;
            recorder.SetClass(scope["Caller"]);
            LogAssert.Expect(LogType.Exception, new Regex("InvalidOperationException: host failure"));

            gameObject.SetActive(true);
            yield return Frames(3);

            Assert.That(string.Join(" ", Log), Does.Contain("BeginUpdate EndUpdate"));
            Assert.That(string.Join(" ", Log), Does.Contain("BeginUpdate after EndUpdate"));
        }

        #endregion

        #region IChowBehaviour

        [Test]
        public void IChowBehaviour_Members_AreTheComponentsOwn()
        {
            var behaviour = NewObject().AddComponent<ChowMonoBehaviour>();
            IChowBehaviour chowBehaviour = behaviour;

            Assert.That(chowBehaviour.GameObject, Is.SameAs(behaviour.GetComponent<ChowGameObject>()));
            Assert.That(chowBehaviour.Tag, Is.EqualTo("Untagged"));
            Assert.That(chowBehaviour.Enabled, Is.True);
            Assert.That(chowBehaviour.IsActiveAndEnabled, Is.True);

            chowBehaviour.Enabled = false;

            Assert.That(behaviour.enabled, Is.False);
            Assert.That(chowBehaviour.IsActiveAndEnabled, Is.False);
        }

        #endregion
    }
}
