using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using SecondCatch.Application;
using SecondCatch.Boat;
using SecondCatch.Player;
using SecondCatch.Solo;
using SecondCatch.Stations;
using SecondCatch.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SecondCatch.Tests
{
    public sealed class ScenePipelineTests
    {
        [UnityTearDown]
        public IEnumerator LeavePlayMode()
        {
            if (UnityEngine.Application.isPlaying)
            {
                SaveSystem.EndTestProfile();
                yield return new ExitPlayMode();
            }
        }

        [Test]
        public void BuildOrderAndSceneReferencesAreValid()
        {
            var expected = new[] { GameScenes.BOOT, GameScenes.MENU, GameScenes.SEA, GameScenes.TUTORIAL };
            Assert.AreEqual(4, EditorBuildSettings.scenes.Length);
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                for (int i = 0; i < expected.Length; i++)
                {
                    Assert.IsTrue(EditorBuildSettings.scenes[i].enabled);
                    Assert.AreEqual(GameScenes.Path(expected[i]), EditorBuildSettings.scenes[i].path);
                    var scene = EditorSceneManager.OpenScene(GameScenes.Path(expected[i]));
                    var roots = scene.GetRootGameObjects();
                    foreach (var root in roots)
                        foreach (var component in root.GetComponentsInChildren<Transform>(true))
                            Assert.AreEqual(0, GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(component.gameObject));
                    Assert.AreEqual(1, roots.SelectMany(root => root.GetComponentsInChildren<AudioListener>())
                        .Count(listener => listener.isActiveAndEnabled), scene.name);
                    if (expected[i] == GameScenes.SEA || expected[i] == GameScenes.TUTORIAL)
                    {
                        using var port = new SerializedObject(FindInActiveScene<HomePortController>());
                        var trade = port.FindProperty("_tradeAudio").objectReferenceValue as AudioSource;
                        Assert.NotNull(trade, scene.name);
                        Assert.AreEqual("SFX", trade.outputAudioMixerGroup.name, scene.name);
                        Assert.AreEqual("sfx_coins_sell", port.FindProperty("_sellSound").objectReferenceValue.name);
                        Assert.AreEqual("sfx_purchase", port.FindProperty("_purchaseSound").objectReferenceValue.name);
                    }
                    if (expected[i] == GameScenes.MENU)
                        Assert.IsTrue(Array.Exists(roots, root => root.TryGetComponent<UnityEngine.Camera>(out var camera)
                            && camera.isActiveAndEnabled), $"Для отрисовки IMGUI в Player нужна камера в {scene.name}");
                    if (expected[i] == GameScenes.SEA || expected[i] == GameScenes.TUTORIAL)
                    {
                        var animators = FindInActiveScene<PlayerController>().GetComponentsInChildren<Animator>(true);
                        Assert.AreEqual(1, animators.Length, scene.name);
                        var animator = animators[0];
                        Assert.That(animator.avatar, Is.Not.Null);
                        Assert.IsTrue(animator.avatar.isValid && animator.avatar.isHuman, scene.name);
                        Assert.IsFalse(animator.applyRootMotion, scene.name);
                        Assert.That(animator.runtimeAnimatorController, Is.Not.Null);
                        var clips = animator.runtimeAnimatorController.animationClips;
                        Assert.AreEqual(4, clips.Length, scene.name);
                        foreach (var clip in clips)
                        {
                            Assert.IsTrue(clip.humanMotion && clip.isLooping, clip.name);
                            Assert.IsFalse(clip.name.StartsWith("__preview__", StringComparison.Ordinal), clip.name);
                        }
                    }
                    if (expected[i] == GameScenes.SEA)
                    {
                        var ocean = FindInActiveScene<OceanSystem>();
                        using var serializedOcean = new SerializedObject(ocean);
                        var shader = serializedOcean.FindProperty("surfaceShader").objectReferenceValue;
                        Assert.NotNull(shader, "Прямая ссылка на шейдер воды нужна для включения в Player");
                        Assert.AreEqual("OceanPro/Depth Foam Water", shader.name);
                        using var portZone = new SerializedObject(FindInActiveScene<PortZone>());
                        var marker = portZone.FindProperty("_markerMaterial").objectReferenceValue as Material;
                        Assert.NotNull(marker, "The Player build needs a serialized material for the berth");
                        Assert.AreEqual("Universal Render Pipeline/Unlit", marker.shader.name);
                        Assert.IsTrue(marker.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT"));
                        using var hud = new SerializedObject(FindInActiveScene<GameplayHud>());
                        Assert.AreSame(FindInActiveScene<UnityEngine.Camera>(),
                            hud.FindProperty("_repairCamera").objectReferenceValue);
                    }
                }
            }
            finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
        }
        [UnityTest]
        public IEnumerator BootMenuPortSeaReturnAndRestart()
        {
            EditorSceneManager.OpenScene(GameScenes.Path(GameScenes.BOOT));
            yield return new EnterPlayMode();
            SaveSystem.BeginTestProfile();
            yield return ExerciseVoyage();
            SaveSystem.EndTestProfile();
            yield return new ExitPlayMode();
        }

        private static IEnumerator ExerciseVoyage()
        {
            yield return WaitFor(GameScenes.MENU);
            var app = GameApplication.Instance;
            Assert.NotNull(app); Assert.IsNull(app.Session);
            FindInActiveScene<MainMenuController>().NewGame();
            Assert.IsTrue(app.IsLoading);
            Assert.IsFalse(app.NewGame(), "Повторная команда отклоняется во время загрузки");
            yield return WaitUntil(() => app.PortMode && !app.IsLoading);
            var session = app.Session;
            Assert.NotNull(session);
            FindInActiveScene<HomePortController>().Depart();
            yield return WaitFor(GameScenes.SEA);
            Assert.IsTrue(session.AtSea);
            var boat = FindInActiveScene<BoatController>();
            var zone = FindInActiveScene<PortZone>();
            var player = FindInActiveScene<PlayerController>();
            Assert.AreSame(boat, player.Boat);
            Assert.IsInstanceOf<HelmStation>(player.GetAvailableStation());
            Assert.AreEqual(60f, boat.HitPoints);
            Assert.AreEqual(60f, boat.MaxHitPoints);
            Assert.IsNull(boat.GetComponent<BoatRespawnController>());
            Assert.NotNull(FindInActiveScene<WaveController>().Ocean);
            Assert.NotNull(boat.GetComponent<BoatBuoyancy>());

            Vector3 departure = boat.transform.position;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.IsFalse(zone.ReadyToDock, "Зона причала не возвращает лодку при спавне");
            Assert.AreEqual(GameScenes.SEA, SceneManager.GetActiveScene().name);

            boat.SetSailRaised(true);
            yield return WaitUntil(() => boat.SailDeployment > 0.99f && boat.LongitudinalSpeed > 0.5f);
            // Трим должен сойтись к рабочему углу до замера (курс спавна влияет на переходный процесс).
            yield return new WaitForSeconds(2f);
            float initialThrust = boat.SailForwardThrust / boat.SailDeployment;
            Assert.Greater(initialThrust, 0f);
            Vector3 windDirection = boat.Wind.Direction;
            float windSpeed = boat.Wind.Speed;
            float windStrength = boat.Wind.Strength;
            yield return WaitUntil(() => zone.ReadyToDock);
            Assert.Greater(boat.transform.position.z, departure.z + 2f);
            Assert.Greater(boat.WaveDrift.sqrMagnitude, 0f);

            boat.SetSailRaised(false);
            yield return HitObstacle(boat, "Reef", new Vector3(-0.6f, 0f, 0.8f), BoatZone.FrontLeft, 45);
            yield return HitObstacle(boat, "WaterDebris", new Vector3(0.6f, 0f, 0.8f), BoatZone.FrontRight, 40);
            yield return HitObstacle(boat, "Rock", new Vector3(-0.6f, 0f, -0.8f), BoatZone.RearLeft, 15);
            for (int i = 0; i < 20; i++)
                Assert.IsTrue(FindInActiveScene<HomeShallowsController>().CollectFish());

            Assert.IsTrue(app.OpenMenu());
            yield return WaitFor(GameScenes.MENU);
            FindInActiveScene<MainMenuController>().ContinueGame();
            yield return WaitFor(GameScenes.SEA);
            boat = FindInActiveScene<BoatController>();
            zone = FindInActiveScene<PortZone>();
            Assert.AreEqual(15f, boat.HitPoints, "HP переживают выгрузку и продолжение рейса");
            float portEdge = zone.GetComponent<BoxCollider>().bounds.max.z;
            PlaceBoat(boat, new Vector3(departure.x, departure.y, portEdge + 4f));
            yield return WaitUntil(() => zone.ReadyToDock);
            PlaceBoat(boat, departure);
            yield return WaitUntil(() => zone.CanDock);
            yield return WaitForDock(zone);
            Assert.AreSame(session, app.Session);
            Assert.IsFalse(session.AtSea); Assert.AreEqual(20, session.Cargo.Count);
            Assert.AreEqual(15, session.Boat.Hp);
            var port = FindInActiveScene<HomePortController>();
            Assert.IsTrue(port.Sell());
            Assert.AreEqual(60, session.Coins);
            Assert.IsTrue(port.BuyUpgrade());
            Assert.IsFalse(port.BuyUpgrade());
            Assert.AreEqual(10, session.Coins);
            Assert.IsTrue(app.Depart()); yield return WaitFor(GameScenes.SEA);
            boat = FindInActiveScene<BoatController>();
            PlaceBoat(boat, new Vector3(-14f, departure.y, departure.z));
            boat.Wind.SetWind(windDirection, windSpeed, windStrength);
            yield return new WaitForSeconds(6.5f);
            boat.SetSailRaised(true);
            yield return WaitUntil(() => boat.SailDeployment > 0.99f);
            yield return new WaitForSeconds(2f);
            Assert.That(boat.SailForwardThrust / boat.SailDeployment, Is.EqualTo(initialThrust * 1.12f).Within(0.05f));
            var voyage = FindInActiveScene<HomeShallowsController>();
            for (int i = 0; i < session.Cargo.Capacity; i++) Assert.IsTrue(voyage.CollectFish());
            Assert.IsFalse(voyage.CollectFish());

            int seaLoads = 0;
            void CountSeaLoads(Scene scene, LoadSceneMode mode) { if (scene.name == GameScenes.SEA) seaLoads++; }
            SceneManager.sceneLoaded += CountSeaLoads;
            long beforeDamage = session.Revision;
            try
            {
                Collider rock = GameObject.Find("Rock").GetComponent<Collider>();
                PlaceBoat(boat, rock.bounds.center);
                yield return WaitUntil(() => voyage.IsDestroyed);
                voyage.ConfirmReturnToPort();
                yield return WaitUntil(() => app.PortMode && !app.IsLoading);
                yield return null;
            }
            finally { SceneManager.sceneLoaded -= CountSeaLoads; }
            Assert.IsTrue(app.PortMode, "Гибель возвращает в порт-режим");
            Assert.AreEqual(0, seaLoads, "Inline-порт не перезагружает сцену моря");
            Assert.AreEqual(beforeDamage + 2, session.Revision, "Гибель и подтверждение возврата");
            Assert.AreEqual(18, session.Boat.Hp);
            Assert.AreEqual(50, session.Cargo.Count);
            Assert.IsFalse(app.ReturnToPort());

            yield return SceneManager.LoadSceneAsync(GameScenes.Path(GameScenes.BOOT), LoadSceneMode.Additive);
            yield return null;
            Assert.AreSame(app, GameApplication.Instance, "Повторная загрузка Boot сохраняет первый корень");
            Assert.AreEqual(1, Object.FindObjectsByType<GameApplication>().Length);
            Assert.IsTrue(app.OpenMenu()); yield return WaitFor(GameScenes.MENU);
            Assert.IsFalse(app.Depart());
            Assert.IsTrue(app.ContinueGame());
            yield return WaitFor(GameScenes.SEA);
            Assert.IsTrue(app.PortMode);
            Assert.AreSame(session, app.Session);
            Assert.IsTrue(FindInActiveScene<PortTradePanel>().GetComponent<Canvas>().enabled);
            Assert.IsFalse(FindInActiveScene<BoatController>().enabled);
            Assert.IsTrue(app.OpenMenu()); yield return WaitFor(GameScenes.MENU);
            Assert.IsTrue(app.NewGame()); yield return WaitUntil(() => app.PortMode && !app.IsLoading);
            Assert.AreNotSame(session, app.Session); Assert.AreEqual(0, app.Session.Coins);
            Assert.AreEqual(1, Object.FindObjectsByType<GameApplication>().Length);
        }

        private static T FindInActiveScene<T>() where T : Component
        {
            var scene = SceneManager.GetActiveScene();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                T component = root.GetComponentInChildren<T>();
                if (component != null) return component;
            }
            Assert.Fail($"{typeof(T).Name} missing from {scene.name}");
            return null;
        }

        private static IEnumerator HitObstacle(BoatController boat, string obstacleName, Vector3 impactDirection,
            BoatZone zone, int expectedHp)
        {
            var obstacle = GameObject.Find(obstacleName).GetComponent<Collider>();
            Assert.IsTrue(obstacle.isTrigger);
            var bounds = obstacle.bounds;
            float radius = Mathf.Max(bounds.extents.x, bounds.extents.z);
            int hpBefore = GameApplication.Instance.Session.Boat.Hp;
            boat.transform.rotation = Quaternion.identity;
            if (obstacleName == "Reef")
            {
                PlaceBoat(boat, bounds.center + Vector3.right * 0.65f - Vector3.forward * (radius + 2.6f));
                typeof(BoatController).GetField("_propulsionVelocity",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .SetValue(boat, Vector3.forward * 3.5f);
            }
            else PlaceBoat(boat, bounds.center - impactDirection * (radius + 1.15f));
            yield return WaitUntil(() => boat.HitPoints <= expectedHp);
            Assert.AreEqual(expectedHp, boat.HitPoints);
            var state = GameApplication.Instance.Session.Boat;
            Assert.AreEqual(expectedHp, state.Hp);
            Assert.AreEqual(hpBefore - expectedHp, state.GetZoneDamage(zone));
        }

        private static void PlaceBoat(BoatController boat, Vector3 position)
        {
            boat.ResetMotion();
            boat.transform.position = position;
            Physics.SyncTransforms();
        }

        private static IEnumerator WaitUntil(Func<bool> condition, [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
        {
            float deadline = Time.realtimeSinceStartup + 20f;
            while (!condition())
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, $"Timed out waiting for the voyage condition at line {line}");
                yield return null;
            }
        }

        private static IEnumerator WaitForDock(PortZone zone)
        {
            // Без фокуса на Game view синтетические клавиши не доходят до игры.
            InputSettings settings = InputSystem.settings;
            var background = settings.backgroundBehavior;
            var editorInput = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                float deadline = Time.realtimeSinceStartup + 20f;
                var app = GameApplication.Instance;
                while (!(app.PortMode && !app.IsLoading))
                {
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
                    Assert.Less(Time.realtimeSinceStartup, deadline,
                        $"Лодка не пришвартовалась удержанием E: keyboard={keyboard != null}, " +
                        $"ready={zone.ReadyToDock}, canDock={zone.CanDock}, held={SecondCatch.Input.GameplayInput.InteractHeld}");
                    yield return null;
                }
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                settings.backgroundBehavior = background;
                settings.editorInputBehaviorInPlayMode = editorInput;
            }
        }
        [Test]
        public void SoloPipelineHasNoPhotonOrCooperativeDependency()
        {
            foreach (var assembly in new[] { typeof(GameApplication).Assembly, typeof(SecondCatch.Solo.SoloGameSession).Assembly })
                foreach (var reference in assembly.GetReferencedAssemblies())
                    StringAssert.DoesNotContain("Photon", reference.Name);
            foreach (string path in System.IO.Directory.GetFiles("Assets/_Project/Scripts/Runtime/Application", "*.cs"))
            {
                string source = System.IO.File.ReadAllText(path);
                StringAssert.DoesNotContain("Photon", source);
                StringAssert.DoesNotContain("SecondCatch.Foundation", source);
            }
        }

        private static IEnumerator WaitFor(string scene)
        {
            float deadline = Time.realtimeSinceStartup + 20;
            while (GameApplication.Instance == null || GameApplication.Instance.IsLoading || SceneManager.GetActiveScene().name != scene)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, "Истекло время загрузки " + scene);
                yield return null;
            }
        }
    }
}
