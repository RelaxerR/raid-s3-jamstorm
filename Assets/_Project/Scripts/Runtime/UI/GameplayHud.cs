using SecondCatch.Application;
using SecondCatch.Boat;
using SecondCatch.Fishing;
using SecondCatch.Input;
using SecondCatch.Player;
using SecondCatch.Stations;
using UnityEngine;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    /// <summary>Передаёт состояние контроллеров отдельным представлениям после движения лодки.</summary>
    [DefaultExecutionOrder(120)]
    [DisallowMultipleComponent]
    public sealed class GameplayHud : MonoBehaviour
    {
        [SerializeField] private BoatController _boat;
        [SerializeField] private HomeShallowsController _voyage;
        [SerializeField] private PlayerController _player;
        [SerializeField] private DeckCatch _deckCatch;
        [SerializeField] private HarpoonStation _harpoon;
        [SerializeField] private Image _crosshair;
        [SerializeField] private Transform _mapCenter;
        [SerializeField] private BoatStatusPanel _boatStatus;
        [SerializeField] private InteractionHintView _interactionHint;
        [SerializeField] private ControlModeView _controlMode;
        [SerializeField] private CompassView _compass;
        [SerializeField] private MinimapView _minimap;
        [SerializeField] private FutureGameplayIndicators _futureIndicators;
        [SerializeField] private BoatRepairView _repairView;
        [SerializeField] private UnityEngine.Camera _repairCamera;

        [SerializeField] private Sprite _cardBackground;
        [SerializeField] private Sprite _slot;
        [SerializeField] private Sprite _catchIcon;
        [SerializeField] private Sprite _normalButton;
        [SerializeField] private Sprite _hoverButton;
        [SerializeField] private Sprite _pressedButton;

        private GameObject _catchCard;
        private Text _catchDetails;
        private Text _keepLabel;
        private NetFillView _netFill;
        private StationActionBar _actionBar;
        private BarrelAutomation _barrelAutomation;
        private VoyageHudPanels _panels;
        // Список позиций косяков переиспользуется каждый кадр, чтобы не выделять память в LateUpdate.
        private readonly System.Collections.Generic.List<Vector3> _schoolPositions = new();

        private readonly System.Collections.Generic.List<bool> _contractSchools = new();

        /// <summary>Подключает prefab HUD к контроллерам другой сцены без поиска объектов.</summary>
        public void Bind(BoatController boat, PlayerController player, Transform mapCenter = null)
        {
            _boat = boat;
            _player = player;
            _mapCenter = mapCenter;
            Refresh();
        }

        private void Awake()
        {
            // HUD на 20% компактнее: 2400×1350 против 1920×1080 при ScaleWithScreenSize.
            var scaler = GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(2400f, 1350f);
                scaler.matchWidthOrHeight = 0.5f;
            }
            // Встроенный шрифт Unity поддерживает русский текст без внешних ассетов.
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            foreach (Text label in GetComponentsInChildren<Text>(true))
                label.font = font;
            UiSprites.Apply(_crosshair, "hud_harpoon_crosshair", 64f);
            if (_catchIcon == null) _catchIcon = UiSprites.Get("hud_cargo_fill_icon");
            if (_cardBackground == null) _cardBackground = UiSprites.Get("panel_bg");
            if (_slot == null) _slot = UiSprites.Get("panel_slot");
            Relayout();
            _panels = gameObject.AddComponent<VoyageHudPanels>();
            if (_minimap != null) _panels.Build((RectTransform)transform, (RectTransform)_minimap.transform);
            if (_harpoon != null)
            {
                CreateCatchCard(font);
                var widgetGo = new GameObject("HarpoonFightWidget", typeof(RectTransform));
                widgetGo.layer = gameObject.layer;
                widgetGo.transform.SetParent(transform, false);
                widgetGo.AddComponent<HarpoonFightWidget>().Build(_harpoon, font);
            }
            if (_voyage != null)
            {
                var deathGo = new GameObject("DeathSummaryView", typeof(RectTransform));
                deathGo.layer = gameObject.layer;
                deathGo.transform.SetParent(transform, false);
                deathGo.AddComponent<DeathSummaryView>().Build(_voyage, font);
            }
        }

        // Новые места панелей и отступы 20-50 px от краёв (ГД 2026-12-09).
        private void Relayout()
        {
            if (_minimap != null)
            {
                var map = (RectTransform)_minimap.transform;
                map.anchorMin = map.anchorMax = new Vector2(1f, 1f);
                map.pivot = new Vector2(1f, 1f);
                map.anchoredPosition = new Vector2(-50f, -50f);
            }
            if (_boatStatus != null)
            {
                var status = (RectTransform)_boatStatus.transform;
                status.anchorMin = status.anchorMax = new Vector2(0f, 1f);
                status.pivot = new Vector2(0f, 1f);
                status.anchoredPosition = new Vector2(50f, -102f);
                status.sizeDelta = new Vector2(340f, status.sizeDelta.y);
                _boatStatus.RelocateHP((RectTransform)transform);
            }
            if (_controlMode != null)
            {
                var mode = (RectTransform)_controlMode.transform;
                mode.anchorMin = mode.anchorMax = new Vector2(0f, 0f);
                mode.pivot = new Vector2(0f, 0f);
                mode.anchoredPosition = new Vector2(50f, 50f);
            }
            if (_interactionHint != null)
            {
                var hint = (RectTransform)_interactionHint.transform;
                hint.anchorMin = hint.anchorMax = new Vector2(1f, 0f);
                hint.pivot = new Vector2(1f, 0f);
                hint.anchoredPosition = new Vector2(-50f, 50f);
                hint.sizeDelta = new Vector2(460f, hint.sizeDelta.y);
            }
        }

        private void OnEnable()
        {
            if (_futureIndicators != null) _futureIndicators.HideAll();
            Refresh();
        }

        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            var session = _voyage != null ? _voyage.Session : null;
            if (_netFill == null && _boat != null)
            {
                var net = _voyage != null ? _voyage.Net : null;
                if (net != null)
                {
                    if (GetComponent<GraphicRaycaster>() == null) gameObject.AddComponent<GraphicRaycaster>();
                    Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    var go = new GameObject("NetFillView", typeof(RectTransform));
                    go.layer = gameObject.layer;
                    go.transform.SetParent(transform, false);
                    _netFill = go.AddComponent<NetFillView>();
                    _netFill.Build(net, font);
                    var netRect = (RectTransform)_netFill.transform;
                    netRect.anchorMin = netRect.anchorMax = new Vector2(0.5f, 0f);
                    netRect.pivot = new Vector2(0.5f, 0f);
                    netRect.anchoredPosition = new Vector2(0f, 88f);
                    netRect.sizeDelta = new Vector2(420f, netRect.sizeDelta.y);
                }
            }
            if (_netFill != null) _netFill.Render();
            if (_actionBar == null && _boat != null && _boat.Sail != null)
            {
                var net = _voyage != null ? _voyage.Net : null;
                if (net != null)
                {
                    if (GetComponent<GraphicRaycaster>() == null) gameObject.AddComponent<GraphicRaycaster>();
                    Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    var barrelGo = new GameObject("BarrelAutomation");
                    _barrelAutomation = barrelGo.AddComponent<BarrelAutomation>();
                    _barrelAutomation.Init(_voyage, _deckCatch);
                    var barGo = new GameObject("StationActionBar", typeof(RectTransform));
                    barGo.layer = gameObject.layer;
                    barGo.transform.SetParent(transform, false);
                    _actionBar = barGo.AddComponent<StationActionBar>();
                    _actionBar.Build(net, _boat.Sail, _barrelAutomation, font, _player);
                    var barRect = (RectTransform)_actionBar.transform;
                    barRect.anchorMin = barRect.anchorMax = new Vector2(0.5f, 0f);
                    barRect.pivot = new Vector2(0.5f, 0f);
                    barRect.anchoredPosition = new Vector2(0f, 170f);
                }
            }
            if (_futureIndicators != null && session != null)
            {
                _futureIndicators.SetCargo(session);
                _futureIndicators.SetWood(session.Wood, session.Scales);
                if (_player != null && _player.ActiveStation is HarpoonStation { Fighting: true } harpoon)
                    _futureIndicators.SetHarpoonLine(harpoon.Tension, harpoon.Length, harpoon.Progress, harpoon.LineLength);
                else
                    _futureIndicators.HideHarpoonLine();
            }
            if (_repairView != null) _repairView.Render(_voyage != null ? _voyage.Repair : null, _repairCamera);

            bool boatAvailable = _boat != null && _boat.isActiveAndEnabled;
            bool playerAvailable = boatAvailable && !_boat.IsRespawning && _player != null && _player.isActiveAndEnabled;
            if (_boatStatus != null) _boatStatus.Render(boatAvailable ? _boat : null);
            if (_controlMode != null) _controlMode.Render(playerAvailable ? _player.ControlMode : PlayerControlMode.Walking, playerAvailable);
            if (_interactionHint != null) _interactionHint.Render(playerAvailable ? _player : null, _deckCatch, _harpoon);
            if (_catchCard != null)
            {
                bool showCard = playerAvailable && _harpoon.CardOpen;
                if (showCard && !_catchCard.activeSelf)
                {
                    bool replace = _harpoon.WillReplace;
                    _catchDetails.text = "Багряная рыба\nВес 18 кг · Редкая"
                        + (replace ? "\nМесто занято.\nЗаменить тушу на палубе?" : "");
                    _keepLabel.text = replace ? "Заменить" : "Забрать";
                }
                _catchCard.SetActive(showCard);
            }
            if (_crosshair != null)
            {
                bool aiming = playerAvailable && _harpoon != null && _player.ActiveStation == _harpoon
                    && !_harpoon.Fighting && !_harpoon.TakingLine && !_harpoon.Secured && _harpoon.RecentLoss == null;
                if (aiming)
                {
                    // Прицел-пушка: всегда в центре экрана (ГД 2026-12-08).
                    _crosshair.rectTransform.position = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                    _crosshair.color = _harpoon.OnTarget ? new Color(0.5f, 1f, 0.5f) : Color.white;
                }
                _crosshair.enabled = aiming;
            }
            if (_compass != null)
            {
                var wind = boatAvailable ? _boat.Wind : null;
                Vector3 direction = Vector3.zero;
                if (wind != null && wind.Type != WindType.Calm) wind.TryGetHorizontalDirection(out direction);
                _compass.Render(boatAvailable ? _boat.HullDirection : Vector3.zero, direction);
            }
            if (_minimap != null)
                _minimap.Render(boatAvailable ? _boat.transform : null, _mapCenter != null ? _mapCenter.position : Vector3.zero);
            if (_minimap != null && _voyage != null && boatAvailable)
            {
                var schools = _voyage.Schools;
                var positions = _schoolPositions;
                positions.Clear();
                _contractSchools.Clear();
                var contract = session?.Contract;
                string targetFish = contract?.State == SecondCatch.Solo.FishContractState.Active ? contract.FishId : null;
                int nearest = -1;
                float best = float.MaxValue;
                FishSchool nearestSchool = null;
                for (int i = 0; i < schools.Count; i++)
                {
                    FishSchool school = schools[i];
                    if (school == null || !school.isActiveAndEnabled || _voyage.WasSchoolCollected(school.SchoolId))
                        continue;
                    Vector3 pos = school.transform.position;
                    positions.Add(pos);
                    _contractSchools.Add(targetFish != null && school.FishId == targetFish);
                    float distance = Vector3.ProjectOnPlane(pos - _boat.transform.position, Vector3.up).magnitude;
                    if (distance < best)
                    {
                        best = distance;
                        nearest = positions.Count - 1;
                        nearestSchool = school;
                    }
                }
                string label = nearestSchool != null
                    ? $"{SecondCatch.Solo.FishCargo.SpeciesName(nearestSchool.FishId)} · {best:0} м"
                    : null;
                _minimap.RenderSchools(positions, nearest, label, _contractSchools, UiSprites.FishIcon(targetFish));
            }
            if (_panels != null)
                _panels.Render(session, _voyage, boatAvailable ? _boat : null,
                    _voyage != null ? _voyage.Net : null, _deckCatch,
                    _minimap != null ? _minimap.NearestSchoolLabel : "");
        }

        private void CreateCatchCard(Font font)
        {
            gameObject.AddComponent<GraphicRaycaster>();
            _catchCard = new GameObject("HarpoonCatchCard", typeof(RectTransform), typeof(Image));
            _catchCard.layer = gameObject.layer;
            var panel = (RectTransform)_catchCard.transform;
            panel.SetParent(transform, false);
            panel.sizeDelta = new Vector2(600f, 268f);
            var background = _catchCard.GetComponent<Image>();
            background.sprite = _cardBackground;
            background.type = Image.Type.Sliced;
            background.pixelsPerUnitMultiplier = 5f;

            var slot = AddCatchImage(panel, "FishSlot", _slot, new Vector2(-211f, 28f), 116f);
            AddCatchImage(slot.rectTransform, "UniqueFishIcon", _catchIcon, Vector2.zero, 100f);

            _catchDetails = new GameObject("CatchDetails", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            _catchDetails.gameObject.layer = gameObject.layer;
            _catchDetails.rectTransform.SetParent(panel, false);
            _catchDetails.rectTransform.anchoredPosition = new Vector2(65f, 30f);
            _catchDetails.rectTransform.sizeDelta = new Vector2(416f, 180f);
            _catchDetails.font = font;
            _catchDetails.fontSize = 26;
            _catchDetails.alignment = TextAnchor.MiddleCenter;
            _catchDetails.raycastTarget = false;
            _catchDetails.color = new Color(0.11f, 0.07f, 0.04f);

            AddCatchButton(panel, font, "ReleaseFish", "Отпустить", -112f, false);
            _keepLabel = AddCatchButton(panel, font, "KeepFish", "Забрать", 112f, true);
            _catchCard.SetActive(false);
        }

        private Image AddCatchImage(RectTransform parent, string name, Sprite sprite, Vector2 position, float size)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.gameObject.layer = gameObject.layer;
            image.rectTransform.SetParent(parent, false);
            image.rectTransform.anchoredPosition = position;
            image.rectTransform.sizeDelta = new Vector2(size, size);
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        private Text AddCatchButton(RectTransform panel, Font font, string name, string caption, float x, bool keep)
        {
            GameObject control = DefaultControls.CreateButton(new DefaultControls.Resources());
            control.name = name;
            control.layer = gameObject.layer;
            var bounds = (RectTransform)control.transform;
            bounds.SetParent(panel, false);
            bounds.anchoredPosition = new Vector2(x, -94f);
            bounds.sizeDelta = new Vector2(196f, 44f);
            var button = control.GetComponent<Button>();
            button.image.sprite = _normalButton;
            button.transition = Selectable.Transition.SpriteSwap;
            button.spriteState = new SpriteState
            {
                highlightedSprite = _hoverButton,
                selectedSprite = _hoverButton,
                pressedSprite = _pressedButton
            };
            button.onClick.AddListener(() => _harpoon.ResolveCatch(keep));
            var label = control.GetComponentInChildren<Text>();
            label.gameObject.layer = gameObject.layer;
            label.font = font;
            label.color = Color.white;
            label.fontSize = 24;
            label.raycastTarget = false;
            label.text = caption;
            return label;
        }
    }
}
