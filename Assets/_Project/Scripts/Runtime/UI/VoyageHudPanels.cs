using SecondCatch.Application;
using SecondCatch.Boat;
using SecondCatch.Fishing;
using SecondCatch.Solo;
using SecondCatch.Stations;
using UnityEngine;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    /// <summary>Панель под мини-картой: активный контракт и ближайший косяк, ниже — общие подсказки со сменой каждые 8 с (ГД 2026-12-09).</summary>
    public sealed class VoyageHudPanels : MonoBehaviour
    {
        private RectTransform _root;
        private Text _contract;
        private Image _fishIcon;
        private Text _hints;
        private float _nextRotate;
        private int _index;
        private readonly System.Collections.Generic.List<string> _pool = new();

        public void Build(RectTransform hudRoot, RectTransform minimap)
        {
            var go = new GameObject("VoyageHudPanels", typeof(RectTransform), typeof(Image));
            go.layer = hudRoot.gameObject.layer;
            _root = (RectTransform)go.transform;
            _root.SetParent(minimap, false);
            _root.anchorMin = _root.anchorMax = new Vector2(1f, 0f);
            _root.pivot = new Vector2(1f, 1f);
            _root.anchoredPosition = new Vector2(0f, -12f);
            _root.sizeDelta = new Vector2(Mathf.Max(minimap.rect.width, 380f), 240f);
            var skin = go.GetComponent<Image>();
            UiSprites.Apply(skin, "panel_bg");
            skin.type = Image.Type.Sliced;
            skin.pixelsPerUnitMultiplier = 5f;
            skin.color = Color.white;
            _contract = CreateText("Contract", 23, 0.37f, 1f);
            _fishIcon = UiSprites.CreateFishIcon(_root, new Vector2(0f, 1f), new Vector2(41f, -38f), 42f);
            _contract.rectTransform.offsetMin = new Vector2(68f, _contract.rectTransform.offsetMin.y);
            _hints = CreateText("Hints", 21, 0f, 0.37f);
        }

        private Text CreateText(string name, int size, float bottom, float top)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.layer = gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(_root, false);
            rect.anchorMin = new Vector2(0f, bottom);
            rect.anchorMax = new Vector2(1f, top);
            rect.offsetMin = new Vector2(18f, bottom == 0f ? 16f : 2f);
            rect.offsetMax = new Vector2(-18f, top == 1f ? -16f : -2f);
            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.color = new Color(0.14f, 0.09f, 0.05f);
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        public void Render(SoloGameSession session, HomeShallowsController voyage, BoatController boat,
            NetStation net, DeckCatch deck, string schoolLine)
        {
            if (_root == null) return;
            if (session != null)
            {
                var contract = session.Contract;
                _fishIcon.sprite = UiSprites.FishIcon(contract.FishId);
                _fishIcon.enabled = contract.State != FishContractState.Closed;
                string line = contract.State switch
                {
                    FishContractState.Active => $"Контракт: {contract.DisplayName} {session.ContractProgress}/{contract.TargetCount}\nНаграда {contract.Reward} монет",
                    FishContractState.Available => $"Контракт: {contract.DisplayName} ×{contract.TargetCount}\nПримите в порту",
                    _ => "Все контракты выполнены",
                };
                _contract.text = line + "\n" + schoolLine;
            }
            _pool.Clear();
            if (voyage != null && voyage.Voyaging)
            {
                if (boat != null && boat.HelmActive && !session.HelmsmanAssigned)
                    _pool.Add("Волна уведёт лодку с курса");
                _pool.Add(voyage.CanDock
                    ? "Удержание E — пришвартоваться"
                    : "Подойдите к главному пирсу со стороны моря");
                if (net != null && net.Deployed && net.LacksFlow)
                    _pool.Add("Мало хода: сеть не ловит — дайте лодке дрейфовать");
                if (net != null && net.IsSpilling) _pool.Add("Улов уходит! S на станции сети");
                if (boat != null && boat.Wind != null && boat.Wind.IsInOuterCalm)
                    _pool.Add("К острову на вёслах · W у руля");
                if (deck != null && deck.Count > 0) _pool.Add("Клик по рыбе — в бочку");
            }
            else
            {
                _pool.Add("Клик по зданию порта — услуга");
                _pool.Add("Отплытие — клик по подписи «В рейс» над пирсом");
            }
            if (Time.unscaledTime >= _nextRotate)
            {
                _index++;
                _nextRotate = Time.unscaledTime + 8f;
            }
            _hints.text = _pool.Count > 0 ? _pool[_index % _pool.Count] : "";
        }
    }
}