using System.Collections.Generic;
using SecondCatch.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    /// <summary>Настройки звука, станций и экрана.</summary>
    public sealed class SettingsPanel : MonoBehaviour
    {
        private static SettingsPanel _instance;
        private Slider _master;
        private Slider _ambience;
        private Slider _music;
        private Slider _effects;
        private Slider _interface;
        private Toggle _mute;

        private readonly RectTransform[] _pages = new RectTransform[3];
        private readonly Button[] _tabs = new Button[3];
        private readonly Dictionary<StationAction, Text> _bindingLabels = new();
        private StationAction? _listening;
        private int _captureFrame;
        private Text _bindingHint;
        private Text _modeLabel;
        private Button _resolutionButton;
        private Text _resolutionLabel;
        private DisplayMode _mode;
        private Vector2Int _resolution;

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
            panel.pixelsPerUnitMultiplier = 5f;
            panel.color = Color.white;
            UiFactory.CreateText(pr, "Title", "Настройки", 40, TextAnchor.MiddleCenter, UiSprites.PanelInk, font)
                .rectTransform.anchoredPosition = new Vector2(0f, 225f);
            string[] titles = { "Звук", "Управление", "Экран" };
            for (int i = 0; i < titles.Length; i++)
            {
                int page = i;
                _pages[i] = new GameObject("Page" + i, typeof(RectTransform)).GetComponent<RectTransform>();
                _pages[i].SetParent(pr, false);
                UiFactory.Stretch(_pages[i]);
                _tabs[i] = UiFactory.CreateButton(pr, "Tab" + i, titles[i], new Vector2((i - 1) * 198f, 160f),
                    new Vector2(190f, 50f), () => OpenPage(page), 26, font);
            }

            var audio = _pages[0];
            _master = VolumeRow(audio, "Master", "Общая громкость", 96f, GameSettings.Master, font);
            _music = VolumeRow(audio, "Music", "Громкость музыки", 48f, GameSettings.Music, font);
            _ambience = VolumeRow(audio, "Ambience", "Громкость окружения", 0f, GameSettings.Ambience, font);
            _effects = VolumeRow(audio, "Effects", "Игровые звуки", -48f, GameSettings.Effects, font);
            _interface = VolumeRow(audio, "Interface", "Звуки интерфейса", -96f, GameSettings.Interface, font);
            _mute = UiFactory.CreateToggle(audio, "Mute", "Без звука", new Vector2(-110f, -155f),
                GameSettings.Mute, _ => SaveValues(), font, 26);
            _mute.GetComponentInChildren<Text>().color = UiSprites.PanelInk;

            BuildBindings(_pages[1], font);
            BuildDisplay(_pages[2], font);
            UiFactory.CreateButton(pr, "Close", "Закрыть", new Vector2(0f, -225f), new Vector2(240f, 50f), Hide, 30, font);
        }

        private void OpenPage(int index)
        {
            _listening = null;
            _bindingHint.text = "";
            for (int i = 0; i < _pages.Length; i++)
            {
                _pages[i].gameObject.SetActive(i == index);
                _tabs[i].interactable = i != index;
            }
            foreach (var entry in _bindingLabels)
                entry.Value.text = StationBindings.GetLabel(entry.Key);
        }

        private void BuildBindings(RectTransform page, Font font)
        {
            AddBinding(StationAction.LowerNet, "Опустить сеть", 96f);
            AddBinding(StationAction.RaiseNet, "Поднять сеть", 44f);
            AddBinding(StationAction.LowerSail, "Опустить парус", -8f);
            AddBinding(StationAction.RaiseSail, "Поднять парус", -60f);
            _bindingHint = UiFactory.CreateText(page, "BindingHint", "", 21, TextAnchor.MiddleCenter, UiSprites.PanelInk, font);
            _bindingHint.horizontalOverflow = HorizontalWrapMode.Wrap;
            _bindingHint.rectTransform.anchoredPosition = new Vector2(0f, -115f);
            _bindingHint.rectTransform.sizeDelta = new Vector2(580f, 55f);
            UiFactory.CreateButton(page, "Defaults", "По умолчанию", new Vector2(0f, -169f), new Vector2(300f, 44f),
                () => { StationBindings.ResetDefaults(); OpenPage(1); }, 24, font);

            void AddBinding(StationAction action, string title, float y)
            {
                Label(page, title, new Vector2(-145f, y), font);
                var button = UiFactory.CreateButton(page, action.ToString(), "", new Vector2(145f, y),
                    new Vector2(230f, 44f), () =>
                    {
                        OpenPage(1);
                        _listening = action;
                        _captureFrame = Time.frameCount;
                        _bindingLabels[action].text = "…";
                        _bindingHint.text = "Нажмите клавишу. Esc — отмена.";
                    }, 26, font);
                _bindingLabels.Add(action, button.GetComponentInChildren<Text>());
            }
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (GameplayInput.CancelPressed)
            {
                if (_listening.HasValue) OpenPage(1);
                else Hide();
                return;
            }
            if (!_listening.HasValue || keyboard == null || _captureFrame == Time.frameCount) return;
            foreach (var control in keyboard.allKeys)
            {
                if (!control.wasPressedThisFrame || control.keyCode == Key.Escape) continue;
                if (StationBindings.TryBind(_listening.Value, control.keyCode, out var error)) OpenPage(1);
                else _bindingHint.text = error;
                break;
            }
        }

        private void BuildDisplay(RectTransform page, Font font)
        {
            Label(page, "Режим окна", new Vector2(-145f, 75f), font);
            _modeLabel = UiFactory.CreateButton(page, "Mode", "", new Vector2(120f, 75f), new Vector2(340f, 50f),
                CycleMode, 25, font).GetComponentInChildren<Text>();
            Label(page, "Разрешение", new Vector2(-145f, 0f), font);
            _resolutionButton = UiFactory.CreateButton(page, "Resolution", "", new Vector2(120f, 0f), new Vector2(340f, 50f),
                CycleResolution, 25, font);
            _resolutionLabel = _resolutionButton.GetComponentInChildren<Text>();
            UiFactory.CreateButton(page, "ApplyDisplay", "Применить", new Vector2(0f, -105f), new Vector2(280f, 52f), () =>
            {
                DisplaySettings.Apply(_mode, _resolution);
                ReadDisplay();
            }, 28, font);
        }

        private void ReadDisplay()
        {
            _mode = DisplaySettings.Mode;
            _resolution = DisplaySettings.Resolution;
            RefreshDisplay();
        }

        private void CycleMode()
        {
            do { _mode = (DisplayMode)(((int)_mode + 1) % 4); }
            while (_mode == DisplayMode.Exclusive && !DisplaySettings.SupportsExclusive);
            RefreshDisplay();
        }

        private void CycleResolution()
        {
            var sizes = DisplaySettings.GetAvailableResolutions(_mode);
            for (int i = 0; i < sizes.Count; i++)
            {
                if (sizes[i] != _resolution) continue;
                _resolution = sizes[(i + 1) % sizes.Count];
                break;
            }
            RefreshDisplay();
        }

        private void RefreshDisplay()
        {
            var sizes = DisplaySettings.GetAvailableResolutions(_mode);
            bool supported = false;
            foreach (var size in sizes) if (size == _resolution) supported = true;
            if (!supported) _resolution = sizes[sizes.Count - 1];
            _modeLabel.text = _mode switch
            {
                DisplayMode.Windowed => "В окне",
                DisplayMode.Borderless => "Без рамки",
                DisplayMode.Exclusive => "Полноэкранный",
                _ => "Развёрнутое окно"
            };
            _resolutionButton.interactable = _mode != DisplayMode.Maximized && sizes.Count > 1;
            _resolutionLabel.text = _mode == DisplayMode.Maximized ? "Рабочий стол" : $"{_resolution.x} × {_resolution.y}";
        }

        private Slider VolumeRow(RectTransform parent, string name, string label, float y, float value, Font font)
        {
            Label(parent, label, new Vector2(-150f, y), font);
            return UiFactory.CreateSlider(parent, name, new Vector2(146f, y), new Vector2(254f, 24f),
                value, _ => SaveValues());
        }

        private void SaveValues() => GameSettings.Set(
            _master.value, _ambience.value, _music.value, _effects.value, _interface.value, _mute.isOn);

        private static void Label(RectTransform parent, string text, Vector2 pos, Font font)
        {
            var label = UiFactory.CreateText(parent, "Label", text, 26, TextAnchor.MiddleLeft, UiSprites.PanelInk, font);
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
            ReadDisplay();
            OpenPage(0);
        }
    }
}
