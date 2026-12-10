using System.Collections;
using System.Collections.Generic;
using System.IO;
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

        public static string ClipPath(string clipName) =>
            Path.Combine(UnityEngine.Application.streamingAssetsPath, "Promo", clipName + ".mp4");

        // StreamingAssets keeps the original H.264 files when Linux builds a desktop player.
        private static void SetVideoFile(VideoPlayer player, string path)
        {
            player.source = VideoSource.Url;
            player.url = path;
        }

        /// <summary>Полноэкранная заставка со звуком ролика; нажатие Space пропускает ролик.</summary>
        public static IEnumerator Play(string clipName)
        {
            if (SkipAll) yield break;
            // Видео меню не должно звучать под заставкой (ГД 2026-12-09).
            StopAllBackgrounds();
            string path = ClipPath(clipName);
            if (!File.Exists(path))
            {
                Debug.LogWarning("Promo clip missing: " + path);
                yield break;
            }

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

            RenderTexture rt = null;
            var raw = new GameObject("Video", typeof(RectTransform)).AddComponent<RawImage>();
            raw.transform.SetParent(go.transform, false);
            UiFactory.Stretch(raw.rectTransform);
            raw.enabled = false;
            var fitter = raw.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;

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
            SetVideoFile(player, path);
            player.renderMode = VideoRenderMode.RenderTexture;
            player.audioOutputMode = VideoAudioOutputMode.AudioSource;
            player.controlledAudioTrackCount = 1;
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
                        int width = Mathf.Max(2, (int)player.width);
                        int height = Mathf.Max(2, (int)player.height);
                        rt = new RenderTexture(width, height, 0);
                        player.targetTexture = rt;
                        raw.texture = rt;
                        raw.enabled = true;
                        fitter.aspectRatio = (float)width / height;
                        deadline = now + player.length + 5.0;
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
                if (rt != null)
                {
                    rt.Release();
                    Object.Destroy(rt);
                }
            }
        }

        /// <summary>Зацикленный фон меню/титров; withAudio — озвученный ролик (ГД 2026-12-10), иначе немой под отдельную музыку.</summary>
        public static GameObject AttachBackgroundLoop(
            string clipName, RectTransform parent, bool withAudio = false, AudioMixerGroup audioGroup = null)
        {
            if (SkipAll || parent == null) return null;
            string path = ClipPath(clipName);
            if (!File.Exists(path))
            {
                Debug.LogWarning("Promo clip missing: " + path);
                return null;
            }
            var raw = new GameObject("PromoBackground_" + clipName, typeof(RectTransform)).AddComponent<RawImage>();
            raw.transform.SetParent(parent, false);
            UiFactory.Stretch(raw.rectTransform);
            raw.enabled = false;
            var player = raw.gameObject.AddComponent<VideoPlayer>();
            SetVideoFile(player, path);
            player.renderMode = VideoRenderMode.APIOnly;
            player.sendFrameReadyEvents = true;
            player.prepareCompleted += video => video.sendFrameReadyEvents = true;
            player.frameReady += (video, _) =>
            {
                if (video.texture == null) return;
                raw.texture = video.texture;
                raw.enabled = true;
                video.sendFrameReadyEvents = false;
            };
            player.errorReceived += (_, reason) => Debug.LogWarning("Promo background failed: " + reason);
            player.isLooping = true;
            player.playOnAwake = true;
            if (withAudio)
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
}
