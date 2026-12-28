using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Chow.Unity.Tests
{
    /// <summary>
    /// What the PlayMode tests share: GameObjects that are destroyed after each test, and scopes whose
    /// <c>log</c> function records what the Chow code did.
    /// </summary>
    public abstract class BridgeTestBase
    {
        /// <summary>A class that logs each of its events, apart from the physics and GUI ones.</summary>
        protected const string RecorderClass =
            "class Recorder:\n" +
            "    def __init__(self):\n" +
            "        log('init')\n" +
            "    def awake(self):\n" +
            "        log('awake')\n" +
            "    def on_enable(self):\n" +
            "        log('on_enable')\n" +
            "    def start(self):\n" +
            "        log('start')\n" +
            "    def update(self):\n" +
            "        log('update')\n" +
            "    def late_update(self):\n" +
            "        log('late_update')\n" +
            "    def on_disable(self):\n" +
            "        log('on_disable')\n" +
            "    def on_destroy(self):\n" +
            "        log('on_destroy')\n";

        readonly List<GameObject> _objects = new List<GameObject>();

        /// <summary>What the Chow code passed to <c>log</c>, in order.</summary>
        protected List<string> Log { get; private set; }

        [SetUp]
        public void CreateLog()
        {
            Log = new List<string>();
        }

        [TearDown]
        public void DestroyObjects()
        {
            foreach (var gameObject in _objects)
            {
                if (gameObject != null)
                {
                    Object.DestroyImmediate(gameObject);
                }
            }

            _objects.Clear();
        }

        /// <summary>Creates a GameObject that is destroyed when the test ends.</summary>
        protected GameObject NewObject(bool active = true, string name = "Test Object")
        {
            var gameObject = new GameObject(name);
            gameObject.SetActive(active);

            return Track(gameObject);
        }

        /// <summary>Has <paramref name="gameObject"/> destroyed when the test ends.</summary>
        protected GameObject Track(GameObject gameObject)
        {
            _objects.Add(gameObject);

            return gameObject;
        }

        /// <summary>
        /// Creates a scope with a <c>log(text)</c> function that adds to <see cref="Log"/>, and runs
        /// <paramref name="source"/> in it.
        /// </summary>
        protected ChowScope NewScope(string source)
        {
            var scope = new ChowScope();
            scope.AddFunction("log", text => Log.Add(text.ToString()));
            ChowEngine.Run(source, scope);

            return scope;
        }

        /// <summary>Waits for <paramref name="count"/> frames.</summary>
        protected static IEnumerator Frames(int count)
        {
            for (var i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        /// <summary>How many times <paramref name="entry"/> is in <see cref="Log"/>.</summary>
        protected int CountOf(string entry)
        {
            var count = 0;

            foreach (var logged in Log)
            {
                if (logged == entry)
                {
                    count++;
                }
            }

            return count;
        }
    }
}
