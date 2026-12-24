using System.Collections.Generic;
using Adapters;
using NUnit.Framework;

namespace Tests.EditMode
{
    public class ControlBindingsTests
    {
        readonly Dictionary<string, string> _keys = new();

        [SetUp]
        public void SetUp() => _keys.Clear();

        [Test]
        public void DefaultsAreUniqueAndAssignable()
        {
            var ids = new HashSet<string>();
            foreach (var action in ControlBindings.Actions)
            {
                Assert.IsTrue(ids.Add(action.Id));
                Assert.IsNull(ControlBindings.TryAssign(_keys, action.Id, action.Id, false));
            }
            foreach (var key in ControlBindings.Slots) Assert.IsTrue(ids.Contains(key));
        }

        [Test]
        public void ConflictRequiresConfirmationAndSwapsCurrentKeys()
        {
            Assert.IsNull(ControlBindings.TryAssign(_keys, "W", "T", false));
            Assert.IsNotNull(ControlBindings.TryAssign(_keys, "W", "R", false));
            Assert.AreEqual("T", _keys["W"]);
            Assert.IsFalse(_keys.ContainsKey("R"));
            Assert.IsNull(ControlBindings.TryAssign(_keys, "W", "R", true));
            Assert.AreEqual("R", _keys["W"]);
            Assert.AreEqual("T", _keys["R"]);
        }

        [TestCase("Tab", "Escape")]
        [TestCase("3", "MMB")]
        [TestCase("LMB", "W")]
        public void InvalidKeysAndIncompatibleSwapsDoNotChangeBindings(string id, string key)
        {
            Assert.IsNotNull(ControlBindings.TryAssign(_keys, id, key, true));
            Assert.IsEmpty(_keys);
        }

        [Test]
        public void FireAndAimCanSwapMouseButtons()
        {
            Assert.IsNull(ControlBindings.TryAssign(_keys, "LMB", "RMB", true));
            Assert.AreEqual("LMB", _keys["RMB"]);
            Assert.AreEqual("RMB", _keys["LMB"]);
        }
    }
}
