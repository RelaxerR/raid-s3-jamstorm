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

        [SerializeField] private UnityEngine.Audio.AudioMixerGroup _musicGroup;
        [SerializeField] private AudioClip _tutorialSting;
        [SerializeField] private AudioClip _upgradeSting;
        [SerializeField] private AudioClip _gameOverSting;
        [SerializeField] private AudioClip _victorySting;
        private AudioSource _musicCue;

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
        public SaveStatus LastContinueStatus { get; private set; }
        private void Awake()
        {
            if (Instance != null) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            _musicCue = gameObject.AddComponent<AudioSource>();
            _musicCue.playOnAwake = false;
            _musicCue.volume = 0.45f;
            _musicCue.outputAudioMixerGroup = _musicGroup;
            SecondCatch.UI.GameSettings.Load();
            DisplaySettings.Load();
        }
        internal void PlayTutorialMusic() => PlayCue(_tutorialSting);
        internal void PlayUpgradeMusic() => PlayCue(_upgradeSting);
        internal void PlayGameOverMusic() => PlayCue(_gameOverSting);
        internal void PlayVictoryMusic() => PlayCue(_victorySting);

        private void PlayCue(AudioClip clip)
        {
            if (clip == null) return;
            _musicCue.clip = clip;
            _musicCue.Play();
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
            StartCoroutine(VideoThen("InNewGame", () =>
            {
                if (!UnityEngine.Application.CanStreamedLevelBeLoaded(GameScenes.Path(GameScenes.SEA)))
                    return Navigate(GameScenes.SEA, null);
                if (!SaveSystem.PrepareNewGame())
                {
                    Error = "Не удалось подготовить сохранение. Проверьте доступ к файлу и повторите.";
                    return false;
                }
                return Navigate(GameScenes.SEA, () => Session = new SoloGameSession(_woodPrice));
            }));
            return true;
        }

        public bool ContinueGame() => Session != null && Navigate(GameScenes.SEA, null);
        public bool ContinueAny() => Session != null ? ContinueGame() : ContinueSaved();
        public bool ContinueSaved()
        {
            if (IsLoading) return false;
            LastContinueStatus = SaveSystem.TryLoad(out var save);
            if (LastContinueStatus != SaveStatus.Ready)
            {
                _continueError = true;
                _canRecover = LastContinueStatus == SaveStatus.Corrupt && SaveSystem.HasRecoveryCopy;
                Error = LastContinueStatus switch
                {
                    SaveStatus.Corrupt when _canRecover => "Сохранение повреждено. Восстановите предыдущую запись или начните новую игру. Исходный файл будет сохранён.",
                    SaveStatus.Corrupt => "Сохранение повреждено. Можно начать новую игру. Исходный файл будет сохранён.",
                    SaveStatus.Unsupported => "Эта версия сохранения не поддерживается. Откройте его в совместимой версии игры или начните новую игру. Исходный файл будет сохранён.",
                    SaveStatus.Unreadable => "Не удалось прочитать сохранение. Проверьте доступ к файлу и повторите.",
                    _ => "Сохранение не найдено."
                };
                return false;
            }
            return Navigate(GameScenes.SEA, () =>
            {
                Session = new SoloGameSession(_woodPrice);
                Session.ApplySave(save);
                // Persist the one-time v2 grace period before another restart can reset its start.
                if (save.saveVersion == 2 && save.portCrew?.Length > 0) SaveSystem.Save(Session);
            });
        }

        public bool RecoverSavedGame()
        {
            if (IsLoading) return false;
            if (!SaveSystem.TryRecover())
            {
                Error = "Не удалось восстановить предыдущую запись. Проверьте доступ к файлам и повторите.";
                _canRecover = SaveSystem.HasRecoveryCopy;
                return false;
            }
            return ContinueSaved();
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
            _continueError = _canRecover = false;
            if (!UnityEngine.Application.CanStreamedLevelBeLoaded(GameScenes.Path(scene)))
            {
                Error = "Scene unavailable: " + scene;
                Debug.LogError(Error); return false;
            }
            IsLoading = true; Error = null;
            _musicCue.Stop();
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
        private bool _canRecover;
        private bool _continueError;
        private void OnGUI()
        {
            if (IsLoading) GUI.Label(new Rect(20, 10, 600, 30), "Loading...");
            if (Error == null) return;
            GUI.Label(new Rect(20, 40, 900, 30), Error);
            if (_canRecover && GUI.Button(new Rect(20, 80, 320, 35), "Восстановить предыдущую запись"))
                RecoverSavedGame();
            else if (!_continueError && GUI.Button(new Rect(20, 80, 200, 35), "В меню"))
                OpenMenu();
        }
    }
}
