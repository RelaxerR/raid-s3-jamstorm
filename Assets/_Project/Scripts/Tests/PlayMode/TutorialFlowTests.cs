using System.Collections;
using System.Linq;
using NUnit.Framework;
using SecondCatch.Application;
using SecondCatch.Boat;
using SecondCatch.Solo;
using SecondCatch.Stations;
using SecondCatch.UI;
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
            Assert.IsTrue(SceneComponent<HarpoonStation>().enabled, "Учебный гарпун привязан к багряной рыбе");
            Assert.AreEqual(TutorialController.Step.Rowing, tutorial.CurrentStep);
            Assert.AreEqual(0f, Time.timeScale, "Вводный текст ставит игру на паузу");
            Click(ButtonNamed(tutorial, "Next"));
            Assert.AreEqual(1f, Time.timeScale);

            yield return PassBuoys(tutorial, boat);
            Assert.AreEqual(TutorialController.Step.Sail, tutorial.CurrentStep);
            Assert.IsTrue(tutorial.GetComponentsInChildren<Text>().Any(label => label.text.Contains("↕")));
            Click(ButtonNamed(tutorial, "Next"));
            Assert.IsNull(session.CrewAt(SoloGameSession.SAIL_ID));
            Assert.AreEqual(SailPosition.Folded, boat.Sail.Position);
            yield return ScrollWheel(120f);
            Assert.AreEqual(SailPosition.Folded, boat.Sail.Position);
            var sailButton = SceneComponent<StationActionBar>().GetComponentsInChildren<Button>()
                .Single(button => button.name == "SailSlot");
            Click(sailButton);
            Assert.AreEqual(SailPosition.Partial, boat.Sail.Position);

            yield return PassBuoys(tutorial, boat);
            Assert.AreEqual(TutorialController.Step.Snake, tutorial.CurrentStep);
            Click(ButtonNamed(tutorial, "Next"));
            yield return PassBuoys(tutorial, boat);
            Assert.AreEqual(TutorialController.Step.Sailor, tutorial.CurrentStep);
            Click(ButtonNamed(tutorial, "Next"));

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
            Assert.IsTrue(tutorial.GetComponentsInChildren<Text>().Any(label => label.text.Contains("Колесо вверх")));
            Click(ButtonNamed(tutorial, "Next"));
            yield return ScrollWheel(120f);
            Assert.AreEqual(SailPosition.Full, boat.Sail.Position);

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

        [UnityTest]
        public IEnumerator LeavingTutorialPreservesCampaignOnDiskAndInMemory()
        {
            yield return StartNewGame();
            var campaign = App.Session;
            campaign.ApplySave(new SessionSave { coins = 314 });
            Assert.IsTrue(App.OpenMenu());
            yield return WaitForScene(GameScenes.MENU);
            Assert.AreEqual(314, SaveSystem.Load().coins);

            Assert.IsTrue(App.StartTutorial());
            yield return WaitForScene(GameScenes.TUTORIAL);
            Assert.AreNotSame(campaign, App.Session);
            Click(ButtonNamed(SceneComponent<TutorialController>(), "Next"));
            Assert.IsTrue(App.OpenMenu());
            yield return WaitForScene(GameScenes.MENU);

            Assert.AreSame(campaign, App.Session);
            Assert.AreEqual(314, SaveSystem.Load().coins);
            Assert.IsFalse(SaveSystem.TutorialDone);
        }

        [UnityTest]
        public IEnumerator ReturnToPortFromPauseCannotDiscardCargoInPort()
        {
            yield return StartNewGame();
            var campaign = App.Session;
            Assert.IsTrue(App.Depart());
            Assert.IsTrue(campaign.CatchFish(FishCargo.AzureFish));
            Assert.IsTrue(App.ReturnToPort());
            yield return WaitForPort();

            Assert.IsFalse(App.ReturnToPortFromPause());
            Assert.AreEqual(1, campaign.Cargo.Count);
        }

        private static IEnumerator PassBuoys(TutorialController tutorial, BoatController boat)
        {
            for (int i = 0; i < 3; i++)
            {
                var target = tutorial.CurrentTarget;
                Assert.NotNull(target, $"Missing buoy {i} for {tutorial.CurrentStep}");
                PlaceBoat(boat, target.position + Vector3.up * 3f);
                yield return null;
                yield return null;
            }
        }

        private static IEnumerator ScrollWheel(float delta)
        {
            using var input = new GameViewInputScope();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                InputSystem.QueueStateEvent(mouse, new MouseState { scroll = new Vector2(0f, delta) });
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState());
                yield return null;
            }
            finally { InputSystem.RemoveDevice(mouse); }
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
