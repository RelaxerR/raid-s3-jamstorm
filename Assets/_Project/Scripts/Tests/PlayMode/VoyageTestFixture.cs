using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SecondCatch.Application;
using SecondCatch.Boat;
using SecondCatch.Fishing;
using SecondCatch.Player;
using SecondCatch.Solo;
using SecondCatch.Stations;
using SecondCatch.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SecondCatch.Tests
{
    public abstract class VoyageTestFixture
    {
        protected static GameApplication App => GameApplication.Instance;

        protected sealed class GameViewInputScope : IDisposable
        {
            private readonly InputSettings _settings = InputSystem.settings;
            private readonly InputSettings.BackgroundBehavior _background;
#if UNITY_EDITOR
            private readonly InputSettings.EditorInputBehaviorInPlayMode _editorInput;
#endif

            public GameViewInputScope()
            {
                // Batch-mode PlayMode has no focused Game view to receive synthetic keys.
                _background = _settings.backgroundBehavior;
#if UNITY_EDITOR
                _editorInput = _settings.editorInputBehaviorInPlayMode;
                _settings.editorInputBehaviorInPlayMode =
                    InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
                _settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            }

            public void Dispose()
            {
                _settings.backgroundBehavior = _background;
#if UNITY_EDITOR
                _settings.editorInputBehaviorInPlayMode = _editorInput;
#endif
            }
        }

        [SetUp]
        public void IsolateSaveProfile() => SaveSystem.BeginTestProfile();

        [TearDown]
        public void DeleteSaveProfile() => SaveSystem.EndTestProfile();

        [UnityTearDown]
        public IEnumerator UnloadVoyage()
        {
            // Пауза/настройки могли оставить timeScale=0 — следующие тесты не должны зависать.
            Time.timeScale = 1f;
            PauseMenu.Close();
            SettingsPanel.Hide();
            if (App != null) Object.Destroy(App.gameObject);
            Cursor.lockState = CursorLockMode.None;
            var scene = SceneManager.CreateScene("VoyageTestCleanup");
            Scene oldScene = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(scene);
            yield return SceneManager.UnloadSceneAsync(oldScene);
        }

        protected static IEnumerator StartNewGame()
        {
            if (App != null)
            {
                Object.Destroy(App.gameObject);
                yield return null;
            }
            yield return SceneManager.LoadSceneAsync(GameScenes.Path(GameScenes.BOOT));
            yield return WaitForScene(GameScenes.MENU);
            SceneComponent<MainMenuController>().NewGame();
            yield return WaitForPort();
        }

        protected static IEnumerator WaitForPort()
        {
            using var input = new GameViewInputScope();
            float deadline = Time.realtimeSinceStartup + 15f;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                while (!(App != null && !App.IsLoading && App.PortMode))
                {
                    if (App != null && App.Session?.AtSea == true && !App.IsLoading
                        && SceneComponent<PortZone>().CanDock)
                        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
                    Assert.Less(Time.realtimeSinceStartup, deadline, "Timed out entering port mode");
                    yield return null;
                }
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
            }
            finally { InputSystem.RemoveDevice(keyboard); }
        }

        protected static IEnumerator WaitForScene(string scene)
        {
            yield return WaitFor(() => App != null && !App.IsLoading && SceneManager.GetActiveScene().name == scene,
                $"Timed out loading {scene}");
            yield return null;
        }

        protected static IEnumerator WaitFor(Func<bool> condition, string message)
        {
            float deadline = Time.realtimeSinceStartup + 15f;
            while (!condition())
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, message);
                yield return null;
            }
        }

        protected static T SceneComponent<T>() where T : Component
        {
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                var component = root.GetComponentInChildren<T>();
                if (component != null) return component;
            }
            Assert.Fail($"No {typeof(T).Name} in {SceneManager.GetActiveScene().name}");
            return null;
        }

        protected static FishSchool[] Schools() => Object.FindObjectsByType<FishSchool>(FindObjectsInactive.Include)
            .OrderBy(school => school.SchoolId).ToArray();

        protected static Text CargoLabel() => SceneComponent<GameplayHud>()
            .GetComponentsInChildren<Text>(true).Single(text => text.text.StartsWith("Улов "));

        protected static void PlacePlayer(PlayerController player, StationInteraction station)
        {
            Vector3 local = player.Boat.transform.InverseTransformPoint(station.InteractionPosition);
            local.y = player.transform.localPosition.y;
            player.transform.localPosition = local;
        }

        protected static IEnumerator SetNetState(NetStation net, NetState expected)
        {
            Vector2 input = expected == NetState.Deployed ? Vector2.up
                : expected == NetState.Stowed ? Vector2.down : Vector2.zero;
            net.HandleInput(input);
            yield return WaitFor(() => net.State == expected, $"Net did not reach {expected}");
        }

        protected static IEnumerator LandSchoolAndStoreFish(BoatController boat, FishSchool school, int count)
        {
            var player = SceneComponent<PlayerController>();
            var net = SceneComponent<NetStation>();
            PlacePlayer(player, net);
            Assert.IsTrue(net.TryEnter(player));
            yield return SetNetState(net, NetState.Deployed);
            PlaceBoat(boat, school.transform.position + Vector3.up);
            yield return WaitFor(() => net.Count == count, "The net did not catch the school");
            yield return SetNetState(net, NetState.Stowed);
            player.ExitStation();
            var deck = SceneComponent<DeckCatch>();
            yield return WaitFor(() => deck.GetComponentsInChildren<FishOnDeck>().Length == count, "The net did not land the fish");
            foreach (FishOnDeck fish in deck.GetComponentsInChildren<FishOnDeck>())
                Assert.AreEqual(DeckFishStoreResult.Stored, fish.TryStore(App.Session));
        }

        protected static void PlaceBoat(BoatController boat, Vector3 position)
        {
            boat.ResetMotion();
            boat.transform.position = position;
            Physics.SyncTransforms();
        }

        protected static Button ButtonIn(PortTradePanel panel, string name) =>
            panel.GetComponentsInChildren<Button>(true).Single(button => button.name == name);

        protected static bool HasText(PortTradePanel panel, string fragment) =>
            panel.GetComponentsInChildren<Text>().Any(text => text.text.Contains(fragment));

        protected static IEnumerable<FishOnDeck> VisibleDeckFish(DeckCatch deck, UnityEngine.Camera camera)
        {
            Physics.SyncTransforms();
            return deck.GetComponentsInChildren<FishOnDeck>().Where(candidate =>
            {
                Vector3 point = camera.WorldToScreenPoint(candidate.transform.position);
                if (point.z <= 0f || !camera.pixelRect.Contains(point)) return false;
                var boat = deck.GetComponentInParent<BoatController>().transform;
                var hit = Physics.RaycastAll(camera.ScreenPointToRay(point), 100f, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore)
                    .Where(h => !h.collider.transform.IsChildOf(boat) || h.collider.GetComponent<FishOnDeck>() != null)
                    .OrderBy(h => h.distance).FirstOrDefault();
                return hit.collider != null && hit.collider.gameObject == candidate.gameObject;
            });
        }

        protected static IEnumerator Press(Keyboard keyboard, Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        protected static IEnumerator Click(Mouse mouse, Vector2 position)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position }.WithButton(MouseButton.Left));
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
            yield return null;
        }

        protected static void Click(Button button)
        {
            Assert.IsTrue(button.gameObject.activeInHierarchy, button.name);
            Assert.IsTrue(button.interactable, button.name);
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            var pointer = new PointerEventData(EventSystem.current)
            {
                button = PointerEventData.InputButton.Left,
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center))
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.IsNotEmpty(hits, $"{button.name} at {pointer.position} on {Screen.width}×{Screen.height}");
            Assert.AreSame(button.gameObject, hits[0].gameObject, button.name);
            ExecuteEvents.Execute(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }
    }
}
