using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Video;

// Настройка промо-роликов (ГД 2026-12-09, #103): отключение Unity-заставки и параметры клипов.
public static class PromoSetupEditor
{
    [MenuItem("Second Catch/Promo/Настроить заставки")]
    public static void Setup()
    {
        // Unity 6: состав API заставки отличается между версиями — ищем переключатель рефлексивно.
        var splashType = typeof(PlayerSettings.SplashScreen);
        var props = splashType.GetProperties(BindingFlags.Public | BindingFlags.Static);
        Debug.Log("SplashScreen props: " + string.Join(", ", props.Select(p => p.Name)));
        var show = props.FirstOrDefault(p => p.Name.ToLower().Contains("unity") && p.CanWrite)
                   ?? props.FirstOrDefault(p => p.Name.ToLower().Contains("show") && p.CanWrite);
        if (show != null)
        {
            show.SetValue(null, false);
            Debug.Log("Unity splash disabled via " + show.Name + " = " + show.GetValue(null));
        }
        else Debug.Log("No Unity splash toggle found; Unity 6 may not show the logo by default.");
        // Полностью убираем экран заставки движка: первый экран билда — видео-логотип команды.
        var showAll = props.FirstOrDefault(p => p.Name == "show" && p.CanWrite);
        if (showAll != null)
        {
            showAll.SetValue(null, false);
            Debug.Log("Splash screen show = " + showAll.GetValue(null));
        }

        foreach (var name in new[] { "LogoNEW", "InTutorialStart", "InTutorialEnd", "InNewGame", "InMainMenu", "InTitle" })
        {
            var clip = Resources.Load<VideoClip>(name);
            if (clip == null) { Debug.LogWarning("Promo clip missing: " + name); continue; }
            Debug.Log($"Promo {name}: {clip.width}x{clip.height}, {clip.length:F1}s, {clip.frameRate:F1}fps, audioTracks={clip.audioTrackCount}");
        }
    }
}
