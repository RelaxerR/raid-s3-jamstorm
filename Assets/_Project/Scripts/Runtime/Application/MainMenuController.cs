using SecondCatch.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace SecondCatch.Application
{
    /// <summary>Главное меню: вертикальный список кнопок слева (layout как Witcher 3), без арт-визуала.</summary>
    public sealed class MainMenuController : MonoBehaviour
    {
        private Button _tutorial;
        private Button _continue;
        private GameObject _credits;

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
            // Зацикленный видеофон меню без звука (ГД 2026-12-09, #103); музыка саунддизайнера играет отдельно.
            PromoVideos.AttachBackgroundLoop("InMainMenu", root);
            var title = UiFactory.CreateText(root, "Title", "ВТОРОЙ УЛОВ", 60, TextAnchor.MiddleLeft, new Color(0.9f, 0.85f, 0.7f));
            var tr = title.rectTransform;
            tr.anchorMin = tr.anchorMax = new Vector2(0f, 1f); tr.pivot = new Vector2(0f, 1f);
            tr.anchoredPosition = new Vector2(80f, -70f);

            _tutorial = LeftButton(root, "Tutorial", "Обучение", 150f, () => GameApplication.Instance?.StartTutorial());
            _continue = LeftButton(root, "Continue", "Продолжить", 70f, () => GameApplication.Instance?.ContinueAny());
            LeftButton(root, "NewGame", "Новая игра", -10f, () => GameApplication.Instance?.NewGame());
            LeftButton(root, "Settings", "Настройки", -90f, () => SettingsPanel.Show());
            LeftButton(root, "Credits", "Разработчики", -170f, () => { if (_credits != null) _credits.SetActive(true); });
            LeftButton(root, "Exit", "Выход из игры", -250f, () => UnityEngine.Application.Quit());

            _credits = UiFactory.CreatePanel(root, "Credits", Vector2.zero, new Vector2(880f, 540f), new Color(0.08f, 0.08f, 0.1f, 0.98f)).gameObject;
            var cr = (RectTransform)_credits.transform;
            // Зацикленный видеофон титров без звука + затемнение для читаемости строк (ГД 2026-12-09, #103).
            PromoVideos.AttachBackgroundLoop("InTitle", cr);
            var shade = UiFactory.CreatePanel(cr, "CreditsShade", Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.45f));
            UiFactory.Stretch(shade.rectTransform);
            // Список и порядок строк согласованы ГД 2026-12-09 (#101).
            UiFactory.CreateText(cr, "CreditsText",
                "Разработчики\n\nJamstorm\n\n"
                + "Вячеслав Хазов — идея, геймдизайн, архитектура, программирование, промо\n"
                + "Вячеслав Киселёв (RelaxerR) — программирование\n"
                + "Артём Володских — окружение уровня, модель лодки, станция паруса\n"
                + "Никита Лебедев — персонажи: рыбак и экипаж, разновидности рыбы, морской дух\n"
                + "Никита Григорьев — пропсы: гарпун и бочки\n"
                + "Ольга Лунева — 2D-ассеты и UI\n"
                + "Антон Кармацкий — звук и музыка\n"
                + "Марина Лебоутова — геймдизайн, промо-материалы\n\n"
                + "Raid3 · 2026", 20, TextAnchor.MiddleCenter, Color.white)
                .rectTransform.anchoredPosition = new Vector2(0f, 30f);
            UiFactory.CreateButton(cr, "Close", "Закрыть", new Vector2(0f, -232f), new Vector2(220f, 48f), () => _credits.SetActive(false));
            _credits.SetActive(false);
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
