using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace SecondCatch.UI
{
    /// <summary>Промо-ролики (ГД 2026-12-09, #103): заставки перед сценами и зацикленные фоны меню/титров.</summary>
    public static class PromoVideos
    {
        // В batchmode (прогоны тестов) графики нет — ролики пропускаются, поток сцен не меняется.
        public static bool SkipAll = UnityEngine.Application.isBatchMode;

        /// <summary>Полноэкранная заставка со звуком ролика; поток продолжается после конца ролика.</summary>
        public static IEnumerator Play(string clipName)
        {
            if (SkipAll) yield break;
            var clip = Resources.Load<VideoClip>(clipName);
            if (clip == null) { Debug.LogWarning("Promo clip missing: " + clipName); yield break; }

            var go = new GameObject("PromoVideo_" + clipName);
            Object.DontDestroyOnLoad(go);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            go.AddComponent<GraphicRaycaster>();

            var black = new GameObject("Black", typeof(RectTransform)).AddComponent<Image>();
            black.transform.SetParent(go.transform, false);
            UiFactory.Stretch(black.rectTransform);
            black.color = Color.black;

            var rt = new RenderTexture(Mathf.Max(2, (int)clip.width), Mathf.Max(2, (int)clip.height), 0);
            var raw = new GameObject("Video", typeof(RectTransform)).AddComponent<RawImage>();
            raw.transform.SetParent(go.transform, false);
            UiFactory.Stretch(raw.rectTransform);
            raw.texture = rt;
            var fitter = raw.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = clip.width / (float)Mathf.Max(1, clip.height);

            var player = go.AddComponent<VideoPlayer>();
            player.clip = clip;
            player.renderMode = VideoRenderMode.RenderTexture;
            player.targetTexture = rt;
            player.audioOutputMode = VideoAudioOutputMode.AudioSource;
            var audio = go.AddComponent<AudioSource>();
            player.SetTargetAudioSource(0, audio);
            bool failed = false;
            bool finished = false;
            player.errorReceived += (_, __) => failed = true;
            player.loopPointReached += _ => finished = true;
            player.Prepare();
            float prepareDeadline = Time.realtimeSinceStartup + 10f;
            while (!player.isPrepared && !failed && Time.realtimeSinceStartup < prepareDeadline) yield return null;
            if (!failed && player.isPrepared)
            {
                player.Play();
                float deadline = Time.realtimeSinceStartup + (float)clip.length + 5f;
                while (!finished && !failed && Time.realtimeSinceStartup < deadline) yield return null;
            }
            player.Stop();
            Object.Destroy(go);
            rt.Release();
            Object.Destroy(rt);
        }

        /// <summary>Зацикленный фон без звука (музыка саунддизайнера играет отдельно): меню и титры.</summary>
        public static void AttachBackgroundLoop(string clipName, RectTransform parent)
        {
            if (SkipAll || parent == null) return;
            var clip = Resources.Load<VideoClip>(clipName);
            if (clip == null) return;
            var rt = new RenderTexture(Mathf.Max(2, (int)clip.width), Mathf.Max(2, (int)clip.height), 0);
            var raw = new GameObject("PromoBackground_" + clipName, typeof(RectTransform)).AddComponent<RawImage>();
            raw.transform.SetParent(parent, false);
            UiFactory.Stretch(raw.rectTransform);
            raw.texture = rt;
            raw.gameObject.AddComponent<RenderTextureCleanup>().Texture = rt;
            var player = raw.gameObject.AddComponent<VideoPlayer>();
            player.clip = clip;
            player.renderMode = VideoRenderMode.RenderTexture;
            player.targetTexture = rt;
            player.isLooping = true;
            player.audioOutputMode = VideoAudioOutputMode.None;
            player.Play();
        }
    }

    /// <summary>Освобождает RenderTexture фона при уничтожении canvas.</summary>
    public sealed class RenderTextureCleanup : MonoBehaviour
    {
        public RenderTexture Texture;
        private void OnDestroy()
        {
            if (Texture == null) return;
            Texture.Release();
            Destroy(Texture);
        }
    }
}
