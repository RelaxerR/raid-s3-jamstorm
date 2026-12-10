using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SecondCatch.UI
{
    public enum DisplayMode { Maximized, Windowed, Exclusive, Borderless }

    /// <summary>Persists the chosen desktop presentation independently of the campaign save.</summary>
    public static class DisplaySettings
    {
        private const string ModeKey = "settings.display.mode";
        private const string WidthKey = "settings.display.width";
        private const string HeightKey = "settings.display.height";
        public static DisplayMode Mode { get; private set; } = DisplayMode.Maximized;
        public static Vector2Int Resolution { get; private set; }
        public static bool SupportsExclusive => UnityEngine.Application.platform == RuntimePlatform.WindowsPlayer;
        public static IReadOnlyList<Vector2Int> AvailableResolutions => GetAvailableResolutions(Mode);

        private static Vector2Int DesktopSize
        {
            get
            {
                var display = Screen.mainWindowDisplayInfo;
                if (display.width > 0 && display.height > 0) return new(display.width, display.height);
                var current = Screen.currentResolution;
                return current.width > 0 && current.height > 0 ? new(current.width, current.height)
                    : new(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height));
            }
        }

        public static IReadOnlyList<Vector2Int> GetAvailableResolutions(DisplayMode mode)
        {
            var sizes = new List<Vector2Int>();
            Vector2Int desktop = DesktopSize;
            foreach (var r in Screen.resolutions)
            {
                var size = new Vector2Int(r.width, r.height);
                if (size.x > 0 && size.y > 0 && !sizes.Contains(size)) sizes.Add(size);
            }
            if (!sizes.Contains(desktop)) sizes.Add(desktop);
            if (mode == DisplayMode.Windowed || mode == DisplayMode.Borderless)
            {
                sizes.RemoveAll(size => size.x > desktop.x || size.y > desktop.y);
                foreach (var size in new[] { new Vector2Int(960, 540), new(1280, 720), new(1600, 900), new(1920, 1080) })
                    if (size.x <= desktop.x && size.y <= desktop.y && !sizes.Contains(size)) sizes.Add(size);
            }
            sizes.Sort((a, b) => a.x == b.x ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
            return sizes;
        }

        internal static DisplayMode SupportedMode(DisplayMode mode, bool supportsExclusive)
        {
            if (!Enum.IsDefined(typeof(DisplayMode), mode)) return DisplayMode.Maximized;
            return mode == DisplayMode.Exclusive && !supportsExclusive ? DisplayMode.Borderless : mode;
        }

        internal static void Load()
        {
            var mode = (DisplayMode)PlayerPrefs.GetInt(ModeKey, (int)DisplayMode.Maximized);
            Configure(mode, new(PlayerPrefs.GetInt(WidthKey, 0), PlayerPrefs.GetInt(HeightKey, 0)));
        }

        public static void Apply(DisplayMode mode, Vector2Int resolution)
        {
            Configure(mode, resolution);
            PlayerPrefs.SetInt(ModeKey, (int)Mode);
            PlayerPrefs.SetInt(WidthKey, Resolution.x);
            PlayerPrefs.SetInt(HeightKey, Resolution.y);
            PlayerPrefs.Save();
        }

        private static void Configure(DisplayMode mode, Vector2Int requested)
        {
            Mode = SupportedMode(mode, SupportsExclusive);
            Resolution = DesktopSize;
            if (Mode != DisplayMode.Maximized && GetAvailableResolutions(Mode).Contains(requested))
                Resolution = requested;
            if (UnityEngine.Application.isEditor || UnityEngine.Application.isBatchMode) return;
            FullScreenMode unityMode = Mode switch
            {
                DisplayMode.Windowed => FullScreenMode.Windowed,
                DisplayMode.Exclusive => FullScreenMode.ExclusiveFullScreen,
                DisplayMode.Borderless => FullScreenMode.FullScreenWindow,
                _ => FullScreenMode.MaximizedWindow
            };
            Screen.SetResolution(Resolution.x, Resolution.y, unityMode);
        }

    }
}
