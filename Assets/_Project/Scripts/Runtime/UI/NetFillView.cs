using SecondCatch.Stations;
using SecondCatch.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    /// <summary>Бар заполненности сети на HUD: цвет предупреждает об утечке улова, тултип по наведению.</summary>
    public sealed class NetFillView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private NetStation _net;
        private Image _fill;
        private Text _label;
        private GameObject _tooltip;
        private Text _tooltipText;
        private bool _hover;

        public void Build(NetStation net, Font font)
        {
            _net = net;
            var root = (RectTransform)transform;
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0f);
            root.pivot = new Vector2(0.5f, 0f);
            root.anchoredPosition = new Vector2(0f, 2f);
            root.sizeDelta = new Vector2(310f, 44f);
            var rootImage = gameObject.AddComponent<Image>();
            rootImage.color = new Color(0f, 0f, 0f, 0f);
            rootImage.raycastTarget = true;

            var bg = new GameObject("NetBarBg", typeof(RectTransform), typeof(Image));
            bg.layer = gameObject.layer;
            var bgRect = (RectTransform)bg.transform;
            bgRect.SetParent(root, false);
            bgRect.anchorMin = Vector2.zero; bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero; bgRect.offsetMax = Vector2.zero;
            var bgImage = bg.GetComponent<Image>();
            bgImage.color = new Color(0f, 0f, 0f, 0.55f);
            UiSprites.Apply(bgImage, "hud_net_status");
            bgImage.type = Image.Type.Sliced;

            var fillGo = new GameObject("NetBarFill", typeof(RectTransform), typeof(Image));
            fillGo.layer = gameObject.layer;
            var fillRect = (RectTransform)fillGo.transform;
            fillRect.SetParent(bgRect, false);
            fillRect.anchorMin = Vector2.zero; fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = new Vector2(3f, 3f); fillRect.offsetMax = new Vector2(-3f, -3f);
            _fill = fillGo.GetComponent<Image>();
            UiSprites.Apply(_fill, "hud_net_status_fill");
            _fill.color = new Color(0.3f, 0.8f, 0.6f);
            _fill.type = Image.Type.Filled;
            _fill.fillMethod = Image.FillMethod.Horizontal;
            _fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            _fill.fillAmount = 0f;
            _fill.raycastTarget = false;

            _label = new GameObject("NetBarLabel", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            _label.gameObject.layer = gameObject.layer;
            var labelRect = _label.rectTransform;
            labelRect.SetParent(bgRect, false);
            labelRect.anchorMin = Vector2.zero; labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero; labelRect.offsetMax = Vector2.zero;
            _label.font = font; _label.fontSize = 18;
            _label.alignment = TextAnchor.MiddleCenter;
            _label.color = Color.white; _label.raycastTarget = false;

            _tooltip = new GameObject("NetTooltip", typeof(RectTransform), typeof(Image));
            _tooltip.layer = gameObject.layer;
            var tipRect = (RectTransform)_tooltip.transform;
            tipRect.SetParent(root, false);
            tipRect.anchorMin = tipRect.anchorMax = new Vector2(0.5f, 1f);
            tipRect.pivot = new Vector2(0.5f, 0f);
            tipRect.anchoredPosition = new Vector2(0f, 6f);
            tipRect.sizeDelta = new Vector2(340f, 72f);
            _tooltip.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.85f);
            _tooltipText = new GameObject("NetTooltipText", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            _tooltipText.gameObject.layer = gameObject.layer;
            var tipTextRect = _tooltipText.rectTransform;
            tipTextRect.SetParent(tipRect, false);
            tipTextRect.anchorMin = Vector2.zero; tipTextRect.anchorMax = Vector2.one;
            tipTextRect.offsetMin = new Vector2(8f, 6f); tipTextRect.offsetMax = new Vector2(-8f, -6f);
            _tooltipText.font = font; _tooltipText.fontSize = 16;
            _tooltipText.alignment = TextAnchor.MiddleCenter;
            _tooltipText.color = Color.white; _tooltipText.raycastTarget = false;
            _tooltip.SetActive(false);
        }

        public void Render()
        {
            if (_net == null) return;
            int count = _net.Count;
            int capacity = Mathf.Max(1, _net.Capacity);
            _fill.fillAmount = Mathf.Clamp01(count / (float)capacity);
            bool spilling = _net.IsSpilling;
            _fill.color = spilling
                ? Color.Lerp(new Color(0.85f, 0.2f, 0.15f), new Color(1f, 0.5f, 0.35f), Mathf.PingPong(Time.time * 2f, 1f))
                : new Color(0.3f, 0.8f, 0.6f);
            string loss = _net.SpilledThisHaul > 0 ? $" · ушло на ходу: {_net.SpilledThisHaul}" : "";
            _label.text = $"Сеть {count}/{capacity}" + loss;
            if (_net.Deployed && count > 0)
            {
                string raise = StationBindings.GetLabel(StationAction.RaiseNet);
                _label.text += spilling ? $"\nУлов уходит! {raise} на станции сети" : $"\nПоднять улов: {raise} на станции сети";
            }
            if (_net.LacksFlow)
                _label.text += "\nМало хода: сеть не ловит — дайте лодке дрейфовать";
            if (_hover)
            {
                _tooltip.SetActive(true);
                _tooltipText.text = spilling
                    ? $"На ходу рыба уходит.\nЗаймите станцию сети и нажмите {StationBindings.GetLabel(StationAction.RaiseNet)}."
                    : _net.State switch
                    {
                        NetState.Deployed => $"Косяки попадают в сеть при касании.\nСеть ловит на ходу: дрейфа достаточно.\nНа станции сети нажмите {StationBindings.GetLabel(StationAction.RaiseNet)} для подъёма.",
                        NetState.Stowed => $"На станции сети нажмите {StationBindings.GetLabel(StationAction.LowerNet)}, чтобы опустить сеть.",
                        _ => _net.Status
                    };
            }
            else _tooltip.SetActive(false);
        }

        public void OnPointerEnter(PointerEventData eventData) => _hover = true;
        public void OnPointerExit(PointerEventData eventData) => _hover = false;
    }
}
