using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using SecondCatch.Application;
using SecondCatch.Solo;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SecondCatch.Tests
{
    public sealed class SaveRecoveryFlowTests : VoyageTestFixture
    {
        [UnityTest]
        public IEnumerator ContinueExplainsBothFailuresThenRestoresThePreviousPort()
        {
            const string future = "{\"saveVersion\":42,\"coins\":150}";
            File.WriteAllText(SaveSystem.SavePath, future);
            yield return SceneManager.LoadSceneAsync(GameScenes.Path(GameScenes.BOOT));
            yield return WaitForScene(GameScenes.MENU);
            var menu = SceneComponent<MainMenuController>();
            var button = menu.GetComponentsInChildren<Button>().Single(item => item.name == "Continue");
            Assert.IsTrue(button.interactable);
            button.onClick.Invoke();
            Assert.AreEqual(SaveStatus.Unsupported, App.LastContinueStatus);
            StringAssert.Contains("версия", App.Error);
            Assert.IsNull(App.Session);
            Assert.AreEqual(future, File.ReadAllText(SaveSystem.SavePath));

            File.WriteAllText(SaveSystem.SavePath, "{");
            var lastPort = new SoloGameSession();
            lastPort.CheatCoins(71);
            File.WriteAllText(SaveSystem.SavePath + ".bak", JsonUtility.ToJson(lastPort.ToSave()));
            button.onClick.Invoke();
            Assert.AreEqual(SaveStatus.Corrupt, App.LastContinueStatus);
            StringAssert.Contains("Восстановите", App.Error);
            Assert.IsTrue(App.RecoverSavedGame());
            yield return WaitForPort();
            Assert.AreEqual(71, App.Session.Coins);
            Assert.AreEqual(71, SaveSystem.Load().coins);
            string original = Directory.GetFiles(Path.GetDirectoryName(SaveSystem.SavePath), "*.original").Single();
            Assert.AreEqual("{", File.ReadAllText(original));
        }
    }
}
