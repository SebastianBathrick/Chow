using Chow.Unity.Internal;
using NUnit.Framework;

namespace Chow.Unity.Tests
{
    /// <summary>Finding a Chow class from the name a developer wrote for it.</summary>
    [TestFixture]
    public class ClassPathTests
    {
        const string DoorClass = "class Door:\n    pass";

        #region TryParse

        [Test]
        public void TryParse_NameAlone_IsOneName()
        {
            Assert.That(ClassPath.TryParse("Door", out var names, out _), Is.True);
            Assert.That(names, Is.EqualTo(new[] { "Door" }));
        }

        [Test]
        public void TryParse_ModuleAndPackage_AreSplitInOrder()
        {
            Assert.That(ClassPath.TryParse("game.doors.Door", out var names, out _), Is.True);
            Assert.That(names, Is.EqualTo(new[] { "game", "doors", "Door" }));
        }

        [Test]
        public void TryParse_SpacesAroundThePath_AreIgnored()
        {
            Assert.That(ClassPath.TryParse("  doors.Door\t", out var names, out _), Is.True);
            Assert.That(names, Is.EqualTo(new[] { "doors", "Door" }));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase(".Door")]
        [TestCase("Door.")]
        [TestCase("doors..Door")]
        [TestCase("doors. Door")]
        [TestCase("doors.Door()")]
        [TestCase("2Door")]
        [TestCase("do-or")]
        [TestCase("doors/Door")]
        [TestCase("doors.Door; x = 1")]
        [TestCase("__import__('os')")]
        public void TryParse_AnythingButNames_IsRejectedWithAReason(string path)
        {
            Assert.That(ClassPath.TryParse(path, out var names, out var error), Is.False);
            Assert.That(names, Is.Null);
            Assert.That(error, Is.Not.Null.And.Not.Empty);
        }

        #endregion

        #region TryFind

        [Test]
        public void TryFind_ClassInTheScope_IsFound()
        {
            var scope = new ChowScope();
            ChowEngine.Run(DoorClass, scope);

            Assert.That(ClassPath.TryFind(scope, "Door", out var chowClass, out var error), Is.True);
            Assert.That(chowClass == scope["Door"], Is.True);
            Assert.That(error, Is.Null);
        }

        [Test]
        public void TryFind_ClassTheHostPutInAModule_IsFoundWithoutAnImport()
        {
            var scope = new ChowScope();
            ChowEngine.Run(DoorClass, scope);
            scope["doors"] = new ChowModule { ["Door"] = scope["Door"] };

            Assert.That(ClassPath.TryFind(scope, "doors.Door", out var chowClass, out _), Is.True);
            Assert.That(chowClass == scope["Door"], Is.True);
        }

        [Test]
        public void TryFind_ClassOfAModulesCode_IsFoundOnlyOnceAScriptImportedIt()
        {
            var scope = new ChowScope { ["doors"] = new ChowModule(ChowEngine.Compile(DoorClass)) };

            Assert.That(ClassPath.TryFind(scope, "doors.Door", out _, out var error), Is.False);
            Assert.That(error, Does.Contain("imported"));

            ChowEngine.Run("import doors", scope);

            Assert.That(ClassPath.TryFind(scope, "doors.Door", out var chowClass, out _), Is.True);
            Assert.That(chowClass.ClassName, Is.EqualTo("Door"));
        }

        [Test]
        public void TryFind_ClassInAPackagesModule_IsFound()
        {
            var scope = new ChowScope
            {
                ["game"] = new ChowPackage("game") { ["doors"] = new ChowModule(ChowEngine.Compile(DoorClass)) }
            };
            ChowEngine.Run("import game.doors", scope);

            Assert.That(ClassPath.TryFind(scope, "game.doors.Door", out var chowClass, out _), Is.True);
            Assert.That(chowClass.IsClass, Is.True);
        }

        [Test]
        public void TryFind_ModuleNotImported_IsNotRunToFindTheClass()
        {
            var runs = 0;
            var doors = new ChowModule(ChowEngine.Compile("mark()\n" + DoorClass));
            doors.AddFunction("mark", () => { runs++; });
            var scope = new ChowScope { ["doors"] = doors };

            Assert.That(ClassPath.TryFind(scope, "doors.Door", out _, out _), Is.False);
            Assert.That(runs, Is.Zero);
        }

        [Test]
        public void TryFind_NameNotInTheScope_SaysWhichName()
        {
            Assert.That(ClassPath.TryFind(new ChowScope(), "doors.Door", out var chowClass, out var error), Is.False);
            Assert.That(chowClass.IsNone, Is.True);
            Assert.That(error, Does.Contain("'doors'"));
        }

        [Test]
        public void TryFind_NameInsideSomethingThatIsNotAModule_SaysSo()
        {
            var scope = new ChowScope { ["doors"] = 5L };

            Assert.That(ClassPath.TryFind(scope, "doors.Door", out _, out var error), Is.False);
            Assert.That(error, Does.Contain("not a module"));
        }

        [TestCase("def Door():\n    pass")]
        [TestCase("Door = 5")]
        [TestCase(DoorClass + "\nDoor = Door()")]
        public void TryFind_NameOfSomethingThatIsNotAClass_SaysSo(string source)
        {
            var scope = new ChowScope();
            ChowEngine.Run(source, scope);

            Assert.That(ClassPath.TryFind(scope, "Door", out var chowClass, out var error), Is.False);
            Assert.That(chowClass.IsNone, Is.True);
            Assert.That(error, Does.Contain("not a class"));
        }

        [Test]
        public void TryFind_PathThatIsNotNames_LooksNothingUp()
        {
            var scope = new ChowScope();
            ChowEngine.Run(DoorClass, scope);

            Assert.That(ClassPath.TryFind(scope, "Door()", out var chowClass, out var error), Is.False);
            Assert.That(chowClass.IsNone, Is.True);
            Assert.That(error, Does.Contain("not a class name"));
        }

        #endregion
    }
}
