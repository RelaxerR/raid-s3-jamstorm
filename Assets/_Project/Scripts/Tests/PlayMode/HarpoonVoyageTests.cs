using System.Collections;
using System.Linq;
using NUnit.Framework;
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
    public sealed class HarpoonVoyageTests : VoyageTestFixture
    {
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
                // Let the reticle follow the moving target. The hull can briefly hide the fish as the boat rocks.
                float shotDeadline = Time.realtimeSinceStartup + 12f;
                while (!harpoon.TakingLine)
                {
                    Assert.Less(Time.realtimeSinceStartup, shotDeadline, "Close hit should start the opening swim");
                    Assert.IsFalse(harpoon.Fighting, "A close hit must swim out before the fight starts");
                    yield return CenterAim(mouse, camera, target, harpoon);
                    InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
                    yield return null;
                    InputSystem.QueueStateEvent(mouse, new MouseState());
                    float traceDeadline = Time.time + 0.5f;
                    while (!harpoon.TakingLine && !harpoon.Fighting && Time.time < traceDeadline)
                        yield return null;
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
                PlaceInOpenWater(boat, target, 23f);
                yield return EnterHarpoon(player, harpoon, keyboard);
                // Выстрел дальше длины лески обязан промахнуться — точное наведение не требуется.
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
                var trace = harpoon.GetComponent<LineRenderer>();
                yield return WaitFor(() => trace.enabled, "The out-of-range shot did not show a trace");
                yield return WaitFor(() => !trace.enabled, "The missed shot did not disappear");
                Assert.IsFalse(harpoon.Fighting);
                StringAssert.Contains("Промах", harpoon.Status);
                InputSystem.QueueStateEvent(mouse, new MouseState());
                boat.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                PlaceAtFishDistance(boat, target, 14f);
                yield return new WaitForSeconds(0.6f);

                yield return CenterAim(mouse, camera, target, harpoon);
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
                yield return WaitFor(() => harpoon.TakingLine || harpoon.Fighting, "The in-range shot missed");
                Assert.IsFalse(harpoon.TakingLine, "An ordinary shot at range should start the fight immediately");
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
                    StringAssert.Contains("Трюм заполнен", hint.text);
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
                for (int i = 0; i < 12; i++)
                {
                    var operatorCollider = new GameObject("Operator test collider").AddComponent<BoxCollider>();
                    operatorCollider.transform.SetParent(player.transform, true);
                    operatorCollider.transform.position = sightLine.GetPoint(1f + i * 0.05f);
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
                yield return OpenCard(mouse, camera, target, harpoon);
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
            }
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
            yield return CenterAim(mouse, camera, target, harpoon);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            yield return WaitFor(() => harpoon.Fighting, $"The aimed shot did not reach the fish: {harpoon.Status}");
            InputSystem.QueueStateEvent(mouse, new MouseState());
        }

        // Прицел-пушка: выстрел идёт по центру экрана. Наводим прицел мышью прямо на рыбу
        // (командуем AimYaw/AimPitch, а не экранной обратной связью — камера догоняет прицел с задержкой).
        private static IEnumerator CenterAim(Mouse mouse, UnityEngine.Camera camera, GameObject target, HarpoonStation harpoon)
        {
            float deadline = Time.realtimeSinceStartup + 12f;
            while (true)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, $"Не удалось навести прицел на рыбу: {harpoon.Status}");
                Vector3 direction = target.transform.position - camera.transform.position;
                if (harpoon.OnTarget || Vector3.Angle(camera.transform.forward, direction) < 5f) yield break;
                // Камера смотрит на точку вдоль прицела с наклоном вниз — правим по фактическому направлению камеры.
                Vector3 fwd = camera.transform.forward;
                float camYaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
                float camPitch = -Mathf.Asin(Mathf.Clamp(fwd.y, -1f, 1f)) * Mathf.Rad2Deg;
                float targetYaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
                float targetPitch = -Mathf.Asin(Mathf.Clamp(direction.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
                // Коэффициент 0.5 гасит колебания из-за задержки сглаживания камеры.
                Vector2 delta = Vector2.ClampMagnitude(
                    new Vector2(Mathf.DeltaAngle(camYaw, targetYaw) / 0.15f, (camPitch - targetPitch) / 0.15f) * 0.5f, 300f);
                InputSystem.QueueStateEvent(mouse, new MouseState { delta = delta });
                yield return null;
            }
        }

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
            // Рыба покачивается у борта — повторяем клик по её экранной позиции, пока карточка не откроется.
            float deadline = Time.realtimeSinceStartup + 10f;
            while (!harpoon.CardOpen)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, "Clicking the secured fish did not open its card");
                Vector3 screen = camera.WorldToScreenPoint(target.transform.position);
                if (screen.z > 0f && camera.pixelRect.Contains(screen))
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = screen }.WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState());
                yield return null;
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
            .GetComponentsInChildren<Text>().Any(label => label.text.StartsWith("Натяжение троса:"));
    }
}
