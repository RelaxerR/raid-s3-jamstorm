using System.Collections;
using System.Linq;
using NUnit.Framework;
using SecondCatch.Boat;
using SecondCatch.Player;
using SecondCatch.Stations;
using UnityEngine;
using UnityEngine.TestTools;

namespace SecondCatch.Tests
{
    public sealed class FishingVisualTests : VoyageTestFixture
    {
        [UnityTest]
        public IEnumerator BothRailNetsUnfoldAndThePatrolFishSwimsHeadFirst()
        {
            yield return StartNewGame();
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(SecondCatch.Application.GameScenes.SEA);
            var boat = SceneComponent<BoatController>();
            var nets = boat.GetComponentsInChildren<SkinnedMeshRenderer>()
                .Where(skin => skin.sharedMaterial.name == "Grid").ToArray();
            Assert.AreEqual(2, nets.Length);
            Assert.Less(boat.transform.InverseTransformPoint(nets[0].bounds.center).x
                * boat.transform.InverseTransformPoint(nets[1].bounds.center).x, 0f);
            foreach (var net in nets)
            {
                Assert.AreEqual("Grid_Texture", net.sharedMaterial.mainTexture.name);
                Assert.AreEqual(100f, net.GetBlendShapeWeight(0));
            }

            var station = SceneComponent<NetStation>();
            var player = SceneComponent<PlayerController>();
            PlacePlayer(player, station);
            player.transform.position -= boat.transform.forward * 0.18f;
            Assert.IsTrue(station.TryEnter(player));
            Vector3 aligned = boat.transform.InverseTransformPoint(player.transform.position);
            Vector3 point = boat.transform.InverseTransformPoint(station.InteractionPosition);
            Assert.AreEqual(point.x, aligned.x, 0.02f);
            Assert.AreEqual(point.z, aligned.z, 0.02f);
            Assert.Greater(Vector3.Dot(player.transform.forward, -boat.transform.right), 0.99f);
            station.HandleInput(Vector2.up);
            yield return WaitFor(() => nets.All(net => net.GetBlendShapeWeight(0) is > 0f and < 100f),
                "Both nets must pass through a partially unfolded pose");
            yield return WaitFor(() => station.Deployed, "Nets did not reach the water");
            Assert.IsTrue(nets.All(net => net.GetBlendShapeWeight(0) == 0f));
            yield return SetNetState(station, NetState.Stowed);
            Assert.IsTrue(nets.All(net => net.GetBlendShapeWeight(0) == 100f));

            Transform target = SceneComponent<HarpoonStation>().FishTarget;
            var animation = target.GetComponentInChildren<Animation>();
            Assert.IsTrue(animation.IsPlaying("Swim"));
            var skin = animation.GetComponentInChildren<SkinnedMeshRenderer>();
            Assert.AreEqual(animation.transform, skin.rootBone);
            Assert.Less(Vector3.Distance(skin.bounds.center, target.position), 0.5f);
            Vector3 start = target.position;
            yield return new WaitForSeconds(0.15f);
            Vector3 course = Vector3.ProjectOnPlane(target.position - start, Vector3.up).normalized;
            Vector3 nose = skin.bones[0].position - skin.bones[skin.bones.Length - 1].position;
            Assert.That(nose.magnitude, Is.InRange(0.45f, 1.8f), "Patrol fish must retain its authored head-to-tail length in metres");
            Assert.Greater(Vector3.Dot(nose.normalized, course), 0.8f);
        }

        [UnityTest]
        public IEnumerator EveryCrimsonGroundSwimsHeadFirst()
        {
            yield return StartNewGame();
            Assert.IsTrue(App.Depart());
            yield return null;
            var station = SceneComponent<HarpoonStation>();
            var targets = Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(station.IsLargeFish).Select(fish => fish.transform).ToArray();
            Assert.Greater(targets.Length, 1, "The voyage scene must include the optional grounds.");
            foreach (Transform target in targets)
                target.gameObject.SetActive(true);
            yield return null;
            var starts = targets.Select(target => target.position).ToArray();
            yield return new WaitForSeconds(0.15f);
            for (int i = 0; i < targets.Length; i++)
            {
                var skin = targets[i].GetComponentInChildren<SkinnedMeshRenderer>();
                Vector3 course = Vector3.ProjectOnPlane(targets[i].position - starts[i], Vector3.up);
                Vector3 nose = skin.bones[0].position - skin.bones[skin.bones.Length - 1].position;
                Assert.Greater(Vector3.Dot(nose.normalized, course.normalized), 0.8f, targets[i].name);
            }
        }

        [UnityTest]
        public IEnumerator LargeFishTouchingTheDeployedMeshShowsOneHintAndRemainsInTheSea()
        {
            yield return StartNewGame();
            Assert.IsTrue(App.Depart());
            var station = SceneComponent<NetStation>();
            var player = SceneComponent<PlayerController>();
            PlacePlayer(player, station);
            Assert.IsTrue(station.TryEnter(player));
            var rail = player.Boat.GetComponentsInChildren<SkinnedMeshRenderer>()
                .First(skin => skin.sharedMaterial.name == "Grid");
            var fish = new GameObject("LargeFishContactTest");
            fish.transform.SetParent(player.Boat.transform);
            fish.AddComponent<BoxCollider>().isTrigger = true;
            fish.AddComponent<LeviathanSwimmer>().enabled = false;
            int notifications = 0;
            station.LargeFishNeedsHarpoon += () => notifications++;
            try
            {
                fish.transform.position = rail.bounds.center;
                yield return new WaitForSeconds(0.3f);
                Assert.IsNull(station.LargeFishHint);
                yield return SetNetState(station, NetState.Deployed);
                // Follow a vertex on the actual deployed render mesh, independent of its imported bounds.
                var mesh = new Mesh();
                rail.BakeMesh(mesh);
                fish.transform.position = rail.transform.TransformPoint(mesh.vertices[0]);
                Object.Destroy(mesh);
                Physics.SyncTransforms();
                yield return WaitFor(() => station.LargeFishHint != null, "No contact warning at the deployed net");
                yield return new WaitForSeconds(1f);
                Assert.AreEqual(1, notifications);
                StringAssert.Contains("гарпун", station.LargeFishHint);
                Assert.IsTrue(fish.activeSelf);
                Assert.AreEqual(0, station.Count);
                Assert.IsFalse(App.Session.UniqueFishCaughtThisVoyage);
            }
            finally { Object.Destroy(fish); }
        }
    }
}
