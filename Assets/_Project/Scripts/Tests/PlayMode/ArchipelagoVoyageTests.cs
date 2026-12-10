using System.Collections;
using System.Linq;
using NUnit.Framework;
using SecondCatch.Application;
using SecondCatch.Boat;
using SecondCatch.World;
using SecondCatch.Stations;
using SecondCatch.Player;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using SecondCatch.UI;
using UnityEngine;
using UnityEngine.TestTools;

namespace SecondCatch.Tests
{
    public sealed class ArchipelagoVoyageTests : VoyageTestFixture
    {
        [UnityTest]
        public IEnumerator StarterBoatStrikesTheLowTriangleAgainstTheCurrent()
        {
            yield return StartNewGame();
            Assert.IsTrue(App.Depart());
            var boat = SceneComponent<BoatController>();
            var player = SceneComponent<PlayerController>();
            var reef = GameObject.Find("REEF_03_r0").GetComponent<MeshCollider>();
            var target = reef.bounds.center;
            Vector3 start = target - Vector3.forward * 11f;
            start.y = boat.transform.position.y;
            PlaceBoat(boat, start);
            boat.transform.rotation = Quaternion.identity;
            PlacePlayer(player, boat.Helm);
            Assert.IsTrue(boat.Helm.TryEnter(player));
            int hits = 0;
            boat.Health.ObstacleHit += type => { if (type == BoatObstacleType.Reef) hits++; };
            float before = boat.HitPoints;
            using var input = new GameViewInputScope();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            Time.timeScale = 2f;
            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                yield return WaitFor(() => hits > 0, $"Starter hull passed the triangular reef at {target}");
                Assert.Less(boat.HitPoints, before);
                Assert.Less(boat.transform.position.z, target.z);
                yield return new WaitForSeconds(2.2f);
                Vector3 stopped = boat.transform.position;
                Assert.Less(stopped.z, target.z, "The bow crossed the visible rock.");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S));
                yield return WaitFor(() => boat.transform.position.z < stopped.z - 0.8f, "Reverse away from rock");
                Assert.AreEqual(1, hits, "Sustained contact and release caused a second impact.");
            }
            finally
            {
                Time.timeScale = 1f;
                InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator EnteringHelmStopsTheFishermansLocomotion()
        {
            yield return StartNewGame();
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var player = SceneComponent<PlayerController>();
            var helm = SceneComponent<BoatController>().Helm;
            Assert.AreSame(helm, player.GetAvailableStation(), "The starter helm must be reachable from spawn");
            var animator = player.GetComponentInChildren<Animator>();
            animator.SetFloat("Speed", 1f);
            animator.SetFloat("Strafe", -1f);
            Assert.IsTrue(helm.TryEnter(player));
            Assert.AreEqual(0f, animator.GetFloat("Speed"));
            Assert.AreEqual(0f, animator.GetFloat("Strafe"));
        }

        [UnityTest]
        public IEnumerator SternAndRudderClearBothEndsOfThePierDuringDocking()
        {
            yield return StartNewGame();
            var boat = SceneComponent<BoatController>();
            var player = SceneComponent<PlayerController>();
            var zone = SceneComponent<PortZone>();
            var deck = GameObject.Find("Пирс_главный_deck").GetComponentInChildren<Renderer>();
            var hull = boat.GetComponentsInChildren<MeshRenderer>().Single(r => r.name == "BoatBase");
            var rudder = boat.GetComponentsInChildren<MeshRenderer>().Single(r => r.name == "BoatPaddle");
            var trigger = zone.GetComponent<BoxCollider>();
            using var input = new GameViewInputScope();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            Time.timeScale = 3f;
            try
            {
                foreach (float end in new[] { -0.8f, 0.8f })
                {
                    Assert.IsTrue(App.Depart());
                    Vector3 sea = zone.SeaDirection;
                    Vector3 aim = trigger.bounds.center + zone.transform.right * (trigger.size.x * 0.5f * end);
                    // The second approach also exercises rotation during the automatic berth.
                    float angle = end < 0f ? 0f : 9f;
                    boat.transform.rotation = Quaternion.LookRotation(sea) * Quaternion.Euler(0f, angle, 0f);
                    PlaceBoat(boat, aim + sea * 4f);
                    PlacePlayer(player, boat.Helm);
                    Assert.IsTrue(boat.Helm.TryEnter(player));
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S));
                    yield return new WaitForSeconds(20f);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    yield return null;
                    Assert.IsTrue(zone.CanDock, $"Could not berth at end {end}, boat {boat.transform.position}, zone {trigger.bounds}, hp {boat.HitPoints}");
                    void AssertClear(bool record = false)
                    {
                        foreach (var part in new[] { hull, rudder })
                        {
                            Vector3 near = part.bounds.ClosestPoint(part.bounds.center - sea * 100f);
                            Vector3 edge = deck.bounds.ClosestPoint(deck.bounds.center + sea * 100f);
                            float clearance = Vector3.Dot(near - edge, sea);
                            if (record) TestContext.WriteLine($"Pier end {end}, {part.name}, clearance {clearance:F2} m, port={App.PortMode}");
                            Assert.GreaterOrEqual(clearance, -0.01f, $"{part.name} penetrated pier at {end}: {clearance:F2} m");
                        }
                    }
                    AssertClear(true);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
                    var voyage = SceneComponent<HomeShallowsController>();
                    yield return WaitFor(() => voyage.Docking, "The docking animation did not start");
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    float deadline = Time.realtimeSinceStartup + 5f;
                    while (voyage.Docking)
                    {
                        AssertClear();
                        Assert.Less(Time.realtimeSinceStartup, deadline);
                        yield return null;
                    }
                    Assert.IsTrue(App.PortMode);
                    AssertClear(true);
                }
            }
            finally
            {
                Time.timeScale = 1f;
                InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator BerthUsesTheHelmDiscoveredAfterTheZoneAwakens()
        {
            yield return StartNewGame();
            var root = new GameObject("Late helm test");
            root.SetActive(false);
            try
            {
                GameObject Child(string name, Transform parent)
                {
                    var child = new GameObject(name);
                    child.transform.SetParent(parent, false);
                    return child;
                }
                var vessel = Child("Late boat", root.transform);
                var boat = vessel.AddComponent<BoatController>();
                var hull = vessel.AddComponent<BoxCollider>();
                var helm = Child("Helm", vessel.transform).AddComponent<HelmStation>();
                var paddle = GameObject.CreatePrimitive(PrimitiveType.Cube);
                paddle.transform.SetParent(helm.transform, false);
                paddle.transform.localPosition = Vector3.back;
                paddle.transform.localScale = new Vector3(0.1f, 0.1f, 2f);
                const System.Reflection.BindingFlags fields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                typeof(HelmStation).GetField("_rudderVisual", fields).SetValue(helm, paddle.transform);
                typeof(StationInteraction).GetField("_boat", fields).SetValue(helm, boat);

                var berth = Child("Late boat berth", root.transform);
                berth.transform.SetAsFirstSibling();
                var zone = berth.AddComponent<PortZone>();
                typeof(PortZone).GetField("_hull", fields).SetValue(zone, hull);
                typeof(PortZone).GetField("_voyage", fields).SetValue(zone, SceneComponent<HomeShallowsController>());
                typeof(PortZone).GetField("_pierDeck", fields).SetValue(zone, berth.transform);
                typeof(PortZone).GetField("_berthVisuals", fields).SetValue(zone, new[] { paddle.GetComponent<Renderer>() });
                Assert.IsNull(boat.Helm, "The helm reference must be discovered during Awake.");
                root.SetActive(true);
                Assert.AreSame(helm, boat.Helm);
                zone.SendMessage("OnTriggerEnter", hull);

                Vector3 Clearance() => zone.KeepClearOfPier(vessel.transform, Vector3.zero, Quaternion.identity);
                Vector3 before = Clearance();
                Assert.Greater(before.z, 1f, "The paddle must determine the stern clearance.");
                Quaternion initial = paddle.transform.rotation;
                helm.SetActive(true);
                helm.SetRowing(-1f);
                helm.SendMessage("Advance", 1.25f);
                Assert.That(helm.RudderAngle, Is.Zero);
                Assert.Greater(Quaternion.Angle(initial, paddle.transform.rotation), 15f);
                Assert.Less(Vector3.Distance(before, Clearance()), 0.0001f);
            }
            finally { Object.Destroy(root); }
        }

        [UnityTest]
        public IEnumerator ReversingAgainstThePierDoesNotSpillTheStationaryNetsCatch()
        {
            yield return StartNewGame();
            Assert.IsTrue(App.Depart());
            var boat = SceneComponent<BoatController>();
            var zone = SceneComponent<PortZone>();
            var player = SceneComponent<PlayerController>();
            var net = SceneComponent<NetStation>();
            SceneComponent<WaveController>().enabled = false;
            Vector3 sea = zone.SeaDirection;
            Vector3 start = zone.GetComponent<BoxCollider>().bounds.center;
            start.y = boat.transform.position.y;
            boat.transform.rotation = Quaternion.LookRotation(sea);
            PlaceBoat(boat, start + sea * 2f);

            PlacePlayer(player, net);
            Assert.IsTrue(net.TryEnter(player));
            yield return SetNetState(net, NetState.Deployed);
            player.ExitStation();
            PlacePlayer(player, boat.Helm);
            Assert.IsTrue(boat.Helm.TryEnter(player));

            using var input = new GameViewInputScope();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            Time.timeScale = 3f;
            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S));
                yield return new WaitForSeconds(12f);
                Assert.IsTrue(zone.CanDock, "The stern must reach the main pier");
                Assert.Greater(boat.ReverseRowingContribution, 0.2f, "Reverse rowing must still be active");
                Vector3 stopped = boat.transform.position;
                const int catchSize = 60;
                Assert.AreEqual(catchSize, App.Session.TakeSchoolIntoNet(999, catchSize, net.Capacity));

                yield return new WaitForSeconds(6f);
                // The raised hull rocks against the pier. Allow centimetres of boundary movement,
                // while separately asserting no spill and checking the speed once rocking is stopped.
                Assert.That(Vector3.ProjectOnPlane(boat.transform.position - stopped, Vector3.up).magnitude,
                    Is.LessThan(0.05f));
                Assert.AreEqual(catchSize, net.Count, "A stationary net must keep its catch");
                Assert.That(net.SpilledThisHaul, Is.Zero);

                // Hull rocking can move the stern boundary slightly without transporting the boat.
                SceneComponent<BoatBuoyancy>().enabled = false;
                yield return new WaitForSeconds(1f);
                Assert.That(boat.CurrentSpeed, Is.LessThan(0.05f));
            }
            finally
            {
                Time.timeScale = 1f;
                InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator StarterBoatRowsFromPierThroughTwoAvailableSchools()
        {
            yield return StartNewGame();
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var boat = SceneComponent<BoatController>();
            var player = SceneComponent<PlayerController>();
            var net = SceneComponent<NetStation>();
            Assert.AreEqual(0, App.Session.Boat.ShipTier);
            PlacePlayer(player, net);
            Assert.IsTrue(net.TryEnter(player));
            yield return SetNetState(net, NetState.Deployed);
            player.ExitStation();
            PlacePlayer(player, boat.Helm);
            Assert.IsTrue(boat.Helm.TryEnter(player));
            using var input = new GameViewInputScope();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            Time.timeScale = 3f;
            try
            {
                foreach (int schoolId in new[] { 1, 101 })
                {
                    var school = Schools().Single(s => s.SchoolId == schoolId);
                    var swimmers = school.GetComponentsInChildren<Animation>();
                    Assert.AreEqual(school.transform.childCount, swimmers.Length);
                    foreach (var swimmer in swimmers)
                    {
                        Assert.IsTrue(swimmer.IsPlaying("Swim"));
                        var skin = swimmer.GetComponentInChildren<SkinnedMeshRenderer>();
                        Assert.NotNull(skin.sharedMaterial);
                        Assert.That(skin.bounds.size.magnitude, Is.InRange(0.2f, 3f));
                    }
                    float start = App.Session.VoyageSeconds;
                    Vector3 departure = boat.transform.position;
                    while (!App.Session.WasSchoolCollected(schoolId))
                    {
                        Vector3 toSchool = Vector3.ProjectOnPlane(school.transform.position - boat.transform.position, Vector3.up);
                        float angle = Vector3.SignedAngle(boat.HullDirection, toSchool, Vector3.up);
                        var keys = angle > 6f ? new KeyboardState(Key.W, Key.D)
                            : angle < -6f ? new KeyboardState(Key.W, Key.A) : new KeyboardState(Key.W);
                        InputSystem.QueueStateEvent(keyboard, keys);
                        Assert.Less(App.Session.VoyageSeconds - start, 65f,
                            $"School {schoolId} at {school.transform.position}, boat at {boat.transform.position}, angle {angle}");
                        yield return null;
                    }
                    TestContext.WriteLine($"School {schoolId} from {departure} to {boat.transform.position} in {App.Session.VoyageSeconds - start:F1} voyage seconds");
                    Assert.Greater(net.Count, 0);
                }
            }
            finally
            {
                Time.timeScale = 1f;
                InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator ForwardAndReverseRowingCanLeaveThePierPassage()
        {
            yield return StartNewGame();
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var boat = SceneComponent<BoatController>();
            var player = SceneComponent<PlayerController>();
            var zone = SceneComponent<PortZone>();
            Vector3 sea = zone.SeaDirection;
            Vector3 berth = boat.transform.position;
            using var input = new GameViewInputScope();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            Time.timeScale = 4f;
            try
            {
                foreach (bool sternFirst in new[] { false, true })
                foreach (float angle in new[] { 0f, -12f, 12f })
                {
                    // Set up offshore along the pier normal. Every following movement uses the unmodified scene helm and hull.
                    var offshore = berth + sea * 9f;
                    boat.transform.rotation = Quaternion.LookRotation(sternFirst ? sea : -sea) * Quaternion.Euler(0f, angle, 0f);
                    PlaceBoat(boat, offshore);
                    PlacePlayer(player, boat.Helm);
                    Assert.IsTrue(boat.Helm.TryEnter(player));
                    yield return new WaitForFixedUpdate();
                    var enter = sternFirst ? Key.S : Key.W;
                    var leave = sternFirst ? Key.W : Key.S;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(enter));
                    float enteringUntil = Time.time + (sternFirst ? 36f : 18f);
                    while (Time.time < enteringUntil && Vector3.Dot(boat.transform.position - berth, sea) > -0.5f)
                        yield return null;
                    var inside = boat.transform.position;
                    string route = $"sternFirst={sternFirst}, angle={angle}, offshore={offshore}, inside={inside}";
                    // A pier can stop an angled hull before the aim point. Exercise the return from there.
                    Assert.Less(Vector3.Dot(inside - berth, sea), 0f, route);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    yield return new WaitForSeconds(1f);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(leave));
                    float leavingUntil = Time.time + (sternFirst ? 24f : 60f);
                    while (Time.time < leavingUntil && Vector3.Dot(boat.transform.position - berth, sea) < 9f)
                        yield return null;
                    TestContext.WriteLine($"{route}, exit={boat.transform.position}");
                    Assert.GreaterOrEqual(Vector3.Dot(boat.transform.position - berth, sea), 9f, route);
                    player.ExitStation();
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    yield return null;
                }
            }
            finally
            {
                Time.timeScale = 1f;
                InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator RowingAtTheCaveIslandStopsOutsideTheShoreAndAllowsTurningAway()
        {
            yield return StartNewGame();
            Assert.IsTrue(App.Depart());
            var boat = SceneComponent<BoatController>();
            var island = GameObject.Find("TERR_ne_cave");
            var surface = island.GetComponent<MeshCollider>();
            var shore = island.GetComponents<BoxCollider>();
            var player = SceneComponent<PlayerController>();
            var start = new Vector3(-80f, boat.transform.position.y, -31f);
            boat.transform.rotation = Quaternion.Euler(0f, 123f, 0f);
            PlaceBoat(boat, start);
            boat.SetSailRaised(false);
            PlacePlayer(player, boat.Helm);
            Assert.IsTrue(boat.Helm.TryEnter(player));
            Vector3 direction = boat.HullDirection;

            // The northern lip is above the water but below the height of the deck collider.
            // The same shoreline should stop the hull across the old and raised waterline.
            foreach (float height in new[] { 1.63f, 2.06f })
            {
                var ray = new Ray(new Vector3(start.x, height, start.z), direction);
                Assert.IsTrue(shore.Any(box => box.Raycast(ray, out _, 7f)), $"Passed the shallow lip at hull height {height}");
            }

            using var input = new GameViewInputScope();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            Time.timeScale = 3f;
            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                float until = Time.time + 20f;
                while (Time.time < until)
                {
                    var underHull = new Ray(boat.transform.position + Vector3.up * 12f, Vector3.down);
                    Assert.IsFalse(surface.Raycast(underHull, out _, 20f), $"The hull crossed the visible shore at {boat.transform.position}");
                    yield return null;
                }
                Vector3 stop = boat.transform.position;
                float traveled = Vector3.Dot(stop - start, direction);
                TestContext.WriteLine($"Cave approach stopped after {traveled:F2} m, hull at {stop}");
                Assert.Greater(traveled, 0.5f, "The boat never started the approach");
                yield return new WaitForSeconds(1f);
                Assert.Less(Vector3.ProjectOnPlane(boat.transform.position - stop, Vector3.up).magnitude, 0.35f,
                    "The bow kept advancing into the island");

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S));
                yield return WaitFor(() => Vector3.Dot(boat.transform.position - stop, direction) < -1f,
                    "The boat could not back out from the shoreline");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S, Key.D));
                yield return WaitFor(() => Vector3.Angle(boat.HullDirection, direction) > 12f,
                    "The cleared stern could not turn away from the island");
            }
            finally
            {
                Time.timeScale = 1f;
                InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator PortRouteUsesArchipelagoFishingAndSceneSky()
        {
            yield return StartNewGame();
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var map = GameObject.Find("VoyageArchipelago");
            Assert.NotNull(map);
            var coast = map.GetComponentsInChildren<MeshCollider>();
            Assert.IsTrue(coast.Any(c => c.name == "TERR_main" && c.gameObject.layer == LayerMask.NameToLayer("VoyageCoast")));
            Assert.AreEqual(12, Schools().Count(s => s.SchoolId >= 101));
            Assert.AreEqual(Schools().Length, Schools().Select(s => s.SchoolId).Distinct().Count());
            Assert.NotNull(SceneComponent<DayNightCycle>());
            var sky = RenderSettings.skybox;
            Assert.NotNull(sky.GetTexture("_DaySky"));
            Assert.NotNull(sky.GetTexture("_NightSky"));
            float firstBlend = sky.GetFloat("_Blend");
            yield return new WaitForSeconds(0.5f);
            Assert.AreNotEqual(firstBlend, sky.GetFloat("_Blend"));
            var ocean = SceneComponent<OceanSystem>();
            var water = ocean.GetComponent<MeshRenderer>().sharedMaterial;
            Assert.AreEqual("Scripts For Unity/Stylized Water", water.shader.name);
            Assert.AreEqual(1f, water.GetFloat("_UseOceanWaves"));

            var boat = SceneComponent<BoatController>();
            Vector3 berth = boat.transform.position;
            int coastMask = LayerMask.GetMask("VoyageCoast");
            // Лодка стоит носом к морю у главного пирса: дек должен блокировать корпус со стороны причала.
            var zone = SceneComponent<PortZone>();
            Assert.IsTrue(Physics.Raycast(berth, -zone.SeaDirection, out var hit, 8f, coastMask, QueryTriggerInteraction.Ignore),
                "The pier must block the hull at water level");
            Assert.AreEqual(PortService.Pier, hit.collider.GetComponentInParent<PortBuilding>()?.Service);
            var obstructions = Physics.OverlapBox(berth, new Vector3(1f, 0.05f, 2f), boat.transform.rotation,
                coastMask, QueryTriggerInteraction.Ignore);
            Assert.IsEmpty(obstructions,
                $"Hull at {berth} intersects {string.Join(", ", obstructions.Select(c => $"{c.name} {c.bounds}"))}");
            var reef = GameObject.Find("Reef West").GetComponent<BoatDamageSource>();
            Assert.IsTrue(reef.GetComponents<Collider>().Any(c => !c.isTrigger && c.enabled));
            var sideSchool = Schools().Single(s => s.SchoolId == 101);
            yield return LandSchoolAndStoreFish(boat, sideSchool, 10);
            Assert.AreEqual(10, App.Session.Cargo.Count);
            yield return WaitFor(() => SceneComponent<PortZone>().ReadyToDock, "Boat did not leave the berth");
            PlaceBoat(boat, berth);
            yield return WaitForPort();
            Assert.AreEqual(10, App.Session.Cargo.Count);
            Assert.IsTrue(SceneComponent<HomePortController>().Sell());
        }
    }
}
