using NUnit.Framework;
using SecondCatch.Input;
using SecondCatch.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SecondCatch.Tests
{
    public sealed class StationSettingsTests
    {
        private const string Profile = "tests.secondCatch.stationBindings";

        [SetUp]
        public void SetUp()
        {
            PlayerPrefs.DeleteKey(Profile);
            StationBindings.Reload(Profile);
        }

        [TearDown]
        public void TearDown()
        {
            PlayerPrefs.DeleteKey(Profile);
            PlayerPrefs.Save();
            StationBindings.Reload();
        }

        [Test]
        public void BindingSurvivesRestartWithoutChangingOtherStationOrOverlappingGlobalShortcuts()
        {
            Assert.AreEqual("↓", StationBindings.GetLabel(StationAction.LowerNet));
            Assert.AreEqual("↑", StationBindings.GetLabel(StationAction.RaiseSail));
            Assert.IsFalse(StationBindings.TryBind(StationAction.LowerNet, Key.UpArrow, out string duplicate));
            Assert.IsNotEmpty(duplicate);
            Assert.IsFalse(StationBindings.TryBind(StationAction.LowerNet, Key.E, out _));
            Assert.IsTrue(StationBindings.TryBind(StationAction.LowerNet, Key.F, out _));
            StationBindings.Reload(Profile);
            Assert.AreEqual(Key.F, StationBindings.GetKey(StationAction.LowerNet));
            Assert.AreEqual(Key.DownArrow, StationBindings.GetKey(StationAction.LowerSail));
            Assert.IsTrue(StationBindings.TryBind(StationAction.LowerSail, Key.F, out _));
            StationBindings.ResetDefaults();
            Assert.AreEqual(Key.DownArrow, StationBindings.GetKey(StationAction.LowerNet));
        }

        [Test]
        public void InvalidSavedPairDefaultsOnlyItsOwnStation()
        {
            PlayerPrefs.SetString(Profile, "UpArrow,UpArrow,F,G");
            StationBindings.Reload(Profile);
            Assert.AreEqual(Key.DownArrow, StationBindings.GetKey(StationAction.LowerNet));
            Assert.AreEqual(Key.F, StationBindings.GetKey(StationAction.LowerSail));
            Assert.AreEqual(Key.G, StationBindings.GetKey(StationAction.RaiseSail));
        }

        [Test]
        public void UnsupportedExclusiveFallsBackToBorderlessAndUnknownModeMaximizes()
        {
            Assert.AreEqual(DisplayMode.Borderless, DisplaySettings.SupportedMode(DisplayMode.Exclusive, false));
            Assert.AreEqual(DisplayMode.Exclusive, DisplaySettings.SupportedMode(DisplayMode.Exclusive, true));
            Assert.AreEqual(DisplayMode.Maximized, DisplaySettings.SupportedMode((DisplayMode)99, false));
        }
    }
}
