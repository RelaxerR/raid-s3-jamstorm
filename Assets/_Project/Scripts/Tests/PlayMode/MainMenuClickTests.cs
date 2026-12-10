using System.Collections;
using System.Linq;
using NUnit.Framework;
using SecondCatch.Application;
using SecondCatch.UI;
using SecondCatch.Input;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SecondCatch.Tests
{
    /// <summary>Клики главного меню доходят до кнопок: сцены меню/Boot несут EventSystem только из кода.</summary>
    public sealed class MainMenuClickTests : VoyageTestFixture
    {
        [UnityTest]
        public IEnumerator MenuButtonsAreClickableAndNewGameStarts()
        {
            yield return SceneManager.LoadSceneAsync(GameScenes.Path(GameScenes.BOOT));
            yield return WaitForScene(GameScenes.MENU);

            var system = EventSystem.current;
            Assert.NotNull(system, "Без EventSystem клики меню не обрабатываются");
            Assert.NotNull(system.GetComponent<InputSystemUIInputModule>());

            var menu = SceneComponent<MainMenuController>();
            Click(MenuButton(menu, "Settings"));
            Assert.IsTrue(SettingsPanel.IsOpen, "Кнопка настроек открывает попап");
            SettingsPanel.Hide();

            Click(MenuButton(menu, "NewGame"));
            yield return WaitForPort();
            Assert.NotNull(App.Session);
            Assert.AreEqual(0, App.Session.Coins);
        }

        [UnityTest]
        public IEnumerator CreditsScrollWithoutHidingBackAndRestoreMenuButtons()
        {
            yield return SceneManager.LoadSceneAsync(GameScenes.Path(GameScenes.BOOT));
            yield return WaitForScene(GameScenes.MENU);
            var menu = SceneComponent<MainMenuController>();
            Click(MenuButton(menu, "Credits"));
            yield return null;
            var scroll = menu.GetComponentInChildren<ScrollRect>();
            Assert.NotNull(scroll);
            Assert.IsFalse(MenuButton(menu, "NewGame").gameObject.activeInHierarchy);
            var banner = scroll.content.Find("CreditsLogos/Raid3Banner").GetComponent<Image>();
            Assert.NotNull(banner.sprite);
            Assert.IsTrue(banner.preserveAspect);
            Assert.Greater(banner.rectTransform.rect.width / banner.rectTransform.rect.height, 2.9f);
            var back = MenuButton(menu, "Back");
            var text = scroll.content.GetComponentInChildren<Text>();
            StringAssert.StartsWith("Разработчики\n\nJamstorm", text.text);
            StringAssert.EndsWith("Raid3 · 2 0 2 6", text.text);
            Assert.That(text.rectTransform.rect.height, Is.GreaterThanOrEqualTo(text.preferredHeight - 1f));
            Assert.That(scroll.content.rect.width, Is.EqualTo(scroll.viewport.rect.width).Within(1f));

            // Simulate a short window, keeping the back button outside the clipped viewport.
            scroll.viewport.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 200f);
            Canvas.ForceUpdateCanvases();
            Assert.Greater(scroll.content.rect.height, scroll.viewport.rect.height);
            Vector3 backPosition = back.transform.position;
            scroll.verticalNormalizedPosition = 0f;
            yield return null;
            Assert.AreEqual(backPosition, back.transform.position);
            Click(back);
            yield return null;

            Assert.IsTrue(MenuButton(menu, "NewGame").gameObject.activeInHierarchy);
            Assert.IsTrue(MenuButton(menu, "Tutorial").gameObject.activeInHierarchy);
            Click(MenuButton(menu, "Settings"));
            Assert.IsTrue(SettingsPanel.IsOpen);
        }

        [UnityTest]
        public IEnumerator SettingsTabsCaptureAStationKeyAndPreviewDisplayModes()
        {
            yield return SceneManager.LoadSceneAsync(GameScenes.Path(GameScenes.BOOT));
            yield return WaitForScene(GameScenes.MENU);
            Click(MenuButton(SceneComponent<MainMenuController>(), "Settings"));
            yield return null;
            var panel = Object.FindFirstObjectByType<SettingsPanel>();
            Button FindButton(string name) => panel.GetComponentsInChildren<Button>().Single(b => b.name == name);
            const string profile = "tests.secondCatch.settingsPanel";
            PlayerPrefs.DeleteKey(profile);
            StationBindings.Reload(profile);
            using var input = new GameViewInputScope();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                Click(FindButton("Tab1"));
                yield return null;
                Click(FindButton("LowerNet"));
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F));
                yield return null;
                Assert.AreEqual(Key.F, StationBindings.GetKey(StationAction.LowerNet));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                Click(FindButton("Defaults"));
                Assert.AreEqual(Key.DownArrow, StationBindings.GetKey(StationAction.LowerNet));
                Click(FindButton("Tab2"));
                yield return null;
                var mode = FindButton("Mode").GetComponentInChildren<Text>();
                string before = mode.text;
                Click(FindButton("Mode"));
                Assert.AreNotEqual(before, mode.text);
                Assert.IsNotEmpty(FindButton("Resolution").GetComponentInChildren<Text>().text);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                yield return null;
                Assert.IsFalse(SettingsPanel.IsOpen);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                PlayerPrefs.DeleteKey(profile);
                StationBindings.Reload();
                SettingsPanel.Hide();
            }
        }

        private static Button MenuButton(MainMenuController menu, string name) =>
            menu.GetComponentsInChildren<Button>(true).Single(button => button.name == name);
    }
}
