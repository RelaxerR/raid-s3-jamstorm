using System.Collections;
using System.Linq;
using NUnit.Framework;
using SecondCatch.Application;
using SecondCatch.Boat;
using SecondCatch.World;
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
            var sideSchool = Schools().Single(s => s.SchoolId == 101);
            yield return LandSchoolAndStoreFish(boat, sideSchool, 10);
            Assert.AreEqual(10, App.Session.Cargo.Count);
            yield return WaitFor(() => SceneComponent<PortZone>().ReadyToDock, "Boat did not leave the berth");
            PlaceBoat(boat, berth);
            yield return WaitForScene(GameScenes.PORT);
            Assert.AreEqual(10, App.Session.Cargo.Count);
            Assert.IsTrue(SceneComponent<HomePortController>().Sell());
        }
    }
}
