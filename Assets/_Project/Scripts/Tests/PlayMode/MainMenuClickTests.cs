using System.Collections;
using System.Linq;
using NUnit.Framework;
using SecondCatch.Application;
using SecondCatch.UI;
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

        private static Button MenuButton(MainMenuController menu, string name) =>
            menu.GetComponentsInChildren<Button>(true).Single(button => button.name == name);
    }
}
