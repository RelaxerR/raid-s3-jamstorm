using System.Collections;
using System.Linq;
using NUnit.Framework;
using SecondCatch.Application;
using SecondCatch.Boat;
using SecondCatch.World;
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
        public IEnumerator EnteringHelmStopsTheFishermansLocomotion()
        {
            yield return StartNewGame();
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var player = SceneComponent<PlayerController>();
            var helm = SceneComponent<BoatController>().Helm;
            PlacePlayer(player, helm);
            var animator = player.GetComponentInChildren<Animator>();
            animator.SetFloat("Speed", 1f);
            animator.SetFloat("Strafe", -1f);
            Assert.IsTrue(helm.TryEnter(player));
            Assert.AreEqual(0f, animator.GetFloat("Speed"));
            Assert.AreEqual(0f, animator.GetFloat("Strafe"));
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
