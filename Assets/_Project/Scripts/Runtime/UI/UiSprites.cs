using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    /// <summary>Единая точка загрузки UI-спрайтов из Art/UI/Resources (новые ассеты ГД 2026-12-10).</summary>
    public static class UiSprites
    {
        private static readonly Dictionary<string, Sprite> Cache = new();

        public static Color PanelInk => new Color(0.14f, 0.09f, 0.05f);

        public static Sprite Get(string name)
        {
            if (Cache.TryGetValue(name, out Sprite sprite)) return sprite;
            sprite = Resources.Load<Sprite>(name);
            Cache[name] = sprite;
            return sprite;
        }

        public static void Apply(Image image, string name, float size = -1f)
        {
            if (image == null) return;
            Sprite sprite = Get(name);
            if (sprite != null) image.sprite = sprite;
            if (size > 0f) image.rectTransform.sizeDelta = new Vector2(size, size);
        }
    }
}