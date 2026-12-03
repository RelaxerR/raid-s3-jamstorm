using SecondCatch.Application;
using UnityEngine;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    /// <summary>Итог гибели: блокирует рейс и предлагает подтвердить возврат в порт. Штраф применяется один раз.</summary>
    public sealed class DeathSummaryView : MonoBehaviour
    {
        private HomeShallowsController _voyage;
        private GameObject _root;
        private Text _summary;

        public void Build(HomeShallowsController voyage, Font font)
        {
            _voyage = voyage;
            var canvasRect = (RectTransform)transform;
            canvasRect.anchorMin = Vector2.zero;
            canvasRect.anchorMax = Vector2.one;
            canvasRect.offsetMin = Vector2.zero;
            canvasRect.offsetMax = Vector2.zero;

            _root = new GameObject("DeathSummary", typeof(RectTransform), typeof(Image));
            _root.layer = gameObject.layer;
            var rootRect = (RectTransform)_root.transform;
            rootRect.SetParent(canvasRect, false);
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            var dim = _root.GetComponent<Image>();
            dim.color = new Color(0.05f, 0.03f, 0.02f, 0.72f);
            dim.raycastTarget = true;

            var box = new GameObject("Box", typeof(RectTransform), typeof(Image));
            box.layer = gameObject.layer;
            var boxRect = (RectTransform)box.transform;
            boxRect.SetParent(rootRect, false);
            boxRect.anchorMin = boxRect.anchorMax = new Vector2(0.5f, 0.5f);
            boxRect.sizeDelta = new Vector2(440f, 230f);
            box.GetComponent<Image>().color = new Color(0.16f, 0.11f, 0.07f, 0.98f);

            var title = CreateText(boxRect, "Title", font, 30, new Vector2(0f, 70f), new Vector2(400f, 40f));
            title.text = "Транспорт уничтожен";
            title.color = new Color(1f, 0.85f, 0.5f);
            title.fontStyle = FontStyle.Bold;

            _summary = CreateText(boxRect, "Summary", font, 19, new Vector2(0f, 10f), new Vector2(400f, 70f));
            _summary.color = new Color(0.95f, 0.92f, 0.85f);

            var buttonGo = new GameObject("ReturnToPortButton", typeof(RectTransform), typeof(Image), typeof(Button));
            buttonGo.layer = gameObject.layer;
            var buttonRect = (RectTransform)buttonGo.transform;
            buttonRect.SetParent(boxRect, false);
            buttonRect.anchorMin = buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
            buttonRect.anchoredPosition = new Vector2(0f, -75f);
            buttonRect.sizeDelta = new Vector2(220f, 46f);
            buttonGo.GetComponent<Image>().color = new Color(0.55f, 0.38f, 0.18f);
            var button = buttonGo.GetComponent<Button>();
            var label = CreateText(buttonRect, "Label", font, 22, Vector2.zero, new Vector2(220f, 46f));
            label.text = "В порт";
            label.color = Color.white;
            button.onClick.AddListener(Confirm);

            _root.SetActive(false);
            if (_voyage == null) return;
            _voyage.Destroyed += Show;
            if (_voyage.IsDestroyed) Show();
        }

        private void Show()
        {
            if (_voyage == null) return;
            _summary.text = $"Потеряно груза: {_voyage.LastCargoLost}. Лодка вернётся в порт с 30% прочности.";
            _root.SetActive(true);
        }

        private void Confirm()
        {
            _root.SetActive(false);
            if (_voyage != null) _voyage.ConfirmReturnToPort();
        }

        private void OnDestroy()
        {
            if (_voyage != null) _voyage.Destroyed -= Show;
        }

        private static Text CreateText(RectTransform parent, string name, Font font, int size, Vector2 position, Vector2 area)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = area;
            var text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }
    }
}
