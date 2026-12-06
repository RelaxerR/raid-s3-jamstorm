using System.Collections;
using System.Linq;
using NUnit.Framework;
using SecondCatch.Application;
using SecondCatch.Boat;
using SecondCatch.Solo;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SecondCatch.Tests
{
    /// <summary>Этап D: обучение ведёт по чекпоинтам, спасает моряка, респавнит на чекпоинте и гасит кнопку в меню.</summary>
    public sealed class TutorialFlowTests : VoyageTestFixture
    {
        [UnityTest]
        public IEnumerator TutorialWalksThroughCheckpointsRescuesSailorAndFinishes()
        {
            yield return StartTutorial();
            var tutorial = SceneComponent<TutorialController>();
            var boat = SceneComponent<BoatController>();
            var session = App.Session;
            Assert.NotNull(session);
            Assert.AreEqual(TutorialController.Step.Rowing, tutorial.CurrentStep);
            Assert.AreEqual(0f, Time.timeScale, "Вводный текст ставит игру на паузу");
            Click(ButtonNamed(tutorial, "Next"));
            Assert.AreEqual(1f, Time.timeScale);

            for (int i = 0; i < 9; i++)
            {
                Transform target = tutorial.CurrentTarget;
                Assert.NotNull(target, $"Нет цели чекпоинта {i}");
                PlaceBoat(boat, target.position + Vector3.up * 3f);
                yield return null;
                yield return null;
                if (Time.timeScale == 0f) Click(ButtonNamed(tutorial, "Next"));
            }
            Assert.AreEqual(TutorialController.Step.Sailor, tutorial.CurrentStep);

            using (var input = new GameViewInputScope())
            {
                var keyboard = InputSystem.AddDevice<Keyboard>();
                try
                {
                    PlaceBoat(boat, tutorial.CurrentTarget.position + Vector3.up);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
                    yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    yield return null;
                }
                finally { InputSystem.RemoveDevice(keyboard); }
            }
            Assert.IsTrue(tutorial.SailorSaved, "Моряк должен присоединиться к команде");
            Assert.AreEqual("crew.anna", session.CrewAt(SoloGameSession.SAIL_ID));
            Assert.AreEqual(TutorialController.Step.Fishing, tutorial.CurrentStep);
            Click(ButtonNamed(tutorial, "Next"));

            Assert.IsTrue(SceneComponent<HomeShallowsController>().CollectFish());
            yield return null;
            Assert.AreEqual(TutorialController.Step.Return, tutorial.CurrentStep);
            Click(ButtonNamed(tutorial, "Next"));

            Assert.IsTrue(App.ReturnToPort());
            yield return WaitFor(() => session.InPort, "Обучение не вернуло лодку в порт");
            yield return null;
            Assert.AreEqual(TutorialController.Step.Done, tutorial.CurrentStep);
            Click(ButtonNamed(tutorial, "Next"));
            yield return WaitForScene(GameScenes.MENU);
            Assert.IsTrue(SaveSystem.TutorialDone);
            Assert.IsNull(App.Session);
        }

        [UnityTest]
        public IEnumerator DeathRespawnsAtCheckpointInsteadOfPort()
        {
            yield return StartTutorial();
            var tutorial = SceneComponent<TutorialController>();
            var boat = SceneComponent<BoatController>();
            var voyage = SceneComponent<HomeShallowsController>();
            Click(ButtonNamed(tutorial, "Next"));
            Vector3 checkpoint = boat.transform.position;
            // Контактный урон рифов покрыт ScenePipelineTests; здесь проверяем окно гибели и респавн обучения.
            boat.Health.TakeDamage(boat.MaxHitPoints);
            yield return WaitFor(() => voyage.IsDestroyed, "Урон не потопил лодку");
            Assert.AreEqual(0f, Time.timeScale, "Гибель в обучении показывает окно с паузой");
            yield return null;
            yield return null;
            Click(ButtonNamed(tutorial, "Respawn"));
            Assert.IsTrue(App.Session.AtSea, "Респавн на чекпоинте, а не возврат в порт");
            Assert.AreEqual(TutorialController.Step.Rowing, tutorial.CurrentStep);
            Assert.Less(Vector3.Distance(boat.transform.position, checkpoint), 2f);
        }

        private static IEnumerator StartTutorial()
        {
            yield return SceneManager.LoadSceneAsync(GameScenes.Path(GameScenes.BOOT));
            yield return WaitForScene(GameScenes.MENU);
            Assert.IsTrue(App.StartTutorial());
            yield return WaitForScene(GameScenes.TUTORIAL);
        }

        private static Button ButtonNamed(TutorialController tutorial, string name) =>
            tutorial.GetComponentsInChildren<Button>(true).Single(button => button.name == name);
    }
}
