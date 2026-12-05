using SecondCatch.Application;
using SecondCatch.Solo;
using UnityEngine;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    /// <summary>Панель верфи: улучшения скорости, корпуса, бочки и лески гарпуна. Открывается кликом по зданию верфи.</summary>
    public sealed class ShipyardPanel : MonoBehaviour
    {
        private HomePortController _port;
        private GameObject _root;
        private Text _status;
        private Button _speed;
        private Button _hull;
        private Button _barrel;
        private Button _line;
        private Text _speedLabel;
        private Text _hullLabel;
        private Text _barrelLabel;
        private Text _lineLabel;
        private SoloGameSession _renderedSession;
        private long _renderedRevision = long.MinValue;

        public bool IsOpen => _root != null && _root.activeSelf;

        public void Build(HomePortController port)
        {
            _port = port;
            var canvasRect = (RectTransform)transform;
            canvasRect.anchorMin = Vector2.zero;
            canvasRect.anchorMax = Vector2.one;
            canvasRect.offsetMin = Vector2.zero;
            canvasRect.offsetMax = Vector2.zero;

            _root = new GameObject("ShipyardBody", typeof(RectTransform), typeof(Image));
            _root.layer = gameObject.layer;
            var rootRect = (RectTransform)_root.transform;
            rootRect.SetParent(canvasRect, false);
            rootRect.anchorMin = rootRect.anchorMax = new Vector2(0.5f, 0.5f);
            rootRect.sizeDelta = new Vector2(420f, 360f);
            _root.GetComponent<Image>().color = new Color(0.14f, 0.1f, 0.07f, 0.97f);

            var title = CreateText(rootRect, "Title", 28, new Vector2(0f, 150f), new Vector2(380f, 40f));
            title.text = "Верфь";
            title.color = new Color(1f, 0.85f, 0.5f);
            title.fontStyle = FontStyle.Bold;

            _status = CreateText(rootRect, "Status", 18, new Vector2(0f, 110f), new Vector2(380f, 30f));
            _status.color = new Color(0.95f, 0.92f, 0.85f);

            (_speed, _speedLabel) = CreateButton(rootRect, "Speed", new Vector2(0f, 55f));
            (_hull, _hullLabel) = CreateButton(rootRect, "Hull", new Vector2(0f, 0f));
            (_barrel, _barrelLabel) = CreateButton(rootRect, "Barrel", new Vector2(0f, -55f));
            (_line, _lineLabel) = CreateButton(rootRect, "Line", new Vector2(0f, -110f));
            _speed.onClick.AddListener(() => { _port?.BuyUpgrade(); Refresh(); });
            _hull.onClick.AddListener(() => { _port?.BuyHullUpgrade(); Refresh(); });
            _barrel.onClick.AddListener(() => { _port?.BuyBarrel(); Refresh(); });
            _line.onClick.AddListener(() => { _port?.BuyHarpoonLine(); Refresh(); });

            var close = CreateButton(rootRect, "CloseShipyard", new Vector2(0f, -155f));
            close.Item2.text = "Закрыть";
            close.Item1.onClick.AddListener(Close);

            _root.SetActive(false);
        }

        public void Open()
        {
            if (_port == null || _port.Session == null) return;
            _root.SetActive(true);
            Refresh();
        }

        public void Close()
        {
            if (_root != null) _root.SetActive(false);
        }

        private void LateUpdate()
        {
            if (IsOpen) Refresh();
        }

        private void Refresh()
        {
            var session = _port != null ? _port.Session : null;
            long revision = session?.Revision ?? -1;
            if (ReferenceEquals(session, _renderedSession) && revision == _renderedRevision) return;
            _renderedSession = session;
            _renderedRevision = revision;
            if (session == null) return;

            _status.text = $"Монеты: {session.Coins} · Плавники: {session.CrimsonFins}";
            Set(_speed, _speedLabel, session.CanBuySpeedUpgrade,
                !session.SpeedUpgradeUnlocked ? "Скорость · выполните контракт"
                : session.Boat.SpeedLevel < BoatState.MaxSpeedLevel
                    ? $"Скорость {session.Boat.SpeedLevel}/{BoatState.MaxSpeedLevel} · +12% · {SoloGameSession.SpeedUpgradePrices[session.Boat.SpeedLevel]} монет"
                    : "Скорость · максимум");
            Set(_hull, _hullLabel, session.CanBuyHullUpgrade,
                session.Boat.HullLevel < BoatState.MaxHullLevel
                    ? $"Корпус {session.Boat.HullLevel}/{BoatState.MaxHullLevel} · +{BoatState.HullHpPerLevel} HP · {SoloGameSession.HullUpgradePrices[session.Boat.HullLevel]} монет"
                    : "Корпус · максимум");
            Set(_barrel, _barrelLabel, session.CanBuyExtraBarrel,
                !session.ExtraBarrelUnlocked ? "Доп. бочка · выполните контракт"
                : session.Cargo.HasExtraBarrel ? "Бочка куплена" : $"Доп. бочка · {SoloGameSession.EXTRA_BARREL_PRICE} монет");
            Set(_line, _lineLabel, session.CanBuyHarpoonLineUpgrade,
                session.HarpoonLineUpgraded ? "Леска удлинена" : $"Леска +5 м · {SoloGameSession.HARPOON_LINE_FIN_COST} плавник");
        }

        private static void Set(Button button, Text label, bool available, string text)
        {
            button.interactable = available;
            button.image.color = available ? Color.white : new Color(0.55f, 0.55f, 0.55f, 0.7f);
            label.text = text;
        }

        private (Button, Text) CreateButton(RectTransform parent, string name, Vector2 position)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(380f, 44f);
            go.GetComponent<Image>().color = new Color(0.5f, 0.36f, 0.2f);
            var label = CreateText(rect, "Label", 19, Vector2.zero, new Vector2(380f, 44f));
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
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            return text;
        }
    }
}
