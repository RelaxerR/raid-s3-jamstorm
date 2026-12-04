using System.Collections;
using System.Linq;
using NUnit.Framework;
using SecondCatch.Application;
using SecondCatch.Boat;
using SecondCatch.World;
using SecondCatch.UI;
using UnityEngine;
using UnityEngine.TestTools;

namespace SecondCatch.Tests
{
    public sealed class ArchipelagoVoyageTests : VoyageTestFixture
    {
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
            Assert.AreEqual(10, Schools().Count(s => s.SchoolId >= 101));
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
            foreach (var direction in new[] { Vector3.left, Vector3.right })
            {
                Assert.IsTrue(Physics.Raycast(berth, direction, out var hit, 8f, coastMask, QueryTriggerInteraction.Ignore),
                    "Both piers must block the hull at water level");
                Assert.AreEqual(PortService.Pier, hit.collider.GetComponentInParent<PortBuilding>()?.Service);
            }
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
