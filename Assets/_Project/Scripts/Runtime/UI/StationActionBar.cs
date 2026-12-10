using SecondCatch.Fishing;
using SecondCatch.Input;
using SecondCatch.Player;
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
        private Text _netKey, _barrelKey;
        private PlayerController _player;
        private Button _netButton; private Image _netIcon; private Text _netLabel;
        private Button _barrelButton; private Image _barrelIcon; private Text _barrelLabel;
        private Button _sailButton; private Image _sailIcon; private Text _sailLabel;
        private int _sailDir = 1;

        public void Build(NetStation net, SailStation sail, BarrelAutomation barrel, Font font, PlayerController player = null)
        {
            _net = net; _sail = sail; _barrel = barrel; _font = font; _player = player;
            var root = (RectTransform)transform;
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0f);
            root.pivot = new Vector2(0.5f, 0f);
            root.anchoredPosition = new Vector2(0f, 70f);
            root.sizeDelta = new Vector2(330f, 64f);
            _netButton = MakeSlot(root, "NetSlot", -110f, "", out _netIcon, out _netLabel, out _netKey);
            _barrelButton = MakeSlot(root, "BarrelSlot", 0f, "", out _barrelIcon, out _barrelLabel, out _barrelKey);
            _sailButton = MakeSlot(root, "SailSlot", 110f, "ЛКМ", out _sailIcon, out _sailLabel, out _);
            _netButton.onClick.AddListener(() =>
            {
                if (_net == null || Time.timeScale <= 0f) return;
                if (_net.CrewActive) _net.RemoteToggle();
                else _net.TryEnter(_player);
            });
            _barrelButton.onClick.AddListener(() => _barrel?.Toggle());
            _sailButton.onClick.AddListener(CycleSail);
            Refresh();
        }

        private void Update()
        {
            if (Time.timeScale <= 0f || PauseMenu.IsPaused) return;
            if (GameplayInput.NetPressed && _net != null && _net.CrewActive) _net.RemoteToggle();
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
                bool crew = _net.CrewActive;
                bool nearby = _net.CanEnter(_player);
                _netButton.interactable = crew || nearby;
                _netKey.text = crew ? "1" : nearby ? "ЛКМ" : "";
                bool down = _net.Deployed || _net.State == NetState.Lowering;
                _netIcon.color = crew ? new Color(0.4f, 0.95f, 0.7f, 1f)
                    : down ? new Color(0.5f, 0.8f, 1f, 1f) : new Color(0.85f, 0.85f, 0.85f, 0.9f);
                _netLabel.text = crew ? $"Сеть · {_net.Count}" : nearby ? "Занять сеть" : "Сеть вручную";
            }
            if (_barrel != null)
            {
                bool avail = _barrel.Available;
                _barrelButton.interactable = avail;
                _barrelKey.text = avail ? "2" : "";
                _barrelIcon.color = _barrel.Active ? new Color(1f, 0.8f, 0.4f, 1f)
                    : avail ? new Color(0.85f, 0.85f, 0.85f, 0.9f) : new Color(0.5f, 0.5f, 0.5f, 0.6f);
                _barrelLabel.text = _barrel.Active ? "Бочка ✓" : "Бочка";
            }
            if (_sail != null)
            {
                float d = _sail.Deployment;
                _sailIcon.color = new Color(0.7f + 0.3f * d, 0.7f + 0.2f * d, 0.6f, 0.95f);
                _sailLabel.text = _sail.Position switch
                {
                    SailPosition.Full => "Парус полный",
                    SailPosition.Partial => "Парус ½",
                    _ => "Парус сложен"
                };
            }
        }

        private Button MakeSlot(RectTransform parent, string name, float x, string key, out Image icon, out Text label, out Text keyText)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.layer = gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchoredPosition = new Vector2(x, 0f);
            rect.sizeDelta = new Vector2(64f, 64f);
            icon = go.GetComponent<Image>();
            UiSprites.Apply(icon, name == "NetSlot" ? "icon_station_net"
                : name == "BarrelSlot" ? "icon_barrel" : "icon_station_sail", 40f);
            icon.color = new Color(0.85f, 0.85f, 0.85f, 0.9f);

            keyText = new GameObject("Key", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            keyText.gameObject.layer = gameObject.layer;
            keyText.rectTransform.SetParent(rect, false);
            keyText.rectTransform.anchorMin = keyText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            keyText.rectTransform.pivot = new Vector2(0.5f, 1f);
            keyText.rectTransform.anchoredPosition = new Vector2(0f, -3f);
            keyText.rectTransform.sizeDelta = new Vector2(60f, 20f);
            keyText.font = _font; keyText.fontSize = 16; keyText.alignment = TextAnchor.UpperCenter;
            keyText.color = Color.white; keyText.raycastTarget = false; keyText.text = key;

            label = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.gameObject.layer = gameObject.layer;
            label.rectTransform.SetParent(rect, false);
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            label.rectTransform.pivot = new Vector2(0.5f, 1f);
            label.rectTransform.anchoredPosition = new Vector2(0f, -3f);
            label.rectTransform.sizeDelta = new Vector2(106f, 24f);
            label.font = _font; label.fontSize = 15; label.alignment = TextAnchor.UpperCenter;
            label.color = Color.white; label.raycastTarget = false;
            return go.GetComponent<Button>();
        }
    }
}
