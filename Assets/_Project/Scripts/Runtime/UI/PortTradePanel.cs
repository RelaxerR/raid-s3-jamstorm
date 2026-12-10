using SecondCatch.Application;
using SecondCatch.Solo;
using UnityEngine;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    [DisallowMultipleComponent]
    public sealed class PortTradePanel : MonoBehaviour
    {
        [SerializeField] private HomePortController _port;
        [SerializeField] private GameObject _tradeBody;
        [SerializeField] private PortContractPanel _contract;
        [SerializeField] private PortCrewPanel _crew;
        [SerializeField] private Text _crewDescription;
        [SerializeField] private GameObject _crewPortrait;
        private RectTransform _crewBody;
        private Text _crewCoins;
        [SerializeField] private Text _cargo;
        [SerializeField] private Text _coins;
        [SerializeField] private Text _wood;
        [SerializeField] private Text _buyWoodLabel;
        [SerializeField] private Text _buyUpgradeLabel;
        [SerializeField] private Text _speedUpgrade;
        [SerializeField] private Button _open;
        [SerializeField] private Button _close;
        [SerializeField] private Button _sellFish;
        [SerializeField] private Button _sellAmber;
        [SerializeField] private Button _sellUnique;
        [SerializeField] private Button _sellAll;
        [SerializeField] private Button _buyUpgrade;
        [SerializeField] private Button _buyWood;
        [SerializeField] private Button _depart;
        [SerializeField] private Button _menu;

        private SoloGameSession _renderedSession;
        private long _renderedRevision = long.MinValue;
        public bool IsBodyOpen => _tradeBody != null && _tradeBody.activeSelf;
        public bool IsContractOpen => _contract != null && _contract.gameObject.activeSelf;
        public bool IsCrewOpen => _crewBody != null && _crewBody.gameObject.activeSelf;
        public bool IsAnyServiceOpen => IsBodyOpen || IsContractOpen || IsCrewOpen;
        private Button _buyBarrel;
        private Button _buyHarpoonLine;
        private Button _sellPredator;
        private Text _buyBarrelLabel;
        private Text _buyHarpoonLineLabel;
        private readonly System.Collections.Generic.List<(CrewMember member, Button button, Text label)> _crewRows = new();
        private RectTransform _crewContent;
        private const float CrewRowHeight = 80f;

        private void Awake()
        {
            _open.onClick.AddListener(Open);
            _close.onClick.AddListener(Close);
            _sellFish.onClick.AddListener(() => SellFish(FishCargo.AzureFish));
            _sellAmber.onClick.AddListener(() => SellFish(FishCargo.AmberFish));
            _sellUnique.onClick.AddListener(() => SellFish(SoloGameSession.UNIQUE_FISH_ID));
            _sellAll.onClick.AddListener(SellAll);
            _buyUpgrade.onClick.AddListener(BuyUpgrade);
            _buyWood.onClick.AddListener(BuyWood);
            _depart.onClick.AddListener(Depart);
            _menu.onClick.AddListener(OpenMenu);
            EnsureExtraPurchaseRow();
            UnifyWindow((RectTransform)_tradeBody.transform);
            EnsurePredatorSellRow();
            // Лавка не дублирует верфь (ГД 2026-12-08): убираем покупки улучшений, оставляем продажу рыбы и древесину.
            _buyUpgrade.gameObject.SetActive(false);
            _buyBarrel.gameObject.SetActive(false);
            _buyHarpoonLine.gameObject.SetActive(false);
            if (_speedUpgrade != null) _speedUpgrade.gameObject.SetActive(false);
            ArrangeShop();
            Close();
        }

        // Ряд покупок бочки и лески достраивается из шаблона BuyWood, чтобы не пересобирать префаб вручную.
        private void EnsureExtraPurchaseRow()
        {
            (_buyBarrel, _buyBarrelLabel) = ClonePurchaseButton("BuyBarrel", new Vector2(-118f, -167f), 232f);
            (_buyHarpoonLine, _buyHarpoonLineLabel) = ClonePurchaseButton("BuyHarpoonLine", new Vector2(118f, -167f), 224f);
            _buyBarrel.onClick.AddListener(() => { _port?.BuyBarrel(); Refresh(); });
            _buyHarpoonLine.onClick.AddListener(() => { _port?.BuyHarpoonLine(); Refresh(); });
        }

        // Продажа зубатки: отдельная кнопка в ряду продажи (ГД 2026-12-09).
        private void EnsurePredatorSellRow()
        {
            _sellPredator = Instantiate(_sellAmber, _sellAmber.transform.parent);
            _sellPredator.name = "SellPredator";
            _sellPredator.GetComponentInChildren<Text>(true).text = "Зубатка";
            foreach (Transform child in _sellPredator.transform)
            {
                if (!child.TryGetComponent<Image>(out var icon)) continue;
                icon.sprite = UiSprites.Get("icon_fish_predator");
                icon.color = Color.white;
                break;
            }
            _sellPredator.onClick = new Button.ButtonClickedEvent();
            _sellPredator.onClick.AddListener(() => SellFish(FishCargo.PredatorFish));

        }

        internal static void SetBox(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        internal static void SetLabel(Text label, int fontSize)
        {
            label.font = UiFactory.DefaultFont;
            label.fontSize = fontSize;
            label.resizeTextForBestFit = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
        }

        internal static void PlaceButton(Button button, float x, float y, float width, float height, int fontSize)
        {
            SetBox((RectTransform)button.transform, x, y, width, height);
            var label = button.GetComponentInChildren<Text>(true);
            SetBox(label.rectTransform, 0f, 0f, width - 20f, height - 4f);
            SetLabel(label, fontSize);
        }

        private void ArrangeShop()
        {
            var body = _tradeBody.transform;
            SetBox((RectTransform)body.Find("TradeTitle"), 0f, 264f, 660f, 52f);
            SetLabel(_cargo, 24);
            SetBox(_cargo.rectTransform, 20f, 150f, 610f, 152f);
            SetBox((RectTransform)body.Find("CargoIcon"), -315f, 150f, 36f, 36f);
            SetLabel(_coins, 25);
            SetBox(_coins.rectTransform, -218f, 32f, 208f, 60f);
            _coins.alignment = TextAnchor.MiddleCenter;
            SetBox((RectTransform)_coins.transform.Find("CoinIcon"), -105f, 0f, 28f, 28f);
            SetLabel(_wood, 23);
            SetBox(_wood.rectTransform, 118f, 32f, 434f, 72f);
            _wood.alignment = TextAnchor.MiddleCenter;
            SetBox((RectTransform)_wood.transform.Find("WoodIcon"), -220f, 0f, 28f, 28f);

            var buttons = new[] { _sellFish, _sellAmber, _sellPredator, _sellUnique, _sellAll };
            for (int i = 0; i < buttons.Length; i++)
            {
                var button = buttons[i];
                PlaceButton(button, (i - 2) * 143f, -65f, 139f, 80f, 21);
                var label = button.GetComponentInChildren<Text>(true);
                SetBox(label.rectTransform, 0f, -18f, 135f, 34f);
                foreach (Transform child in button.transform)
                    if (child.TryGetComponent<Image>(out var icon))
                        SetBox(icon.rectTransform, 0f, 16f, 32f, 32f);
            }
            PlaceButton(_buyWood, 0f, -157f, 410f, 54f, 26);
            PlaceButton(_crew.GetComponent<Button>(), 156f, -221f, 300f, 44f, 20);
            SetBox(_crewDescription.rectTransform, -155f, -221f, 300f, 66f);
            SetLabel(_crewDescription, 19);
            PlaceButton(_close, 0f, -286f, 285f, 52f, 26);
            _close.GetComponentInChildren<Text>(true).text = "Закрыть";
            SetBox((RectTransform)_close.transform.Find("CloseIcon"), -100f, 0f, 35f, 35f);
        }

        private (Button button, Text label) ClonePurchaseButton(string name, Vector2 position, float width)
        {
            var copy = Instantiate(_buyWood.gameObject, _buyWood.transform.parent);
            copy.name = name;
            var rect = (RectTransform)copy.transform;
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
            var button = copy.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            return (button, copy.GetComponentInChildren<Text>(true));
        }

        private void OnEnable() => Refresh();
        private void LateUpdate() => Refresh();

        public void Open()
        {
            if (_port == null || _port.Session == null) return;
            _contract.gameObject.SetActive(false);
            if (_crewBody != null) _crewBody.gameObject.SetActive(false);
            _tradeBody.SetActive(true);
            _open.gameObject.SetActive(false);
            Refresh();
        }

        public void Close()
        {
            _departArmed = false;
            var departLabel = _depart != null ? _depart.GetComponentInChildren<Text>() : null;
            if (departLabel != null) departLabel.text = "В рейс";
            _tradeBody.SetActive(false);
            if (_crewBody != null) _crewBody.gameObject.SetActive(false);
            _contract.gameObject.SetActive(!_hubMode);
            _open.gameObject.SetActive(!_hubMode);
        }

        private bool _hubMode;

        /// <summary>Режим 3D-хаба: навигацию задают здания острова, 2D-кнопки скрыты, тело лавки центрируется.</summary>
        public void SetHubMode(bool hub)
        {
            if (hub && _crewBody == null)
            {
                _contract.AddCloseButton(_close, Close);
                CreateCrewBody();
            }
            if (hub != _hubMode) SetCrewLayout(hub);
            _hubMode = hub;
            _open.gameObject.SetActive(!hub);
            // Отплытие только кликом по подписи «В рейс» у пирса (ГД 2026-12-09); кнопка в панели скрыта.
            _depart.gameObject.SetActive(false);
            _menu.gameObject.SetActive(!hub);
            if (hub)
            {
                _contract.gameObject.SetActive(false);
                var body = (RectTransform)_tradeBody.transform;
                body.anchoredPosition = new Vector2(0f, 10f);
            }
        }

        private void CreateCrewBody()
        {
            var panel = new GameObject("CrewBody", typeof(RectTransform), typeof(Image));
            panel.layer = gameObject.layer;
            panel.SetActive(false);
            _crewBody = (RectTransform)panel.transform;
            _crewBody.SetParent(transform, false);
            _crewBody.sizeDelta = new Vector2(780f, 680f);
            var background = panel.GetComponent<Image>();
            UiSprites.Apply(background, "panel_bg");
            background.type = Image.Type.Sliced;
            background.color = Color.white;
            UnifyWindow(_crewBody);
            var close = Instantiate(_close, _crewBody);
            close.name = "CloseCrew";
            close.GetComponentInChildren<Text>(true).text = "Закрыть";
            PlaceButton(close, 0f, -286f, 285f, 52f, 26);
            close.onClick = new Button.ButtonClickedEvent();
            close.onClick.AddListener(Close);
            _crewCoins = Instantiate(_coins, _crewBody);
            SetBox(_crewCoins.rectTransform, 0f, 263f, 240f, 54f);

            // Скролл списка найма (ГД 2026-12-08): строки не перекрывают кнопку закрытия.
            var scrollGo = new GameObject("CrewScroll", typeof(RectTransform), typeof(ScrollRect), typeof(Image));
            scrollGo.layer = gameObject.layer;
            var scrollRect = (RectTransform)scrollGo.transform;
            scrollRect.SetParent(_crewBody, false);
            scrollRect.anchoredPosition = new Vector2(0f, -60f);
            scrollRect.sizeDelta = new Vector2(690f, 370f);
            scrollGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.01f);
            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(Mask));
            viewport.layer = gameObject.layer;
            var vr = (RectTransform)viewport.transform;
            vr.SetParent(scrollRect, false);
            vr.anchorMin = Vector2.zero; vr.anchorMax = Vector2.one; vr.offsetMin = Vector2.zero; vr.offsetMax = Vector2.zero;
            viewport.GetComponent<Image>().color = Color.white;
            viewport.GetComponent<Mask>().showMaskGraphic = false;
            var content = new GameObject("Content", typeof(RectTransform));
            content.layer = gameObject.layer;
            _crewContent = (RectTransform)content.transform;
            _crewContent.SetParent(vr, false);
            _crewContent.anchorMin = new Vector2(0.5f, 1f); _crewContent.anchorMax = new Vector2(0.5f, 1f);
            _crewContent.pivot = new Vector2(0.5f, 1f);
            _crewContent.anchoredPosition = Vector2.zero;
            var scroll = scrollGo.GetComponent<ScrollRect>();
            scroll.content = _crewContent; scroll.viewport = vr;
            scroll.horizontal = false; scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;

            const float padding = 8f;
            const float spacing = 4f;
            float rowTop = padding;
            foreach (CrewMember member in CrewRoster.All)
            {
                if (member.Id == SoloGameSession.HELMSMAN_ID) continue;
                var row = CreateCrewRow(member, rowTop);
                _crewRows.Add((member, row.button, row.label));
                rowTop += CrewRowHeight + spacing;
            }
            _crewContent.sizeDelta = new Vector2(672f, rowTop - spacing + padding);
        }

        /// <summary>Единый размер и скин окон порта (ГД 2026-12-10): как верфь, 780×680, panel_bg;
        /// центр экрана и масштаб −33% (ГД: окна огромные, уменьшить на 30-35%).</summary>
        internal static void UnifyWindow(RectTransform body)
        {
            body.sizeDelta = new Vector2(780f, 680f);
            body.anchorMin = body.anchorMax = new Vector2(0.5f, 0.5f);
            body.anchoredPosition = Vector2.zero;
            body.localScale = new Vector3(0.67f, 0.67f, 1f);
            var image = body.GetComponent<Image>();
            if (image == null) return;
            UiSprites.Apply(image, "panel_bg");
            image.type = Image.Type.Sliced;
            image.color = Color.white;
        }

        private (Button button, Text label) CreateCrewRow(CrewMember member, float rowTop)
        {
            var go = new GameObject("Hire_" + member.Id, typeof(RectTransform), typeof(Image), typeof(Button));
            go.layer = gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(_crewContent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -rowTop);
            rect.sizeDelta = new Vector2(672f, CrewRowHeight);
            UiSprites.Apply(go.GetComponent<Image>(), "panel_button_normal");
            var button = go.GetComponent<Button>();
            var label = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.gameObject.layer = gameObject.layer;
            label.rectTransform.SetParent(rect, false);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(8f, 0f);
            label.rectTransform.offsetMax = new Vector2(-8f, 0f);
            label.font = UiFactory.DefaultFont;
            label.fontSize = 24;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.raycastTarget = false;
            string id = member.Id;
            button.onClick.AddListener(() => { _port?.SelectCrew(id); Refresh(); });
            return (button, label);
        }

        private void SetCrewLayout(bool hub)
        {
            var parent = hub ? _crewBody : (RectTransform)_tradeBody.transform;
            var action = (RectTransform)_crew.transform;
            action.SetParent(parent, false);
            PlaceButton(_crew.GetComponent<Button>(), hub ? 0f : 156f, hub ? 147f : -221f, hub ? 490f : 300f, 46f, hub ? 23 : 20);
            var description = _crewDescription.rectTransform;
            description.SetParent(parent, false);
            SetBox(description, hub ? 45f : -155f, hub ? 206f : -221f, hub ? 530f : 300f, 64f);
            SetLabel(_crewDescription, hub ? 24 : 19);
            if (hub) SetBox((RectTransform)_crewPortrait.transform, -305f, 0f, 64f, 64f);
            _crewPortrait.SetActive(hub);

            _crewBody.gameObject.SetActive(false);
        }

        public void ShowCrew()
        {
            if (!_hubMode || _port.Session?.InPort != true) return;
            Close();
            _crewCoins.text = _coins.text;
            _crewBody.gameObject.SetActive(true);
        }

        public void ShowContract() => _contract.gameObject.SetActive(true);

        private void SellFish(string fishId)
        {
            _port?.SellFish(fishId);
            Refresh();
        }

        private void SellAll()
        {
            _port?.Sell();
            Refresh();
        }

        private void BuyUpgrade()
        {
            _port?.BuyUpgrade();
            Refresh();
        }

        private void BuyWood()
        {
            _port?.BuyWood();
            Refresh();
        }

        private bool _departArmed;
        private void Depart()
        {
            var label = _depart.GetComponentInChildren<Text>();
            if (!_departArmed)
            {
                _departArmed = true;
                if (label != null) label.text = "Точно в рейс?";
                return;
            }
            _departArmed = false;
            if (label != null) label.text = "В рейс";
            _port?.Depart();
            Refresh();
        }

        private void OpenMenu()
        {
            _port?.OpenMenu();
            Refresh();
        }

        private static void SetAvailable(Button button, bool available)
        {
            button.interactable = available;
            // Белая подсветка делала текст нечитаемым (ГД 2026-12-09): доступность — тёплый тон, не белый.
            button.image.color = available ? new Color(0.55f, 0.4f, 0.22f, 1f) : new Color(0.3f, 0.26f, 0.2f, 0.7f);
        }

        private void Refresh()
        {
            var session = _port != null ? _port.Session : null;
            long revision = session?.Revision ?? -1;
            if (ReferenceEquals(session, _renderedSession) && revision == _renderedRevision) return;
            _renderedSession = session;
            _renderedRevision = revision;

            _contract.Refresh(_port);
            bool ready = session?.InPort == true;
            SetAvailable(_open, ready);
            SetAvailable(_depart, ready);
            SetAvailable(_menu, ready);
            SetAvailable(_sellAll, session?.CanSell == true);
            SetAvailable(_sellFish, session?.CanSellFish(FishCargo.AzureFish) == true);
            SetAvailable(_sellAmber, session?.CanSellFish(FishCargo.AmberFish) == true);
            SetAvailable(_sellUnique, session?.CanSellFish(SoloGameSession.UNIQUE_FISH_ID) == true);
            SetAvailable(_sellPredator, session?.CanSellFish(FishCargo.PredatorFish) == true);
            SetAvailable(_buyUpgrade, session?.CanBuySpeedUpgrade == true);
            SetAvailable(_buyWood, session?.CanBuyWood == true);
            SetAvailable(_buyBarrel, session?.CanBuyExtraBarrel == true);
            SetAvailable(_buyHarpoonLine, session?.CanBuyHarpoonLineUpgrade == true);
            if (!ready) return;

            string barrels = $"1: {FutureGameplayIndicators.DescribeBarrel(session.Cargo.First)}";
            if (session.Cargo.HasSecondBarrel) barrels += $"     2: {FutureGameplayIndicators.DescribeBarrel(session.Cargo.Second)}";
            if (session.Cargo.HasExtraBarrel) barrels += $"     3: {FutureGameplayIndicators.DescribeBarrel(session.Cargo.Extra)}";
            _cargo.text = $"Улов {session.Cargo.Count}/{session.Cargo.Capacity} · лазурная {SoloGameSession.AZURE_FISH_PRICE} · янтарная {SoloGameSession.AMBER_FISH_PRICE} · зубатка {SoloGameSession.PREDATOR_FISH_PRICE} монет\n"
                + barrels + "\n"
                + $"Багряная рыба {session.UniqueFishCount}/{session.UniqueFishCapacity} · {SoloGameSession.UNIQUE_FISH_PRICE} монет + плавник";
            _coins.text = $"Монеты: {session.Coins}";
            if (_crewCoins != null) _crewCoins.text = _coins.text;
            _wood.text = $"Древесина: {session.Wood} · Плавники: {session.CrimsonFins} · Чешуя: {session.Scales}";
            _buyWoodLabel.text = $"Купить древесину · {session.WoodPrice} монет";
            _speedUpgrade.text = $"Скорость {session.Boat.SpeedLevel}/{BoatState.MaxSpeedLevel} · тяга ×{session.Boat.SpeedMultiplier:0.00}";
            _buyUpgradeLabel.text = session.Boat.SpeedLevel < BoatState.MaxSpeedLevel
                ? $"Купить · {SoloGameSession.SpeedUpgradePrices[session.Boat.SpeedLevel]} монет"
                : "Куплено";
            _buyBarrelLabel.text = session.Cargo.HasExtraBarrel
                ? "Бочка куплена"
                : $"Купить бочку · {SoloGameSession.EXTRA_BARREL_PRICE} монет";
            _buyHarpoonLineLabel.text = session.LineLevel >= 3
                ? "Леска · максимум"
                : $"Леска: сопротивление {session.LineLevel}/3 · {SoloGameSession.LineUpgradePrices[session.LineLevel]} плавник";
            foreach (var row in _crewRows)
            {
                bool can = session.CanHireCrew(row.member.Id)
                    || session.CanAssignCrew(row.member.Id, row.member.StationId);
                row.button.interactable = can;
                row.button.image.color = can ? Color.white : new Color(0.65f, 0.65f, 0.65f, 1f);
                string status = !session.IsUnlocked(row.member)
                    ? $"Нужен контракт {row.member.UnlockContracts}"
                    : row.member.StationId == SoloGameSession.HARPOON_ID && !session.HarpoonOwned
                        ? "Нужен гарпун"
                        : !session.IsHired(row.member.Id)
                            ? $"нанять · {row.member.Price} монет"
                            : session.CrewAt(row.member.StationId) == row.member.Id
                                ? "в экипаже ✓" : "назначить";
                row.label.text = $"{row.member.Name} · {row.member.StationLabel} · {status}\n{row.member.Description}";
            }
        }
    }
}
