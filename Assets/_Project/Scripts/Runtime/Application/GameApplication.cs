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
        public bool PortMode => _voyage != null && !_voyage.Docking && Session?.InPort == true;
        private HomeShallowsController _voyage;
        public string Error { get; private set; }
        private void Awake()
        {
            if (Instance != null) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            SecondCatch.UI.GameSettings.Load();
        }
        private void Start() { if (Instance == this) OpenMenu(); }
        private void OnDestroy() { if (Instance == this) Instance = null; }
        public bool OpenMenu() => Navigate(GameScenes.MENU, null);
        public bool NewGame()
        {
            SaveSystem.Delete();
            return Navigate(GameScenes.SEA, () => Session = new SoloGameSession(_woodPrice));
        }
        public bool ContinueGame() => Session != null && Navigate(GameScenes.SEA, null);
        public bool ContinueAny() => Session != null ? ContinueGame() : ContinueSaved();
        public bool ContinueSaved()
        {
            var save = SaveSystem.Load();
            if (save == null) return false;
            Session = new SoloGameSession(_woodPrice);
            Session.ApplySave(save);
            return Navigate(GameScenes.SEA, null);
        }
        public bool StartTutorial()
        {
            if (Session != null) SaveSystem.Save(Session);
            return Navigate(GameScenes.TUTORIAL, () => Session = new SoloGameSession(_woodPrice));
        }

        /// <summary>Обучение пройдено: флаг гасит кнопку в меню, прогресс игрока берётся из сохранения.</summary>
        public void EndTutorial()
        {
            SaveSystem.TutorialDone = true;
            Session = null;
            OpenMenu();
        }
        public bool OpenMenuSaving() { SaveSystem.Save(Session); return OpenMenu(); }
        public bool ReturnToPortFromPause()
        {
            if (Session == null) return false;
            Session.AbandonVoyageCargo();
            Session.Dock();
            return Navigate(GameScenes.SEA, null);
        }
        internal void BindVoyage(HomeShallowsController voyage) => _voyage = voyage;
        public bool Depart() => !IsLoading && _voyage != null && _voyage.TryDepart();
        public bool ReturnToPort() => !IsLoading && _voyage != null && _voyage.TryDock();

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
            // Инициализируем сессию до Awake загружаемой сцены.
            commit?.Invoke();
            yield return operation;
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
