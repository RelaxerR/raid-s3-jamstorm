using UnityEngine;
using UnityEngine.Audio;

namespace SecondCatch.UI
{
    /// <summary>Музыкальный канал меню с плавными затуханиями (ГД 2026-12-09): меню ↔ титры и выход из меню.</summary>
    public static class MenuAudio
    {
        private static GameObject _go;
        private static AudioSource _source;
        internal static bool IsPlaying => _source != null && _source.isPlaying;

        private static void Ensure()
        {
            if (_go != null) return;
            _go = new GameObject("MenuAudio");
            Object.DontDestroyOnLoad(_go);
            _source = _go.AddComponent<AudioSource>();
            _source.loop = true;
            _source.playOnAwake = false;
            _source.volume = 0f;
            _go.AddComponent<MenuAudioRunner>();
        }

        /// <summary>Запускает музыку меню с плавным нарастанием; null-клип — канал молчит.</summary>
        public static void Play(AudioClip clip, AudioMixerGroup group)
        {
            if (clip == null) return;
            Ensure();
            _source.outputAudioMixerGroup = group;
            if (_source.clip != clip)
            {
                _source.clip = clip;
                _source.volume = 0f;
            }
            if (!_source.isPlaying) _source.Play();
            FadeTo(1f, 0.8f);
        }

        public static void FadeTo(float target, float seconds)
        {
            if (_go == null) return;
            _go.GetComponent<MenuAudioRunner>().Fade(Mathf.Clamp01(target), seconds);
        }

        public static void StopAfterFade(float seconds = 0.5f)
        {
            if (_go == null) return;
            _go.GetComponent<MenuAudioRunner>().FadeAndStop(seconds);
        }
    }

    /// <summary>Несжатое затухание громкости музыкального канала.</summary>
    public sealed class MenuAudioRunner : MonoBehaviour
    {
        private AudioSource _source;
        private float _from, _to, _duration, _t;
        private bool _stopAfter;

        private void Awake()
        {
            _source = GetComponent<AudioSource>();
            enabled = false;
        }

        public void Fade(float to, float seconds)
        {
            _from = _source.volume;
            _to = to;
            _duration = Mathf.Max(0.01f, seconds);
            _t = 0f;
            _stopAfter = false;
            enabled = true;
        }

        public void FadeAndStop(float seconds)
        {
            Fade(0f, seconds);
            _stopAfter = true;
        }

        private void Update()
        {
            _t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(_t / _duration);
            _source.volume = Mathf.Lerp(_from, _to, k);
            if (k < 1f) return;
            enabled = false;
            if (_stopAfter) _source.Stop();
        }
    }
}
