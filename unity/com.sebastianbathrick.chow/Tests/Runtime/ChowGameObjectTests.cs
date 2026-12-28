using System;
using NUnit.Framework;
using UnityEngine;

namespace Chow.Unity.Tests
{
    /// <summary>The marker component, and how it connects a GameObject to a scope.</summary>
    [TestFixture]
    public class ChowGameObjectTests : BridgeTestBase
    {
        [Test]
        public void Scope_BeforeAttach_IsNull()
        {
            Assert.That(NewObject().AddComponent<ChowGameObject>().Scope, Is.Null);
        }

        [Test]
        public void Attach_Scope_IsKept()
        {
            var marker = NewObject().AddComponent<ChowGameObject>();
            var scope = new ChowScope();

            marker.Attach(scope);

            Assert.That(marker.Scope, Is.SameAs(scope));
        }

        [Test]
        public void Attach_Null_Throws()
        {
            var marker = NewObject().AddComponent<ChowGameObject>();

            Assert.Throws<ArgumentNullException>(() => marker.Attach(null));
        }

        [Test]
        public void Attach_AnotherScope_Throws()
        {
            var marker = NewObject().AddComponent<ChowGameObject>();
            marker.Attach(new ChowScope());

            Assert.Throws<InvalidOperationException>(() => marker.Attach(new ChowScope()));
        }

        [Test]
        public void Attach_SameScopeAgain_IsAllowed()
        {
            var marker = NewObject().AddComponent<ChowGameObject>();
            var scope = new ChowScope();
            ChowScope sameScope = (ChowObject)scope;
            marker.Attach(scope);

            Assert.DoesNotThrow(() => marker.Attach(scope));
            Assert.DoesNotThrow(() => marker.Attach(sameScope));
        }

        [Test]
        public void Attach_ObjectWithSeveralBehaviours_StartsEachOneWaitingForAClass()
        {
            var scope = NewScope("class First:\n    pass\nclass Second:\n    pass");
            var gameObject = NewObject();
            var first = gameObject.AddComponent<ChowMonoBehaviour>();
            var second = gameObject.AddComponent<ChowMonoBehaviour>();
            var none = gameObject.AddComponent<ChowMonoBehaviour>();
            first.ClassName = "First";
            second.ClassName = "Second";
            second.enabled = false;

            gameObject.GetComponent<ChowGameObject>().Attach(scope);

            Assert.That(first.Instance.ClassName, Is.EqualTo("First"));
            Assert.That(second.Instance.ClassName, Is.EqualTo("Second"));
            Assert.That(none.Instance.IsNone, Is.True);
        }

        [Test]
        public void Attach_DoesNotRunAnythingInTheScope()
        {
            var runs = 0;
            var mods = new ChowModule(ChowEngine.Compile("mark()"));
            mods.AddFunction("mark", () => { runs++; });
            var scope = new ChowScope { ["mods"] = mods };

            NewObject().AddComponent<ChowGameObject>().Attach(scope);

            Assert.That(runs, Is.Zero);
        }

        [Test]
        public void Handle_AskedForTwice_IsTheSameObject()
        {
            var marker = NewObject().AddComponent<ChowGameObject>();

            Assert.That(marker.Handle, Is.SameAs(marker.Handle));
        }

        [Test]
        public void Handle_BackInCSharp_IsTheMarkerItself()
        {
            var marker = NewObject().AddComponent<ChowGameObject>();

            Assert.That(marker.Handle.As<ChowGameObject>(), Is.SameAs(marker));
        }

        [Test]
        public void Handle_OfTwoObjects_AreNotEqual()
        {
            var first = NewObject().AddComponent<ChowGameObject>();
            var second = NewObject().AddComponent<ChowGameObject>();

            Assert.That(first.Handle == second.Handle, Is.False);
        }

        [Test]
        public void Instantiate_AttachedObject_CopyStartsWithNoScope()
        {
            var original = NewObject().AddComponent<ChowGameObject>();
            original.Attach(new ChowScope());

            var copy = Track(UnityEngine.Object.Instantiate(original.gameObject)).GetComponent<ChowGameObject>();

            Assert.That(copy.Scope, Is.Null);
            Assert.That(copy.Handle.As<ChowGameObject>(), Is.SameAs(copy));
        }
    }
}
