using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

namespace SecondCatch.UI
{
    /// <summary>Промо-ролики (ГД 2026-12-09, #103): заставки перед сценами и зацикленные фоны меню/титров.</summary>
    public static class PromoVideos
    {
        // В batchmode (прогоны тестов) графики нет — ролики пропускаются, поток сцен не меняется.
        public static bool SkipAll = UnityEngine.Application.isBatchMode;

        private static readonly List<GameObject> Backgrounds = new();

        /// <summary>Полноэкранная заставка со звуком ролика; нажатие Space пропускает ролик.</summary>
        public static IEnumerator Play(string clipName)
        {
            if (SkipAll) yield break;
            // Видео меню не должно звучать под заставкой (ГД 2026-12-09).
            StopAllBackgrounds();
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

            // Подсказка пропуска в нижнем центральном углу.
            var hint = new GameObject("SkipHint", typeof(RectTransform)).AddComponent<Text>();
            hint.transform.SetParent(go.transform, false);
            var hintRect = hint.rectTransform;
            hintRect.anchorMin = hintRect.anchorMax = new Vector2(0.5f, 0f);
            hintRect.pivot = new Vector2(0.5f, 0f);
            hintRect.anchoredPosition = new Vector2(0f, 46f);
            hintRect.sizeDelta = new Vector2(760f, 34f);
            hint.font = UiFactory.DefaultFont;
            hint.fontSize = 22;
            hint.alignment = TextAnchor.MiddleCenter;
            hint.color = Color.white;
            hint.text = "Space — пропустить";

            var player = go.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.clip = clip;
            player.renderMode = VideoRenderMode.RenderTexture;
            player.targetTexture = rt;
            player.audioOutputMode = VideoAudioOutputMode.AudioSource;
            var audio = go.AddComponent<AudioSource>();
            player.SetTargetAudioSource(0, audio);
            bool playing = false;
            bool finished = false;
            bool failed = false;
            void OnError(VideoPlayer source, string reason)
            {
                if (failed) return;
                failed = true;
                Debug.LogWarning($"Promo clip '{clipName}' failed during {(playing ? "playback" : "preparation")}: {reason}");
            }

            player.errorReceived += OnError;
            player.loopPointReached += _ => finished = true;
            try
            {
                // Даём музыке меню затихнуть во время подготовки, прежде чем включать звук ролика.
                MenuAudio.StopAfterFade();
                player.Prepare();
                double deadline = Time.realtimeSinceStartupAsDouble + 10.0;
                while (!finished && !failed)
                {
                    double now = Time.realtimeSinceStartupAsDouble;
                    if (Keyboard.current?.spaceKey.wasPressedThisFrame == true) break;

                    if (!playing && player.isPrepared && !MenuAudio.IsPlaying)
                    {
                        playing = true;
                        deadline = now + clip.length + 5.0;
                        player.Play();
                    }
                    if (now >= deadline)
                    {
                        Debug.LogWarning($"Promo clip '{clipName}' timed out during {(playing ? "playback" : "preparation")}.");
                        break;
                    }
                    yield return null;
                }
            }
            finally
            {
                player.errorReceived -= OnError;
                player.Stop();
                audio.Stop();
                player.targetTexture = null;
                raw.texture = null;
                Object.Destroy(go);
                rt.Release();
                Object.Destroy(rt);
            }
        }

        /// <summary>Зацикленный фон меню/титров; withAudio — озвученный ролик (ГД 2026-12-10), иначе немой под отдельную музыку.</summary>
        public static GameObject AttachBackgroundLoop(
            string clipName, RectTransform parent, bool withAudio = false, AudioMixerGroup audioGroup = null)
        {
            if (SkipAll || parent == null) return null;
            var clip = Resources.Load<VideoClip>(clipName);
            if (clip == null) return null;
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
            player.playOnAwake = true;
            if (withAudio && clip.audioTrackCount > 0)
            {
                player.audioOutputMode = VideoAudioOutputMode.AudioSource;
                player.controlledAudioTrackCount = 1;
                var audio = raw.gameObject.AddComponent<AudioSource>();
                audio.playOnAwake = false;
                audio.outputAudioMixerGroup = audioGroup;
                player.EnableAudioTrack(0, true);
                player.SetTargetAudioSource(0, audio);
            }
            else
            {
                player.audioOutputMode = VideoAudioOutputMode.None;
                player.controlledAudioTrackCount = 0;
            }
            player.Play();
            Backgrounds.Add(raw.gameObject);
            return raw.gameObject;
        }

        /// <summary>Останавливает все фоновые видео (меню/титры) — при заставках и открытии титров.</summary>
        public static void StopAllBackgrounds()
        {
            for (int i = Backgrounds.Count - 1; i >= 0; i--)
            {
                if (Backgrounds[i] == null) Backgrounds.RemoveAt(i);
                else Backgrounds[i].SetActive(false);
            }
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
