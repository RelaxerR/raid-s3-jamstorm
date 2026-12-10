using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SecondCatch.Tests
{
    public sealed class FishSchoolTests : VoyageTestFixture
    {
        [UnityTest]
        public IEnumerator AutoPickupSkipsAnotherSpeciesAndUsesTheSpaceInAPartlyFilledBarrel()
        {
            yield return StartNewGame();
            Assert.IsTrue(App.Depart());
            var session = App.Session;
            var deck = SceneComponent<DeckCatch>();
            Assert.IsTrue(session.CatchFish(FishCargo.AmberFish));
            Assert.AreEqual(1, session.TakeSchoolIntoNet(1, 1, 100, FishCargo.AzureFish));
            Assert.AreEqual(1, session.TakeSchoolIntoNet(2, 1, 100, FishCargo.AmberFish));
            session.LandNetCatch();
            yield return WaitFor(() => deck.GetComponentsInChildren<FishOnDeck>().Length == 2, "Catch did not land");

            Assert.AreEqual(DeckFishStoreResult.Incompatible, session.StoreDeckFish(FishCargo.AzureFish));
            Assert.IsTrue(deck.TryAutoStoreOne(), "The collector must skip azure and store amber.");
            Assert.AreEqual(FishCargo.AmberFish, session.Cargo.First.FishId);
            Assert.AreEqual(2, session.Cargo.First.Count);
            Assert.AreEqual(1, session.DeckFishCount);
        }

        [UnityTest]
        public IEnumerator SchoolModelsIdentifyTheSpeciesThatCanBeCaught()
        {
            yield return StartNewGame();
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var schools = Schools();
            foreach (var (species, expected) in new[]
            {
                (FishCargo.AzureFish, new[] { "Herring", "Mackerel", "Sea_Bass" }),
                (FishCargo.AmberFish, new[] { "Red_Snapper", "Sea_Bream", "Grouper" }),
                (FishCargo.PredatorFish, new[] { "Chert" })
            })
            {
                var school = schools.First(s => s.FishId == species && s.gameObject.activeInHierarchy);
                var swimmers = school.GetComponentsInChildren<Animation>();
                Assert.That(swimmers, Has.Length.EqualTo(school.transform.childCount));
                var skins = swimmers.Select(swimmer => swimmer.GetComponentInChildren<SkinnedMeshRenderer>()).ToArray();
                CollectionAssert.AreEquivalent(expected, skins.Select(skin => skin.sharedMesh.name).Distinct());
                Assert.IsTrue(swimmers.All(swimmer => swimmer.IsPlaying("Swim")));
                Assert.IsTrue(skins.All(skin => skin.bounds.size.magnitude is > 0.2f and < 4f));
                Assert.IsTrue(skins.All(skin => skin.sharedMaterial.mainTexture != null));
                if (species == FishCargo.PredatorFish)
                    Assert.AreEqual("Chert_Texture", skins[0].sharedMaterial.mainTexture.name);
            }
        }

        [UnityTest]
        public IEnumerator VoyageAppliesTheSameLayoutToSchoolTriggersAndCrimsonGrounds()
        {
            yield return StartNewGame();
            var session = App.Session;
            session.ApplySave(new SessionSave { voyageLayoutSeed = 41 });
            Assert.IsTrue(App.Depart());
            yield return null;
            yield return null;
            var schools = Schools();
            foreach (var school in schools.Where(s => s.SchoolId >= 9 && s.SchoolId <= 15))
            {
                bool expected = session.FishingSpotRoll(school.SchoolId) % 100 < session.OptionalSchoolPercent;
                Assert.AreEqual(expected, school.gameObject.activeInHierarchy, school.name);
                Vector3 position = school.transform.position;
                school.StartVoyage(session);
                Assert.AreEqual(position, school.transform.position, school.name);
                Assert.AreEqual(expected, school.gameObject.activeInHierarchy, school.name);
            }
            foreach (int id in new[] { 1, 8, 101, 102 })
                Assert.IsTrue(schools.Single(s => s.SchoolId == id).gameObject.activeInHierarchy);
            for (int i = 0; i < 11; i++)
                Assert.AreEqual(session.FishingSpotRoll(20000 + i) % 100 < session.OptionalCrimsonPercent,
                    GameObject.Find($"CrimsonFish ({i + 1})") != null);
            Assert.IsNotNull(GameObject.Find("CrimsonFish"));
        }

        [UnityTest]
        public IEnumerator BootVoyageUsesNetAndMouseOnTheMovingBoatAndReturnsToPort()
        {
            yield return StartNewGame();
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var session = App.Session;
            var boat = SceneComponent<BoatController>();
            Vector3 departure = boat.transform.position;
            var portZone = SceneComponent<PortZone>();
            var school = Schools()[0];
            // Take the clear stretch of water north of the school and use a fixed wind.
            // This test drives the sail and pickup; wind transitions are exercised later in the same voyage.
            Vector3 approach = school.transform.position + Vector3.forward * 10f;
            approach.y = departure.y;
            SceneComponent<WaveController>().enabled = false;
            PlaceBoat(boat, approach);
            yield return WaitFor(() => portZone.ReadyToDock, "Boat must leave the berth");
            var player = SceneComponent<PlayerController>();
            var sail = SceneComponent<SailStation>();
            var net = SceneComponent<NetStation>();
            var deck = SceneComponent<DeckCatch>();
            // This voyage checks wind and cargo; overboard loss has its own tests.
            SetDeckField(deck, "_lossChance", 0f);
            var hold = Object.FindObjectsByType<CargoHold>().Single(barrel => barrel.BarrelIndex == 0);
            var feedbackAudio = deck.GetComponent<AudioSource>();
            Assert.NotNull(feedbackAudio);
            var camera = SceneComponent<UnityEngine.Camera>();

            using var input = new GameViewInputScope();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                var netSlot = SceneComponent<StationActionBar>().GetComponentsInChildren<Button>().Single(slot => slot.name == "NetSlot");
                Assert.IsFalse(net.CrewActive);
                yield return Press(keyboard, Key.Digit1);
                Assert.AreEqual(NetState.Stowed, net.State);
                Assert.IsNull(player.ActiveStation);
                PlacePlayer(player, net);
                yield return null;
                Click(netSlot);
                Assert.AreSame(net, player.ActiveStation);
                yield return Press(keyboard, Key.E);
                Assert.AreSame(net, player.GetAvailableStation());
                yield return Press(keyboard, Key.E);
                Assert.AreSame(net, player.ActiveStation);
                Assert.AreEqual(NetState.Stowed, net.State);
                StringAssert.Contains("0/100", Hint());
                Assert.IsTrue(net.AllowsCameraOrbit, "The net camera should preserve access to orbit.");

                yield return Press(keyboard, StationBindings.GetKey(StationAction.LowerNet));
                Assert.AreSame(net, player.ActiveStation);
                Assert.AreEqual(NetState.Lowering, net.State);
                yield return WaitFor(() => net.State == NetState.Deployed, "Net did not lower");
                yield return Press(keyboard, Key.E);
                Assert.AreEqual(PlayerControlMode.Walking, player.ControlMode);
                StringAssert.DoesNotContain("Сеть:", Hint());
                Assert.AreEqual(NetState.Deployed, net.State);

                player.transform.localPosition = new Vector3(0f, player.transform.localPosition.y, 0f);
                Assert.IsTrue(sail.TryEnter(player));
                // целимся в первый косяк, чтобы тест не зависел от его позиции на уровне.
                Vector3 toSchool = Vector3.ProjectOnPlane(school.transform.position - boat.transform.position, Vector3.up);
                boat.Wind.SetWind(toSchool, 5f, 1f);
                yield return WaitFor(() => Vector3.Dot(boat.Wind.Direction, toSchool.normalized) > 0.999f,
                    "Wind did not settle along the test approach");
                boat.transform.rotation = Quaternion.LookRotation(toSchool, Vector3.up);
                boat.SetSailRaised(true);
                player.ExitStation();
                // Keep the helm manned on the approach so waves cannot turn the unattended rudder.
                PlacePlayer(player, boat.Helm);
                yield return Press(keyboard, Key.E);
                Assert.AreSame(boat.Helm, player.ActiveStation);
                yield return WaitFor(() => !school.gameObject.activeSelf, "Sailing through the first school did not yield fish");
                Assert.Greater(boat.LongitudinalSpeed, 0.5f);
                yield return Press(keyboard, Key.E);
                PlacePlayer(player, net);
                yield return Press(keyboard, Key.E);
                Assert.AreSame(net, player.ActiveStation);
                AssertInFrame(camera, school.transform.position);
                AssertInFrame(camera, net.transform.position);
                Assert.AreEqual(10, net.Count);
                Assert.AreEqual(0, session.Cargo.Count);
                Assert.AreEqual(0, session.DeckFishCount);
                yield return Press(keyboard, StationBindings.GetKey(StationAction.RaiseNet));
                Assert.AreEqual(NetState.Raising, net.State);
                yield return Press(keyboard, StationBindings.GetKey(StationAction.RaiseNet));
                Assert.AreEqual(NetState.Raising, net.State);
                yield return Press(keyboard, Key.E);
                Assert.AreEqual(PlayerControlMode.Walking, player.ControlMode);

                yield return WaitFor(() => deck.GetComponentsInChildren<FishOnDeck>().Length == 10, "Raise did not spawn deck fish");
                Assert.AreEqual(NetState.Stowed, net.State);
                Assert.AreEqual(0, net.Count);
                Assert.AreEqual(0, session.Cargo.Count);
                Assert.AreEqual("Улов · Бочка 1 0/100 · пусто\nТуша 0/1\nКонтракт: Лазурная ×10 — примите в порту", CargoLabel().text);
                StringAssert.Contains("Клик по рыбе", Hint());

                foreach (float x in new[] { -1f, 1f })
                    foreach (float z in new[] { -2f, 2f })
                        AssertInFrame(camera, boat.transform.TransformPoint(new Vector3(x, 0f, z)));

                FishOnDeck fish = VisibleDeckFish(deck, camera).First();
                Assert.AreSame(boat.transform, fish.transform.parent.parent);
                Vector2 target = camera.WorldToScreenPoint(fish.transform.position);
                Vector3 start = hold.transform.InverseTransformPoint(fish.transform.position);
                // Boat fittings between the camera and the selected fish must not steal a pickup.
                var fitting = new GameObject("SailFitting", typeof(BoxCollider));
                fitting.transform.SetParent(boat.transform);
                fitting.transform.position = Vector3.Lerp(camera.transform.position, fish.transform.position, 0.75f);
                fitting.transform.localScale = Vector3.one * 0.4f;
                Physics.SyncTransforms();
                Assert.IsTrue(Physics.Raycast(camera.ScreenPointToRay(target), out var firstHit));
                Assert.AreSame(fitting.transform, firstHit.collider.transform);
                float clickedAt = Time.time;
                yield return Click(mouse, target);
                Object.Destroy(fitting);
                Assert.AreEqual(1, session.Cargo.Count);
                Assert.AreEqual(9, session.DeckFishCount);
                Assert.AreSame(hold.transform, fish.transform.parent);
                Assert.IsTrue(fish.gameObject.activeInHierarchy);
                Assert.IsTrue(fish.GetComponentInChildren<SkinnedMeshRenderer>().enabled);
                Assert.IsFalse(fish.GetComponent<Collider>().enabled);
                Assert.AreEqual(DeckFishStoreResult.Unavailable, fish.TryStore(session));
                Assert.AreEqual(1, session.Cargo.Count);
                Assert.IsEmpty(hold.GetComponentsInChildren<CargoFish>());
                Assert.AreEqual("sfx_fish_pickup", feedbackAudio.clip.name);
                yield return WaitFor(() => fish != null && Vector3.Distance(start, fish.transform.localPosition) > 0.08f,
                    "The selected fish did not travel to the hold");
                yield return WaitFor(() => fish == null, "The transfer did not finish");
                Assert.That(Time.time - clickedAt, Is.InRange(0.19f, 0.4f));
                Assert.AreEqual(1, hold.GetComponentsInChildren<CargoFish>().Length);
                yield return WaitFor(() => CargoLabel().text.Contains("Бочка 1 1/100"), "HUD did not show the stored fish");

                Vector2 plainDeck = camera.WorldToScreenPoint(boat.transform.TransformPoint(new Vector3(0.65f, 0.06f, 1.65f)));
                Assert.IsTrue(camera.pixelRect.Contains(plainDeck));
                yield return Click(mouse, plainDeck);
                Assert.AreEqual(1, session.Cargo.Count);

                FishOnDeck incompatible = VisibleDeckFish(deck, camera).First();
                FieldInfo fishId = typeof(FishOnDeck).GetField("_fishId", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.NotNull(fishId);
                fishId.SetValue(incompatible, "fish.other");
                yield return Click(mouse, camera.WorldToScreenPoint(incompatible.transform.position));
                yield return WaitFor(() => Hint().Contains("В бочке другой вид"), "HUD did not explain the incompatible fish");
                Assert.AreEqual("sfx_ui_error", feedbackAudio.clip.name);
                Assert.IsTrue(incompatible.GetComponent<Collider>().enabled);
                Assert.AreSame(deck.transform, incompatible.transform.parent);
                Assert.AreEqual(1, session.Cargo.Count);
                fishId.SetValue(incompatible, FishCargo.AzureFish);

                Assert.IsTrue(portZone.ReadyToDock);
                boat.SetSailRaised(false);
                boat.ResetMotion();
                while (session.Cargo.Count < session.Cargo.Capacity)
                    Assert.IsTrue(session.CatchFish(FishCargo.AzureFish));
                FishOnDeck rejected = VisibleDeckFish(deck, camera).First();
                yield return Click(mouse, camera.WorldToScreenPoint(rejected.transform.position));
                yield return WaitFor(() => Hint().Contains("Бочка заполнена"), "HUD did not explain the rejection");
                Assert.AreEqual("sfx_barrel_full", feedbackAudio.clip.name);
                Assert.IsTrue(rejected.gameObject.activeSelf);
                Assert.IsTrue(rejected.GetComponent<Collider>().enabled);
                Assert.AreEqual(9, session.DeckFishCount);

                var wind = boat.Wind;
                var randomState = Random.state;
                bool changedDirection = false;
                wind.WindDirectionChanged += _ => changedDirection = true;
                try
                {
                    Random.InitState(124);
                    // Advance the scheduled deadline; ordinary Update still selects and blends the next wind.
                    typeof(WindController).GetProperty(nameof(WindController.TimeUntilChange)).SetValue(wind, 0.25f);
                    yield return WaitFor(() => changedDirection, "The voyage did not encounter a timed wind change");
                    Assert.That(wind.TimeUntilChange, Is.InRange(119f, 300f));
                    yield return new WaitForSeconds(2.1f);
                    Assert.IsTrue(session.AtSea);
                    Assert.AreSame(session, App.Session);
                }
                finally
                {
                    Random.state = randomState;
                }

                // Телепортируем в порт: тест про сохранение груза, а не про навигацию сквозь препятствия.
                PlaceBoat(boat, departure);
                yield return WaitForPort();
                Assert.IsFalse(session.AtSea);
                Assert.AreEqual(0, session.DeckFishCount);
                Assert.AreEqual(session.Cargo.Capacity, session.Cargo.Count, "Docking must preserve the barrel");
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator NetRaisesUseDifferentFreeDeckPoints()
        {
            yield return StartNewGame();
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var deck = SceneComponent<DeckCatch>();
            SetDeckField(deck, "_lossChance", 0f);
            var net = SceneComponent<NetStation>();
            var player = SceneComponent<PlayerController>();
            PlacePlayer(player, net);
            Assert.IsTrue(net.TryEnter(player));
            Vector2Int[] firstPoints = null;
            var randomState = Random.state;
            try
            {
                for (int haul = 0; haul < 3; haul++)
                {
                    yield return SetNetState(net, NetState.Deployed);
                    int catchSize = haul < 2 ? 10 : 45;
                    Assert.AreEqual(catchSize, App.Session.TakeSchoolIntoNet(90 + haul, catchSize, 100,
                        haul < 2 ? FishCargo.AzureFish : FishCargo.AmberFish));
                    Random.InitState(124 + haul);
                    yield return SetNetState(net, NetState.Stowed);
                    int visible = haul < 2 ? 10 : 55;
                    yield return WaitFor(() => deck.GetComponentsInChildren<FishOnDeck>().Length == visible,
                        "The raise did not fill the available deck points");
                    var fish = deck.GetComponentsInChildren<FishOnDeck>();
                    Vector2Int[] occupied = fish.Select(DeckPoint).ToArray();
                    if (haul < 2)
                    {
                        Assert.AreEqual(visible, occupied.Distinct().Count());
                        Assert.IsTrue(occupied.All(point => point.x >= 0 && point.x < 4 && point.y >= 0 && point.y < 5));
                    }
                    else
                    {
                        Assert.AreEqual(DeckFishStoreResult.Stored, fish[0].TryStore(App.Session));
                        yield return null;
                        CollectionAssert.AreEquivalent(fish.Skip(1), deck.GetComponentsInChildren<FishOnDeck>());
                    }

                    if (haul == 0)
                    {
                        firstPoints = occupied;
                        foreach (FishOnDeck selected in fish)
                            Assert.AreEqual(DeckFishStoreResult.Stored, selected.TryStore(App.Session));
                    }
                    else if (haul == 1)
                    {
                        Assert.IsFalse(firstPoints.ToHashSet().SetEquals(occupied), "Different seeds chose the same deck points");
                    }
                }
                Assert.AreEqual(54, App.Session.DeckFishCount);
            }
            finally { Random.state = randomState; }
        }

        private static Vector2Int DeckPoint(FishOnDeck fish)
        {
            Vector3 position = fish.transform.localPosition;
            Rect area = DeckCatch.LandingArea;
            return new Vector2Int(Mathf.FloorToInt((position.x - area.xMin) / area.width * 4),
                Mathf.FloorToInt((position.z - area.yMin) / area.height * 5));
        }

        [UnityTest]
        public IEnumerator StationaryHullInsideSchoolCatchesOnlyAfterStartingToMove()
        {
            yield return StartNewGame();
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var session = App.Session;
            Assert.AreSame(session, SceneComponent<HomeShallowsController>().Session);
            var boat = SceneComponent<BoatController>();
            var first = Schools()[0];
            var player = SceneComponent<PlayerController>();
            var net = SceneComponent<NetStation>();
            SceneComponent<WaveController>().enabled = false;
            PlaceBoat(boat, first.transform.position + Vector3.up);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(first.gameObject.activeSelf);
            Assert.AreEqual(0, session.Cargo.Count);
            Assert.AreEqual(0, net.Count);

            PlacePlayer(player, net);
            Assert.IsTrue(net.TryEnter(player));
            yield return SetNetState(net, NetState.Deployed);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(0f, boat.CurrentSpeed, 0.001f);
            Assert.AreEqual(0, net.Count, "Lowering the net at rest must not take fish");
            Assert.IsTrue(first.gameObject.activeSelf);

            boat.SetSailRaised(true);
            yield return WaitFor(() => net.Count == 10, "The net missed the school when the hull began to move");
            Assert.GreaterOrEqual(boat.CurrentSpeed, 0.05f);
            Assert.AreEqual(0, session.Cargo.Count);
            Collider hull = boat.GetComponentsInChildren<Collider>().Single(SceneComponent<HomeShallowsController>().IsHull);
            Assert.IsFalse(first.TryCollect(hull));
        }

        [UnityTest]
        public IEnumerator NetAndDeckCatchSurviveContinue()
        {
            yield return StartNewGame();
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var session = App.Session;
            var net = SceneComponent<NetStation>();
            var player = SceneComponent<PlayerController>();
            PlacePlayer(player, net);
            Assert.IsTrue(net.TryEnter(player));
            yield return SetNetState(net, NetState.Deployed);
            var school = Schools()[0];
            PlaceBoat(SceneComponent<BoatController>(), school.transform.position + Vector3.up);
            yield return WaitFor(() => net.Count == 10, "The drifting hull did not catch the school");

            Assert.IsTrue(App.OpenMenu());
            yield return WaitForScene(GameScenes.MENU);
            Assert.IsTrue(App.ContinueGame());
            yield return WaitForScene(GameScenes.SEA);
            net = SceneComponent<NetStation>();
            player = SceneComponent<PlayerController>();
            Assert.AreEqual(NetState.Deployed, net.State);
            Assert.AreEqual(10, net.Count);
            Assert.IsFalse(Schools()[0].gameObject.activeSelf);
            PlacePlayer(player, net);
            Assert.IsTrue(net.TryEnter(player));
            yield return SetNetState(net, NetState.Stowed);
            player.ExitStation();

            var deck = SceneComponent<DeckCatch>();
            yield return WaitFor(() => deck.GetComponentsInChildren<FishOnDeck>().Length == 10, "Loose fish did not appear");
            var fish = deck.GetComponentInChildren<FishOnDeck>();
            Assert.AreEqual(DeckFishStoreResult.Stored, fish.TryStore(session));
            Assert.AreEqual(DeckFishStoreResult.Unavailable, fish.TryStore(session));
            yield return WaitFor(() => SceneComponent<CargoHold>().GetComponentsInChildren<CargoFish>().Length == 1,
                "The hold did not render the stored fish");

            Assert.IsTrue(App.OpenMenu());
            yield return WaitForScene(GameScenes.MENU);
            Assert.IsTrue(App.ContinueGame());
            yield return WaitForScene(GameScenes.SEA);
            Assert.AreEqual(1, session.Cargo.Count);
            Assert.AreEqual(9, SceneComponent<DeckCatch>().GetComponentsInChildren<FishOnDeck>().Length);
            Assert.IsFalse(Schools()[0].gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator LossChanceFallsAcrossBoatLocalRiskBandAndReportsOneJump()
        {
            yield return StartNewGame();
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var deck = SceneComponent<DeckCatch>();
            var boat = SceneComponent<BoatController>();
            PlaceBoat(boat, new Vector3(-15f, boat.transform.position.y, 26f));
            boat.transform.rotation = Quaternion.Euler(0f, 57f, 0f);
            LandFullDeck();
            yield return WaitFor(() => deck.GetComponentsInChildren<FishOnDeck>().Length == 20, "The deck did not fill");
            var fish = deck.GetComponentsInChildren<FishOnDeck>();
            FishOnDeck lost = fish[0];
            var losses = new List<FishOnDeck>();
            deck.FishLost += losses.Add;
            long revision = App.Session.Revision;

            int rolls = 0;
            float Roll()
            {
                rolls++;
                return 0.20f;
            }

            CheckForLoss(deck, Roll);
            Assert.AreEqual(0, rolls, "Loss tick fired before its interval");

            // Only the edge fish exceeds the 20% roll immediately after landing.
            float[] xPositions = { 0.79f, 0.55f, 0.40f, 0.30f };
            for (int i = 0; i < fish.Length; i++)
                fish[i].transform.localPosition = new Vector3(i < xPositions.Length ? xPositions[i] : 0f, 0f, 0f);
            SetDeckField(deck, "_nextLossCheck", Time.time);
            CheckForLoss(deck, Roll);

            Assert.AreEqual(fish.Length, rolls);
            CollectionAssert.AreEqual(new[] { lost }, losses);
            Assert.IsTrue(lost.gameObject.activeInHierarchy);
            Assert.IsTrue(lost.GetComponentInChildren<Renderer>().enabled);
            Assert.IsFalse(lost.GetComponent<Collider>().enabled);
            Assert.IsTrue(fish.Skip(1).All(candidate => candidate.GetComponent<Collider>().enabled));
            Assert.AreEqual(19, App.Session.DeckFishCount);
            Assert.AreEqual(0, App.Session.Cargo.Count);
            Assert.AreEqual(revision + 1, App.Session.Revision);
            Assert.AreEqual(DeckFishStoreResult.Unavailable, lost.TryStore(App.Session));
            Assert.IsFalse(lost.TryLose(App.Session, Vector3.right));

            // Force another tick while the same fish is still visible in flight.
            foreach (FishOnDeck candidate in fish.Skip(1))
                candidate.transform.localPosition = Vector3.zero;
            SetDeckField(deck, "_nextLossCheck", Time.time);
            CheckForLoss(deck, () => 1f);
            CollectionAssert.AreEqual(new[] { lost }, losses);
            Assert.AreEqual(revision + 1, App.Session.Revision);

            yield return WaitFor(() => lost != null && lost.transform.localPosition.x > 1f,
                "The fish did not visibly cross the side of the rotated boat");
            yield return WaitFor(() => lost == null, "The fish did not disappear after the jump");
            yield return WaitFor(() => Hint().Contains("Рыба упала за борт"), "HUD did not report the loss");
            Assert.AreEqual(1, losses.Count);
        }

        [UnityTest]
        public IEnumerator OlderFishInTheMiddleCanEscapeOnARollThatSparesFreshFish()
        {
            yield return StartNewGame();
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var deck = SceneComponent<DeckCatch>();
            SetDeckField(deck, "_lossChance", 0f);
            var session = App.Session;
            Assert.AreEqual(1, session.TakeSchoolIntoNet(97, 1, 100));
            session.LandNetCatch();
            yield return WaitFor(() => deck.GetComponentInChildren<FishOnDeck>() != null, "Old fish missing");
            var old = deck.GetComponentInChildren<FishOnDeck>();
            float previousScale = Time.timeScale;
            try
            {
                Time.timeScale = 3f;
                yield return new WaitForSeconds(10f);
                Assert.AreEqual(1, session.TakeSchoolIntoNet(98, 1, 100));
                session.LandNetCatch();
                yield return WaitFor(() => deck.GetComponentsInChildren<FishOnDeck>().Length == 2, "Fresh fish missing");
                var fresh = deck.GetComponentsInChildren<FishOnDeck>().Single(fish => fish != old);
                old.transform.localPosition = fresh.transform.localPosition = Vector3.zero;
                SetDeckField(deck, "_lossChance", 0.3f);
                SetDeckField(deck, "_nextLossCheck", Time.time);
                CheckForLoss(deck, () => 0.04f);
                Assert.IsFalse(old.GetComponent<Collider>().enabled);
                Assert.IsTrue(fresh.GetComponent<Collider>().enabled);
                Assert.AreEqual(1, session.DeckFishCount);
            }
            finally { Time.timeScale = previousScale; }
        }

        [UnityTest]
        public IEnumerator OldHaulEscapesOverboardByTwentySecondsWithoutTakingTheNextHaul()
        {
            yield return StartNewGame();
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var deck = SceneComponent<DeckCatch>();
            // Keep the random checks out of the deadline measurement.
            SetDeckField(deck, "_lossChance", 0f);
            var net = SceneComponent<NetStation>();
            var player = SceneComponent<PlayerController>();
            PlacePlayer(player, net);
            Assert.IsTrue(net.TryEnter(player));
            yield return SetNetState(net, NetState.Deployed);
            Assert.AreEqual(45, App.Session.TakeSchoolIntoNet(98, 45, 100));
            float raisedAt = Time.time;
            yield return SetNetState(net, NetState.Stowed);
            yield return WaitFor(() => deck.GetComponentsInChildren<FishOnDeck>().Length == 45, "Incomplete unload");
            var original = deck.GetComponentsInChildren<FishOnDeck>();
            Assert.AreEqual(45, original.Length);
            var lost = new List<FishOnDeck>();
            deck.FishLost += lost.Add;
            float previousScale = Time.timeScale;
            try
            {
                Time.timeScale = 3f;
                yield return new WaitForSeconds(8f);
                yield return SetNetState(net, NetState.Deployed);
                Assert.AreEqual(3, App.Session.TakeSchoolIntoNet(97, 3, 100));
                yield return SetNetState(net, NetState.Stowed);
                Assert.AreEqual(48, App.Session.DeckFishCount);
                yield return WaitFor(() => lost.Count == 45, "First haul did not leap overboard");
                Assert.That(Time.time - raisedAt, Is.InRange(19.4f, 20f));
                CollectionAssert.AreEquivalent(original, lost);
                Assert.IsTrue(lost.All(fish => fish.gameObject.activeSelf && !fish.GetComponent<Collider>().enabled));
                Assert.AreEqual(3, App.Session.DeckFishCount);
                yield return WaitFor(() => original.All(fish => fish == null), "The jump animation did not finish");
                Assert.AreEqual(3, deck.GetComponentsInChildren<FishOnDeck>().Length);
            }
            finally { Time.timeScale = previousScale; }
        }

        [UnityTest]
        public IEnumerator OrdinarySchoolRepopulatesAndCanBeCaughtAgainWithinTheVoyage()
        {
            yield return StartNewGame();
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var boat = SceneComponent<BoatController>();
            var school = Schools()[1];
            typeof(FishSchool).GetField("_respawnSeconds", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(school, 2f);
            var net = SceneComponent<NetStation>();
            var player = SceneComponent<PlayerController>();
            PlacePlayer(player, net);
            Assert.IsTrue(net.TryEnter(player));
            yield return SetNetState(net, NetState.Deployed);
            PlaceBoat(boat, school.transform.position + Vector3.up);
            yield return WaitFor(() => !school.gameObject.activeSelf, "The regular school was not collected");
            int portion = net.Count;
            Assert.Greater(portion, 0);
            PlaceBoat(boat, school.transform.position + Vector3.right * 12f + Vector3.up);
            yield return SetNetState(net, NetState.Stowed);
            yield return WaitFor(() => school.gameObject.activeSelf, "Regular school did not return");
            Assert.IsFalse(App.Session.WasSchoolCollected(school.SchoolId));
            yield return SetNetState(net, NetState.Deployed);
            PlaceBoat(boat, school.transform.position + Vector3.up);
            yield return WaitFor(() => net.Count == portion, "Respawned school did not provide a fresh portion");
        }

        [UnityTest]
        public IEnumerator ClickWinsOverLossTickForTheSameEdgeFish()
        {
            yield return StartNewGame();
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var deck = SceneComponent<DeckCatch>();
            var camera = SceneComponent<UnityEngine.Camera>();
            SetDeckField(deck, "_lossChance", 0f);
            LandFullDeck();
            yield return WaitFor(() => deck.GetComponentsInChildren<FishOnDeck>().Length == 20, "The deck did not fill");
            FishOnDeck clicked = VisibleDeckFish(deck, camera).First();
            var losses = new List<FishOnDeck>();
            deck.FishLost += losses.Add;
            long revision = App.Session.Revision;

            using var input = new GameViewInputScope();
            var mouse = InputSystem.AddDevice<Mouse>();
            bool armed = false;
            void ArmLossOnClick()
            {
                if (armed || !mouse.leftButton.wasPressedThisFrame) return;
                SetDeckField(deck, "_lossChance", 1f);
                SetDeckField(deck, "_lossEdgeDistance", float.MaxValue);
                SetDeckField(deck, "_nextLossCheck", Time.time);
                armed = true;
            }

            InputSystem.onAfterUpdate += ArmLossOnClick;
            try
            {
                yield return Click(mouse, camera.WorldToScreenPoint(clicked.transform.position));
                Assert.IsTrue(armed);
                Assert.IsTrue(deck.HasRecentLoss, "No other fish was lost on the click frame");
                Assert.AreEqual(1, App.Session.Cargo.Count);
                Assert.AreEqual(0, clicked.transform.parent.GetComponent<CargoHold>().BarrelIndex);
                Assert.AreEqual(0, App.Session.DeckFishCount);
                // +20: сбор рыбы и 19 потерь; +1 сверху — возможная чешуя при клик-сборе (30%).
                Assert.That(App.Session.Revision, Is.InRange(revision + 20, revision + 21));
                Assert.AreEqual(19, losses.Count);
                Assert.AreEqual(19, losses.Distinct().Count());
                CollectionAssert.DoesNotContain(losses, clicked);
            }
            finally
            {
                InputSystem.onAfterUpdate -= ArmLossOnClick;
                InputSystem.RemoveDevice(mouse);
            }
        }

        [UnityTest]
        public IEnumerator OverflowAnimatesIntoOwnedBarrelsAndHoldingEReleasesTheThird()
        {
            yield return StartNewGame();
            var session = App.Session;
            session.CheatSetShipTier(1);
            session.CheatAddSecondBarrel();
            Assert.IsTrue(App.Depart());
            var player = SceneComponent<PlayerController>();
            var extra = player.Boat.GetComponentsInChildren<CargoHold>().Single(hold => hold.BarrelIndex == 2);
            var position = extra.transform.localPosition;
            position.y = player.transform.localPosition.y;
            player.transform.localPosition = position;
            Assert.IsEmpty(extra.GetComponentsInChildren<Renderer>());
            Assert.AreNotSame(extra, player.GetAvailableBarrel());
            Assert.AreEqual(50, session.CatchSchool(80, 50));
            Assert.IsTrue(App.ReturnToPort());
            yield return WaitForPort();
            Assert.IsTrue(session.Sell());
            session.CheatSetContracts(4);
            Assert.IsTrue(session.BuyExtraBarrel());
            Assert.IsTrue(App.Depart());
            Assert.AreEqual(100, session.CatchSchool(81, 100));
            Assert.AreEqual(2, session.TakeSchoolIntoNet(82, 2, 100));
            session.LandNetCatch();
            var deck = SceneComponent<DeckCatch>();
            SetDeckField(deck, "_lossChance", 0f);
            yield return WaitFor(() => deck.GetComponentsInChildren<FishOnDeck>().Length == 2, "Two fish must land");
            var fish = deck.GetComponentsInChildren<FishOnDeck>();
            Assert.AreEqual(DeckFishStoreResult.Stored, fish[0].TryStore(session));
            Assert.AreEqual(1, fish[0].transform.parent.GetComponent<CargoHold>().BarrelIndex);
            Assert.AreEqual(1, session.Cargo.Second.Count);
            Assert.AreEqual(99, session.CatchSchool(83, 99));
            Assert.AreEqual(DeckFishStoreResult.Stored, fish[1].TryStore(session));
            Assert.AreEqual(1, session.Cargo.Extra.Count);
            Assert.AreSame(extra.transform, fish[1].transform.parent);
            Assert.AreEqual(0, session.DeckFishCount);
            yield return WaitFor(() => extra.GetComponentsInChildren<CargoFish>().Length == 1,
                "The purchased barrel must show the transferred catch");
            PlaceBoat(player.Boat, player.Boat.transform.position + Vector3.forward * 12f);
            yield return WaitFor(() => SceneComponent<PortZone>().ReadyToDock, "Leave the berth to release cargo");
            Assert.AreSame(extra, player.GetAvailableBarrel());
            yield return WaitFor(() => CargoLabel().text.Contains("Бочка 3 1/100"), "HUD must report the third barrel");
            Assert.LessOrEqual(CargoLabel().preferredHeight, CargoLabel().rectTransform.rect.height);
            using var input = new GameViewInputScope();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
                yield return WaitFor(() => session.Cargo.Extra.Count == 0, "Holding E must empty the third barrel");
                Assert.AreEqual(100, session.Cargo.First.Count);
                Assert.AreEqual(100, session.Cargo.Second.Count);
                yield return WaitFor(() => extra.GetComponentsInChildren<CargoFish>().Length == 0,
                    "Released fish must leave the third barrel");
            }
            finally { InputSystem.RemoveDevice(keyboard); }
        }

        private static void LandFullDeck()
        {
            Assert.AreEqual(20, App.Session.TakeSchoolIntoNet(99, 20, 100));
            App.Session.LandNetCatch();
        }

        private static void CheckForLoss(DeckCatch deck, System.Func<float> roll)
        {
            MethodInfo check = typeof(DeckCatch).GetMethod("CheckForLoss", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(check);
            check.Invoke(deck, new object[] { roll });
        }

        private static void SetDeckField(DeckCatch deck, string name, float value)
        {
            FieldInfo field = typeof(DeckCatch).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(field);
            field.SetValue(deck, value);
        }

        private static readonly bool[] DrainBeforeHaul = { false, true };

        [UnityTest]
        public IEnumerator ThreeSchoolsReconcileSpillAtHelmWithFishLandedFromStation(
            [ValueSource(nameof(DrainBeforeHaul))] bool drainCompletely)
        {
            yield return StartNewGame();
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var boat = SceneComponent<BoatController>();
            var player = SceneComponent<PlayerController>();
            var net = SceneComponent<NetStation>();
            var deck = SceneComponent<DeckCatch>();
            var label = SceneComponent<NetFillView>().transform.Find("NetBarBg/NetBarLabel").GetComponent<Text>();
            using var input = new GameViewInputScope();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                // Ручное управление у станции: хоткей 1 с руля доступен только нанятому сетевику (ГД 2026-12-08).
                PlacePlayer(player, net);
                Assert.IsTrue(net.TryEnter(player));
                yield return Press(keyboard, StationBindings.GetKey(StationAction.LowerNet));
                yield return WaitFor(() => net.Deployed, "Bound key did not lower the net from the station");
                player.ExitStation();
                PlacePlayer(player, boat.Helm);
                Assert.IsTrue(boat.Helm.TryEnter(player));
                var schools = Schools().Where(s => s.SchoolId >= 101).Take(3).ToArray();
                Assert.AreEqual(3, schools.Length);
                int caught = 0;
                foreach (FishSchool school in schools)
                {
                    boat.transform.position = school.transform.position + Vector3.up;
                    Physics.SyncTransforms();
                    yield return WaitFor(() => App.Session.WasSchoolCollected(school.SchoolId), school.name);
                    caught += school.Portion;
                    Assert.AreEqual(caught, net.Count + net.SpilledThisHaul, school.name);
                    TestContext.WriteLine($"School {school.SchoolId}: net {net.Count}, lost {net.SpilledThisHaul}");
                }
                boat.transform.position = new Vector3(-15f, boat.transform.position.y, 26f);
                Physics.SyncTransforms();
                boat.SetSailRaised(true);
                yield return WaitFor(() => net.SpilledThisHaul > 0 && label.text.Contains("Улов уходит!"), "Spill at helm");
                Assert.AreSame(boat.Helm, player.ActiveStation);
                StringAssert.Contains($"{StationBindings.GetLabel(StationAction.RaiseNet)} на станции сети", label.text);
                if (drainCompletely)
                {
                    Time.timeScale = 4f;
                    yield return WaitFor(() => net.Count == 0 && label.text.Contains("ушло на ходу: 32"),
                        "The helm must explain an empty net even after the last fish has escaped");
                }
                player.ExitStation();
                PlacePlayer(player, net);
                Assert.IsTrue(net.TryEnter(player));
                int remaining = net.Count;
                int lost = net.SpilledThisHaul;
                if (!drainCompletely) Assert.Greater(remaining, 0);
                Assert.AreEqual(caught, remaining + lost);
                yield return SetNetState(net, NetState.Stowed);
                Assert.AreEqual(remaining, deck.Count);
                yield return WaitFor(() => deck.GetComponentsInChildren<FishOnDeck>().Length == remaining,
                    "A deck fish must spawn for every fish left at the start of the haul");
                Assert.AreEqual(0, net.Count);
                Assert.AreEqual(0, App.Session.Cargo.Count);
                TestContext.WriteLine($"Caught {caught}, lost {lost}, before raise {remaining}, deck {deck.Count}");
            }
            finally { InputSystem.RemoveDevice(keyboard); }
        }

        [UnityTest]
        public IEnumerator FullNetLeavesSchoolAvailableAndLosesPartOfCatchUnderSail()
        {
            yield return StartNewGame();
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var boat = SceneComponent<BoatController>();
            var player = SceneComponent<PlayerController>();
            var net = SceneComponent<NetStation>();
            PlacePlayer(player, net);
            Assert.IsTrue(net.TryEnter(player));
            yield return SetNetState(net, NetState.Deployed);

            var schools = Schools();
            Assert.AreEqual(100, App.Session.TakeSchoolIntoNet(99, 100, 100));
            PlaceBoat(boat, schools[0].transform.position + Vector3.up);
            yield return WaitFor(() => boat.CurrentSpeed >= 0.05f, "Hull did not start drifting");
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(100, net.Count);
            Assert.IsTrue(schools[0].gameObject.activeSelf);
            Assert.AreEqual(0, App.Session.Cargo.Count);

            PlaceBoat(boat, new Vector3(-15f, boat.transform.position.y, 26f));
            boat.SetSailRaised(true);
            yield return CheckSpill(net, 100, 90, 81);
            Assert.Greater(boat.CurrentSpeed, 0.2f);
            yield return SetNetState(net, NetState.Stowed);
            Assert.AreEqual(81, App.Session.DeckFishCount);
            Assert.AreEqual(0, net.Count);
            Assert.AreEqual(0, App.Session.Cargo.Count);
        }

        [UnityTest]
        public IEnumerator SmallCatchLosesTenPercentEachSecondRoundedUp()
        {
            yield return StartNewGame();
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var boat = SceneComponent<BoatController>();
            var player = SceneComponent<PlayerController>();
            var net = SceneComponent<NetStation>();
            PlacePlayer(player, net);
            Assert.IsTrue(net.TryEnter(player));
            yield return SetNetState(net, NetState.Deployed);
            PlaceBoat(boat, new Vector3(-15f, boat.transform.position.y, 26f));
            Assert.AreEqual(10, App.Session.TakeSchoolIntoNet(99, 10, 100));
            yield return new WaitForSeconds(4.1f);
            Assert.AreEqual(10, net.Count, "No fish should be lost while the boat is below the spill speed");

            boat.SetSailRaised(true);
            yield return CheckSpill(net, 10, 9, 8);
        }

        private static IEnumerator CheckSpill(NetStation net, int initial, int first, int second)
        {
            yield return new WaitForSeconds(2.9f);
            Assert.AreEqual(initial, net.Count, "Loss started before the grace period ended");
            yield return WaitFor(() => net.Count < initial, "First second of loss did not finish");
            Assert.AreEqual(first, net.Count);
            yield return WaitFor(() => net.Count < first, "Second second of loss did not finish");
            Assert.AreEqual(second, net.Count);
        }

        private static void AssertInFrame(UnityEngine.Camera camera, Vector3 worldPoint)
        {
            Vector3 point = camera.WorldToViewportPoint(worldPoint);
            Assert.That(point.x, Is.InRange(0f, 1f));
            Assert.That(point.y, Is.InRange(0f, 1f));
            Assert.Greater(point.z, 0f);
        }

        private static string Hint() => SceneComponent<InteractionHintView>().GetComponentInChildren<Text>().text;

    }
}
