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
        private Text _hints;
        private float _nextRotate;
        private int _index;
        private readonly System.Collections.Generic.List<string> _pool = new();

        public void Build(RectTransform hudRoot, RectTransform minimap)
        {
            var go = new GameObject("VoyageHudPanels", typeof(RectTransform), typeof(Image));
            go.layer = hudRoot.gameObject.layer;
            _root = (RectTransform)go.transform;
            _root.SetParent(hudRoot, false);
            _root.anchorMin = _root.anchorMax = new Vector2(1f, 1f);
            _root.pivot = new Vector2(1f, 1f);
            _root.anchoredPosition = new Vector2(minimap.anchoredPosition.x, minimap.anchoredPosition.y - minimap.rect.height - 12f);
            _root.sizeDelta = new Vector2(minimap.rect.width, 200f);
            var skin = go.GetComponent<Image>();
            UiSprites.Apply(skin, "panel_bg");
            skin.type = Image.Type.Sliced;
            skin.color = Color.white;
            _contract = CreateText("Contract", 16, new Vector2(8f, -96f), new Vector2(-8f, -8f));
            _hints = CreateText("Hints", 15, new Vector2(8f, -8f), new Vector2(-8f, -104f));
            _hints.color = new Color(1f, 0.9f, 0.6f, 1f);
        }

        private Text CreateText(string name, int size, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.layer = gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(_root, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.color = Color.white;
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