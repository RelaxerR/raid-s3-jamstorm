using System.Collections;
using System.Linq;
using NUnit.Framework;
using SecondCatch.Application;
using SecondCatch.UI;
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
            Assert.AreEqual(TextAnchor.MiddleCenter, MenuButton(menu, "NewGame").GetComponentInChildren<Text>().alignment);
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
            var back = MenuButton(menu, "Back");
            var text = scroll.content.GetComponentInChildren<Text>();
            StringAssert.StartsWith("Разработчики\n\nJamstorm", text.text);
            StringAssert.EndsWith("Raid3 · 2026", text.text);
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

        private static Button MenuButton(MainMenuController menu, string name) =>
            menu.GetComponentsInChildren<Button>(true).Single(button => button.name == name);
    }
}
