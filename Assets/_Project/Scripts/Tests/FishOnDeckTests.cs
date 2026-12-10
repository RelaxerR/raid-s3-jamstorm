using System.Collections;
using NUnit.Framework;
using SecondCatch.Fishing;
using SecondCatch.Solo;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace SecondCatch.Tests
{
    public sealed class FishOnDeckTests
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Fish/FishOnDeck.prefab";

        [UnityTest]
        public IEnumerator StoreTransfersOneFishAndRejectsASecondAttemptOnTheSameObject()
        {
            yield return new EnterPlayMode();
            var session = SessionWithDeckFish();
            var fish = CreateFish();
            var animator = fish.GetComponentInChildren<Animator>();
            Assert.NotNull(animator);
            yield return null;
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("OutWater"));
            var skin = fish.GetComponentInChildren<SkinnedMeshRenderer>();
            Assert.NotNull(skin.sharedMaterial.mainTexture);
            Assert.Greater(skin.bounds.size.z, 0.08f);
            Assert.Less(skin.bounds.size.z, 0.38f, "The fish must remain within the original deck pickup footprint");
            long revision = session.Revision;

            Assert.AreEqual(DeckFishStoreResult.Stored, fish.TryStore(session));
            Assert.IsFalse(fish.gameObject.activeSelf);
            Assert.AreEqual(DeckFishStoreResult.Unavailable, fish.TryStore(session));
            Assert.IsFalse(fish.TryLose(session, Vector3.right));
            Assert.AreEqual(1, session.Cargo.Count);
            Assert.AreEqual(1, session.DeckFishCount);
            Assert.AreEqual(revision + 1, session.Revision);
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator LossRemovesOneLooseFishAndRejectsLatePickupWhileOtherFishRemain()
        {
            yield return new EnterPlayMode();
            var session = SessionWithDeckFish();
            var fish = CreateFish();
            long revision = session.Revision;

            Assert.IsTrue(fish.TryLose(session, Vector3.right));
            Assert.IsFalse(fish.GetComponent<BoxCollider>().enabled);
            Assert.IsTrue(fish.gameObject.activeSelf, "The model must stay visible for the jump");
            Assert.IsFalse(fish.TryLose(session, Vector3.right));
            Assert.AreEqual(DeckFishStoreResult.Unavailable, fish.TryStore(session));
            Assert.AreEqual(0, session.Cargo.Count);
            Assert.AreEqual(1, session.DeckFishCount);
            Assert.AreEqual(revision + 1, session.Revision);
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator LandedSpeciesUseDistinctAnimatedModelsWithinTheirPickupFootprint()
        {
            yield return new EnterPlayMode();
            foreach (var (species, modelName) in new[]
            {
                (FishCargo.AzureFish, "Cod"),
                (FishCargo.AmberFish, "Red_Snapper"),
                (FishCargo.PredatorFish, "Chert")
            })
            {
                var fish = CreateFish();
                fish.enabled = false;
                fish.Configure(new LooseFish(species, 0f), null, null, null);
                yield return null;
                var skin = fish.GetComponentInChildren<SkinnedMeshRenderer>();
                Assert.That(fish.GetComponentsInChildren<SkinnedMeshRenderer>(), Has.Length.EqualTo(1));
                Assert.AreEqual(modelName, skin.sharedMesh.name);
                Assert.NotNull(skin.sharedMaterial.mainTexture);
                if (species != FishCargo.AzureFish)
                    Assert.IsTrue(fish.GetComponentInChildren<Animation>().IsPlaying("OutWater"));
                var baked = new Mesh();
                skin.BakeMesh(baked, false);
                // BakeMesh includes the animated skeleton's scale. Apply only the renderer's pose.
                var pose = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
                var vertices = baked.vertices;
                var visible = new Bounds(pose.MultiplyPoint3x4(vertices[0]), Vector3.zero);
                foreach (var vertex in vertices) visible.Encapsulate(pose.MultiplyPoint3x4(vertex));
                Object.Destroy(baked);
                Physics.SyncTransforms();
                var pickup = fish.GetComponent<BoxCollider>().bounds;
                Assert.That(visible.size.z, Is.InRange(pickup.size.z * 0.5f, pickup.size.z * 1.5f), modelName);
                Assert.IsTrue(pickup.Contains(visible.center), modelName);
                Assert.IsTrue(skin.bounds.Intersects(visible), modelName);
                Assert.Less(skin.bounds.size.magnitude, pickup.size.magnitude * 2f, modelName);
                Object.Destroy(fish.gameObject);
            }
            yield return new ExitPlayMode();
        }

        [TestCase(true, DeckFishStoreResult.Full)]
        [TestCase(false, DeckFishStoreResult.Incompatible)]
        public void RejectedFishRemainsOnDeck(bool fillBarrel, DeckFishStoreResult expected)
        {
            var session = SessionWithDeckFish();
            var fish = CreateFish();
            try
            {
                if (fillBarrel)
                    for (int i = 0; i < session.Cargo.Capacity; i++)
                        Assert.IsTrue(session.CatchFish(FishCargo.AzureFish));
                else
                {
                    using var serializedFish = new SerializedObject(fish);
                    serializedFish.FindProperty("_fishId").stringValue = "fish.other";
                    serializedFish.ApplyModifiedPropertiesWithoutUndo();
                }
                long revision = session.Revision;
                Assert.AreEqual(expected, fish.TryStore(session));
                Assert.IsTrue(fish.GetComponent<BoxCollider>().enabled);
                Assert.IsTrue(fish.gameObject.activeSelf);
                Assert.AreEqual(2, session.DeckFishCount);
                Assert.AreEqual(fillBarrel ? session.Cargo.Capacity : 0, session.Cargo.Count);
                Assert.AreEqual(revision, session.Revision);
            }
            finally { Object.DestroyImmediate(fish.gameObject); }
        }

        private static FishOnDeck CreateFish()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.NotNull(prefab);
            FishOnDeck source = prefab.GetComponent<FishOnDeck>();
            Assert.NotNull(source);
            return Object.Instantiate(source);
        }

        private static SoloGameSession SessionWithDeckFish()
        {
            var session = new SoloGameSession();
            session.Depart();
            Assert.AreEqual(2, session.TakeSchoolIntoNet(1, 2, 100));
            session.LandNetCatch();
            return session;
        }
    }
}
