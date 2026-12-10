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
        private Vector3 _lastCenter;
        private static Sprite _dotSprite;

        private void Awake()
        {
            // Текст под мини-картой убран по ГД 2026-12-10: подписи живут в панели под картой.
            if (_caption != null) _caption.gameObject.SetActive(false);
            var frame = GetComponent<Image>();
            if (frame == null) frame = gameObject.AddComponent<Image>();
            UiSprites.Apply(frame, "hud_minimap_frame");
            frame.type = Image.Type.Sliced;
            frame.raycastTarget = false;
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
                // Вершина стрелки смотрит вверх (+Z): при нулевом повороте маркера лодка идёт вверх по карте (#86).
                float half = (1f - (y + 0.5f) / n) * (n * 0.5f);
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
            if (_caption != null) _caption.text = outside ? "Карта архипелага · лодка за краем" : "Карта архипелага";
        }

        // Точки доступных косяков и подсказка ближайшего (#97): маршрут к рыбе читается со схемы, без обхода карты наугад.
        public void RenderSchools(System.Collections.Generic.IReadOnlyList<Vector3> positions, int nearest, string nearestLabel,
            System.Collections.Generic.IReadOnlyList<bool> contractSchools = null, Sprite targetIcon = null)
        {
            if (_mapArea == null) return;
            if (_schoolRoot == null)
            {
                var root = new GameObject("SchoolMarkers", typeof(RectTransform));
                root.layer = gameObject.layer;
                _schoolRoot = (RectTransform)root.transform;
                _schoolRoot.SetParent(_mapArea, false);
                if (_boatMarker != null && _boatMarker.parent == _mapArea)
                    _schoolRoot.SetSiblingIndex(_boatMarker.GetSiblingIndex());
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
                bool target = targetIcon != null && contractSchools != null && i < contractSchools.Count && contractSchools[i];
                _schoolDots[i].sprite = target ? targetIcon : DotSprite();
                _schoolDots[i].preserveAspect = true;
                _schoolDots[i].rectTransform.sizeDelta = Vector2.one * (target ? 21f : 8f);
                _schoolDots[i].color = target ? Color.white : i == nearest ? new Color(1f, 0.88f, 0.48f, 1f) : new Color(1f, 1f, 1f, 0.45f);
            }
            // Статичная строка ближайшего косяка живёт в панели под мини-картой (ГД 2026-12-09), не на самой карте.
            NearestSchoolLabel = nearest >= 0 && nearestLabel != null
                ? $"Ближайший косяк: {nearestLabel}"
                : "Доступных косяков нет";
        }

        public string NearestSchoolLabel { get; private set; } = "Доступных косяков нет";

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
