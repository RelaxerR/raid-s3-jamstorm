using SecondCatch.UI;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SecondCatch.Application
{
    /// <summary>Главное меню: вертикальный список кнопок слева (layout как Witcher 3), видеофон и полноэкранные титры.</summary>
    public sealed class MainMenuController : MonoBehaviour
    {
        [SerializeField] private AudioClip _menuMusic;
        [SerializeField] private AudioMixerGroup _musicGroup;
        private Button _continue;
        private GameObject _credits;
        private RectTransform _menuControls;
        private ScrollRect _creditScroll;
        private GameObject _menuVideo;
        private GameObject _creditsVideo;

        private void Awake() { Build(); }
        private void OnEnable() { Refresh(); }

        private void Start()
        {
            GameSettings.RegisterMixer(_musicGroup != null ? _musicGroup.audioMixer : null);
            MenuAudio.Play(_menuMusic, _musicGroup);
        }

        private void Build()
        {
            var canvas = UiFactory.CreateCanvas("MainMenuCanvas", 50);
            canvas.transform.SetParent(transform, false);
            var root = (RectTransform)canvas.transform;
            UiFactory.Stretch(root);
            var bg = UiFactory.CreatePanel(root, "Bg", Vector2.zero, Vector2.zero, new Color(0.04f, 0.06f, 0.08f, 1f));
            UiFactory.Stretch(bg.rectTransform);
            // Озвученный видеофон меню (ГД 2026-12-10); музыка саунддизайнера — через MenuAudio.
            _menuVideo = PromoVideos.AttachBackgroundLoop("InMainMenu", root, true, _musicGroup);
            _menuControls = new GameObject("MenuControls", typeof(RectTransform)).GetComponent<RectTransform>();
            _menuControls.SetParent(root, false);
            UiFactory.Stretch(_menuControls);
            var font = UiFactory.GetFont("Templegarten");
            var title = UiFactory.CreateText(_menuControls, "Title", "ВТОРОЙ УЛОВ", 80, TextAnchor.MiddleCenter, new Color(0.9f, 0.85f, 0.7f), font);
            title.fontSize = 80;
            title.gameObject.AddComponent<UiFontSize>().size = 80;
            var tr = title.rectTransform;
            tr.anchorMin = tr.anchorMax = new Vector2(0f, 1f); tr.pivot = new Vector2(0.5f, 1f);
            // Центр лесенки кнопок: средний X кнопок 79.6 + половина ширины кнопки 190 (ГД 2026-12-10).
            tr.anchoredPosition = new Vector2(269.6f, -256.5f);
            tr.sizeDelta = new Vector2(760f, 100f);

            LeftButton(_menuControls, "Tutorial", "Обучение", new Vector2(84.7f, 67f), () => GameApplication.Instance?.StartTutorial(), font);
            _continue = LeftButton(_menuControls, "Continue", "Продолжить", new Vector2(56.8f, -5f), () => GameApplication.Instance?.ContinueAny(), font);
            LeftButton(_menuControls, "NewGame", "Новая игра", new Vector2(84.6f, -77.9f), () => GameApplication.Instance?.NewGame(), font);
            LeftButton(_menuControls, "Settings", "Настройки", new Vector2(80.1f, -157.8f), () => SettingsPanel.Show(), font);
            LeftButton(_menuControls, "Credits", "Разработчики", new Vector2(59.6f, -227.2f), OpenCredits, font);
            LeftButton(_menuControls, "Exit", "Выход из игры", new Vector2(111.7f, -305.4f), () => UnityEngine.Application.Quit(), font);

            // Титры на полный экран: видеофон InTitle, возврат по ESC или кнопкой слева сверху (ГД 2026-12-09).
            _credits = UiFactory.CreatePanel(root, "Credits", Vector2.zero, Vector2.zero, new Color(0.04f, 0.06f, 0.08f, 1f)).gameObject;
            var cr = (RectTransform)_credits.transform;
            UiFactory.Stretch(cr);
            var shade = UiFactory.CreatePanel(cr, "CreditsShade", Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.55f));
            UiFactory.Stretch(shade.rectTransform);
            BuildCredits(cr, font);
            var back = UiFactory.CreateButton(cr, "Back", "В меню", Vector2.zero, new Vector2(220f, 52f), CloseCredits, 30, font);
            var backRect = (RectTransform)back.transform;
            backRect.anchorMin = backRect.anchorMax = new Vector2(0f, 1f);
            backRect.pivot = new Vector2(0f, 1f);
            backRect.anchoredPosition = new Vector2(30.9f, -60f);
            _credits.SetActive(false);
        }

        private void BuildCredits(RectTransform root, Font font)
        {
            // Подложка титров не нужна — текст читаем сам по себе (ГД 2026-12-10).
            var viewport = UiFactory.CreatePanel(root, "CreditsViewport", Vector2.zero, Vector2.zero,
                new Color(0f, 0f, 0f, 0f)).rectTransform;
            viewport.anchorMin = new Vector2(0.42f, 0f);
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(0f, 50f);
            viewport.offsetMax = new Vector2(-50f, -50f);
            viewport.gameObject.AddComponent<RectMask2D>();

            var content = new GameObject("CreditsContent", typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(viewport, false);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            content.anchoredPosition = Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(28, 28, 24, 24);
            // Логотипы под текстом с отступом 30 px (ГД 2026-12-10).
            layout.spacing = 30f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Список и порядок строк согласованы ГД 2026-12-09 (#101), формулировки обновлены ГД 2026-12-10.
            var text = UiFactory.CreateText(content, "CreditsText",
                "Разработчики\n\nJamstorm\n\n"
                + "Вячеслав Хазов — идея, геймдизайн, архитектура, программирование, промо\n"
                + "Вячеслав Киселёв (RelaxerR) — программирование, дизайн\n"
                + "Артём Володских — ассет уровня, модель лодки, станция паруса\n"
                + "Никита Лебедев — персонажи: рыбак и экипаж, разновидности рыбы, морской дух, станция гарпуна, станция сети\n"
                + "Никита Григорьев — пропсы: гарпун и бочки\n"
                + "Ольга Лунева — 2D-ассеты и UI\n"
                + "Антон Кармацкий — звук и музыка\n"
                + "Марина Лебоутова — геймдизайн, промо-материалы\n\n"
                + "Raid3 · 2 0 2 6", 30, TextAnchor.UpperRight, Color.white, font);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;

            var logos = new GameObject("CreditsLogos", typeof(RectTransform), typeof(LayoutElement));
            logos.transform.SetParent(content, false);
            logos.GetComponent<LayoutElement>().preferredHeight = 96f;
            AddCreditsLogo(logos.transform, "logo_myindie_dino", -108f);
            AddCreditsLogo(logos.transform, "logo_myindie_light", 0f);
            // Логотип Raid3 появится в ряду автоматически, когда ГД положит logo_raid3.png в UI/Resources.
            if (UiSprites.Get("logo_raid3") != null) AddCreditsLogo(logos.transform, "logo_raid3", -216f);

            _creditScroll = viewport.gameObject.AddComponent<ScrollRect>();
            _creditScroll.viewport = viewport;
            _creditScroll.content = content;
            _creditScroll.horizontal = false;
            _creditScroll.movementType = ScrollRect.MovementType.Clamped;
            _creditScroll.scrollSensitivity = 36f;
        }

        private static void AddCreditsLogo(Transform parent, string sprite, float x)
        {
            var logo = new GameObject(sprite, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            logo.transform.SetParent(parent, false);
            var rect = logo.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(x, 0f);
            rect.sizeDelta = new Vector2(96f, 96f);
            logo.sprite = UiSprites.Get(sprite);
            logo.preserveAspect = true;
            logo.raycastTarget = false;
        }

        private void OpenCredits()
        {
            if (_credits == null) return;
            // Видео меню замолкает и останавливается; музыка плавно затухает (ГД 2026-12-09).
            PromoVideos.StopAllBackgrounds();
            _menuControls.gameObject.SetActive(false);
            _credits.SetActive(true);
            Canvas.ForceUpdateCanvases();
            _creditScroll.verticalNormalizedPosition = 1f;
            if (_creditsVideo == null)
            {
                _creditsVideo = PromoVideos.AttachBackgroundLoop("InTitle", (RectTransform)_credits.transform);
                if (_creditsVideo != null) _creditsVideo.transform.SetAsFirstSibling();
            }
            MenuAudio.FadeTo(0f, 0.8f);
        }

        private void CloseCredits()
        {
            if (_credits == null) return;
            _credits.SetActive(false);
            _menuControls.gameObject.SetActive(true);
            if (_creditsVideo != null) { Destroy(_creditsVideo); _creditsVideo = null; }
            if (_menuVideo != null) _menuVideo.SetActive(true);
            MenuAudio.FadeTo(1f, 0.8f);
        }

        private void Update()
        {
            if (_credits != null && _credits.activeSelf
                && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                CloseCredits();
        }

        private Button LeftButton(RectTransform root, string name, string label, Vector2 pos, UnityAction onClick, Font font)
        {
            var button = UiFactory.CreateButton(root, name, label, Vector2.zero, new Vector2(380f, 56f), onClick, 30, font);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = pos;
            return button;
        }

        private void Refresh()
        {
            var app = GameApplication.Instance;
            if (_continue != null) _continue.interactable = app != null && (app.Session != null || SaveSystem.HasSave);
            // Кнопка «Обучение» всегда белая (FFFFFF, альфа 255) — решение ГД 2026-12-10.
        }

        public void NewGame() { GameApplication.Instance?.NewGame(); }
        public void ContinueGame() { GameApplication.Instance?.ContinueAny(); }
    }
}
