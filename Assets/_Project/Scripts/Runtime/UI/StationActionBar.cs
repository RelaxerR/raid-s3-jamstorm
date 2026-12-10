using SecondCatch.Fishing;
using SecondCatch.Input;
using SecondCatch.Stations;
using UnityEngine;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    /// <summary>Панель станций у руля: иконки 64×64, хоткеи 1 (сеть) / 2 (бочка), клик по парусу — цикл положений.</summary>
    public sealed class StationActionBar : MonoBehaviour
    {
        private NetStation _net;
        private SailStation _sail;
        private BarrelAutomation _barrel;
        private Font _font;
        private Button _netButton; private Image _netIcon; private Text _netLabel;
        private Button _barrelButton; private Image _barrelIcon; private Text _barrelLabel;
        private Button _sailButton; private Image _sailIcon; private Text _sailLabel;
        private int _sailDir = 1;

        public void Build(NetStation net, SailStation sail, BarrelAutomation barrel, Font font)
        {
            _net = net; _sail = sail; _barrel = barrel; _font = font;
            var root = (RectTransform)transform;
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0f);
            root.pivot = new Vector2(0.5f, 0f);
            root.anchoredPosition = new Vector2(0f, 70f);
            root.sizeDelta = new Vector2(330f, 64f);
            _netButton = MakeSlot(root, "NetSlot", -108f, "1", out _netIcon, out _netLabel);
            _barrelButton = MakeSlot(root, "BarrelSlot", 0f, "2", out _barrelIcon, out _barrelLabel);
            _sailButton = MakeSlot(root, "SailSlot", 108f, "↕", out _sailIcon, out _sailLabel);
            _netButton.onClick.AddListener(() => _net?.RemoteToggle());
            _barrelButton.onClick.AddListener(() => _barrel?.Toggle());
            _sailButton.onClick.AddListener(CycleSail);
        }

        private void Update()
        {
            if (PauseMenu.IsPaused || SettingsPanel.IsOpen) return;
            if (GameplayInput.NetPressed) _net?.RemoteToggle();
            if (GameplayInput.BarrelPressed) _barrel?.Toggle();
            Refresh();
        }

        private void CycleSail()
        {
            // Парус всегда доступен вручную, без экипажа (ГД 2026-12-08).
            if (_sail == null) return;
            int pos = (int)_sail.Position;
            if (pos >= 2) _sailDir = -1;
            else if (pos <= 0) _sailDir = 1;
            _sail.SetPosition((SailPosition)Mathf.Clamp(pos + _sailDir, 0, 2));
        }

        private void Refresh()
        {
            if (_net != null)
            {
                bool down = _net.Deployed || _net.State == NetState.Lowering;
                _netIcon.color = _net.CrewActive ? new Color(0.4f, 0.95f, 0.7f, 1f)
                    : down ? new Color(0.5f, 0.8f, 1f, 1f) : new Color(0.85f, 0.85f, 0.85f, 0.9f);
                _netLabel.text = _net.CrewActive ? $"Сеть {_net.Count} ✓" : $"Сеть {_net.Count}";
            }
            if (_barrel != null)
            {
                bool avail = _barrel.Available;
                _barrelButton.interactable = avail;
                _barrelIcon.color = _barrel.Active ? new Color(1f, 0.8f, 0.4f, 1f)
                    : avail ? new Color(0.85f, 0.85f, 0.85f, 0.9f) : new Color(0.5f, 0.5f, 0.5f, 0.6f);
                _barrelLabel.text = _barrel.Active ? "Бочка ✓" : "Бочка";
            }
            if (_sail != null)
            {
                float d = _sail.Deployment;
                _sailIcon.color = new Color(0.7f + 0.3f * d, 0.7f + 0.2f * d, 0.6f, 0.95f);
                _sailLabel.text = _sail.CrewActive ? $"Парус {(int)_sail.Position} ✓" : $"Парус {(int)_sail.Position}";
            }
        }

        private Button MakeSlot(RectTransform parent, string name, float x, string key, out Image icon, out Text label)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.layer = gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchoredPosition = new Vector2(x, 0f);
            rect.sizeDelta = new Vector2(64f, 64f);
            icon = go.GetComponent<Image>();
            UiSprites.Apply(icon, name == "NetSlot" ? "icon_station_net"
                : name == "BarrelSlot" ? "icon_barrel" : "icon_station_sail");
            icon.color = new Color(0.85f, 0.85f, 0.85f, 0.9f);

            var keyText = new GameObject("Key", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            keyText.gameObject.layer = gameObject.layer;
            keyText.rectTransform.SetParent(rect, false);
            keyText.rectTransform.anchorMin = keyText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            keyText.rectTransform.pivot = new Vector2(0.5f, 1f);
            keyText.rectTransform.anchoredPosition = new Vector2(0f, 25f);
            keyText.rectTransform.sizeDelta = new Vector2(64f, 26f);
            keyText.font = _font; keyText.fontSize = 24; keyText.alignment = TextAnchor.UpperCenter;
            keyText.color = Color.white; keyText.raycastTarget = false; keyText.text = key;

            label = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.gameObject.layer = gameObject.layer;
            label.rectTransform.SetParent(rect, false);
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            label.rectTransform.pivot = new Vector2(0.5f, 1f);
            label.rectTransform.anchoredPosition = new Vector2(0f, -3f);
            label.rectTransform.sizeDelta = new Vector2(110f, 32f);
            label.font = _font; label.fontSize = 24; label.alignment = TextAnchor.UpperCenter;
            label.color = Color.white; label.raycastTarget = false;
            return go.GetComponent<Button>();
        }
    }
}
