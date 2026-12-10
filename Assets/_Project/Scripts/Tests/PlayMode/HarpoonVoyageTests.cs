using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SecondCatch.Application;
using SecondCatch.Boat;
using SecondCatch.Camera;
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
    public sealed class HarpoonVoyageTests : VoyageTestFixture
    {
        [UnityTest]
        public IEnumerator PurchasedStationShowsTheDeliveredRigAndRedrawsAfterAFiredShot()
        {
            yield return StartNewGame();
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var station = SceneComponent<HarpoonStation>();
            var mount = station.CameraAnchor;
            Assert.IsFalse(mount.gameObject.activeSelf);
            App.Session.CheatUnlockHarpoon();
            yield return WaitFor(() => mount.gameObject.activeSelf, "The purchased station did not appear");
            Assert.AreEqual(4, mount.GetComponentsInChildren<Renderer>().Length);
            Assert.IsEmpty(mount.GetComponentsInChildren<Collider>());
            var bow = mount.GetComponentInChildren<SkinnedMeshRenderer>();
            int draw = bow.sharedMesh.GetBlendShapeIndex("Key 1");
            Assert.That(draw, Is.GreaterThanOrEqualTo(0));
            Assert.AreEqual(100f, bow.GetBlendShapeWeight(draw));
            using var input = new GameViewInputScope();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                yield return EnterHarpoon(SceneComponent<PlayerController>(), station, keyboard);
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
                yield return WaitFor(() => bow.GetBlendShapeWeight(draw) < 50f, "The fired shot did not release the bowstring");
                InputSystem.QueueStateEvent(mouse, new MouseState());
                yield return WaitFor(() => bow.GetBlendShapeWeight(draw) == 100f, "The bowstring did not draw again");
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator RunInputChangesOutcomeAndLeavingTheStationImmediatelyLosesTheFish()
        {
            yield return StartNewGame();
            App.Session.CheatUnlockHarpoon();
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var boat = SceneComponent<BoatController>();

            using var input = new GameViewInputScope();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                var harpoon = SceneComponent<HarpoonStation>();
                var player = SceneComponent<PlayerController>();
                var camera = SceneComponent<UnityEngine.Camera>();
                var target = GameObject.Find("CrimsonFish");
                PlaceInOpenWater(boat, target, 10f);
                yield return EnterHarpoon(player, harpoon, keyboard);
                yield return HookFish(mouse, camera, target, harpoon);
                Assert.That(harpoon.Tension, Is.EqualTo(0.5f).Within(0.04f));
                Assert.IsTrue(harpoon.Running);

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                float startDistance = HorizontalDistance(harpoon, target);
                float startTension = harpoon.Tension;
                yield return MoveFight(keyboard, harpoon, against: false, 0.2f);
                Assert.Greater(HorizontalDistance(harpoon, target), startDistance + 0.3f);
                float followTension = harpoon.Tension - startTension;
                startDistance = HorizontalDistance(harpoon, target);
                startTension = harpoon.Tension;
                yield return MoveFight(keyboard, harpoon, against: true, 0.2f);
                Assert.That(HorizontalDistance(harpoon, target), Is.EqualTo(startDistance).Within(0.18f));
                Assert.Greater(harpoon.Tension - startTension, followTension + 0.025f);
                Assert.IsTrue(TensionIsVisible());

                var line = harpoon.GetComponent<LineRenderer>();
                float buildDeadline = Time.time + 20f;
                while (harpoon.Fighting && harpoon.Tension < 0.82f && Time.time < buildDeadline)
                {
                    InputSystem.QueueStateEvent(keyboard, harpoon.Running
                        ? new KeyboardState(DirectionKey(harpoon, true))
                        : new KeyboardState());
                    yield return null;
                }
                Assert.GreaterOrEqual(harpoon.Tension, 0.8f);
                Assert.AreEqual(Color.red, LineColor(line));
                float oldLength = harpoon.Length;
                float easeEnd = Time.time + 0.21f;
                while (Time.time < easeEnd)
                {
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(DirectionKey(harpoon, true), Key.S));
                    yield return null;
                }
                Assert.Greater(harpoon.Length, oldLength);
                Assert.Less(harpoon.Tension, 0.8f);
                Vector4 originalColor = line.sharedMaterial.GetColor("_BaseColor");
                Vector4 restoredColor = LineColor(line);
                Assert.That((originalColor - restoredColor).magnitude, Is.LessThan(0.001f));

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                yield return null;
                Assert.AreEqual(PlayerControlMode.Walking, player.ControlMode);
                Assert.IsFalse(harpoon.Fighting);
                Assert.IsFalse(harpoon.TakingLine);
                Assert.IsFalse(harpoon.Secured);
                Assert.IsFalse(harpoon.CardOpen);
                Assert.That(harpoon.RecentLoss, Does.Contain("покинули гарпун"));
                yield return null;
                Assert.IsFalse(TensionIsVisible());
                Assert.IsFalse(SceneComponent<HarpoonFightWidget>().GetComponent<Image>().enabled);
                Assert.AreEqual(0, App.Session.UniqueFishCount);
                Assert.IsFalse(line.enabled);
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator CloseHitSwimsOutAndRequiresMoreThanOneReelingPhase()
        {
            yield return StartNewGame();
            App.Session.CheatUnlockHarpoon();
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var boat = SceneComponent<BoatController>();
            var harpoon = SceneComponent<HarpoonStation>();
            var target = GameObject.Find("CrimsonFish");
            var camera = SceneComponent<UnityEngine.Camera>();
            using var input = new GameViewInputScope();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                PlaceInOpenWater(boat, target, 2f);
                yield return EnterHarpoon(SceneComponent<PlayerController>(), harpoon, keyboard);
                // Наклоняем прицел вниз, чтобы луч встретил воду ближе MinimumFightDistance — близкий выстрел даёт рывок.
                SetAimPitch(harpoon, 20f);
                yield return new WaitForSeconds(0.6f);
                PlaceFishOnAimLine(camera, target, harpoon);
                float shotDeadline = Time.realtimeSinceStartup + 12f;
                while (!harpoon.TakingLine)
                {
                    Assert.Less(Time.realtimeSinceStartup, shotDeadline, "Close hit should start the opening swim");
                    Assert.IsFalse(harpoon.Fighting, "A close hit must swim out before the fight starts");
                    if (harpoon.OnTarget)
                    {
                        InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
                        yield return null;
                        InputSystem.QueueStateEvent(mouse, new MouseState());
                        float traceDeadline = Time.time + 0.5f;
                        while (!harpoon.TakingLine && !harpoon.Fighting && Time.time < traceDeadline)
                            yield return null;
                    }
                    else yield return null;
                }
                float hitDistance = HorizontalDistance(harpoon, target);
                Assert.IsTrue(harpoon.GetComponent<LineRenderer>().enabled);
                InputSystem.QueueStateEvent(mouse, new MouseState());
                yield return new WaitForSeconds(0.25f);
                Assert.IsTrue(harpoon.TakingLine);
                Assert.Greater(HorizontalDistance(harpoon, target), hitDistance + 0.5f);
                // Model the upgraded boat covering water toward the target while the harpoon operator holds station.
                float swimStart = Time.time;
                while (harpoon.TakingLine)
                {
                    Assert.Less(Time.time - swimStart, 2.5f, "Approaching the fish must not stall the opening swim");
                    Vector3 towardFish = Vector3.ProjectOnPlane(target.transform.position - boat.transform.position, Vector3.up).normalized;
                    boat.transform.position += towardFish * (5.6f * Time.deltaTime);
                    yield return null;
                }
                Assert.IsTrue(harpoon.Fighting);

                var hint = SceneComponent<InteractionHintView>().GetComponentInChildren<Text>();
                yield return null;
                StringAssert.Contains(harpoon.RunDirection < 0 ? "вправо" : "влево", hint.text);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S));
                yield return WaitFor(() => !harpoon.Running, "No rest after the opening run");
                yield return null;
                StringAssert.Contains("Удерживайте W", hint.text);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                yield return WaitFor(() => harpoon.Running || !harpoon.Fighting, "First rest never ended");
                Assert.IsTrue(harpoon.Fighting, "Close shot must leave a second fight cycle");
                Assert.IsFalse(harpoon.Secured);
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator ContinuingALegacyUpgradedLineAllowsBoardingTheHarpoon()
        {
            yield return StartNewGame();
            Assert.IsTrue(App.OpenMenu());
            yield return WaitForScene(GameScenes.MENU);
            File.WriteAllText(SaveSystem.SavePath, "{\"lineUpgraded\":true,\"coins\":17}");
            Assert.IsTrue(App.ContinueSaved());
            yield return WaitForPort();
            Assert.AreEqual(1, App.Session.LineLevel);
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var player = SceneComponent<PlayerController>();
            var harpoon = SceneComponent<HarpoonStation>();
            PlacePlayer(player, harpoon);
            Assert.IsTrue(harpoon.TryEnter(player));
            Assert.AreEqual(PlayerControlMode.Harpoon, player.ControlMode);
            Assert.AreEqual(17, App.Session.Coins);
        }

        [UnityTest]
        public IEnumerator ALongShotMissesAndPayingOutAtTheLimitLosesTheFish()
        {
            yield return StartNewGame();
            App.Session.CheatUnlockHarpoon();
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var boat = SceneComponent<BoatController>();
            var target = GameObject.Find("CrimsonFish");
            var harpoon = SceneComponent<HarpoonStation>();
            var player = SceneComponent<PlayerController>();
            var camera = SceneComponent<UnityEngine.Camera>();
            using var input = new GameViewInputScope();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                PlaceBoatForRangeShots(boat);
                yield return EnterHarpoon(player, harpoon, keyboard);
                SceneComponent<BoatCameraController>().enabled = false;
                var fish = CreateStationaryFish(harpoon, target.transform.position.y, 23f, 0f);
                RaycastHit hit = AimRangeShot(camera, harpoon, fish, player, 23f);
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
                var trace = harpoon.GetComponent<LineRenderer>();
                yield return WaitFor(() => trace.enabled, "The out-of-range shot did not show a trace");
                Assert.IsFalse(harpoon.OnTarget);
                Assert.That(Vector3.Distance(trace.GetPosition(0), hit.point), Is.EqualTo(23f).Within(0.35f));
                yield return WaitFor(() => !trace.enabled, "The missed shot did not disappear");
                Assert.IsFalse(harpoon.Fighting);
                StringAssert.Contains("Промах", harpoon.Status);
                InputSystem.QueueStateEvent(mouse, new MouseState());
                yield return new WaitForSeconds(0.6f);

                hit = AimRangeShot(camera, harpoon, fish, player, 14f);
                yield return WaitFor(() => harpoon.OnTarget, "The in-range fish was not under the centre reticle");
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
                yield return WaitFor(() => trace.enabled, "The in-range shot did not show a trace");
                Assert.That(Vector3.Distance(trace.GetPosition(0), hit.point), Is.EqualTo(14f).Within(0.35f));
                yield return WaitFor(() => harpoon.Fighting || harpoon.TakingLine, "The in-range shot did not hook the fish");
                Assert.IsFalse(harpoon.TakingLine, "A 14 m shot must enter the fight without an opening swim");
                Assert.AreSame(fish.transform, harpoon.FishTarget);
                InputSystem.QueueStateEvent(mouse, new MouseState());
                float deadline = Time.realtimeSinceStartup + 25f;
                while (harpoon.Fighting)
                {
                    Assert.Less(Time.realtimeSinceStartup, deadline, "Paying out should let the fish escape");
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(DirectionKey(harpoon, false), Key.S));
                    yield return null;
                }
                yield return ReleaseFight(keyboard);
                StringAssert.Contains("пределе лески", harpoon.RecentLoss);
                Assert.AreEqual(0, App.Session.UniqueFishCount);
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator CatchCardReleasesKeepsAndReplacesOneCarcassAcrossVoyages()
        {
            yield return StartNewGame();
            App.Session.CheatUnlockHarpoon();
            using var input = new GameViewInputScope();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                for (int voyage = 0; voyage < 2; voyage++)
                {
                    Assert.IsTrue(App.Depart());
                    yield return WaitForScene(GameScenes.SEA);
                    var boat = SceneComponent<BoatController>();
                    Vector3 departure = boat.transform.position;
                    Quaternion departureRotation = boat.transform.rotation;
                    var target = GameObject.Find("CrimsonFish");
                    PlaceInOpenWater(boat, target, 10f);
                    Vector3 fishingPosition = boat.transform.position;
                    var harpoon = SceneComponent<HarpoonStation>();
                    var player = SceneComponent<PlayerController>();
                    var camera = SceneComponent<UnityEngine.Camera>();
                    var carcass = boat.transform.Find("CrimsonFishOnDeck").gameObject;
                    yield return EnterHarpoon(player, harpoon, keyboard);
                    var hint = SceneComponent<InteractionHintView>().GetComponentInChildren<Text>();
                    StringAssert.Contains("ЛКМ — выстрел", hint.text);
                    StringAssert.DoesNotContain("ПКМ", hint.text);
                    yield return LandFish(mouse, keyboard, camera, target, harpoon);
                    Assert.AreEqual(voyage, App.Session.UniqueFishCount, "Securing does not stow a fish");
                    Assert.IsFalse(harpoon.CardOpen);
                    Assert.IsFalse(TensionIsVisible());
                    yield return OpenCard(mouse, camera, target, harpoon);
                    var details = GameObject.Find("CatchDetails").GetComponent<Text>();
                    StringAssert.Contains("Редкая", details.text);
                    if (voyage == 1)
                        StringAssert.Contains("Место занято.\nЗаменить тушу на палубе?", details.text);
                    Canvas.ForceUpdateCanvases();
                    Assert.That(details.preferredHeight, Is.LessThanOrEqualTo(details.rectTransform.rect.height));

                    if (voyage == 0)
                    {
                        Click(GameObject.Find("ReleaseFish").GetComponent<Button>());
                        Assert.AreEqual(0, App.Session.UniqueFishCount);
                        Assert.IsFalse(carcass.activeSelf);
                        Assert.IsFalse(harpoon.Secured);
                        PlaceBoat(boat, fishingPosition);
                        yield return new WaitForSeconds(0.6f);
                        yield return LandFish(mouse, keyboard, camera, target, harpoon);
                        yield return OpenCard(mouse, camera, target, harpoon);
                    }

                    var keep = GameObject.Find("KeepFish").GetComponent<Button>();
                    Assert.AreEqual(voyage == 0 ? "Забрать" : "Заменить", keep.GetComponentInChildren<Text>().text);
                    Click(keep);
                    Assert.AreEqual(1, App.Session.UniqueFishCount);
                    Assert.IsTrue(App.Session.UniqueFishCaughtThisVoyage);
                    Assert.AreEqual(0, App.Session.Cargo.Count);
                    Assert.IsTrue(target.activeSelf, "Повторная охота разрешена: новая рыба появляется сразу");
                    Assert.IsTrue(carcass.activeSelf);
                    yield return new WaitForSeconds(2.6f);
                    StringAssert.Contains("Туша 1/1", CargoLabel().text);
                    StringAssert.Contains("Место занято", hint.text);
                    StringAssert.Contains("выстрел", hint.text);
                    StringAssert.Contains("Esc / E — выйти", hint.text);
                    Assert.IsTrue(App.Session.TryStowUniqueFish(replace: true));

                    yield return WaitFor(() => SceneComponent<PortZone>().ReadyToDock, "Port zone was not armed");
                    boat.transform.rotation = departureRotation;
                    PlaceBoat(boat, departure);
                    yield return WaitForPort();
                    Assert.AreEqual(1, App.Session.UniqueFishCount);
                }

                var panel = SceneComponent<PortTradePanel>();
                panel.Open();
                yield return null;
                var sellUnique = ButtonIn(panel, "SellUnique");
                Assert.IsTrue(sellUnique.interactable);
                Assert.IsFalse(ButtonIn(panel, "SellFish").interactable);
                Click(sellUnique);
                Assert.AreEqual(SoloGameSession.UNIQUE_FISH_PRICE, App.Session.Coins);
                Assert.AreEqual(1, App.Session.CrimsonFins);
                Assert.AreEqual(0, App.Session.UniqueFishCount);
                Assert.IsFalse(sellUnique.interactable);
                Assert.IsFalse(SceneComponent<HomePortController>().SellFish(SoloGameSession.UNIQUE_FISH_ID));
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator ClickingSecuredFishIgnoresOnlyTheOperator()
        {
            yield return StartNewGame();
            App.Session.CheatUnlockHarpoon();
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var boat = SceneComponent<BoatController>();
            var player = SceneComponent<PlayerController>();
            var harpoon = SceneComponent<HarpoonStation>();
            var camera = SceneComponent<UnityEngine.Camera>();
            var target = GameObject.Find("CrimsonFish");
            PlaceInOpenWater(boat, target, 10f);
            using var input = new GameViewInputScope();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                yield return EnterHarpoon(player, harpoon, keyboard);
                yield return LandFish(mouse, keyboard, camera, target, harpoon);
                Ray sightLine = camera.ScreenPointToRay(camera.WorldToScreenPoint(target.transform.position));
                // More operator colliders than fit in the initial hit buffer must still leave the wall visible.
                var testColliders = new System.Collections.Generic.List<GameObject>();
                for (int i = 0; i < 12; i++)
                {
                    var operatorCollider = new GameObject("Operator test collider").AddComponent<BoxCollider>();
                    operatorCollider.transform.SetParent(player.transform, true);
                    operatorCollider.transform.position = sightLine.GetPoint(1f + i * 0.05f);
                    testColliders.Add(operatorCollider.gameObject);
                }
                var obstacle = new GameObject("Solid obstacle behind operator").AddComponent<BoxCollider>();
                obstacle.transform.position = sightLine.GetPoint(3f);
                Physics.SyncTransforms();

                InputSystem.QueueStateEvent(mouse, MouseAt(camera, target).WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState());
                yield return null;
                Assert.IsFalse(harpoon.CardOpen, "The solid obstacle behind the operator must block the click");
                obstacle.enabled = false;
                foreach (var go in testColliders) Object.Destroy(go);
                Object.Destroy(obstacle.gameObject);
                Physics.SyncTransforms();
                yield return OpenCard(mouse, camera, target, harpoon);
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator AimingAtAnotherFishDuringTheTraceKeepsTheConfirmedCatch()
        {
            yield return StartNewGame();
            App.Session.CheatUnlockHarpoon();
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var boat = SceneComponent<BoatController>();
            var harpoon = SceneComponent<HarpoonStation>();
            var camera = SceneComponent<UnityEngine.Camera>();
            var patrol = GameObject.Find("CrimsonFish");
            using var input = new GameViewInputScope();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            float previousFrameStep = Time.captureDeltaTime;
            try
            {
                PlaceBoatForRangeShots(boat);
                var player = SceneComponent<PlayerController>();
                yield return EnterHarpoon(player, harpoon, keyboard);
                SceneComponent<BoatCameraController>().enabled = false;
                var first = CreateStationaryFish(harpoon, patrol.transform.position.y, 14f, 0f);
                var second = CreateStationaryFish(harpoon, patrol.transform.position.y, 14f, 10f);
                AimRangeShot(camera, harpoon, second, player, 14f);
                Vector3 secondPosition = second.transform.position;
                AimRangeShot(camera, harpoon, first, player, 14f);
                yield return WaitFor(() => harpoon.OnTarget, "The first fish was not in sight");
                // Give the 0.23 s trace a fixed number of input frames regardless of runner speed.
                Time.captureDeltaTime = 1f / 120f;
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
                var trace = harpoon.GetComponent<LineRenderer>();
                yield return WaitFor(() => trace.enabled, "No shot was fired");
                InputSystem.QueueStateEvent(mouse, new MouseState());
                camera.transform.LookAt(camera.transform.position + Vector3.up + camera.transform.forward);
                yield return null;
                Assert.IsFalse(harpoon.OnTarget, "Aim did not leave the first fish");
                AimAtClearFish(camera, harpoon, second, player);
                yield return null;
                Assert.IsTrue(harpoon.OnTarget, "The second fish did not enter the reticle");
                Assert.IsFalse(harpoon.Fighting || harpoon.TakingLine, "Aim must switch before the trace ends");
                Assert.AreSame(first.transform, harpoon.FishTarget, "The confirmed target changed during the trace");
                Time.captureDeltaTime = previousFrameStep;
                yield return WaitFor(() => harpoon.Fighting, "The confirmed shot did not attach");
                Assert.AreSame(first.transform, harpoon.FishTarget);
                Assert.That(Vector3.Distance(trace.GetPosition(1), first.transform.position), Is.LessThan(0.01f));
                Assert.AreEqual(secondPosition, second.transform.position);
            }
            finally
            {
                Time.captureDeltaTime = previousFrameStep;
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
            }
        }

        private static void PlaceBoatForRangeShots(BoatController boat)
        {
            // The southwest lane keeps both shots clear of shore debris. Stop drift relative to the stationary targets.
            boat.Waves.enabled = false;
            boat.Wind.SetWind(Vector3.forward, 0f, 1f);
            boat.transform.rotation = Quaternion.identity;
            PlaceBoat(boat, new Vector3(-110f, boat.transform.position.y, -110f));
        }

        private static SphereCollider CreateStationaryFish(HarpoonStation harpoon, float waterHeight, float distance, float yaw)
        {
            var fish = new GameObject("Stationary test fish");
            fish.AddComponent<LeviathanSwimmer>().enabled = false;
            var collider = fish.AddComponent<SphereCollider>();
            collider.isTrigger = true;
            Vector3 forward = Vector3.ProjectOnPlane(harpoon.CameraAnchor.forward, Vector3.up).normalized;
            Vector3 position = harpoon.Muzzle + Quaternion.AngleAxis(yaw, Vector3.up) * forward * distance;
            position.y = waterHeight;
            fish.transform.position = position;
            return collider;
        }

        private static RaycastHit AimRangeShot(UnityEngine.Camera camera, HarpoonStation harpoon,
            SphereCollider fish, PlayerController player, float distance)
        {
            Vector3 muzzle = harpoon.Muzzle;
            Vector3 direction = (fish.transform.position - muzzle).normalized;
            // Set the distance to the near surface. Keep the independent camera ray clear of the bow.
            fish.transform.position = muzzle + direction * (distance + fish.radius);
            camera.transform.position = muzzle + Vector3.up * 0.35f;
            RaycastHit hit = AimAtClearFish(camera, harpoon, fish, player);
            Assert.That(Vector3.Distance(muzzle, hit.point), Is.EqualTo(distance).Within(0.05f));
            return hit;
        }

        private static RaycastHit AimAtClearFish(UnityEngine.Camera camera, HarpoonStation harpoon, Collider fish,
            PlayerController player)
        {
            RaycastHit hit = AimAtFish(camera, fish);
            AssertClearPath(camera.transform.position, hit.point, player, "Camera");
            AssertClearPath(harpoon.Muzzle, hit.point, player, "Muzzle");
            return hit;
        }

        private static void AssertClearPath(Vector3 origin, Vector3 destination, PlayerController player, string source)
        {
            Vector3 direction = destination - origin;
            var obstacle = Physics.RaycastAll(origin, direction, direction.magnitude,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                .FirstOrDefault(hit => !hit.transform.IsChildOf(player.transform));
            Assert.IsNull(obstacle.collider, $"{source} ray is blocked by {obstacle.collider?.name} at {obstacle.distance:F2} m");
        }

        private static RaycastHit AimAtFish(UnityEngine.Camera camera, Collider fish)
        {
            Physics.SyncTransforms();
            camera.transform.LookAt(fish.bounds.center);
            Ray ray = camera.ScreenPointToRay(new Vector2(Screen.width, Screen.height) * 0.5f);
            Assert.IsTrue(fish.Raycast(ray, out RaycastHit hit, camera.farClipPlane), "The centre ray missed the collider");
            return hit;
        }

        private static IEnumerator EnterHarpoon(PlayerController player, HarpoonStation harpoon, Keyboard keyboard)
        {
            PlacePlayer(player, harpoon);
            Assert.AreSame(harpoon, player.GetAvailableStation());
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(PlayerControlMode.Harpoon, player.ControlMode);
        }

        private static IEnumerator HookFish(Mouse mouse, UnityEngine.Camera camera, GameObject target, HarpoonStation harpoon)
        {
            PlaceFishOnAimLine(camera, target, harpoon);
            float deadline = Time.realtimeSinceStartup + 15f;
            while (!harpoon.Fighting)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, $"The aimed shot did not reach the fish: {harpoon.Status}");
                if (harpoon.OnTarget)
                {
                    InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
                    yield return null;
                    InputSystem.QueueStateEvent(mouse, new MouseState());
                    float trace = Time.time + 0.6f;
                    while (!harpoon.Fighting && !harpoon.TakingLine && Time.time < trace) yield return null;
                }
                else yield return null;
            }
        }

        private static readonly FieldInfo PatrolCenter =
            typeof(HarpoonStation).GetField("_patrolCenter", BindingFlags.NonPublic | BindingFlags.Instance);

        // Прицел-пушка бьёт по центру экрана. Вместо наведения камеры ставим центр патруля рыбы
        // на луч прицела на уровне воды: патруль пересекает луч, и выстрел гарантированно задевает рыбу.
        private static void PlaceFishOnAimLine(UnityEngine.Camera camera, GameObject target, HarpoonStation harpoon)
        {
            Vector3 origin = camera.transform.position;
            Vector3 dir = camera.transform.forward;
            float waterY = target.transform.position.y;
            float t = dir.y < -0.001f ? (waterY - origin.y) / dir.y : 12f;
            PatrolCenter.SetValue(harpoon, origin + dir * Mathf.Clamp(t, 1f, 25f));
        }

        private static void SetAimPitch(HarpoonStation harpoon, float pitch) =>
            typeof(HarpoonStation).GetProperty("AimPitch", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(harpoon, pitch);


        private static IEnumerator LandFish(Mouse mouse, Keyboard keyboard, UnityEngine.Camera camera, GameObject target,
            HarpoonStation harpoon)
        {
            yield return HookFish(mouse, camera, target, harpoon);
            float deadline = Time.realtimeSinceStartup + 15f;
            while (harpoon.Fighting)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, "Reeling and easing did not secure the fish");
                Key reel = harpoon.Running && harpoon.Tension > 0.66f ? Key.S : Key.W;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(DirectionKey(harpoon, true), reel));
                yield return null;
            }
            Assert.IsTrue(harpoon.Secured, harpoon.Status);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        private static IEnumerator OpenCard(Mouse mouse, UnityEngine.Camera camera, GameObject target, HarpoonStation harpoon)
        {
            // Рыба покачивается у борта — кликаем по её экранной позиции и по центру прицела, пока карточка не откроется.
            float deadline = Time.realtimeSinceStartup + 15f;
            int attempt = 0;
            while (!harpoon.CardOpen)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, "Clicking the secured fish did not open its card");
                Vector3 screen = camera.WorldToScreenPoint(target.transform.position);
                Vector2 pos = attempt % 2 == 0 && screen.z > 0f
                    ? new Vector2(Mathf.Clamp(screen.x, 1f, Screen.width - 1f), Mathf.Clamp(screen.y, 1f, Screen.height - 1f))
                    : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = pos }.WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState());
                yield return null;
                attempt++;
            }
        }

        private static IEnumerator MoveFight(Keyboard keyboard, HarpoonStation harpoon, bool against, float seconds)
        {
            Key key = DirectionKey(harpoon, against);
            float end = Time.time + seconds;
            do
            {
                Key reel = keyboard.wKey.isPressed ? Key.W : keyboard.sKey.isPressed ? Key.S : Key.None;
                InputSystem.QueueStateEvent(keyboard, reel == Key.None ? new KeyboardState(key) : new KeyboardState(key, reel));
                yield return null;
            }
            while (Time.time < end);
        }

        private static Key DirectionKey(HarpoonStation harpoon, bool against)
        {
            bool left = against ? harpoon.RunDirection > 0 : harpoon.RunDirection < 0;
            return left ? Key.A : Key.D;
        }

        private static IEnumerator ReleaseFight(Keyboard keyboard)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        private static void PlaceInOpenWater(BoatController boat, GameObject target, float distance)
        {
            // Approach the patrol from the sea so the pier cannot obstruct the shot or the catch card.
            boat.transform.rotation = Quaternion.LookRotation(Vector3.back);
            PlaceAtFishDistance(boat, target, distance);
            boat.Wind.SetWind(Vector3.forward, 0f, 1f);
        }

        private static void PlaceAtFishDistance(BoatController boat, GameObject target, float distance)
        {
            Vector3 position = target.transform.position - boat.transform.forward * (distance + 2f);
            position.y = boat.transform.position.y;
            PlaceBoat(boat, position);
        }

        private static float HorizontalDistance(HarpoonStation harpoon, GameObject target) =>
            Vector3.ProjectOnPlane(target.transform.position - harpoon.transform.position, Vector3.up).magnitude;

        private static MouseState MouseAt(UnityEngine.Camera camera, GameObject target)
        {
            Vector3 screen = camera.WorldToScreenPoint(target.transform.position);
            Assert.Greater(screen.z, 0f);
            Assert.IsTrue(camera.pixelRect.Contains(screen), $"Fish was outside the frame at {screen}");
            return new MouseState { position = screen };
        }

        private static Color LineColor(LineRenderer line)
        {
            var properties = new MaterialPropertyBlock();
            line.GetPropertyBlock(properties);
            return properties.GetColor("_BaseColor");
        }

        private static bool TensionIsVisible() => SceneComponent<GameplayHud>()
            .GetComponentsInChildren<Text>().Any(label => label.text.StartsWith("Натяжение лески:"));
    }
}
