using UnityEngine;
using UnityEngine.Audio;

namespace SecondCatch.UI
{
    /// <summary>Громкость игры и отдельных звуковых шин; хранится в PlayerPrefs, применяется к AudioMixer.</summary>
    public static class GameSettings
    {
        public static float Master { get; private set; } = 1f;
        public static float Ambience { get; private set; } = 1f;
        public static float Music { get; private set; } = 1f;
        public static float Effects { get; private set; } = 1f;
        public static float Interface { get; private set; } = 1f;
        public static bool Mute { get; private set; }
        private static AudioMixer _mixer;

        public static void RegisterMixer(AudioMixer mixer)
        {
            if (mixer != null) _mixer = mixer;
            Apply();
        }

        public static void Load()
        {
            Master = PlayerPrefs.GetFloat("settings.master", 1f);
            Ambience = PlayerPrefs.GetFloat("settings.ambience", 1f);
            Music = PlayerPrefs.GetFloat("settings.music", 1f);
            Effects = PlayerPrefs.GetFloat("settings.effects", 1f);
            Interface = PlayerPrefs.GetFloat("settings.interface", 1f);
            Mute = PlayerPrefs.GetInt("settings.mute", 0) == 1;
            Apply();
        }

        public static void Set(float master, float ambience, float music, float effects, float ui, bool mute)
        {
            Master = Mathf.Clamp01(master);
            Ambience = Mathf.Clamp01(ambience);
            Music = Mathf.Clamp01(music);
            Effects = Mathf.Clamp01(effects);
            Interface = Mathf.Clamp01(ui);
            Mute = mute;
            PlayerPrefs.SetFloat("settings.master", Master);
            PlayerPrefs.SetFloat("settings.ambience", Ambience);
            PlayerPrefs.SetFloat("settings.music", Music);
            PlayerPrefs.SetFloat("settings.effects", Effects);
            PlayerPrefs.SetFloat("settings.interface", Interface);
            PlayerPrefs.SetInt("settings.mute", Mute ? 1 : 0);
            PlayerPrefs.Save();
            Apply();
        }

        public static void Apply()
        {
            AudioListener.volume = Mute ? 0f : Master;
            if (_mixer == null) return;
            _mixer.SetFloat("AmbienceVolume", ToDb(Ambience));
            _mixer.SetFloat("MusicVolume", ToDb(Music));
            _mixer.SetFloat("EffectsVolume", ToDb(Effects));
            _mixer.SetFloat("InterfaceVolume", ToDb(Interface));
        }

        private static float ToDb(float linear) => linear <= 0.0001f ? -80f : Mathf.Log10(linear) * 20f;
    }
}
