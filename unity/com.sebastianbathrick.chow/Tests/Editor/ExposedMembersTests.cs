using System;
using System.Linq;
using Chow.Unity.Internal;
using NUnit.Framework;
using UnityEngine;

// The types below exist only to be read by reflection, so their members are never used.
#pragma warning disable CS0067, CS0169, CS0414, CS0649, IDE0051, IDE0052

namespace System.Runtime.CompilerServices
{
    // Lets this assembly declare an init-only setter, which Unity's C# needs this type for.
    static class IsExternalInit
    {
    }
}

namespace Chow.Unity.Tests
{
    /// <summary>Which members [ChowExposed] shares, and under what names.</summary>
    [TestFixture]
    public class ExposedMembersTests
    {
        #region Types to inspect

        class Door
        {
            [ChowExposed] public bool isOpen;
            [ChowExposed] bool _locked;
            [ChowExposed] public readonly int Width = 2;
            [ChowExposed] public const int MaxDoors = 4;
            [ChowExposed] public static int Count;
            [ChowExposed("hp")] public int HitPoints;

            [ChowExposed] public float Speed { get; set; }
            [ChowExposed] public int Health { get; private set; }
            [ChowExposed] public int Armour { get; protected set; }
            [ChowExposed] public string Label => "door";
            [ChowExposed] public string Material { get; init; }
            [ChowExposed] int Secret { get; set; }
            [ChowExposed] public int Volume { set { } }

            [ChowExposed] public void Open() { }
            [ChowExposed] void Close() { }
            [ChowExposed] public static void ResetAll() { }

            public int notExposed;
            public int NotExposedEither { get; set; }
            public void AlsoNotExposed() { }
        }

        class Base
        {
            [ChowExposed] public int baseField;
            [ChowExposed] int _hiddenBaseField;
            [ChowExposed] public virtual int Level { get; set; }
            [ChowExposed] public virtual void Toggle() { }
        }

        class Derived : Base
        {
            [ChowExposed] public int derivedField;
            public override int Level { get; set; }
            public override void Toggle() { }
        }

        class NameClash
        {
            [ChowExposed] public bool isOpen;
            [ChowExposed] public bool IsOpen => isOpen;
        }

        class Overloads
        {
            [ChowExposed] public void Open() { }
            [ChowExposed] public void Open(float speed) { }
        }

        class ExplicitNameClash
        {
            [ChowExposed] public int health;
            [ChowExposed("health")] public int HitPoints;
        }

        class BadExplicitName
        {
            [ChowExposed("hit points")] public int HitPoints;
        }

        class BadDerivedName
        {
            [ChowExposed] public int _2d;
        }

        class WithIndexer
        {
            [ChowExposed] public int this[int index] => index;
        }

        class Lever : MonoBehaviour
        {
            [ChowExposed] public bool pulled;
            [ChowExposed] public void Pull() { }
        }

        [ChowExposed] class Marked { }

        [ChowExposed("Gate")] class Renamed { }

        [ChowExposed("not a name")] class BadlyRenamed { }

        class Unmarked { }

        class ChildOfMarked : Marked { }

        #endregion

        static ExposedMember Find(Type type, string chowName)
        {
            return ExposedMembers.Of(type).Single(member => member.ChowName == chowName);
        }

        #region Which members

        [Test]
        public void Of_MembersWithoutTheAttribute_AreLeftOut()
        {
            var names = ExposedMembers.Of(typeof(Door)).Select(member => member.ChowName).ToArray();

            Assert.That(names, Is.EquivalentTo(new[]
            {
                "is_open", "locked", "width", "max_doors", "count", "hp", "speed", "health", "armour", "label",
                "material", "secret", "volume", "open", "close", "reset_all",
            }));
        }

        [Test]
        public void Of_PrivateMembers_AreFound()
        {
            Assert.That(Find(typeof(Door), "locked").Kind, Is.EqualTo(ExposedMemberKind.Field));
            Assert.That(Find(typeof(Door), "secret").Kind, Is.EqualTo(ExposedMemberKind.Property));
            Assert.That(Find(typeof(Door), "close").Kind, Is.EqualTo(ExposedMemberKind.Method));
        }

        [Test]
        public void Of_MonoBehaviour_SharesNoneOfUnitysOwnMembers()
        {
            var names = ExposedMembers.Of(typeof(Lever)).Select(member => member.ChowName).ToArray();

            Assert.That(names, Is.EquivalentTo(new[] { "pulled", "pull" }));
        }

        [Test]
        public void Of_TypeWithNothingMarked_IsEmpty()
        {
            Assert.That(ExposedMembers.Of(typeof(Unmarked)), Is.Empty);
        }

        [Test]
        public void Of_SameTypeTwice_ReturnsTheSameList()
        {
            Assert.That(ExposedMembers.Of(typeof(Door)), Is.SameAs(ExposedMembers.Of(typeof(Door))));
        }

