using System;
using System.Collections;
using SecondCatch.Solo;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace SecondCatch.Application
{
    /// <summary>Корень приложения из Boot; владеет сессией и последовательной загрузкой сцен.</summary>
    public sealed class GameApplication : MonoBehaviour
    {
        [SerializeField, Min(1)] private int _woodPrice = SoloGameSession.DEFAULT_WOOD_PRICE;

        public static GameApplication Instance { get; private set; }
        public SoloGameSession Session { get; private set; }
        public bool IsLoading { get; private set; }
        public bool PortMode { get; private set; }
        public string Error { get; private set; }
        private void Awake()
        {
            if (Instance != null) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        private void Start() { if (Instance == this) OpenMenu(); }
        private void OnDestroy() { if (Instance == this) Instance = null; }
        public bool OpenMenu() => Navigate(GameScenes.MENU, null);
        public bool NewGame()
        {
            if (IsLoading) return false;
            Session = new SoloGameSession(_woodPrice);
            PortMode = true;
            return Navigate(GameScenes.SEA, null);
        }
        public bool ContinueGame() => Session != null && Navigate(GameScenes.SEA, () => PortMode = !Session.AtSea);
        public bool Depart()
        {
            if (Session == null || Session.AtSea) return false;
            Session.Depart();
            PortMode = false;
            var hub = UnityEngine.Object.FindAnyObjectByType<SecondCatch.UI.SeaPortHub>();
            if (hub != null) hub.ExitPort();
            return true;
        }
        public bool ReturnToPort()
        {
            if (Session == null || PortMode) return false;
            Session.Dock();
            PortMode = true;
            var hub = UnityEngine.Object.FindAnyObjectByType<SecondCatch.UI.SeaPortHub>();
            if (hub != null) hub.EnterPort();
            return true;
        }
        private bool Navigate(string scene, Action commit)
        {
            if (IsLoading) return false;
            if (!UnityEngine.Application.CanStreamedLevelBeLoaded(GameScenes.Path(scene)))
            {
                Error = "Scene unavailable: " + scene;
                Debug.LogError(Error); return false;
            }
            IsLoading = true; Error = null;
            StartCoroutine(Load(scene, commit)); return true;
        }
        private IEnumerator Load(string scene, Action commit)
        {
            AsyncOperation operation = null;
            try { operation = SceneManager.LoadSceneAsync(GameScenes.Path(scene), LoadSceneMode.Single); }
            catch (Exception exception) { Error = exception.Message; Debug.LogException(exception); }
            if (operation == null) { IsLoading = false; yield break; }
            yield return operation;
            // Модель меняется только после успешной загрузки; сцены читают её после IsLoading=false.
            commit?.Invoke();
            IsLoading = false;
        }
        private void OnGUI()
        {
            if (IsLoading) GUI.Label(new Rect(20, 10, 600, 30), "Loading...");
            if (Error == null) return;
            GUI.Label(new Rect(20, 40, 900, 30), Error);
            if (GUI.Button(new Rect(20, 80, 200, 35), "Retry menu")) OpenMenu();
        }
    }
}
