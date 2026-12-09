using UnityEngine;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    /// <summary>Проецирует мировые X/Z в схему моря с фиксированным севером, без навигационной системы.</summary>
    public sealed class MinimapView : MonoBehaviour
    {
        [SerializeField] private RectTransform _mapArea;
        [SerializeField] private RectTransform _boatMarker;
        [SerializeField] private Text _caption;
        [SerializeField] private RectTransform _futureMarkers;
        [SerializeField] private Vector2 _worldSize = new Vector2(400f, 400f);
        [SerializeField, Min(0f)] private float _markerPadding = 14f;
        public RectTransform FutureMarkers => _futureMarkers;

        private RectTransform _schoolRoot;
        private readonly System.Collections.Generic.List<Image> _schoolDots = new();
        private Text _schoolHint;
        private Vector3 _lastCenter;
        private static Sprite _dotSprite;

        private void Awake()
        {
            if (_boatMarker == null) return;
            var text = _boatMarker.GetComponent<Text>();
            if (text == null) return;
            // Во встроенном шрифте нет глифа «▲»: маркер рисовался пустым местом (#86).
            // На GameObject допустим только один Graphic, поэтому стрелка — дочерний Image, Text гасим.
            text.enabled = false;
            var arrow = new GameObject("Arrow", typeof(RectTransform), typeof(Image));
            arrow.layer = gameObject.layer;
            var rect = (RectTransform)arrow.transform;
            rect.SetParent(_boatMarker, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var image = arrow.GetComponent<Image>();
            image.sprite = CreateArrowSprite();
            image.color = text.color;
            image.raycastTarget = false;
        }

        private static Sprite CreateArrowSprite()
        {
            const int n = 32;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var pixels = new Color[n * n];
            for (int y = 0; y < n; y++)
            {
                float half = (y + 0.5f) / n * (n * 0.5f);
                for (int x = 0; x < n; x++)
                    pixels[y * n + x] = Mathf.Abs(x - (n - 1) * 0.5f) <= half ? Color.white : Color.clear;
            }
            tex.SetPixels(pixels);
            tex.Apply();
            tex.hideFlags = HideFlags.DontSave;
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }

        public void Render(Transform boat, Vector3 center)
        {
            if (_boatMarker == null || _mapArea == null) return;
            _boatMarker.gameObject.SetActive(boat != null);
            if (boat == null)
            {
                if (_caption != null) _caption.text = "СХЕМА · Лодка недоступна";
                return;
            }
            _lastCenter = center;
            Vector3 offset = boat.position - center;
            Vector2 size = _mapArea.rect.size;
            Vector2 position = new Vector2(offset.x / Mathf.Max(1f, _worldSize.x) * size.x,
                offset.z / Mathf.Max(1f, _worldSize.y) * size.y);
            Vector2 limit = new Vector2(Mathf.Max(0f, size.x * 0.5f - _markerPadding), Mathf.Max(0f, size.y * 0.5f - _markerPadding));
            bool outside = Mathf.Abs(position.x) > limit.x || Mathf.Abs(position.y) > limit.y;
            _boatMarker.anchoredPosition = new Vector2(Mathf.Clamp(position.x, -limit.x, limit.x), Mathf.Clamp(position.y, -limit.y, limit.y));
            _boatMarker.localRotation = Quaternion.Euler(0f, 0f, -boat.eulerAngles.y);
            if (_caption != null) _caption.text = outside ? "СХЕМА · Лодка за краем" : "СХЕМА · Север сверху";
        }

        // Точки доступных косяков и подсказка ближайшего (#97): маршрут к рыбе читается со схемы, без обхода карты наугад.
        public void RenderSchools(System.Collections.Generic.IReadOnlyList<Vector3> positions, int nearest, string nearestLabel)
        {
            if (_mapArea == null) return;
            if (_schoolRoot == null)
            {
                var root = new GameObject("SchoolMarkers", typeof(RectTransform));
                root.layer = gameObject.layer;
                _schoolRoot = (RectTransform)root.transform;
                _schoolRoot.SetParent(_mapArea, false);
                _schoolRoot.anchorMin = Vector2.zero;
                _schoolRoot.anchorMax = Vector2.one;
                _schoolRoot.offsetMin = Vector2.zero;
                _schoolRoot.offsetMax = Vector2.zero;
            }
            while (_schoolDots.Count < positions.Count)
            {
                var dot = new GameObject("School" + _schoolDots.Count, typeof(RectTransform), typeof(Image));
                dot.layer = gameObject.layer;
                var rect = (RectTransform)dot.transform;
                rect.SetParent(_schoolRoot, false);
                rect.sizeDelta = new Vector2(8f, 8f);
                var image = dot.GetComponent<Image>();
                image.sprite = DotSprite();
                image.raycastTarget = false;
                _schoolDots.Add(image);
            }
            Vector2 size = _mapArea.rect.size;
            Vector2 limit = new Vector2(Mathf.Max(0f, size.x * 0.5f - _markerPadding), Mathf.Max(0f, size.y * 0.5f - _markerPadding));
            for (int i = 0; i < _schoolDots.Count; i++)
            {
                bool shown = i < positions.Count;
                _schoolDots[i].gameObject.SetActive(shown);
                if (!shown) continue;
                Vector3 offset = positions[i] - _lastCenter;
                Vector2 position = new Vector2(offset.x / Mathf.Max(1f, _worldSize.x) * size.x,
                    offset.z / Mathf.Max(1f, _worldSize.y) * size.y);
                _schoolDots[i].rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(position.x, -limit.x, limit.x), Mathf.Clamp(position.y, -limit.y, limit.y));
                _schoolDots[i].color = i == nearest ? new Color(1f, 0.88f, 0.48f, 1f) : new Color(1f, 1f, 1f, 0.45f);
            }
            if (_schoolHint == null)
            {
                var hint = new GameObject("SchoolHint", typeof(RectTransform), typeof(Text));
                hint.layer = gameObject.layer;
                var rect = (RectTransform)hint.transform;
                rect.SetParent(transform, false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.zero;
                rect.pivot = Vector2.zero;
                rect.anchoredPosition = new Vector2(8f, 6f);
                rect.sizeDelta = new Vector2(250f, 20f);
                _schoolHint = hint.GetComponent<Text>();
                _schoolHint.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                _schoolHint.fontSize = 14;
                _schoolHint.color = new Color(1f, 1f, 1f, 0.85f);
                _schoolHint.horizontalOverflow = HorizontalWrapMode.Wrap;
                _schoolHint.verticalOverflow = VerticalWrapMode.Overflow;
            }
            _schoolHint.text = nearest >= 0 && nearestLabel != null
                ? $"Ближайший косяк: {nearestLabel}"
                : "Доступных косяков нет";
        }

        private static Sprite DotSprite()
        {
            if (_dotSprite == null)
            {
                var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                var pixels = new Color[16];
                for (int i = 0; i < 16; i++) pixels[i] = Color.white;
                tex.SetPixels(pixels);
                tex.Apply();
                tex.hideFlags = HideFlags.DontSave;
                _dotSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
            }
            return _dotSprite;
        }
    }
}
