using UnityEngine;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    /// <summary>Показывает курс носа лодки; мировой +Z принят за север, +X за восток.</summary>
    public sealed class CompassView : MonoBehaviour
    {
        [SerializeField] private Text _heading;
        [SerializeField] private RectTransform _dial;
        [SerializeField] private RectTransform _windArrow;
        [SerializeField] private RectTransform _futureMarkers;

        private void Awake()
        {
            UiSprites.Apply(_dial != null ? _dial.GetComponent<Image>() : null, "hud_compass", 96f);
            if (_windArrow != null && _windArrow.TryGetComponent<Image>(out var arrow))
            {
                UiSprites.Apply(arrow, "hud_wind_arrow", 54f);
                arrow.preserveAspect = true;
                arrow.color = Color.white;
                if (arrow.sprite == null) arrow.sprite = ArrowSprite();
            }
        }
        public RectTransform FutureMarkers => _futureMarkers;
        private static readonly string[] Directions = { "С", "СВ", "В", "ЮВ", "Ю", "ЮЗ", "З", "СЗ" };
        private static Sprite _arrowSprite;

        // Процедурная стрелка ветра (ГД 2026-12-08): заменяет прямоугольный индикатор.
        private static Sprite ArrowSprite()
        {
            if (_arrowSprite != null) return _arrowSprite;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "WindArrow" };
            var pixels = new Color[n * n];
            float cx = n / 2f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                bool head = y >= 38 && Mathf.Abs(x - cx) <= (n - y) * 0.9f;
                bool shaft = y >= 6 && y < 40 && Mathf.Abs(x - cx) <= 4f;
                pixels[y * n + x] = head || shaft ? Color.white : Color.clear;
            }
            tex.SetPixels(pixels); tex.Apply();
            _arrowSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 64f);
            return _arrowSprite;
        }

        public void Render(Vector3 forward, Vector3 wind = default)
        {
            if (_heading == null) return;
            bool hasWind = forward.sqrMagnitude > 0.001f && wind.sqrMagnitude > 0.001f;
            if (_windArrow != null) _windArrow.gameObject.SetActive(hasWind);
            if (forward.sqrMagnitude < 0.001f) { _heading.text = "КУРС —"; return; }
            float heading = Mathf.Repeat(Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg, 360f);
            if (_dial != null) _dial.localRotation = Quaternion.Euler(0f, 0f, heading);
            if (_windArrow != null && hasWind)
            {
                float windHeading = Mathf.Atan2(wind.x, wind.z) * Mathf.Rad2Deg;
                _windArrow.localRotation = Quaternion.Euler(0f, 0f, heading - windHeading);
            }
            int degrees = Mathf.RoundToInt(heading) % 360;
            int sector = Mathf.RoundToInt(heading / 45f) % Directions.Length;
            _heading.text = $"КУРС  {Directions[sector]}  {degrees:000}°";
        }
    }
}
