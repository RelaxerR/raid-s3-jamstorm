using SecondCatch.Application;
using SecondCatch.Solo;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    /// <summary>Верфь: тиры корабля (иконки 2:1, цена слева внизу, hover-попап) и все улучшения корабля.</summary>
    public sealed class ShipyardPanel : MonoBehaviour
    {
        private HomePortController _port;
        private GameObject _root;
        private Text _status;
        private Text _popup;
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
            rootRect.sizeDelta = new Vector2(780f, 520f);
            _root.GetComponent<Image>().color = new Color(0.14f, 0.1f, 0.07f, 0.97f);

            var title = CreateText(rootRect, "Title", 28, new Vector2(0f, 238f), new Vector2(720f, 36f));
            title.text = "Верфь"; title.color = new Color(1f, 0.85f, 0.5f); title.fontStyle = FontStyle.Bold;
            _status = CreateText(rootRect, "Status", 18, new Vector2(0f, 203f), new Vector2(720f, 28f));
            _status.color = new Color(0.95f, 0.92f, 0.85f);

            // Тиры корабля: иконки 512×256 (2:1), цена в левом нижнем углу, hover-попап.
            for (int i = 0; i < 3; i++)
            {
                int tier = i;
                var icon = new GameObject("Tier" + i, typeof(RectTransform), typeof(Image), typeof(Button));
                icon.layer = gameObject.layer;
                var rect = (RectTransform)icon.transform;
                rect.SetParent(rootRect, false);
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = new Vector2((i - 1) * 250f, 130f);
                rect.sizeDelta = new Vector2(230f, 115f);
                _tierIcons[i] = icon.GetComponent<Image>();
                UiSprites.Apply(_tierIcons[i], "boat_tier_" + (i + 1));
                _tierIcons[i].preserveAspect = true;
                _tierButtons[i] = icon.GetComponent<Button>();
                _tierButtons[i].onClick.AddListener(() => { _port?.BuyShipTier(); Refresh(); });
                var name = CreateText(rect, "Name", 20, new Vector2(0f, 20f), new Vector2(220f, 30f));
                name.text = BoatState.TierNames[i]; name.color = Color.white; name.fontStyle = FontStyle.Bold;
                _tierPrices[i] = CreateText(rect, "Price", 16, Vector2.zero, new Vector2(214f, 54f));
                _tierPrices[i].rectTransform.anchorMin = _tierPrices[i].rectTransform.anchorMax = new Vector2(0f, 0f);
                _tierPrices[i].rectTransform.pivot = new Vector2(0f, 0f);
                _tierPrices[i].rectTransform.anchoredPosition = new Vector2(8f, 6f);
                _tierPrices[i].alignment = TextAnchor.MiddleLeft;
                _tierPrices[i].color = new Color(1f, 0.9f, 0.6f);
                var hover = icon.AddComponent<ShipTierIcon>();
                hover.Init(this, tier);
            }
            _popup = CreateText(rootRect, "TierPopup", 17, new Vector2(0f, 26f), new Vector2(740f, 80f));
            _popup.color = new Color(0.95f, 0.92f, 0.85f);
            _popup.gameObject.SetActive(false);

            (_speed, _speedLabel) = CreateButton(rootRect, "Speed", 0);
            (_hull, _hullLabel) = CreateButton(rootRect, "Hull", 1);
            (_barrel, _barrelLabel) = CreateButton(rootRect, "Barrel", 2);
            (_harpoon, _harpoonLabel) = CreateButton(rootRect, "Harpoon", 3);
            (_line, _lineLabel) = CreateButton(rootRect, "Line", 4);
            _speed.onClick.AddListener(() => { _port?.BuyUpgrade(); Refresh(); });
            _hull.onClick.AddListener(() => { _port?.BuyHullUpgrade(); Refresh(); });
            _barrel.onClick.AddListener(() => { if (_port?.Session?.Cargo.HasSecondBarrel == true) _port?.BuyBarrel(); else _port?.BuySecondBarrel(); Refresh(); });
            _harpoon.onClick.AddListener(() => { _port?.BuyHarpoon(); Refresh(); });
            _line.onClick.AddListener(() => { _port?.BuyHarpoonLine(); Refresh(); });
            var close = CreateButton(rootRect, "CloseShipyard", 5);
            close.Item2.text = "Закрыть";
            close.Item1.onClick.AddListener(Close);
            _root.SetActive(false);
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
        }
        internal void HideTierPopup() { if (_popup != null) _popup.gameObject.SetActive(false); }

        private void Refresh()
        {
            var session = _port != null ? _port.Session : null;
            long revision = session?.Revision ?? -1;
            if (ReferenceEquals(session, _renderedSession) && revision == _renderedRevision) return;
            _renderedSession = session; _renderedRevision = revision;
            if (session == null) return;

            _status.text = $"Монеты: {session.Coins} · Плавники: {session.CrimsonFins} · Чешуя: {session.Scales} · Корабль: {BoatState.TierNames[session.Boat.ShipTier]}";
            for (int i = 0; i < 3; i++)
            {
                bool owned = session.Boat.ShipTier >= i;
                bool next = session.Boat.ShipTier + 1 == i;
                _tierButtons[i].interactable = next && session.CanBuyShipTier;
                _tierIcons[i].color = owned ? new Color(0.35f, 0.5f, 0.35f, 0.95f)
                    : next ? new Color(0.5f, 0.4f, 0.22f, 0.95f) : new Color(0.2f, 0.2f, 0.22f, 0.8f);
                _tierPrices[i].text = i == 0 ? "Есть" : owned ? "Куплено"
                    : session.TierUnlocked(i) ? TierPrice(i, "\n")
                    : i == 1 ? $"После контракта {FishContract.StageCount}\n{TierPrice(i, "\n")}"
                    : "Шхуна · RoadMap";
            }
            Set(_speed, _speedLabel, session.CanBuySpeedUpgrade,
                session.Boat.SpeedLevel < BoatState.MaxSpeedLevel
                    ? $"Скорость {session.Boat.SpeedLevel}/{BoatState.MaxSpeedLevel} · +12% · {SoloGameSession.SpeedUpgradePrices[session.Boat.SpeedLevel]} монет"
                    : "Скорость · максимум");
            Set(_hull, _hullLabel, session.CanBuyHullUpgrade,
                session.Boat.HullLevel < BoatState.MaxHullLevel
                    ? $"Корпус {session.Boat.HullLevel}/{BoatState.MaxHullLevel} · +{BoatState.HullHpPerLevel} HP · {SoloGameSession.HullUpgradePrices[session.Boat.HullLevel]} монет"
                    : "Корпус · максимум");
            bool barrelAvailable = session.Cargo.HasSecondBarrel ? session.CanBuyExtraBarrel : session.CanBuySecondBarrel;
            string barrelText = !session.Cargo.HasSecondBarrel ? $"Вторая бочка · {SoloGameSession.SECOND_BARREL_PRICE} монет"
                : session.Cargo.HasExtraBarrel ? "Третья бочка куплена" : $"Третья бочка · {SoloGameSession.EXTRA_BARREL_PRICE} монет";
            Set(_barrel, _barrelLabel, barrelAvailable, barrelText);
            Set(_harpoon, _harpoonLabel, session.CanBuyHarpoon,
                session.HarpoonOwned ? "Гарпун куплен"
                : !session.HarpoonUnlocked ? "Гарпун · нужно 3 контракта"
                : $"Гарпун · {SoloGameSession.HARPOON_PRICE} монет");
            Set(_line, _lineLabel, session.CanBuyHarpoonLineUpgrade,
                !session.HarpoonOwned ? "Леска · нужен гарпун"
                : session.LineLevel >= 3 ? "Леска · максимум"
                : $"Леска: сопротивление {session.LineLevel}/3 · {SoloGameSession.LineUpgradePrices[session.LineLevel]} плавник");
        }

        private static string TierPrice(int tier, string afterCoins) =>
            $"Монеты: {SoloGameSession.ShipTierPrices[tier]}{afterCoins}"
            + $"Плавники: {SoloGameSession.ShipTierFins[tier]} · Чешуя: {SoloGameSession.ShipTierScales[tier]}";

        private static void Set(Button button, Text label, bool available, string text)
        {
            button.interactable = available;
            // Белая подсветка делала белый текст нечитаемым (ГД 2026-12-09).
            button.image.color = available ? new Color(0.62f, 0.46f, 0.26f, 1f) : new Color(0.3f, 0.26f, 0.2f, 0.7f);
            label.text = text;
        }

        private (Button, Text) CreateButton(RectTransform parent, string name, int row)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            const float rowHeight = 36f;
            const float gap = 4f;
            const float firstRowTop = -20f;
            rect.anchoredPosition = new Vector2(0f, firstRowTop - rowHeight / 2f - row * (rowHeight + gap));
            rect.sizeDelta = new Vector2(700f, rowHeight);
            go.GetComponent<Image>().color = new Color(0.5f, 0.36f, 0.2f);
            var label = CreateText(rect, "Label", 19, Vector2.zero, rect.sizeDelta);
            label.color = Color.white;
            return (go.GetComponent<Button>(), label);
        }

        private Text CreateText(RectTransform parent, string name, int size, Vector2 position, Vector2 area)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = area;
            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size; text.alignment = TextAnchor.MiddleCenter; text.raycastTarget = false;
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