        [Test]
        public void Of_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => ExposedMembers.Of(null));
        }

        #endregion

        #region Names

        [Test]
        public void Of_NameGivenToTheAttribute_IsUsedAsWritten()
        {
            Assert.That(Find(typeof(Door), "hp").Member.Name, Is.EqualTo("HitPoints"));
        }

        [Test]
        public void Of_TwoMembersWithTheSameChowName_Throws()
        {
            var error = Assert.Throws<InvalidOperationException>(() => ExposedMembers.Of(typeof(NameClash)));

            Assert.That(error.Message, Does.Contain("'is_open'"));
        }

        [Test]
        public void Of_OverloadedMethods_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => ExposedMembers.Of(typeof(Overloads)));
        }

        [Test]
        public void Of_GivenNameThatMatchesAnotherMember_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => ExposedMembers.Of(typeof(ExplicitNameClash)));
        }

        [TestCase(typeof(BadExplicitName))]
        [TestCase(typeof(BadDerivedName))]
        public void Of_NameChowDoesNotAccept_Throws(Type type)
        {
            Assert.Throws<InvalidOperationException>(() => ExposedMembers.Of(type));
        }

        #endregion

        #region Reading and writing

        [Test]
        public void Of_Field_CanBeReadAndWritten()
        {
            var field = Find(typeof(Door), "is_open");

            Assert.That(field.Kind, Is.EqualTo(ExposedMemberKind.Field));
            Assert.That(field.CanRead, Is.True);
            Assert.That(field.CanWrite, Is.True);
            Assert.That(field.IsStatic, Is.False);
        }

        [TestCase("width")]
        [TestCase("max_doors")]
        public void Of_ReadOnlyFieldOrConstant_CanOnlyBeRead(string chowName)
        {
            var field = Find(typeof(Door), chowName);

            Assert.That(field.CanRead, Is.True);
            Assert.That(field.CanWrite, Is.False);
        }

        [TestCase("speed")]
        [TestCase("secret")]
        public void Of_PropertyWithBothAccessorsAlike_CanBeReadAndWritten(string chowName)
        {
            var property = Find(typeof(Door), chowName);

            Assert.That(property.CanRead, Is.True);
            Assert.That(property.CanWrite, Is.True);
        }

        [TestCase("health")]
        [TestCase("armour")]
        [TestCase("label")]
        [TestCase("material")]
        public void Of_PropertyWithNoSetterOrANarrowerOne_CanOnlyBeRead(string chowName)
        {
            var property = Find(typeof(Door), chowName);

            Assert.That(property.CanRead, Is.True);
            Assert.That(property.CanWrite, Is.False);
        }

        [Test]
        public void Of_PropertyWithOnlyASetter_CanOnlyBeWritten()
        {
            var property = Find(typeof(Door), "volume");

            Assert.That(property.CanRead, Is.False);
            Assert.That(property.CanWrite, Is.True);
        }

        [Test]
        public void Of_Method_IsNeitherReadNorWritten()
        {
            var method = Find(typeof(Door), "open");

            Assert.That(method.Kind, Is.EqualTo(ExposedMemberKind.Method));
            Assert.That(method.CanRead, Is.False);
            Assert.That(method.CanWrite, Is.False);
        }

        [TestCase("count")]
        [TestCase("max_doors")]
        [TestCase("reset_all")]
        public void Of_StaticMember_IsMarkedStatic(string chowName)
        {
            Assert.That(Find(typeof(Door), chowName).IsStatic, Is.True);
        }

        [Test]
        public void Of_Indexer_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => ExposedMembers.Of(typeof(WithIndexer)));
        }

        #endregion

        #region Inheritance

        [Test]
        public void Of_DerivedType_IncludesItsBaseTypesMembers()
        {
            var names = ExposedMembers.Of(typeof(Derived)).Select(member => member.ChowName).ToArray();

            Assert.That(names, Is.EquivalentTo(new[]
            {
                "derived_field", "base_field", "hidden_base_field", "level", "toggle",
            }));
        }

        [TestCase("level")]
        [TestCase("toggle")]
        public void Of_OverriddenMember_IsListedOnceAsTheOverride(string chowName)
        {
            Assert.That(Find(typeof(Derived), chowName).Member.DeclaringType, Is.EqualTo(typeof(Derived)));
        }

        #endregion

        #region Class names

        [Test]
        public void TryGetClassName_MarkedClass_IsItsOwnName()
        {
            Assert.That(ExposedMembers.TryGetClassName(typeof(Marked), out var className), Is.True);
            Assert.That(className, Is.EqualTo("Marked"));
        }

        [Test]
        public void TryGetClassName_NameGivenToTheAttribute_IsUsed()
        {
            Assert.That(ExposedMembers.TryGetClassName(typeof(Renamed), out var className), Is.True);
            Assert.That(className, Is.EqualTo("Gate"));
        }

        [TestCase(typeof(Unmarked))]
        [TestCase(typeof(ChildOfMarked))]
        public void TryGetClassName_ClassNotMarkedItself_IsFalse(Type type)
        {
            Assert.That(ExposedMembers.TryGetClassName(type, out var className), Is.False);
            Assert.That(className, Is.Null);
        }

        [Test]
        public void TryGetClassName_NameChowDoesNotAccept_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => ExposedMembers.TryGetClassName(typeof(BadlyRenamed), out _));
        }

        #endregion

        #region The attribute

        [Test]
        public void Constructor_NullName_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => _ = new ChowExposedAttribute(null));
        }

        [Test]
        public void Name_NoneGiven_IsNull()
        {
            Assert.That(new ChowExposedAttribute().Name, Is.Null);
        }

        #endregion
    }
}
