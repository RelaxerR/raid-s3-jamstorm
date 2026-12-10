using SecondCatch.Application;
using SecondCatch.Solo;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    /// <summary>Верфь: тиры корабля (белый фон, имя под иконкой, цена в нижнем углу), статус-иконки ресурсов и улучшения с иконками.</summary>
    public sealed class ShipyardPanel : MonoBehaviour
    {
        private HomePortController _port;
        private GameObject _root;
        private Text _coinsText, _finsText, _scalesText;
        private Text _popup;
        private GameObject _popupRoot;
        private Button _speed, _hull, _barrel, _harpoon, _line;
        private Text _speedLabel, _hullLabel, _barrelLabel, _harpoonLabel, _lineLabel;
        private readonly Button[] _tierButtons = new Button[3];
        private readonly Text[] _tierPrices = new Text[3];
        private readonly Image[] _tierIcons = new Image[3];
        private SoloGameSession _renderedSession;
        private long _renderedRevision = long.MinValue;

        public bool IsOpen => _root != null && _root.activeSelf;

        public void Build(HomePortController port)
        {
            _port = port;
            var canvasRect = (RectTransform)transform;
            canvasRect.anchorMin = Vector2.zero; canvasRect.anchorMax = Vector2.one;
            canvasRect.offsetMin = Vector2.zero; canvasRect.offsetMax = Vector2.zero;

            _root = new GameObject("ShipyardBody", typeof(RectTransform), typeof(Image));
            _root.layer = gameObject.layer;
            var rootRect = (RectTransform)_root.transform;
            rootRect.SetParent(canvasRect, false);
            rootRect.anchorMin = rootRect.anchorMax = new Vector2(0.5f, 0.5f);
            // Единый размер окон порта и скин panel_bg (ГД 2026-12-10).
            rootRect.sizeDelta = new Vector2(780f, 680f);
            var rootImage = _root.GetComponent<Image>();
            UiSprites.Apply(rootImage, "panel_bg");
            rootImage.type = Image.Type.Sliced;
            rootImage.color = Color.white;
            PortTradePanel.UnifyWindow(rootRect);

            var title = CreateText(rootRect, "Title", new Vector2(0f, 309f), new Vector2(720f, 48f));
            title.text = "Верфь"; title.color = new Color(0.3f, 0.2f, 0.1f); title.fontStyle = FontStyle.Bold;

            // Тиры корабля: фон белый без прозрачности, имя под иконкой, цена в нижнем углу (ГД 2026-12-10).
            for (int i = 0; i < 3; i++)
            {
                int tier = i;
                var icon = new GameObject("Tier" + i, typeof(RectTransform), typeof(Image), typeof(Button));
                icon.layer = gameObject.layer;
                var rect = (RectTransform)icon.transform;
                rect.SetParent(rootRect, false);
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = new Vector2((i - 1) * 250f, 224f);
                rect.sizeDelta = new Vector2(230f, 98f);
                _tierIcons[i] = icon.GetComponent<Image>();
                UiSprites.Apply(_tierIcons[i], "boat_tier_" + (i + 1));
                _tierIcons[i].preserveAspect = true;
                _tierIcons[i].color = Color.white;
                _tierButtons[i] = icon.GetComponent<Button>();
                _tierButtons[i].onClick.AddListener(() => { _port?.BuyShipTier(); Refresh(); });
                var name = CreateText(rect, "Name", new Vector2(0f, -66f), new Vector2(220f, 28f));
                name.fontSize = 24; name.text = BoatState.TierNames[i]; name.color = new Color(0.16f, 0.12f, 0.08f); name.fontStyle = FontStyle.Bold;
                _tierPrices[i] = CreateText(rect, "Price", Vector2.zero, new Vector2(214f, 83f));
                _tierPrices[i].rectTransform.anchorMin = _tierPrices[i].rectTransform.anchorMax = new Vector2(0f, 0f);
                _tierPrices[i].rectTransform.pivot = new Vector2(0f, 0f);
                _tierPrices[i].rectTransform.anchoredPosition = new Vector2(8f, 6f);
                _tierPrices[i].fontSize = 20;
                _tierPrices[i].alignment = TextAnchor.LowerLeft;
                _tierPrices[i].color = new Color(0.3f, 0.2f, 0.1f);
                var hover = icon.AddComponent<ShipTierIcon>();
                hover.Init(this, tier);
            }

            // Статус-ресурсы: иконки с числами между тирами и улучшениями, по центру (ГД 2026-12-10).
            var statusRow = new GameObject("Status", typeof(RectTransform));
            statusRow.layer = gameObject.layer;
            var statusRect = (RectTransform)statusRow.transform;
            statusRect.SetParent(rootRect, false);
            statusRect.anchorMin = statusRect.anchorMax = new Vector2(0.5f, 0.5f);
            statusRect.anchoredPosition = new Vector2(0f, 124f);
            statusRect.sizeDelta = new Vector2(720f, 34f);
            _coinsText = ResourceGroup(statusRect, -240f, "icon_resource_coin");
            _finsText = ResourceGroup(statusRect, 0f, "icon_resource_fin");
            _scalesText = ResourceGroup(statusRect, 240f, "icon_resource_scales");

            // Подложка попапа — отдельный объект: на одном GameObject может быть только один Graphic.
            var popupGo = new GameObject("TierPopup", typeof(RectTransform), typeof(Image));
            popupGo.layer = gameObject.layer;
            var popupRect = (RectTransform)popupGo.transform;
            popupRect.SetParent(rootRect, false);
            popupRect.anchorMin = popupRect.anchorMax = new Vector2(0.5f, 0.5f);
            popupRect.anchoredPosition = new Vector2(0f, 64f);
            popupRect.sizeDelta = new Vector2(740f, 80f);
            var popupImage = popupGo.GetComponent<Image>();
            popupImage.color = new Color(0f, 0f, 0f, 0.78f);
            popupImage.raycastTarget = false;
            _popup = CreateText(popupRect, "Text", Vector2.zero, new Vector2(720f, 76f));
            _popup.fontSize = 22;
            _popup.color = Color.white;
            _popupRoot = popupGo;
            popupGo.SetActive(false);

            (_speed, _speedLabel) = CreateUpgradeRow(rootRect, "Speed", 0, "icon_upgrade_speed");
            (_hull, _hullLabel) = CreateUpgradeRow(rootRect, "Hull", 1, "icon_upgrade_hp");
            (_barrel, _barrelLabel) = CreateUpgradeRow(rootRect, "Barrel", 2, "icon_upgrade_cargo");
            (_harpoon, _harpoonLabel) = CreateUpgradeRow(rootRect, "Harpoon", 3, "icon_upgrade_cargo");
            (_line, _lineLabel) = CreateUpgradeRow(rootRect, "Line", 4, "icon_station_sail");
            _speed.onClick.AddListener(() => { _port?.BuyUpgrade(); Refresh(); });
            _hull.onClick.AddListener(() => { _port?.BuyHullUpgrade(); Refresh(); });
            _barrel.onClick.AddListener(() => { if (_port?.Session?.Cargo.HasSecondBarrel == true) _port?.BuyBarrel(); else _port?.BuySecondBarrel(); Refresh(); });
            _harpoon.onClick.AddListener(() => { _port?.BuyHarpoon(); Refresh(); });
            _line.onClick.AddListener(() => { _port?.BuyHarpoonLine(); Refresh(); });
            UiFactory.CreateButton(rootRect, "CloseShipyard", "Закрыть", new Vector2(0f, -312f), new Vector2(240f, 40f), Close, 30);
            _root.SetActive(false);
        }

        private Text ResourceGroup(RectTransform parent, float x, string sprite)
        {
            var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icon.layer = gameObject.layer;
            var iconRect = (RectTransform)icon.transform;
            iconRect.SetParent(parent, false);
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0.5f, 0.5f);
            iconRect.anchoredPosition = new Vector2(x - 80f, 0f);
            UiSprites.Apply(icon.GetComponent<Image>(), sprite, 32f);
            var value = CreateText(parent, "Value", new Vector2(x - 56f, 0f), new Vector2(150f, 36f));
            value.rectTransform.pivot = new Vector2(0f, 0.5f);
            value.alignment = TextAnchor.MiddleLeft;
            value.color = new Color(0.16f, 0.12f, 0.08f);
            return value;
        }

        public void Open()
        {
            if (_port == null || _port.Session == null) return;
            _root.SetActive(true); Refresh();
        }
        public void Close() { if (_root != null) _root.SetActive(false); }
        private void LateUpdate() { if (IsOpen) Refresh(); }

        internal void ShowTierPopup(int tier)
        {
            if (_popup == null) return;
            float speed = 1f + tier * 0.25f;
            int cap = tier * 50;
            string price = tier == 0 ? "Стартовое судно" : TierPrice(tier, " · ");
            int barrels = tier >= 1 ? 3 : 1;
            int harpoons = tier >= 1 ? 2 : 1;
            int unique = 1 + tier;
            string spirit = tier >= 2 ? " · охота на духа" : "";
            _popup.text = $"{BoatState.TierNames[tier]} · скорость ×{speed:0.00} · ёмкость +{cap}\n"
                + $"Бочки: {barrels} · гарпуны: {harpoons} · уникальная рыба: {unique}{spirit}\n{price}";
            _popup.gameObject.SetActive(true);
            if (_popupRoot != null) _popupRoot.SetActive(true);
        }
        internal void HideTierPopup()
        {
            if (_popupRoot != null) _popupRoot.SetActive(false);
        }

        private void Refresh()
        {
            var session = _port != null ? _port.Session : null;
            long revision = session?.Revision ?? -1;
            if (ReferenceEquals(session, _renderedSession) && revision == _renderedRevision) return;
            _renderedSession = session; _renderedRevision = revision;
            if (session == null) return;

            _coinsText.text = session.Coins.ToString();
            _finsText.text = session.CrimsonFins.ToString();
            _scalesText.text = session.Scales.ToString();
            for (int i = 0; i < 3; i++)
            {
                bool owned = session.Boat.ShipTier >= i;
                bool next = session.Boat.ShipTier + 1 == i;
                _tierButtons[i].interactable = next && session.CanBuyShipTier;
                _tierIcons[i].color = Color.white;
                _tierPrices[i].text = i == 0 ? "Есть" : owned ? "Куплено"
                    : session.TierUnlocked(i) ? TierPrice(i, "\n")
                    : i == 1 ? $"После контракта {FishContract.StageCount}\n{TierPrice(i, "\n")}"
                    : "Шхуна · RoadMap";
            }
            Set(_speed, _speedLabel, session.CanBuySpeedUpgrade,
                session.Boat.SpeedLevel < BoatState.MaxSpeedLevel
                    ? $"Улучшение проходимости волн {session.Boat.SpeedLevel}/{BoatState.MaxSpeedLevel}\n+12% · {SoloGameSession.SpeedUpgradePrices[session.Boat.SpeedLevel]} монет"
                    : "Улучшение проходимости волн\nмаксимум");
            Set(_hull, _hullLabel, session.CanBuyHullUpgrade,
                session.Boat.HullLevel < BoatState.MaxHullLevel
                    ? $"Улучшение кормы {session.Boat.HullLevel}/{BoatState.MaxHullLevel}\n+{BoatState.HullHpPerLevel} HP · {SoloGameSession.HullUpgradePrices[session.Boat.HullLevel]} монет"
                    : "Улучшение кормы\nмаксимум");
            bool barrelAvailable = session.Cargo.HasSecondBarrel ? session.CanBuyExtraBarrel : session.CanBuySecondBarrel;
            string barrelText = !session.Cargo.HasSecondBarrel ? $"Дополнительная бочка\n{SoloGameSession.SECOND_BARREL_PRICE} монет"
                : session.Cargo.HasExtraBarrel ? "Дополнительная бочка\nтретья куплена" : $"Дополнительная бочка\nтретья · {SoloGameSession.EXTRA_BARREL_PRICE} монет";
            Set(_barrel, _barrelLabel, barrelAvailable, barrelText);
            Set(_harpoon, _harpoonLabel, session.CanBuyHarpoon,
                session.HarpoonOwned ? "Гарпун\nкуплен"
                : !session.HarpoonUnlocked ? "Гарпун\nнужно 3 контракта"
                : $"Гарпун\n{SoloGameSession.HARPOON_PRICE} монет");
            Set(_line, _lineLabel, session.CanBuyHarpoonLineUpgrade,
                !session.HarpoonOwned ? "Улучшение тросса\nнужен гарпун"
                : session.LineLevel >= 3 ? "Улучшение тросса\nмаксимум"
                : $"Улучшение тросса {session.LineLevel}/3\n{SoloGameSession.LineUpgradePrices[session.LineLevel]} плавник");
        }

        private static string TierPrice(int tier, string afterCoins) =>
            $"Монеты: {SoloGameSession.ShipTierPrices[tier]}{afterCoins}"
            + $"Плавники: {SoloGameSession.ShipTierFins[tier]} · Чешуя: {SoloGameSession.ShipTierScales[tier]}";

        private static void Set(Button button, Text label, bool available, string text)
        {
            button.interactable = available;
            button.image.color = available ? new Color(0.45f, 0.33f, 0.2f, 1f) : new Color(0.3f, 0.26f, 0.22f, 0.75f);
            label.text = text;
        }

        private (Button, Text) CreateUpgradeRow(RectTransform parent, string name, int row, string iconSprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            const float rowHeight = 56f;
            const float gap = 4f;
            const float firstRowTop = 18f;
            rect.anchoredPosition = new Vector2(0f, firstRowTop - rowHeight / 2f - row * (rowHeight + gap));
            rect.sizeDelta = new Vector2(700f, rowHeight);
            go.GetComponent<Image>().color = new Color(0.45f, 0.33f, 0.2f, 1f);
            // Иконка улучшения слева от покупки (ГД 2026-12-10).
            var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icon.layer = parent.gameObject.layer;
            var iconRect = (RectTransform)icon.transform;
            iconRect.SetParent(rect, false);
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0.5f, 0.5f);
            iconRect.anchoredPosition = new Vector2(-320f, 0f);
            UiSprites.Apply(icon.GetComponent<Image>(), iconSprite, 40f);
            icon.GetComponent<Image>().raycastTarget = false;
            var label = CreateText(rect, "Label", new Vector2(35f, 0f), new Vector2(610f, rowHeight));
            label.fontSize = 24;
            label.alignment = TextAnchor.MiddleLeft;
            label.color = Color.white;
            return (go.GetComponent<Button>(), label);
        }

        private Text CreateText(RectTransform parent, string name, Vector2 position, Vector2 area)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = area;
            var text = go.GetComponent<Text>();
            text.font = UiFactory.DefaultFont;
            text.fontSize = UiFactory.IsHeader(name) ? 40 : 30;
            text.alignment = TextAnchor.MiddleCenter; text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }
    }

    /// <summary>Hover-попап характеристик тира корабля.</summary>
    public sealed class ShipTierIcon : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private ShipyardPanel _panel;
        private int _tier;
        public void Init(ShipyardPanel panel, int tier) { _panel = panel; _tier = tier; }
        public void OnPointerEnter(PointerEventData eventData) => _panel?.ShowTierPopup(_tier);
        public void OnPointerExit(PointerEventData eventData) => _panel?.HideTierPopup();
    }
}
