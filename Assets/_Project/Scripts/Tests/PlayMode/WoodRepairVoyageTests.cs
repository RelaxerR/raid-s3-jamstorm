using System.Collections;
using System.Linq;
using NUnit.Framework;
using SecondCatch.Input;
using SecondCatch.Application;
using SecondCatch.Boat;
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
    public sealed class WoodRepairVoyageTests : VoyageTestFixture
    {
        private Keyboard _keyboard;
        private GameViewInputScope _input;

        [TearDown]
        public void RemoveKeyboard()
        {
            if (_keyboard != null && _keyboard.added) InputSystem.RemoveDevice(_keyboard);
            _input?.Dispose();
        }

        [UnityTest]
        public IEnumerator BootToPurchaseAndRepairUsesOneStockAndRealDeckInput()
        {
            yield return StartNewGame();

            var session = App.Session;
            var panel = SceneComponent<PortTradePanel>();
            panel.Open();
            yield return null;
            Assert.IsTrue(HasText(panel, "Древесина: 0"));
            Assert.IsFalse(ButtonIn(panel, "BuyWood").interactable);
            Assert.IsTrue(App.Depart());

            yield return WaitForScene(GameScenes.SEA);
            var boat = SceneComponent<BoatController>();
            Vector3 departure = boat.transform.position;
            yield return LandSchoolAndStoreFish(boat, Schools()[0], 10);
            yield return WaitFor(() => SceneComponent<PortZone>().ReadyToDock, "The boat has not cleared the port");
            PlaceBoat(boat, departure);
            yield return WaitForPort();

            panel = SceneComponent<PortTradePanel>();
            panel.Open();
            yield return null;
            Click(ButtonIn(panel, "SellFish"));
            Assert.That(session.Coins, Is.EqualTo(30));
            long revision = session.Revision;
            Click(ButtonIn(panel, "BuyWood"));
            Assert.That(session.Coins, Is.EqualTo(15));
            Assert.That(session.Wood, Is.EqualTo(1));
            Assert.That(session.Revision, Is.EqualTo(revision + 1));
            Assert.IsTrue(HasText(panel, "Монеты: 15"));
            Assert.IsTrue(HasText(panel, "Древесина: 1"));
            Assert.IsTrue(App.Depart());

            yield return WaitForScene(GameScenes.SEA);
            var voyage = SceneComponent<HomeShallowsController>();
            Assert.AreSame(session, voyage.Session);
            Assert.IsFalse(session.BuyWood());
            Assert.That(session.Coins, Is.EqualTo(15));
            var hud = SceneComponent<GameplayHud>();
            Text wood = hud.GetComponentsInChildren<Text>(true).Single(label => label.text.StartsWith("Древесина: 1"));
            Assert.IsTrue(wood.gameObject.activeInHierarchy);

            boat = SceneComponent<BoatController>();
            var repair = voyage.Repair;
            var player = SceneComponent<PlayerController>();
            var visual = player.transform.Find("Body/RepairVisual");
            Assert.NotNull(visual);
            Assert.IsNull(visual.GetComponent<Collider>());
            var mark = boat.transform.Find("FrontLeftDamage").gameObject;
            PlaceAtDamageMark(player, mark.transform);
            boat.Health.TakeDamage(1f, boat.transform.TransformPoint(new Vector3(-0.72f, 0f, 1.52f)));
            yield return null;
            Assert.That(boat.Health.Current, Is.EqualTo(59));
            Assert.IsFalse(mark.activeSelf, "The mark must wait until the zone damage reaches its threshold");
            Assert.IsNull(repair.SelectedZone);

            var debris = Object.FindObjectsByType<BoatDamageSource>(FindObjectsInactive.Exclude)
                .Single(source => source.name == "WaterDebris");
            Vector3 debrisCenter = debris.GetComponent<Collider>().bounds.center;
            PlaceBoat(boat, debrisCenter - boat.transform.TransformVector(new Vector3(-1.4f, 0f, 1.8f)));
            yield return WaitFor(() => session.Boat.Hp < 59, "The debris did not hit the hull");
            PlaceBoat(boat, new Vector3(-14f, 1.65f, 15f));
            Assert.That(session.Boat.GetZoneDamage(BoatZone.FrontLeft), Is.EqualTo(6));
            Assert.That(boat.Health.Current, Is.EqualTo(54));

            var prompt = hud.GetComponentInChildren<BoatRepairView>(true);
            var track = (RectTransform)prompt.transform.Find("ProgressTrack");
            var fill = (RectTransform)track.Find("ProgressFill");

            _input = new GameViewInputScope();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            // Damage overlaps the helm and net interaction areas. Both still own E at their stations.
            boat.Health.TakeDamage(5f, boat.transform.TransformPoint(new Vector3(-0.72f, 0f, -1.18f)));
            var helm = SceneComponent<HelmStation>();
            PlacePlayer(player, helm);
            Assert.AreSame(helm, player.GetAvailableStation());
            yield return Keys(Key.E);
            Assert.AreSame(helm, player.ActiveStation);
            yield return AssertInterrupted(repair, track, visual, boat, 49);
            yield return Keys();
            yield return Keys(Key.E);
            Assert.IsNull(player.ActiveStation);
            yield return Keys();

            var net = SceneComponent<NetStation>();
            PlacePlayer(player, net);
            yield return Keys(Key.E);
            Assert.AreSame(net, player.ActiveStation);
            yield return AssertInterrupted(repair, track, visual, boat, 49);
            yield return Keys();
            yield return Keys(StationBindings.GetKey(StationAction.LowerNet));
            yield return WaitFor(() => net.State == NetState.Deployed, "Bound key did not lower the net");
            Assert.AreSame(net, player.ActiveStation);
            yield return Keys();
            yield return Keys(Key.E);
            Assert.IsNull(player.ActiveStation);
            yield return Keys();
            // Ждём усадки камеры после фиксированного вида сети, иначе подсказка ремонта уплывает за кадр.
            yield return new WaitForSeconds(1f);

            PlaceAtDamageMark(player, mark.transform);
            yield return WaitFor(() => repair.SelectedZone == BoatZone.FrontLeft && prompt.gameObject.activeInHierarchy,
                "No prompt over the damaged bow");
            Assert.IsTrue(mark.activeInHierarchy);
            Assert.IsFalse(track.gameObject.activeInHierarchy);

            ExpectRepairLog("[BoatRepair] zone=FrontLeft state=started reason=- woodSpent=0 wood=1");
            yield return Keys(Key.E);
            Assert.IsTrue(track.gameObject.activeInHierarchy);
            Quaternion firstStroke = visual.localRotation;
            Assert.That(Quaternion.Angle(Quaternion.identity, firstStroke), Is.GreaterThan(1f));
            yield return WaitFor(() => fill.anchorMax.x > 0.1f
                && Quaternion.Angle(firstStroke, visual.localRotation) > 1f, "Repair did not animate while the bar filled");
            Assert.That(boat.Health.Current, Is.EqualTo(49));
            Assert.That(session.Wood, Is.EqualTo(1));
            ExpectRepairLog("[BoatRepair] zone=FrontLeft state=interrupted reason=released woodSpent=0 wood=1");
            yield return Keys();
            yield return AssertInterrupted(repair, track, visual, boat, 49);

            yield return Keys(Key.E);
            yield return WaitFor(() => repair.Progress > 0.1f, "Repair did not restart after releasing E");
            yield return Keys(Key.E, Key.S);
            yield return WaitFor(() => !repair.IsRepairing, "Leaving the zone did not cancel repair");
            yield return AssertInterrupted(repair, track, visual, boat, 49);

            yield return Keys(Key.E);
            PlaceAtDamageMark(player, mark.transform);
            yield return new WaitForSeconds(0.2f);
            yield return AssertInterrupted(repair, track, visual, boat, 49);
            yield return Keys();
            revision = session.Revision;
            float holdStarted = Time.time;
            yield return Keys(Key.E);
            yield return WaitFor(() => repair.Progress > 0.75f, "The repair did not approach completion");
            Assert.That(session.Wood, Is.EqualTo(1));
            Assert.That(boat.Health.Current, Is.EqualTo(49));
            ExpectRepairLog("[BoatRepair] zone=FrontLeft state=completed reason=- woodSpent=1 wood=0");
            yield return WaitFor(() => session.Wood == 0, "Three seconds of holding E did not repair the zone");
            Assert.That(Time.time - holdStarted, Is.GreaterThanOrEqualTo(3f));
            Assert.That(session.Revision, Is.EqualTo(revision + 1));
            Assert.That(boat.Health.Current, Is.EqualTo(55));
            Assert.That(session.Boat.GetZoneDamage(BoatZone.FrontLeft), Is.Zero);
            Assert.That(session.Boat.GetZoneDamage(BoatZone.RearLeft), Is.EqualTo(5));
            yield return WaitFor(() => wood.text.StartsWith("Древесина: 0"), "The sea HUD did not reflect the repair");
            Assert.IsFalse(mark.activeSelf);
            Assert.IsFalse(track.gameObject.activeInHierarchy);
            AssertRestPose(visual);
            Assert.IsTrue(hud.GetComponentsInChildren<Text>().Any(label => label.text.Contains("HP 55/60")));
            yield return Keys();

            PlaceAtDamageMark(player, boat.transform.Find("RearLeftDamage"));
            Assert.IsNull(player.GetAvailableStation(), "The helm should not capture input at the damaged stern");
            Assert.IsNull(player.GetAvailableBarrel(), "Holding E at the damage mark must perform only repair");
            yield return WaitFor(() => repair.SelectedZone == BoatZone.RearLeft && prompt.gameObject.activeInHierarchy
                && prompt.GetComponentInChildren<Text>().text == "Нужна древесина",
                "The damaged stern did not show the missing wood prompt");
            revision = session.Revision;
            ExpectRepairLog("[BoatRepair] zone=RearLeft state=rejected reason=no_wood woodSpent=0 wood=0");
            yield return Keys(Key.E);
            yield return new WaitForSeconds(3.1f);
            Assert.That(session.Revision, Is.EqualTo(revision));
            Assert.That(session.Wood, Is.Zero);
            Assert.That(boat.Health.Current, Is.EqualTo(55));
            Assert.That(repair.Progress, Is.Zero);
            Assert.IsFalse(track.gameObject.activeInHierarchy);
            AssertRestPose(visual);
            yield return Keys();

            PlaceBoat(boat, departure);
            yield return WaitForPort();
            panel = SceneComponent<PortTradePanel>();
            panel.Open();
            yield return null;
            Assert.IsTrue(HasText(panel, "Древесина: 0"));
            Assert.That(session.Boat.Hp, Is.EqualTo(55));
        }

        private IEnumerator AssertInterrupted(BoatRepairController repair, RectTransform track,
            Transform visual, BoatController boat, int hp)
        {
            yield return null;
            Assert.That(repair.Progress, Is.Zero);
            Assert.That(boat.Health.Current, Is.EqualTo(hp));
            Assert.That(App.Session.Wood, Is.EqualTo(1));
            Assert.IsFalse(track.gameObject.activeInHierarchy);
            AssertRestPose(visual);
        }

        private static void AssertRestPose(Transform visual)
        {
            Assert.That(visual.localPosition, Is.EqualTo(Vector3.zero));
            Assert.That(visual.localRotation, Is.EqualTo(Quaternion.identity));
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        private static void ExpectRepairLog(string message) => LogAssert.Expect(LogType.Log, message);

        private IEnumerator Keys(params Key[] keys)
        {
            _keyboard.MakeCurrent();
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));
            yield return null;
            yield return null;
        }

        private static void PlaceAtDamageMark(PlayerController player, Transform mark)
        {
            Vector3 position = player.Boat.transform.InverseTransformPoint(mark.position);
            position.y = player.transform.localPosition.y;
            player.transform.localPosition = position;
        }
    }
}
