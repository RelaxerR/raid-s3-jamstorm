using SecondCatch.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SecondCatch.Application
{
    /// <summary>Главное меню: вертикальный список кнопок слева (layout как Witcher 3), видеофон и полноэкранные титры.</summary>
    public sealed class MainMenuController : MonoBehaviour
    {
        [SerializeField] private AudioClip _menuMusic;
        private Button _tutorial;
        private Button _continue;
        private GameObject _credits;
        private GameObject _menuVideo;
        private GameObject _creditsVideo;

        private void Awake() { Build(); }
        private void OnEnable() { Refresh(); }

        private void Build()
        {
            var canvas = UiFactory.CreateCanvas("MainMenuCanvas", 50);
            canvas.transform.SetParent(transform, false);
            var root = (RectTransform)canvas.transform;
            UiFactory.Stretch(root);
            var bg = UiFactory.CreatePanel(root, "Bg", Vector2.zero, Vector2.zero, new Color(0.04f, 0.06f, 0.08f, 1f));
            UiFactory.Stretch(bg.rectTransform);
            // Зацикленный видеофон меню без звука; музыка саунддизайнера — через MenuAudio (ГД 2026-12-09, #103).
            _menuVideo = PromoVideos.AttachBackgroundLoop("InMainMenu", root);
            MenuAudio.Play(_menuMusic);
            var title = UiFactory.CreateText(root, "Title", "ВТОРОЙ УЛОВ", 60, TextAnchor.MiddleLeft, new Color(0.9f, 0.85f, 0.7f));
            var tr = title.rectTransform;
            tr.anchorMin = tr.anchorMax = new Vector2(0f, 1f); tr.pivot = new Vector2(0f, 1f);
            tr.anchoredPosition = new Vector2(80f, -70f);

            _tutorial = LeftButton(root, "Tutorial", "Обучение", 150f, () => GameApplication.Instance?.StartTutorial());
            _continue = LeftButton(root, "Continue", "Продолжить", 70f, () => GameApplication.Instance?.ContinueAny());
            LeftButton(root, "NewGame", "Новая игра", -10f, () => GameApplication.Instance?.NewGame());
            LeftButton(root, "Settings", "Настройки", -90f, () => SettingsPanel.Show());
            LeftButton(root, "Credits", "Разработчики", -170f, OpenCredits);
            LeftButton(root, "Exit", "Выход из игры", -250f, () => UnityEngine.Application.Quit());

            // Титры на полный экран: видеофон InTitle, возврат по ESC или кнопкой слева сверху (ГД 2026-12-09).
            _credits = UiFactory.CreatePanel(root, "Credits", Vector2.zero, Vector2.zero, new Color(0.04f, 0.06f, 0.08f, 1f)).gameObject;
            var cr = (RectTransform)_credits.transform;
            UiFactory.Stretch(cr);
            var shade = UiFactory.CreatePanel(cr, "CreditsShade", Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.55f));
            UiFactory.Stretch(shade.rectTransform);
            // Список и порядок строк согласованы ГД 2026-12-09 (#101).
            var text = UiFactory.CreateText(cr, "CreditsText",
                "Разработчики\n\nJamstorm\n\n"
                + "Вячеслав Хазов — идея, геймдизайн, архитектура, программирование, промо\n"
                + "Вячеслав Киселёв (RelaxerR) — программирование\n"
                + "Артём Володских — окружение уровня, модель лодки, станция паруса\n"
                + "Никита Лебедев — персонажи: рыбак и экипаж, разновидности рыбы, морской дух\n"
                + "Никита Григорьев — пропсы: гарпун и бочки\n"
                + "Ольга Лунева — 2D-ассеты и UI\n"
                + "Антон Кармацкий — звук и музыка\n"
                + "Марина Лебоутова — геймдизайн, промо-материалы\n\n"
                + "Raid3 · 2026", 22, TextAnchor.UpperLeft, Color.white);
            // Текст слева, блок в правом верхнем углу с отступами 50 px (ГД 2026-12-10).
            var textRect = text.rectTransform;
            textRect.anchorMin = textRect.anchorMax = new Vector2(1f, 1f);
            textRect.pivot = new Vector2(1f, 1f);
            textRect.anchoredPosition = new Vector2(-50f, -50f);
            textRect.sizeDelta = new Vector2(760f, 640f);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            // Логотипы myindie под блоком текста; логотип Raid ГД передаст отдельно.
            var dino = new GameObject("LogoMyindieDino", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            dino.transform.SetParent(cr, false);
            var dinoRect = (RectTransform)dino.transform;
            dinoRect.anchorMin = dinoRect.anchorMax = new Vector2(1f, 1f);
            dinoRect.pivot = new Vector2(1f, 1f);
            dinoRect.anchoredPosition = new Vector2(-158f, -702f);
            dinoRect.sizeDelta = new Vector2(96f, 96f);
            dino.GetComponent<UnityEngine.UI.Image>().sprite = UiSprites.Get("logo_myindie_dino");
            var mark = new GameObject("LogoMyindieMark", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            mark.transform.SetParent(cr, false);
            var markRect = (RectTransform)mark.transform;
            markRect.anchorMin = markRect.anchorMax = new Vector2(1f, 1f);
            markRect.pivot = new Vector2(1f, 1f);
            markRect.anchoredPosition = new Vector2(-50f, -702f);
            markRect.sizeDelta = new Vector2(96f, 96f);
            mark.GetComponent<UnityEngine.UI.Image>().sprite = UiSprites.Get("logo_myindie_light");
            var back = UiFactory.CreateButton(cr, "Back", "← В меню", Vector2.zero, new Vector2(220f, 52f), CloseCredits);
            var backRect = (RectTransform)back.transform;
            backRect.anchorMin = backRect.anchorMax = new Vector2(0f, 1f);
            backRect.pivot = new Vector2(0f, 1f);
            backRect.anchoredPosition = new Vector2(24f, -24f);
            _credits.SetActive(false);
        }

        private void OpenCredits()
        {
            if (_credits == null) return;
            // Видео меню замолкает и останавливается; музыка плавно затухает (ГД 2026-12-09).
            PromoVideos.StopAllBackgrounds();
            _credits.SetActive(true);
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

        private Button LeftButton(RectTransform root, string name, string label, float y, UnityAction onClick)
        {
            var button = UiFactory.CreateButton(root, name, label, Vector2.zero, new Vector2(380f, 56f), onClick, 30);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(80f, y);
            var text = button.GetComponentInChildren<Text>();
            if (text != null) text.alignment = TextAnchor.MiddleLeft;
            return button;
        }

        private void Refresh()
        {
            var app = GameApplication.Instance;
            if (_continue != null) _continue.interactable = app != null && (app.Session != null || SaveSystem.HasSave);
            if (_tutorial != null)
            {
                var img = _tutorial.GetComponent<Image>();
                if (img != null) img.color = SaveSystem.TutorialDone
                    ? new Color(0.1f, 0.1f, 0.12f, 0.6f)
                    : new Color(0.32f, 0.27f, 0.14f, 0.95f);
            }
        }

        public void NewGame() { GameApplication.Instance?.NewGame(); }
        public void ContinueGame() { GameApplication.Instance?.ContinueAny(); }
    }
}
