using System.Linq;
using NUnit.Framework;
using SecondCatch.Application;
using SecondCatch.Boat;
using SecondCatch.Camera;
using SecondCatch.Stations;
using SecondCatch.Player;
using SecondCatch.Solo;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SecondCatch.Tests
{
    public sealed class BoatCameraControllerTests : BoatTestFixture
    {
        private BoatCameraController Camera()
        {
            var camera = Create("Camera").AddComponent<BoatCameraController>();
            Set(camera, "_boat", Boat.transform);
            Call(camera, "OnEnable");
            return camera;
        }

        [Test]
        public void ManualOrbitAndWheelChangeAzimuthAndClampElevationAndDistance()
        {
            var camera = Camera();
            Call(camera, "Advance", new Vector2(100f, -10000f), 100f, false, 0.02f);
            Assert.AreEqual(20f, Get<float>(camera, "_azimuth"), 0.001f);
            Assert.AreEqual(80f, Get<float>(camera, "_elevation"));
            Assert.AreEqual(3f, Get<float>(camera, "_targetDistance"));
            Call(camera, "Advance", new Vector2(0f, 10000f), -100f, false, 0.02f);
            Assert.AreEqual(12f, Get<float>(camera, "_elevation"));
            Assert.AreEqual(15f, Get<float>(camera, "_targetDistance"));
        }

        [Test]
        public void ResetCommandReturnsSmoothlyToBoatAndDefaultDistance()
        {
            var camera = Camera();
            Call(camera, "Advance", new Vector2(500f, 100f), -2f, false, 0.02f);
            float azimuth = Get<float>(camera, "_azimuth");
            Vector3 position = camera.transform.position;
            Call(camera, "Advance", Vector2.zero, 0f, true, 0.02f);
            Assert.That(Get<float>(camera, "_azimuth"), Is.InRange(1f, azimuth - 1f));
            Vector3 destination = (Vector3)Call(camera, "OrbitPosition");
            VectorEqual(Vector3.Lerp(position, destination, 1f - Mathf.Exp(-8f * 0.02f)), camera.transform.position);
            Assert.Greater(Vector3.Distance(destination, camera.transform.position), 0.01f);
            Assert.AreEqual(6.29f, Get<float>(camera, "_targetDistance"), 0.001f);
            for (int i = 0; i < 300; i++) Call(camera, "Advance", Vector2.zero, 0f, false, 0.02f);
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(0f, Get<float>(camera, "_azimuth"))), 0.01f);
            Assert.AreEqual(42f, Get<float>(camera, "_elevation"), 0.01f);
            Assert.AreEqual(6.29f, Get<float>(camera, "_distance"), 0.01f);
        }

        [Test]
        public void StationOrbitBlendsAndResetsToDeckOnExitOrRespawn()
        {
            var camera = Camera();
            Set(camera, "_player", Player);
            Set(camera, "_defaultAzimuth", 34f);
            Set(camera, "_defaultElevation", 53f);
            Call(camera, "OnEnable");

            var sail = Create("Sail", Boat.transform).AddComponent<SailStation>();
            Set(sail, "_boat", Boat);
            Set(sail, "_cameraProfile", new StationCameraProfile { Azimuth = 48f, Elevation = 37f, Distance = 7f });
            Assert.IsTrue(sail.TryEnter(Player));
            Call(camera, "Advance", Vector2.zero, 0f, false, 0.02f);
            Assert.That(Get<float>(camera, "_elevation"), Is.InRange(37.1f, 52.9f));
            for (int i = 0; i < 20; i++) Call(camera, "Advance", Vector2.zero, 0f, false, 0.02f);
            Assert.AreEqual(37f, Get<float>(camera, "_elevation"), 0.25f);
            Assert.AreEqual(48f, Get<float>(camera, "_azimuth"), 0.25f);

            Player.ExitStation();
            for (int i = 0; i < 21; i++) Call(camera, "Advance", Vector2.zero, 0f, false, 0.02f);
            Assert.AreEqual(53f, Get<float>(camera, "_elevation"), 0.25f);
            Assert.AreEqual(34f, Get<float>(camera, "_azimuth"), 0.25f);

            Set(Helm, "_cameraProfile", new StationCameraProfile { Elevation = 24f, Distance = 7f });
            Assert.IsTrue(Helm.TryEnter(Player));
            for (int i = 0; i < 21; i++) Call(camera, "Advance", Vector2.zero, 0f, false, 0.02f);
            Assert.AreEqual(24f, Get<float>(camera, "_elevation"), 0.25f);
            var respawn = Boat.GetComponent<BoatRespawnController>();
            Call(respawn, "Awake");
            Call(respawn, "BeginRespawn");
            Assert.IsTrue(Boat.IsRespawning);
            Call(camera, "Advance", Vector2.zero, 0f, false, 0.02f);
            Assert.IsNull(Get<StationInteraction>(camera, "_station"));
            Assert.AreEqual(6.29f, Get<float>(camera, "_targetDistance"), 0.001f);
        }

        [Test]
        public void VoyageOrbitTracksHullCenterAndAllStationsCanBeReachedInsideTheTaperedDeck()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Project/Scenes/HomeShallows.unity");
            try
            {
                var roots = scene.GetRootGameObjects();
                var player = roots.SelectMany(root => root.GetComponentsInChildren<PlayerController>()).Single();
                var camera = roots.SelectMany(root => root.GetComponentsInChildren<BoatCameraController>()).Single();
                Call(player, "Awake");
                Call(camera, "OnEnable");
                // Гарпун доступен только после покупки — открываем его в сессии превью-сцены.
                var voyage = roots.SelectMany(root => root.GetComponentsInChildren<HomeShallowsController>()).Single();
                var session = new SoloGameSession();
                session.CheatUnlockHarpoon();
                Set(voyage, "_session", session);
                Vector3 center = (Vector3)Call(camera, "FocusPosition");
                Assert.Less(Vector3.Distance(center, player.Boat.transform.position), 0.05f);
                foreach (StationInteraction station in Get<StationInteraction[]>(player, "_stations"))
                {
                    Vector3 local = player.Boat.transform.InverseTransformPoint(station.InteractionPosition);
                    player.transform.localPosition = local;
                    Call(player, "ConstrainToDeck");
                    Assert.AreSame(station, player.GetAvailableStation(), station.name);
                    Set(camera, "_station", station);
                    VectorEqual(center, (Vector3)Call(camera, "FocusPosition"));
                }

                player.transform.localPosition = new Vector3(-2f, 0f, 5f);
                Call(player, "ConstrainToDeck");
                Assert.That(player.transform.localPosition.z, Is.EqualTo(1.53f).Within(0.02f));
                Assert.That(player.transform.localPosition.x, Is.EqualTo(-0.14f).Within(0.02f));
                player.transform.localPosition = new Vector3(2f, 0f, -5f);
                Call(player, "ConstrainToDeck");
                Assert.That(player.transform.localPosition.z, Is.EqualTo(-1.48f).Within(0.02f));
                Assert.That(player.transform.localPosition.x, Is.EqualTo(0.16f).Within(0.02f));

                Call(camera, "OnEnable");
                Vector3 position = camera.transform.position;
                Vector3 displacement = new Vector3(3f, 0f, -2f);
                player.Boat.transform.position += displacement;
                Call(camera, "Advance", Vector2.zero, 0f, false, 0.02f);
                VectorEqual(position + displacement, camera.transform.position);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void BoatRollDoesNotChangeCameraFocusOrHorizon()
        {
            var camera = Camera();
            Vector3 position = camera.transform.position;
            Quaternion rotation = camera.transform.rotation;
            Boat.transform.rotation = Quaternion.Euler(0f, 0f, 20f);
            Call(camera, "Advance", Vector2.zero, 0f, false, 0.02f);
            VectorEqual(position, camera.transform.position);
            Assert.Less(Quaternion.Angle(rotation, camera.transform.rotation), 0.01f);
        }
    }
}
