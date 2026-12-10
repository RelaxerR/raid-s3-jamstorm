using System.Collections.Generic;
using SecondCatch.Solo;
using UnityEngine;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    /// <summary>Единая точка загрузки UI-спрайтов из Art/UI/Resources (новые ассеты ГД 2026-12-10).</summary>
    public static class UiSprites
    {
        private static readonly Dictionary<string, Sprite> Cache = new();

        public static Sprite Get(string name)
        {
            if (Cache.TryGetValue(name, out Sprite sprite)) return sprite;
            sprite = Resources.Load<Sprite>(name);
            Cache[name] = sprite;
            return sprite;
        }

        public static Sprite FishIcon(string fishId) => fishId switch
        {
            FishCargo.AzureFish => Get("icon_fish_azure"),
            FishCargo.AmberFish => Get("icon_fish_amber"),
            FishCargo.PredatorFish => Get("icon_fish_predator"),
            SoloGameSession.UNIQUE_FISH_ID => Get("icon_fish_unique_01"),
            _ => null
        };

        public static Image CreateFishIcon(RectTransform parent, Vector2 anchor, Vector2 position, float size)
        {
            var go = new GameObject("ContractFishIcon", typeof(RectTransform), typeof(Image));
            go.layer = parent.gameObject.layer;
            var icon = go.GetComponent<Image>();
            var rect = icon.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(size, size);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            return icon;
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