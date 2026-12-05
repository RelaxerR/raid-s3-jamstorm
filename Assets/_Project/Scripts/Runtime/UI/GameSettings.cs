using UnityEngine;
using UnityEngine.Audio;

namespace SecondCatch.UI
{
    /// <summary>Громкость окружения/музыки и mute; хранится в PlayerPrefs, применяется к AudioMixer.</summary>
    public static class GameSettings
    {
        public static float Ambience { get; private set; } = 1f;
        public static float Music { get; private set; } = 1f;
        public static bool Mute { get; private set; }
        private static AudioMixer _mixer;

        public static void RegisterMixer(AudioMixer mixer)
        {
            if (mixer != null) _mixer = mixer;
            Apply();
        }

        public static void Load()
        {
            Ambience = PlayerPrefs.GetFloat("settings.ambience", 1f);
            Music = PlayerPrefs.GetFloat("settings.music", 1f);
            Mute = PlayerPrefs.GetInt("settings.mute", 0) == 1;
            Apply();
        }

        public static void Set(float ambience, float music, bool mute)
        {
            Ambience = Mathf.Clamp01(ambience);
            Music = Mathf.Clamp01(music);
            Mute = mute;
            PlayerPrefs.SetFloat("settings.ambience", Ambience);
            PlayerPrefs.SetFloat("settings.music", Music);
            PlayerPrefs.SetInt("settings.mute", Mute ? 1 : 0);
            PlayerPrefs.Save();
            Apply();
        }

        public static void Apply()
        {
            AudioListener.volume = Mute ? 0f : 1f;
            if (_mixer == null) return;
            _mixer.SetFloat("AmbienceVolume", ToDb(Ambience));
            _mixer.SetFloat("MusicVolume", ToDb(Music));
        }

        private static float ToDb(float linear) => linear <= 0.0001f ? -80f : Mathf.Log10(linear) * 20f;
    }
}
