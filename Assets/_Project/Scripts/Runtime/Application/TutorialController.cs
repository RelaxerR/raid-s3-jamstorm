using SecondCatch.Boat;
using SecondCatch.Input;
using SecondCatch.Solo;
using SecondCatch.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace SecondCatch.Application
{
    /// <summary>Обучение «за ручку»: чекпоинты А/Б/В, разовые тексты с паузой, спасение моряка, респавн на чекпоинте.</summary>
    public sealed class TutorialController : MonoBehaviour
    {
        public enum Step { Rowing, Sail, Snake, Sailor, Fishing, Return, Done }

        private const string IntroText = "Обучение · Вёсла\nW/S — гребля, A/D — поворот.\nПройдите буи А, Б, В.";
        private const string SailText = "Парус и рифы\nКнопка ↕ внизу экрана меняет положение паруса.\nУ станции паруса (E): W/S или колесо мыши.\nПКМ + мышь — обзор камеры.\nВетер толкает лодку, волны дрейфуют к острову.\nПройдите буи А, Б, В между рифами. Пробоины чинятся древесиной на станции ремонта.";
        private const string SnakeText = "Узкий фарватер\nМежду рифами несколько путей. Держите ход и не задевайте камни.\nГибель вернёт на старт чекпоинта.";
        private const string SailorText = "Моряк на досках\nПодплывите к доскам и нажмите E.";
        private const string SailorDoneText = "Анна спасена и встала к парусу.\nКолесо вверх — поднять парус, вниз — опустить.";
        private const string FishingText = "Промысел\nУ сети нажмите E. W опускает сеть, S поднимает.\nПройдите через косяк с опущенной сетью.\nПоднимите сеть и выйдите со станции.\nЛКМ по рыбе на палубе — в бочку. В каждой бочке один вид.";
        private const string ReturnText = "Возвращение\nВернитесь в порт и пришвартуйтесь.";
        private const string DoneText = "Обучение пройдено!\nВ порту примите контракт мастера: контракты открывают найм экипажа и улучшения.\nКнопка «Обучение» в меню погаснет.";
        private const string DeathText = "Лодка погибла на рифах.\nРеспавн на старте чекпоинта.";
        private const string RescuedSailorId = "crew.anna";

        [SerializeField] private HomeShallowsController _voyage;
        [SerializeField] private BoatController _boat;
        [SerializeField] private Transform[] _rowing = new Transform[3];
        [SerializeField] private Transform[] _sail = new Transform[3];
        [SerializeField] private Transform[] _snake = new Transform[3];
        [SerializeField] private Transform _sailor;
        [SerializeField] private GameObject _sailorVisual;
        [SerializeField] private Transform _fishing;
        [SerializeField, Min(1f)] private float _buoyRadius = 7f;
        [SerializeField, Min(1f)] private float _sailorRadius = 6f;

        private Step _step;
        private int _buoy;
        private Pose _checkpoint;
        private GameObject _window;
        private Text _windowText;
        private UnityAction _windowClose;
        private GameObject _death;
        private bool _sailorSaved;

        public Step CurrentStep => _step;
        public int CurrentBuoy => _buoy;
        public bool SailorSaved => _sailorSaved;
        internal bool IsModalOpen => (_window != null && _window.activeSelf) || (_death != null && _death.activeSelf);

        public Transform CurrentTarget => _step switch
        {
            Step.Rowing => Target(_rowing),
            Step.Sail => Target(_sail),
            Step.Snake => Target(_snake),
            Step.Sailor => _sailor,
            Step.Fishing => _fishing,
            _ => null,
        };

        private Transform Target(Transform[] buoys) => buoys != null && _buoy < buoys.Length ? buoys[_buoy] : null;

        private void Start()
        {
            if (_voyage == null || _boat == null)
            {
                Debug.LogError($"Обучение: не задана ссылка {(_voyage == null ? nameof(_voyage) : nameof(_boat))}.", this);
                enabled = false;
                return;
            }
            // В обучении гибель ведёт на чекпоинт, а не в порт: штатное окно итога не нужно.
            var summary = UnityEngine.Object.FindFirstObjectByType<DeathSummaryView>();
            if (summary != null) Destroy(summary);
            _voyage.Destroyed += OnDeath;
            BuildWindows();
            _voyage.TryDepart();
            _checkpoint = BoatPose();
            Show(IntroText, null);
        }

        private void OnDestroy()
        {
            if (_voyage != null) _voyage.Destroyed -= OnDeath;
            Time.timeScale = 1f;
        }

        private void Update()
        {
            if (_voyage == null || _boat == null || _step == Step.Done) return;
            var app = GameApplication.Instance;
            if (app == null || app.IsLoading) return;
            if (IsModalOpen || PauseMenu.IsPaused) return;
            if (_voyage.IsDestroyed) return;
            var session = _voyage.Session;
            if (session == null) return;

            HighlightTarget();
            switch (_step)
            {
                case Step.Rowing:
                    AdvanceBuoy(_rowing, Step.Sail, SailText);
                    break;
                case Step.Sail:
                    AdvanceBuoy(_sail, Step.Snake, SnakeText);
                    break;
                case Step.Snake:
                    AdvanceBuoy(_snake, Step.Sailor, SailorText);
                    break;
                case Step.Sailor:
                    if (Near(_sailor, _sailorRadius) && GameplayInput.InteractPressed) RescueSailor();
                    break;
                case Step.Fishing:
                    if (session.Cargo.Count > 0)
                    {
                        _checkpoint = BoatPose();
                        _step = Step.Return;
                        Show(ReturnText, null);
                    }
                    break;
                case Step.Return:
                    if (session.InPort)
                    {
                        _step = Step.Done;
                        Show(DoneText, () => GameApplication.Instance?.EndTutorial());
                    }
                    break;
            }
        }

        private void AdvanceBuoy(Transform[] buoys, Step next, string nextText)
        {
            if (buoys == null || _buoy >= buoys.Length || buoys[_buoy] == null) return;
            if (!Near(buoys[_buoy], _buoyRadius)) return;
            _buoy++;
            if (_buoy < buoys.Length) return;
            _buoy = 0;
            _step = next;
            _checkpoint = BoatPose();
            Show(nextText, null);
        }

        private void RescueSailor()
        {
            _sailorSaved = _voyage.Session.GrantCrew(RescuedSailorId, SoloGameSession.SAIL_ID);
            if (_sailorSaved && _sailorVisual != null) _sailorVisual.SetActive(false);
            _checkpoint = BoatPose();
            _step = Step.Fishing;
            Show(SailorDoneText + "\n\n" + FishingText, null);
        }

        private void OnDeath()
        {
            if (_step == Step.Done || _death == null) return;
            _death.SetActive(true);
            Time.timeScale = 0f;
        }

        private void ConfirmRespawn()
        {
            _voyage.ResumeAtCheckpoint(_checkpoint.position, _checkpoint.rotation);
            if (_sailorSaved) _voyage.Session.GrantCrew(RescuedSailorId, SoloGameSession.SAIL_ID);
            _death.SetActive(false);
            Time.timeScale = 1f;
        }

        private Pose BoatPose() => new Pose(_boat.transform.position, _boat.transform.rotation);

        private bool Near(Transform target, float radius) => target != null
            && Vector3.Distance(_boat.transform.position, target.position) <= radius;

        // Подсветка маршрута (ГД 2026-12-08): текущий буй пульсирует, сохраняя базовый масштаб.
        private Transform _highlighted;
        private Vector3 _highlightBaseScale = Vector3.one;
        private void HighlightTarget()
        {
            var target = CurrentTarget;
            if (_highlighted != null && _highlighted != target) _highlighted.localScale = _highlightBaseScale;
            if (target != _highlighted)
            {
                _highlighted = target;
                if (target != null) _highlightBaseScale = target.localScale;
            }
            if (target == null) return;
            float pulse = 1f + 0.22f * Mathf.Sin(Time.unscaledTime * 5f);
            target.localScale = _highlightBaseScale * pulse;
        }

        private void Show(string text, UnityAction close)
        {
            _windowText.text = text;
            _windowClose = close;
            _window.SetActive(true);
            Time.timeScale = 0f;
        }

        private void HideWindow()
        {
            _window.SetActive(false);
            Time.timeScale = 1f;
            UnityAction close = _windowClose;
            _windowClose = null;
            close?.Invoke();
        }

        private void BuildWindows()
        {
            var canvas = UiFactory.CreateCanvas("TutorialCanvas", 400);
            canvas.transform.SetParent(transform, false);
            var root = (RectTransform)canvas.transform;
            UiFactory.Stretch(root);

            var window = UiFactory.CreatePanel(root, "TutorialWindow", Vector2.zero, new Vector2(640f, 320f),
                new Color(0.07f, 0.08f, 0.1f, 0.97f));
            _window = window.gameObject;
            var wr = window.rectTransform;
            _windowText = UiFactory.CreateText(wr, "Text", "", 24, TextAnchor.MiddleCenter, Color.white);
            _windowText.rectTransform.anchoredPosition = new Vector2(0f, 30f);
            _windowText.rectTransform.sizeDelta = new Vector2(600f, 220f);
            UiFactory.CreateButton(wr, "Next", "Далее", new Vector2(0f, -120f), new Vector2(220f, 50f), HideWindow, 24);
            _window.SetActive(false);

            var death = UiFactory.CreatePanel(root, "TutorialDeath", Vector2.zero, new Vector2(560f, 240f),
                new Color(0.12f, 0.07f, 0.06f, 0.97f));
            _death = death.gameObject;
            var dr = death.rectTransform;
            var deathText = UiFactory.CreateText(dr, "Text", DeathText, 24, TextAnchor.MiddleCenter, Color.white);
            deathText.rectTransform.anchoredPosition = new Vector2(0f, 35f);
            deathText.rectTransform.sizeDelta = new Vector2(520f, 120f);
            UiFactory.CreateButton(dr, "Respawn", "Продолжить с чекпоинта", new Vector2(0f, -75f), new Vector2(360f, 50f),
                ConfirmRespawn, 22);
            _death.SetActive(false);
        }
    }
}
