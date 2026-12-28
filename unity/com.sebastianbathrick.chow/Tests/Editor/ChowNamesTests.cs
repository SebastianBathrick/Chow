using System;
using Chow.Unity.Internal;
using NUnit.Framework;

namespace Chow.Unity.Tests
{
    /// <summary>How C# member names become the names scripts use.</summary>
    [TestFixture]
    public class ChowNamesTests
    {
        [TestCase("isOpen", "is_open")]
        [TestCase("IsOpen", "is_open")]
        [TestCase("_isOpen", "is_open")]
        [TestCase("__isOpen", "is_open")]
        [TestCase("m_IsOpen", "is_open")]
        [TestCase("m_isOpen", "is_open")]
        [TestCase("Open", "open")]
        [TestCase("x", "x")]
        [TestCase("X", "x")]
        [TestCase("is_open", "is_open")]
        [TestCase("Is_Open", "is_open")]
        [TestCase("GetComponent", "get_component")]
        [TestCase("IsActiveAndEnabled", "is_active_and_enabled")]
        [TestCase("fixedUpdate", "fixed_update")]
        public void FromMember_CamelOrPascalCase_BecomesSnakeCase(string memberName, string expected)
        {
            Assert.That(ChowNames.FromMember(memberName), Is.EqualTo(expected));
        }

        [TestCase("OnGUI", "on_gui")]
        [TestCase("HP", "hp")]
        [TestCase("playerID", "player_id")]
        [TestCase("HTTPServer", "http_server")]
        [TestCase("getURLFor", "get_url_for")]
        [TestCase("UIManager", "ui_manager")]
        public void FromMember_RunOfCapitals_StaysOneWord(string memberName, string expected)
        {
            Assert.That(ChowNames.FromMember(memberName), Is.EqualTo(expected));
        }

        [TestCase("Vector3", "vector3")]
        [TestCase("Vector3Int", "vector3_int")]
        [TestCase("position2D", "position2d")]
        [TestCase("Is2DMode", "is2d_mode")]
        [TestCase("maxHP2", "max_hp2")]
        public void FromMember_Number_StaysWithTheWordBeforeIt(string memberName, string expected)
        {
            Assert.That(ChowNames.FromMember(memberName), Is.EqualTo(expected));
        }

        [TestCase("")]
        [TestCase("_")]
        [TestCase("___")]
        [TestCase("m_")]
        [TestCase("m__")]
        public void FromMember_NothingButAPrefix_Throws(string memberName)
        {
            Assert.Throws<ArgumentException>(() => ChowNames.FromMember(memberName));
        }

        [Test]
        public void FromMember_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => ChowNames.FromMember(null));
        }

        [TestCase("door")]
        [TestCase("Door")]
        [TestCase("_door")]
        [TestCase("door_2")]
        [TestCase("__init__")]
        public void IsIdentifier_NameChowAccepts_IsTrue(string name)
        {
            Assert.That(ChowNames.IsIdentifier(name), Is.True);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(" ")]
        [TestCase("2door")]
        [TestCase("do or")]
        [TestCase("do-or")]
        [TestCase("door.open")]
        [TestCase("door()")]
        [TestCase("dör")]
        public void IsIdentifier_AnythingElse_IsFalse(string name)
        {
            Assert.That(ChowNames.IsIdentifier(name), Is.False);
        }
    }
}
