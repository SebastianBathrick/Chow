using NUnit.Framework;

namespace Chow.Unity.Tests
{
    /// <summary>Whether Chow itself loads and runs inside the Unity Editor.</summary>
    [TestFixture]
    public class ChowInUnityTests
    {
        [Test]
        public void Run_Expression_ReturnsItsValue()
        {
            Assert.That(ChowEngine.Run("1 + 2") == 3L, Is.True);
        }

        [Test]
        public void Run_ClassWithMethod_CanBeCalledFromTheHost()
        {
            var scope = new ChowScope();
            ChowEngine.Run("class Counter:\n    def __init__(self):\n        self.count = 0\n    def bump(self):\n        self.count = self.count + 1\n        return self.count", scope);

            var counter = scope["Counter"].CallSelf();
            counter.CallMethod("bump");

            Assert.That(counter.CallMethod("bump") == 2L, Is.True);
        }
    }
}
