using SecondCatch.Input;
using SecondCatch.Stations;
using UnityEngine;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    /// <summary>Анимированный индикатор борьбы на WASD: A/D тянут против хода, W подтягивает, S ослабляет.</summary>
    public sealed class HarpoonFightWidget : MonoBehaviour
    {
        private RectTransform _rect;
        private Text _arrow;
        private Image _ring;
        private HarpoonStation _station;
        private float _offset;
        private static Sprite _circleSprite;

        private static readonly Color Green = new Color(0.4f, 0.95f, 0.45f);
        private static readonly Color Red = new Color(1f, 0.35f, 0.3f);
        private static readonly Color Yellow = new Color(1f, 0.85f, 0.3f);
        private static readonly Color Blue = new Color(0.5f, 0.8f, 1f);

        public void Build(HarpoonStation station, Font font)
        {
            _station = station;
            _rect = (RectTransform)transform;
            _rect.anchorMin = _rect.anchorMax = new Vector2(0.5f, 0.5f);
            _rect.anchoredPosition = new Vector2(0f, -170f);
            _rect.sizeDelta = new Vector2(130f, 130f);

            _ring = gameObject.AddComponent<Image>();
            _ring.sprite = CircleSprite();
            _ring.color = new Color(1f, 1f, 1f, 0.5f);
            _ring.raycastTarget = false;

            var arrowGo = new GameObject("Arrow", typeof(RectTransform), typeof(Text));
            arrowGo.layer = gameObject.layer;
            var arrowRect = (RectTransform)arrowGo.transform;
            arrowRect.SetParent(_rect, false);
            arrowRect.anchoredPosition = Vector2.zero;
            arrowRect.sizeDelta = _rect.sizeDelta;
            _arrow = arrowGo.GetComponent<Text>();
            _arrow.font = font;
            _arrow.fontSize = 52;
            _arrow.alignment = TextAnchor.MiddleCenter;
            _arrow.color = Color.white;
            _arrow.raycastTarget = false;
            _ring.enabled = false;
            _arrow.enabled = false;
        }

        private void LateUpdate()
        {
            // HUD борьбы только при ручной ловле (ГД 2026-12-08); авто-ловля экипажем — без виджета.
            bool fighting = _station != null && _station.Fighting && _station.Operator != null;
            _ring.enabled = fighting;
            _arrow.enabled = fighting;
            if (!fighting)
            {
                _offset = 0f;
                _rect.localScale = Vector3.one;
                return;
            }

            Vector2 input = GameplayInput.Movement;
            bool running = _station.Running;
            int runDirection = _station.RunDirection;
            float targetOffset = 0f;
            Color color = Yellow;
            bool active = false;

            if (running)
            {
                targetOffset = input.x * 70f;
                bool pulling = Mathf.Abs(input.x) > 0.1f;
                active = pulling;
                if (!pulling)
                {
                    color = Yellow;
                    _arrow.text = runDirection > 0 ? "←" : "→";
                }
                else
                {
                    bool against = Mathf.Sign(input.x) == -runDirection;
                    color = against ? Green : Red;
                    _arrow.text = against ? "←" : "→";
                }
            }
            else
            {
                if (input.y > 0.1f)
                {
                    color = Green;
                    _arrow.text = "W ↑";
                    active = true;
                }
                else if (input.y < -0.1f)
                {
                    color = Blue;
                    _arrow.text = "S ↓";
                    active = true;
                }
                else
                {
                    color = Yellow;
                    _arrow.text = "W";
                }
            }

            _offset = Mathf.Lerp(_offset, targetOffset, Time.deltaTime * 12f);
            _rect.anchoredPosition = new Vector2(_offset, -170f);
            float pulse = active ? 1f + 0.07f * Mathf.Sin(Time.time * 12f) : 1f;
            _rect.localScale = new Vector3(pulse, pulse, 1f);
            _ring.color = new Color(color.r, color.g, color.b, 0.5f);
            _arrow.color = color;
        }

        private static Sprite CircleSprite()
        {
            if (_circleSprite != null) return _circleSprite;
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            float radius = size * 0.5f - 1f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float distance = Mathf.Sqrt((x - radius) * (x - radius) + (y - radius) * (y - radius));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, distance <= radius ? 1f : 0f);
                }
            texture.SetPixels(pixels);
            texture.Apply();
            _circleSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
            return _circleSprite;
        }
    }
}
