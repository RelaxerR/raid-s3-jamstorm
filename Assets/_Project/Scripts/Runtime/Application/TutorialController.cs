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
        private static string SailText => $"Парус и рифы\nКнопка ↕ внизу экрана меняет положение паруса.\nУ станции паруса (E): {StationBindings.GetLabel(StationAction.RaiseSail)} — поднять, {StationBindings.GetLabel(StationAction.LowerSail)} — опустить, или колесо мыши.\nПКМ + мышь — обзор камеры.\nВетер толкает лодку, волны дрейфуют к острову.\nПройдите буи А, Б, В между рифами. Пробоины чинятся древесиной на станции ремонта.";
        private const string SnakeText = "Узкий фарватер\nМежду рифами несколько путей. Держите ход и не задевайте камни.\nГибель вернёт на старт чекпоинта.";
        private const string SailorText = "Моряк на досках\nПодплывите к доскам и нажмите E.";
        private const string SailorDoneText = "Анна спасена и встала к парусу.\nКолесо вверх — поднять парус, вниз — опустить.";
        private static string FishingText => $"Промысел\nУ сети нажмите E. {StationBindings.GetLabel(StationAction.LowerNet)} опускает сеть, {StationBindings.GetLabel(StationAction.RaiseNet)} поднимает.\nПройдите через косяк с опущенной сетью.\nПоднимите сеть и выйдите со станции.\nЛКМ по рыбе на палубе — в бочку. В каждой бочке один вид.";
        private const string ReturnText = "Возвращение\nВернитесь в порт и пришвартуйтесь.";
        private const string DoneText = "Обучение пройдено!\nВ порту примите контракт мастера: контракты открывают найм экипажа и улучшения.";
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
        [SerializeField, Min(1f)] private float _buoyRadius = 3.6f;
        [SerializeField, Min(1f)] private float _sailorRadius = 6f;

        private Step _step;
        private int _buoy;
        private Pose _checkpoint;
        private GameObject _window;
        private Text _windowText;
        private Image _lessonIcon;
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

        private Transform _rescueArrow;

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
            GameApplication.Instance?.PlayTutorialMusic();
            _voyage.Destroyed += OnDeath;
            BuildWindows();
            _voyage.TryDepart();
            _checkpoint = BoatPose();
            var marker = _rowing[0].GetComponent<Renderer>().sharedMaterial;
            _rescueArrow = BuildRescueArrow(marker);
            UpdateMarkers();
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

            if (_rescueArrow.gameObject.activeSelf)
                _rescueArrow.localPosition = Vector3.up * (3f + 0.25f * Mathf.Sin(Time.time * 3f));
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
            if (_buoy < buoys.Length)
            {
                UpdateMarkers();
                return;
            }
            _buoy = 0;
            _step = next;
            _checkpoint = BoatPose();
            UpdateMarkers();
            Show(nextText, null);
        }

        private void RescueSailor()
        {
            _sailorSaved = _voyage.Session.GrantCrew(RescuedSailorId, SoloGameSession.SAIL_ID);
            if (_sailorSaved && _sailorVisual != null) _sailorVisual.SetActive(false);
            _checkpoint = BoatPose();
            _step = Step.Fishing;
            UpdateMarkers();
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
            && Vector3.ProjectOnPlane(_boat.transform.position - target.position, Vector3.up).sqrMagnitude <= radius * radius;

        private void UpdateMarkers()
        {
            var target = CurrentTarget;
            SetVisibleBuoy(_rowing, target);
            SetVisibleBuoy(_sail, target);
            SetVisibleBuoy(_snake, target);
            _rescueArrow.gameObject.SetActive(_step == Step.Sailor);
        }

        private static void SetVisibleBuoy(Transform[] group, Transform target)
        {
            foreach (var buoy in group) buoy.gameObject.SetActive(buoy == target);
        }

        private Transform BuildRescueArrow(Material material)
        {
            var arrow = new GameObject("RescueArrow").transform;
            arrow.SetParent(_sailor, false);
            arrow.localPosition = Vector3.up * 3f;
            // Four fins make the downward arrow readable from any approach.
            for (int i = 0; i < 4; i++)
            {
                Quaternion azimuth = Quaternion.Euler(0f, i * 90f, 0f);
                var fin = new GameObject("Fin").AddComponent<LineRenderer>();
                fin.transform.SetParent(arrow, false);
                fin.useWorldSpace = false;
                fin.sharedMaterial = material;
                fin.startWidth = fin.endWidth = 0.22f;
                fin.positionCount = 3;
                fin.SetPositions(new[] { Vector3.up * 2.2f, Vector3.zero, azimuth * new Vector3(0.8f, 0.9f, 0f) });
            }
            return arrow;
        }

        private void Show(string text, UnityAction close)
        {
            _window.SetActive(true);
            _windowText.text = text;
            _lessonIcon.sprite = UiSprites.Get(_step switch
            {
                Step.Sail => "tut_icon_wind",
                Step.Sailor => "tut_icon_crew",
                Step.Fishing => "tut_icon_cargo",
                Step.Done => "tut_icon_sell",
                _ => "tut_icon_port"
            });
            _lessonIcon.enabled = _lessonIcon.sprite != null;
            float height = Mathf.Ceil(_windowText.preferredHeight);
            var rect = (RectTransform)_window.transform;
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height + 188f);
            _windowClose = close;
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

            var window = UiFactory.CreatePanel(root, "TutorialWindow", Vector2.zero, new Vector2(890f, 320f),
                new Color(0.07f, 0.08f, 0.1f, 0.97f));
            _window = window.gameObject;
            var wr = window.rectTransform;
            _lessonIcon = new GameObject("LessonIcon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            _lessonIcon.transform.SetParent(wr, false);
            _lessonIcon.rectTransform.anchorMin = _lessonIcon.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _lessonIcon.rectTransform.anchoredPosition = new Vector2(0f, -46f);
            _lessonIcon.rectTransform.sizeDelta = new Vector2(62f, 62f);
            _lessonIcon.preserveAspect = true;
            _lessonIcon.raycastTarget = false;
            _windowText = UiFactory.CreateText(wr, "Text", "", 30, TextAnchor.MiddleCenter, UiSprites.PanelInk);
            _windowText.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiFactory.Stretch(_windowText.rectTransform);
            _windowText.rectTransform.offsetMin = new Vector2(45f, 88f);
            _windowText.rectTransform.offsetMax = new Vector2(-45f, -88f);
            var next = UiFactory.CreateButton(wr, "Next", "Далее", Vector2.zero, new Vector2(220f, 50f), HideWindow, 24);
            var nextRect = (RectTransform)next.transform;
            nextRect.anchorMin = nextRect.anchorMax = new Vector2(0.5f, 0f);
            nextRect.anchoredPosition = new Vector2(0f, 47f);
            _window.SetActive(false);

            var death = UiFactory.CreatePanel(root, "TutorialDeath", Vector2.zero, new Vector2(560f, 240f),
                new Color(0.12f, 0.07f, 0.06f, 0.97f));
            _death = death.gameObject;
            var dr = death.rectTransform;
            var deathText = UiFactory.CreateText(dr, "Text", DeathText, 24, TextAnchor.MiddleCenter, UiSprites.PanelInk);
            deathText.rectTransform.anchoredPosition = new Vector2(0f, 35f);
            deathText.rectTransform.sizeDelta = new Vector2(520f, 120f);
            UiFactory.CreateButton(dr, "Respawn", "Продолжить с чекпоинта", new Vector2(0f, -75f), new Vector2(360f, 50f),
                ConfirmRespawn, 22);
            _death.SetActive(false);
        }
    }
}
