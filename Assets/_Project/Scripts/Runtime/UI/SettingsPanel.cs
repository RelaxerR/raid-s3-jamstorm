using UnityEngine;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    /// <summary>Настройки громкости игры и звуковых шин.</summary>
    public sealed class SettingsPanel : MonoBehaviour
    {
        private static SettingsPanel _instance;
        private Slider _master;
        private Slider _ambience;
        private Slider _music;
        private Slider _effects;
        private Slider _interface;
        private Toggle _mute;

        public static bool IsOpen => _instance != null && _instance.gameObject.activeSelf;

        public static void Show()
        {
            if (_instance == null)
            {
                var canvas = UiFactory.CreateCanvas("SettingsCanvas", 300);
                DontDestroyOnLoad(canvas.gameObject);
                _instance = canvas.gameObject.AddComponent<SettingsPanel>();
                _instance.Build();
            }
            _instance.gameObject.SetActive(true);
            _instance.Refresh();
        }

        public static void Hide()
        {
            if (_instance != null) _instance.gameObject.SetActive(false);
        }

        private void Build()
        {
            var font = UiFactory.GetFont("Templegarten");
            var root = (RectTransform)transform;
            UiFactory.Stretch(root);
            var dim = UiFactory.CreatePanel(root, "Dim", Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.6f));
            UiFactory.Stretch(dim.rectTransform);
            dim.raycastTarget = true;
            // Структура v0.3.4 (5 шин громкости) + шрифт Templegarten ГД 2026-12-10.
            var panel = UiFactory.CreatePanel(root, "Panel", Vector2.zero, new Vector2(700f, 580f), new Color(0.05f, 0.05f, 0.07f, 0.97f));
            var pr = panel.rectTransform;
            // Задний фон настроек — панельный скин ГД (2026-12-10).
            UiSprites.Apply(panel, "panel_bg");
            panel.type = Image.Type.Sliced;
            panel.color = Color.white;
            UiFactory.CreateText(pr, "Title", "Настройки", 40, TextAnchor.MiddleCenter, Color.white, font)
                .rectTransform.anchoredPosition = new Vector2(0f, 205f);

            _master = VolumeRow(pr, "Master", "Общая громкость", 140f, GameSettings.Master, font);
            _music = VolumeRow(pr, "Music", "Громкость музыки", 85f, GameSettings.Music, font);
            _ambience = VolumeRow(pr, "Ambience", "Громкость окружения", 30f, GameSettings.Ambience, font);
            _effects = VolumeRow(pr, "Effects", "Игровые звуки", -25f, GameSettings.Effects, font);
            _interface = VolumeRow(pr, "Interface", "Звуки интерфейса", -80f, GameSettings.Interface, font);
            _mute = UiFactory.CreateToggle(pr, "Mute", "Без звука", new Vector2(-130f, -135f),
                GameSettings.Mute, _ => SaveValues(), font, 30);
            UiFactory.CreateButton(pr, "Close", "Закрыть", new Vector2(0f, -205f), new Vector2(240f, 50f), Hide, 30, font);
        }

        private Slider VolumeRow(RectTransform parent, string name, string label, float y, float value, Font font)
        {
            Label(parent, label, new Vector2(-150f, y), font);
            return UiFactory.CreateSlider(parent, name, new Vector2(135f, y), new Vector2(275f, 24f),
                value, _ => SaveValues());
        }

        private void SaveValues() => GameSettings.Set(
            _master.value, _ambience.value, _music.value, _effects.value, _interface.value, _mute.isOn);

        private static void Label(RectTransform parent, string text, Vector2 pos, Font font)
        {
            var label = UiFactory.CreateText(parent, "Label", text, 30, TextAnchor.MiddleLeft, Color.white, font);
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            label.rectTransform.anchoredPosition = pos;
            label.rectTransform.sizeDelta = new Vector2(280f, 30f);
        }

        private void Refresh()
        {
            _master.SetValueWithoutNotify(GameSettings.Master);
            _effects.SetValueWithoutNotify(GameSettings.Effects);
            _interface.SetValueWithoutNotify(GameSettings.Interface);
            _ambience.SetValueWithoutNotify(GameSettings.Ambience);
            _music.SetValueWithoutNotify(GameSettings.Music);
            _mute.SetIsOnWithoutNotify(GameSettings.Mute);
        }
    }
}
