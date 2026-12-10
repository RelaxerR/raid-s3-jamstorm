using System;
using System.Collections;
using SecondCatch.Solo;
using SecondCatch.UI;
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
        public bool CanPause => !IsLoading && _voyage != null;
        public bool CanReturnToPortFromPause => !IsTutorial && _voyage != null && _voyage.Voyaging;
        private HomeShallowsController _voyage;
        private SoloGameSession _campaignBeforeTutorial;
        private bool IsTutorial { get; set; }
        public string Error { get; private set; }
        private void Awake()
        {
            if (Instance != null) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            SecondCatch.UI.GameSettings.Load();
        }
        private void Start() { if (Instance == this) StartCoroutine(BootFlow()); }
        private void Update()
        {
            if (!IsLoading && !IsTutorial && Session?.RefreshPortCrew() == true)
                SavePortState();
        }

        private IEnumerator BootFlow()
        {
            // Видео-логотип команды при включении билда (ГД 2026-12-09, #103).
            yield return PromoVideos.Play("LogoNEW");
            OpenMenu();
        }
        private void OnDestroy() { if (Instance == this) Instance = null; }
        public bool OpenMenu() => Navigate(GameScenes.MENU, () =>
        {
            if (IsTutorial) RestoreCampaign();
            else SaveSystem.Save(Session);
        });

        public bool NewGame()
        {
            if (IsLoading) return false;
            StartCoroutine(VideoThen("InNewGame", () => Navigate(GameScenes.SEA, () =>
            {
                SaveSystem.Delete();
                Session = new SoloGameSession(_woodPrice);
            })));
            return true;
        }

        public bool ContinueGame() => Session != null && Navigate(GameScenes.SEA, null);
        public bool ContinueAny() => Session != null ? ContinueGame() : ContinueSaved();
        public bool ContinueSaved()
        {
            if (IsLoading) return false;
            var save = SaveSystem.Load();
            if (save == null) return false;
            return Navigate(GameScenes.SEA, () =>
            {
                Session = new SoloGameSession(_woodPrice);
                Session.ApplySave(save);
                // Persist the one-time v2 grace period before another restart can reset its start.
                if (save.saveVersion == 2 && save.portCrew?.Length > 0) SaveSystem.Save(Session);
            });
        }

        public bool StartTutorial()
        {
            if (IsTutorial || IsLoading) return false;
            StartCoroutine(VideoThen("InTutorialStart", () => Navigate(GameScenes.TUTORIAL, () =>
            {
                _campaignBeforeTutorial = Session;
                Session = new SoloGameSession(_woodPrice);
                IsTutorial = true;
            })));
            return true;
        }

        // Перезапуск обучения из паузы (ГД 2026-12-08): свежая сессия обучения, кампания сохраняется.
        public bool RestartTutorial()
        {
            if (!IsTutorial) return StartTutorial();
            var campaign = _campaignBeforeTutorial;
            return Navigate(GameScenes.TUTORIAL, () =>
            {
                _campaignBeforeTutorial = campaign;
                Session = new SoloGameSession(_woodPrice);
                IsTutorial = true;
            });
        }

        public void EndTutorial()
        {
            if (!IsTutorial || IsLoading) return;
            StartCoroutine(VideoThen("InTutorialEnd", () => Navigate(GameScenes.MENU, () =>
            {
                SaveSystem.TutorialDone = true;
                RestoreCampaign();
            })));
        }

        // Заставка перед переходом; IsLoading блокирует повторные клики и навигацию во время ролика.
        private IEnumerator VideoThen(string clipName, Func<bool> action)
        {
            IsLoading = true;
            yield return PromoVideos.Play(clipName);
            IsLoading = false;
            action();
        }

        private void RestoreCampaign()
        {
            Session = _campaignBeforeTutorial;
            _campaignBeforeTutorial = null;
            IsTutorial = false;
        }

        public bool ReturnToPortFromPause() => CanReturnToPortFromPause && Navigate(GameScenes.SEA, () =>
        {
            Session.AbandonVoyageCargo();
            Session.Dock();
            SaveSystem.Save(Session);
        });

        internal void BindVoyage(HomeShallowsController voyage) => _voyage = voyage;
        public bool Depart() => !IsLoading && _voyage != null && _voyage.TryDepart();
        // Сохранение при входе в порт (#27): прогресс переживает закрытие Player между рейсами.
        public bool ReturnToPort()
        {
            if (IsLoading || _voyage == null || !_voyage.TryDock()) return false;
            SavePortState();
            return true;
        }

        internal void SavePortState()
        {
            if (!IsTutorial && Session?.InPort == true) SaveSystem.Save(Session);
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
            // Музыка меню плавно замолкает при выходе в игру/обучение (ГД 2026-12-09).
            if (SceneManager.GetActiveScene().name == GameScenes.MENU) MenuAudio.StopAfterFade(0.5f);
            StartCoroutine(Load(scene, commit)); return true;
        }
        private IEnumerator Load(string scene, Action commit)
        {
            AsyncOperation operation = null;
            try { operation = SceneManager.LoadSceneAsync(GameScenes.Path(scene), LoadSceneMode.Single); }
            catch (Exception exception) { Error = exception.Message; Debug.LogException(exception); }
            if (operation == null) { IsLoading = false; yield break; }
            PauseMenu.Close();
            _voyage = null;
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
