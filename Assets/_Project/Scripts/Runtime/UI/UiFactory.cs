using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    /// <summary>Минимальная фабрика uGUI для код-интерфейсов (меню, пауза, настройки).</summary>
    public static class UiFactory
    {
        /// <summary>Единый шрифт UI — Templegarten ГД (2026-12-10); fallback — встроенный.</summary>
        public static Font DefaultFont => GetFont("Templegarten");

        private static readonly Dictionary<string, Font> Fonts = new();
        private static Font _builtinFont;

        /// <summary>Шрифт из Resources (например Templegarten в UI/Fonts/Resources); fallback — встроенный.</summary>
        public static Font GetFont(string name)
        {
            if (!string.IsNullOrEmpty(name))
            {
                if (Fonts.TryGetValue(name, out var font)) return font;
                font = Resources.Load<Font>(name);
                if (font != null)
                {
                    Fonts[name] = font;
                    return font;
                }
            }
            if (_builtinFont == null)
                _builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (!string.IsNullOrEmpty(name)) Fonts[name] = _builtinFont;
            return _builtinFont;
        }

        /// <summary>Сцены меню и Boot не содержат EventSystem, без него uGUI-клики не обрабатываются.</summary>
        public static EventSystem EnsureEventSystem()
        {
            var existing = UnityEngine.Object.FindFirstObjectByType<EventSystem>();
            if (existing != null) return existing;
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            return go.GetComponent<EventSystem>();
        }

        public static Canvas CreateCanvas(string name, int sortOrder = 100)
        {
            EnsureEventSystem();
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortOrder;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        public static RectTransform Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
            return rect;
        }

        public static Image CreatePanel(Transform parent, string name, Vector2 anchoredPos, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;
            var image = go.GetComponent<Image>();
            image.color = color;
            // Светлые панели получают новый скин ГД; тёмные шейды остаются плоскими.
            if (color.r + color.g + color.b > 0.2f)
            {
                var skin = UiSprites.Get("panel_bg");
                if (skin != null)
                {
                    image.sprite = skin;
                    image.type = Image.Type.Sliced;
                    image.color = Color.white;
                }
            }
            return image;
        }

        public static Text CreateText(Transform parent, string name, string text, int fontSize, TextAnchor anchor, Color color, Font font = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            var label = go.GetComponent<Text>();
            label.font = font != null ? font : DefaultFont;
            // Единая шкала ГД 2026-12-10: заголовки 40, обычный текст 30.
            label.fontSize = IsHeader(name) ? 40 : 30;
            label.alignment = anchor; label.color = color;
            label.text = text; label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            return label;
        }

        /// <summary>Заголовок окна/панели — 40 px, остальной текст — 30 px (ГД 2026-12-10).</summary>
        public static bool IsHeader(string name) => name.Contains("Title") || name.Contains("Header");

        public static Button CreateButton(Transform parent, string name, string label, Vector2 anchoredPos, Vector2 size, UnityAction onClick, int fontSize = 28, Font font = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;
            var image = go.GetComponent<Image>();
            image.color = Color.white;
            var button = go.GetComponent<Button>();
            var normal = UiSprites.Get("panel_button_normal");
            if (normal != null)
            {
                image.sprite = normal;
                button.transition = Selectable.Transition.SpriteSwap;
                var sprites = button.spriteState;
                sprites.highlightedSprite = UiSprites.Get("panel_button_hover");
                sprites.pressedSprite = UiSprites.Get("panel_button_pressed");
                sprites.disabledSprite = normal;
                button.spriteState = sprites;
            }
            else
            {
                image.color = new Color(0.12f, 0.12f, 0.14f, 0.85f);
            }
            var colors = button.colors;
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.6f);
            button.colors = colors;
            if (onClick != null) button.onClick.AddListener(onClick);
            var text = CreateText(rect, "Label", label, fontSize, TextAnchor.MiddleCenter, Color.white, font);
            Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(12f, 0f);
            text.rectTransform.offsetMax = new Vector2(-12f, 0f);
            return button;
        }

        public static Slider CreateSlider(Transform parent, string name, Vector2 anchoredPos, Vector2 size, float value, UnityAction<float> onChange)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Slider));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;
            var slider = go.GetComponent<Slider>();

            var bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bg.layer = go.layer;
            Stretch((RectTransform)bg.transform).SetParent(rect, false);
            bg.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);

            var fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.layer = go.layer;
            var fillAreaRect = Stretch((RectTransform)fillArea.transform);
            fillAreaRect.SetParent(rect, false);
            fillAreaRect.offsetMin = new Vector2(5f, 0f); fillAreaRect.offsetMax = new Vector2(-5f, 0f);
            var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.layer = go.layer;
            var fillRect = (RectTransform)fill.transform;
            fillRect.SetParent(fillAreaRect, false);
            fillRect.anchorMin = Vector2.zero; fillRect.anchorMax = new Vector2(0f, 1f);
            fillRect.sizeDelta = new Vector2(10f, 0f);
            fill.GetComponent<Image>().color = new Color(0.75f, 0.6f, 0.3f, 1f);

            var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.layer = go.layer;
            var handleAreaRect = Stretch((RectTransform)handleArea.transform);
            handleAreaRect.SetParent(rect, false);
            handleAreaRect.offsetMin = new Vector2(5f, 0f); handleAreaRect.offsetMax = new Vector2(-5f, 0f);
            var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handle.layer = go.layer;
            var handleRect = (RectTransform)handle.transform;
            handleRect.SetParent(handleAreaRect, false);
            handleRect.sizeDelta = new Vector2(18f, 0f);
            handle.GetComponent<Image>().color = Color.white;

            slider.fillRect = fillRect;
            slider.handleRect = handleRect;
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f; slider.maxValue = 1f; slider.value = value;
            if (onChange != null) slider.onValueChanged.AddListener(onChange);
            return slider;
        }

        public static Toggle CreateToggle(Transform parent, string name, string label, Vector2 anchoredPos, bool value, UnityAction<bool> onChange, Font font = null, int fontSize = 22)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Toggle));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = new Vector2(320f, 36f);
            var toggle = go.GetComponent<Toggle>();

            var bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bg.layer = go.layer;
            var bgRect = (RectTransform)bg.transform;
            bgRect.SetParent(rect, false);
            bgRect.anchorMin = bgRect.anchorMax = new Vector2(0f, 0.5f);
            bgRect.anchoredPosition = new Vector2(18f, 0f);
            bgRect.sizeDelta = new Vector2(28f, 28f);
            bg.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);
            var check = new GameObject("Checkmark", typeof(RectTransform), typeof(Image));
            check.layer = go.layer;
            var checkRect = Stretch((RectTransform)check.transform);
            checkRect.SetParent(bgRect, false);
            checkRect.offsetMin = new Vector2(4f, 4f); checkRect.offsetMax = new Vector2(-4f, -4f);
            check.GetComponent<Image>().color = new Color(0.75f, 0.6f, 0.3f, 1f);

            var text = CreateText(rect, "Label", label, fontSize, TextAnchor.MiddleLeft, Color.white, font);
            var textRect = text.rectTransform;
            textRect.anchorMin = textRect.anchorMax = new Vector2(0f, 0.5f);
            // Подпись справа от чекбокса заглушения (ГД 2026-12-10): левый край подписи за чекбоксом.
            textRect.pivot = new Vector2(0f, 0.5f);
            textRect.anchoredPosition = new Vector2(44f, 0f);
            textRect.sizeDelta = new Vector2(260f, 36f);

            toggle.graphic = check.GetComponent<Image>();
            toggle.isOn = value;
            if (onChange != null) toggle.onValueChanged.AddListener(onChange);
            return toggle;
        }
    }
}
