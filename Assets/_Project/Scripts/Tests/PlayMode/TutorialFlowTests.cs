using System.Collections;
using System.Linq;
using NUnit.Framework;
using SecondCatch.Input;
using SecondCatch.Application;
using SecondCatch.Boat;
using SecondCatch.Fishing;
using SecondCatch.Player;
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

            var startingPlayer = SceneComponent<PlayerController>();
            Assert.AreSame(boat.Helm, startingPlayer.GetAvailableStation(), "The tutorial helm must be reachable from spawn");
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
            Assert.IsTrue(tutorial.CurrentTarget.Find("RescueArrow").gameObject.activeInHierarchy);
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
            Assert.IsFalse(GameObject.Find("SailorPOI").transform.Find("RescueArrow").gameObject.activeSelf);
            Assert.IsTrue(tutorial.SailorSaved, "Моряк должен присоединиться к команде");
            Assert.AreEqual("crew.anna", session.CrewAt(SoloGameSession.SAIL_ID));
            Transform crewModel = boat.transform.Find("crew.anna");
            Assert.IsNotNull(crewModel, "The rescued sailor appears aboard.");
            Assert.IsTrue(crewModel.GetComponentInChildren<Animator>().isHuman);
            Assert.IsFalse(GameObject.Find("SailorPOI").transform.Find("Sailor").gameObject.activeSelf);
            Assert.AreEqual(TutorialController.Step.Fishing, tutorial.CurrentStep);
            Assert.IsTrue(tutorial.GetComponentsInChildren<Text>().Any(label => label.text.Contains("Колесо вверх")));
            Click(ButtonNamed(tutorial, "Next"));
            yield return ScrollWheel(120f);
            Assert.AreEqual(SailPosition.Full, boat.Sail.Position);

            yield return FishAtTutorialMarker(tutorial, boat, session);
            yield return null;
            Assert.AreEqual(TutorialController.Step.Return, tutorial.CurrentStep);
            Click(ButtonNamed(tutorial, "Next"));

            Assert.IsTrue(App.ReturnToPort());
            yield return WaitFor(() => session.InPort, "Обучение не вернуло лодку в порт");
            yield return null;
            Assert.AreEqual(TutorialController.Step.Done, tutorial.CurrentStep);
            var finalText = tutorial.GetComponentsInChildren<Text>().Single(label => label.text.StartsWith("Обучение пройдено"));
            Canvas.ForceUpdateCanvases();
            Assert.AreEqual(HorizontalWrapMode.Wrap, finalText.horizontalOverflow);
            Assert.GreaterOrEqual(finalText.rectTransform.rect.height + 1f, finalText.preferredHeight);
            Assert.IsTrue(tutorial.transform.GetComponentsInChildren<Image>().Any(icon => icon.name == "LessonIcon" && icon.sprite != null));
            Click(ButtonNamed(tutorial, "Next"));
            yield return WaitForScene(GameScenes.MENU);
            Assert.IsTrue(SaveSystem.TutorialDone);
            Assert.IsNull(App.Session);
        }

        [UnityTest]
        public IEnumerator StarterOarsStrikeASceneReefOnceAndBackOut()
        {
            yield return StartTutorial();
            var tutorial = SceneComponent<TutorialController>();
            Click(ButtonNamed(tutorial, "Next"));
            var boat = SceneComponent<BoatController>();
            var player = SceneComponent<PlayerController>();
            var reef = tutorial.GetComponentsInChildren<BoatDamageSource>().First();
            var rock = reef.GetComponent<BoxCollider>();
            Assert.IsFalse(rock.isTrigger);
            // Approach an actual flat face with the local drift, starting clear of its neighbors.
            Vector3 heading = reef.transform.forward;
            if (Vector3.Dot(heading, boat.Waves.DriftVelocityAt(reef.transform.position)) < 0f) heading = -heading;
            Vector3 start = reef.transform.position - heading * 10f;
            start.y = boat.transform.position.y;
            PlaceBoat(boat, start);
            boat.transform.rotation = Quaternion.LookRotation(heading);
            PlacePlayer(player, boat.Helm);
            Assert.IsTrue(boat.Helm.TryEnter(player));
            float hp = boat.HitPoints;
            int sounds = 0;
            boat.Health.ObstacleHit += type => { if (type == BoatObstacleType.Reef) sounds++; };
            using var input = new GameViewInputScope();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            Time.timeScale = 2f;
            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                yield return WaitFor(() => sounds > 0, "Full rowing stroke did not hit the authored reef");
                Assert.Less(boat.HitPoints, hp);
                Assert.AreEqual(1, sounds);
                hp = boat.HitPoints;
                yield return new WaitForSeconds(2.2f);
                Vector3 stopped = boat.transform.position;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S));
                yield return WaitFor(() => Vector3.Dot(boat.transform.position - stopped, heading) < -0.7f,
                    "The starter boat could not reverse from the reef");
                Assert.AreEqual(1, sounds);
                Assert.AreEqual(hp, boat.HitPoints);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                Time.timeScale = 1f;
            }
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

        private static IEnumerator FishAtTutorialMarker(TutorialController tutorial, BoatController boat, SoloGameSession session)
        {
            var school = Schools().Single(school => Vector3.Distance(school.transform.position, tutorial.CurrentTarget.position) < 0.1f);
            Assert.IsTrue(school.isActiveAndEnabled);
            var net = SceneComponent<NetStation>();
            var deck = SceneComponent<DeckCatch>();
            var player = SceneComponent<PlayerController>();
            var camera = SceneComponent<UnityEngine.Camera>();
            using var input = new GameViewInputScope();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                if (player.ActiveStation != null) yield return Press(keyboard, Key.E);
                PlacePlayer(player, net);
                Assert.AreSame(net, player.GetAvailableStation());
                yield return Press(keyboard, Key.E);
                Assert.AreSame(net, player.ActiveStation);
                yield return Press(keyboard, StationBindings.GetKey(StationAction.LowerNet));
                yield return WaitFor(() => net.State == NetState.Deployed, "Bound key did not lower the tutorial net");

                // Approach the marked school from open water under the sail raised after rescuing Anna.
                Vector3 heading = Vector3.back;
                boat.transform.rotation = Quaternion.LookRotation(heading);
                boat.Wind.SetWind(heading, 10f, 1f);
                PlaceBoat(boat, school.transform.position - heading * 5f + Vector3.up);
                yield return WaitFor(() => net.Count > 0, "Passing the tutorial school did not fill the deployed net");
                Assert.AreEqual(0, session.Cargo.Count);
                yield return Press(keyboard, StationBindings.GetKey(StationAction.RaiseNet));
                yield return WaitFor(() => net.State == NetState.Stowed && deck.GetComponentInChildren<FishOnDeck>() != null,
                    "Bound key did not land the tutorial catch on deck");
                yield return Press(keyboard, Key.E);
                Assert.AreEqual(PlayerControlMode.Walking, player.ControlMode);
                Assert.AreEqual(TutorialController.Step.Fishing, tutorial.CurrentStep);

                float deadline = Time.realtimeSinceStartup + 8f;
                while (session.Cargo.Count == 0)
                {
                    Assert.Less(Time.realtimeSinceStartup, deadline, "Clicking a visible tutorial fish did not put it in the barrel");
                    var fish = VisibleDeckFish(deck, camera).FirstOrDefault();
                    if (fish != null) yield return Click(mouse, camera.WorldToScreenPoint(fish.transform.position));
                    else yield return null;
                }
                Assert.AreEqual(1, session.Cargo.First.Count);
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
            }
        }

        private static IEnumerator PassBuoys(TutorialController tutorial, BoatController boat)
        {
            for (int i = 0; i < 3; i++)
            {
                var target = tutorial.CurrentTarget;
                Assert.NotNull(target, $"Missing buoy {i} for {tutorial.CurrentStep}");
                var visible = tutorial.GetComponentsInChildren<Transform>()
                    .Where(marker => marker.name == "TutorialBuoy").ToArray();
                CollectionAssert.AreEqual(new[] { target }, visible);
                Assert.AreEqual(i, tutorial.CurrentBuoy, "Each checkpoint requires a distinct approach.");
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

        [UnityTest]
        public IEnumerator EscapeKeepsTutorialPausedUntilNext()
        {
            yield return StartTutorial();
            var tutorial = SceneComponent<TutorialController>();
            using var input = new GameViewInputScope();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                for (int press = 0; press < 2; press++)
                {
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                    yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    yield return null;
                    Assert.IsFalse(PauseMenu.IsPaused);
                    Assert.AreEqual(0f, Time.timeScale, "Окно обучения продолжает удерживать паузу");
                }
            }
            finally { InputSystem.RemoveDevice(keyboard); }

            Click(ButtonNamed(tutorial, "Next"));
            Assert.AreEqual(1f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator RespawnAfterRescueRestoresTheSailStationAssignment()
        {
            yield return StartTutorial();
            var tutorial = SceneComponent<TutorialController>();
            var boat = SceneComponent<BoatController>();
            var voyage = SceneComponent<HomeShallowsController>();
            Click(ButtonNamed(tutorial, "Next"));
            yield return AdvanceTutorialAndRescueSailor(tutorial, boat);
            Click(ButtonNamed(tutorial, "Next"));

            boat.Health.TakeDamage(boat.MaxHitPoints);
            yield return WaitFor(() => voyage.IsDestroyed, "Урон не потопил лодку");
            Assert.IsNull(voyage.Session.CrewAt(SoloGameSession.SAIL_ID));
            yield return null;
            yield return null;
            Click(ButtonNamed(tutorial, "Respawn"));

            Assert.IsTrue(voyage.Session.AtSea);
            Assert.AreEqual(TutorialController.Step.Fishing, tutorial.CurrentStep);
            Assert.AreEqual("crew.anna", voyage.Session.CrewAt(SoloGameSession.SAIL_ID));
            Assert.IsTrue(SceneComponent<SailStation>().CrewActive);
        }

        private static IEnumerator AdvanceTutorialAndRescueSailor(TutorialController tutorial, BoatController boat)
        {
            for (int i = 0; i < 9; i++)
            {
                Transform target = tutorial.CurrentTarget;
                Assert.NotNull(target, $"Нет цели чекпоинта {i}");
                var visible = tutorial.GetComponentsInChildren<Transform>()
                    .Where(marker => marker.name == "TutorialBuoy").ToArray();
                CollectionAssert.AreEqual(new[] { target }, visible);
                Assert.AreEqual((TutorialController.Step)(i / 3), tutorial.CurrentStep);
                Assert.AreEqual(i % 3, tutorial.CurrentBuoy, "Each checkpoint requires a distinct approach.");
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
