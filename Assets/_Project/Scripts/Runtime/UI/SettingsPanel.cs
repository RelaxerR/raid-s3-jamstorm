using UnityEngine;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    /// <summary>Попап настроек по центру: слайдеры окружения/музыки и mute.</summary>
    public sealed class SettingsPanel : MonoBehaviour
    {
        private static SettingsPanel _instance;
        private Slider _ambience;
        private Slider _music;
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
            // Координаты ГД 2026-12-10 (Play-подбор): панель pivot Bottom Left, дети относительно центра панели.
            var panel = UiFactory.CreatePanel(root, "Panel", new Vector2(-390.5f, -206f), new Vector2(620f, 380f), new Color(0.08f, 0.08f, 0.1f, 0.97f));
            var pr = panel.rectTransform;
            pr.pivot = new Vector2(0f, 0f);
            UiFactory.CreateText(pr, "Title", "Настройки", 40, TextAnchor.MiddleCenter, Color.white, font)
                .rectTransform.anchoredPosition = new Vector2(0f, 150f);

            Label(pr, "Громкость окружения", new Vector2(-150f, 9.2f), font);
            _ambience = UiFactory.CreateSlider(pr, "Ambience", new Vector2(255.5f, 9.2f), new Vector2(300f, 24f),
                GameSettings.Ambience, v => GameSettings.Set(v, GameSettings.Music, GameSettings.Mute));
            Label(pr, "Громкость музыки", new Vector2(-150f, -46.7f), font);
            _music = UiFactory.CreateSlider(pr, "Music", new Vector2(255.5f, -46.7f), new Vector2(300f, 24f),
                GameSettings.Music, v => GameSettings.Set(GameSettings.Ambience, v, GameSettings.Mute));
            _mute = UiFactory.CreateToggle(pr, "Mute", "Без звука", new Vector2(-40.5f, -111.9f),
                GameSettings.Mute, m => GameSettings.Set(GameSettings.Ambience, GameSettings.Music, m), font, 30);
            var muteLabel = _mute.GetComponentInChildren<Text>();
            if (muteLabel != null) muteLabel.rectTransform.anchoredPosition = new Vector2(188.3f, 0f);
            UiFactory.CreateButton(pr, "Close", "Закрыть", new Vector2(80.5f, -168.6f), new Vector2(240f, 50f), Hide, 30, font);
        }

        private static void Label(RectTransform parent, string text, Vector2 pos, Font font)
        {
            var label = UiFactory.CreateText(parent, "Label", text, 30, TextAnchor.MiddleLeft, Color.white, font);
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            label.rectTransform.anchoredPosition = pos;
            label.rectTransform.sizeDelta = new Vector2(280f, 30f);
        }

        private void Refresh()
        {
            _ambience.SetValueWithoutNotify(GameSettings.Ambience);
            _music.SetValueWithoutNotify(GameSettings.Music);
            _mute.SetIsOnWithoutNotify(GameSettings.Mute);
        }
    }
}
