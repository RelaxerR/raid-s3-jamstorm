using SecondCatch.Application;
using SecondCatch.Input;
using UnityEngine;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    /// <summary>ESC-пауза в рейсе: Продолжить / Вернуться в порт (с подтверждением) / Настройки / В главное меню.</summary>
    [DefaultExecutionOrder(-100)]
    public sealed class PauseMenu : MonoBehaviour
    {
        public static bool IsPaused { get; private set; }
        private static PauseMenu _instance;
        private GameObject _root;
        private GameObject _confirm;
        private Text _toPortLabel;
        private Button _toPort;

        public static void Ensure()
        {
            if (_instance != null) return;
            var go = new GameObject("PauseMenu");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<PauseMenu>();
            _instance.Build();
            _instance.ApplyOpen(false);
        }

        public static void Close()
        {
            if (_instance != null) _instance.ApplyOpen(false);
        }

        private void Build()
        {
            var canvas = UiFactory.CreateCanvas("PauseCanvas", 150);
            canvas.transform.SetParent(transform, false);
            _root = canvas.gameObject;
            var root = (RectTransform)_root.transform;
            UiFactory.Stretch(root);
            var dim = UiFactory.CreatePanel(root, "Dim", Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.6f));
            UiFactory.Stretch(dim.rectTransform);
            dim.raycastTarget = true;
            var panel = UiFactory.CreatePanel(root, "Panel", Vector2.zero, new Vector2(480f, 440f), new Color(0.08f, 0.08f, 0.1f, 0.97f));
            var pr = panel.rectTransform;
            UiFactory.CreateText(pr, "Title", "Пауза", 32, TextAnchor.MiddleCenter, Color.white)
                .rectTransform.anchoredPosition = new Vector2(0f, 180f);
            UiFactory.CreateButton(pr, "Resume", "Продолжить", new Vector2(0f, 95f), new Vector2(380f, 54f), () => ApplyOpen(false));
            _toPort = UiFactory.CreateButton(pr, "ToPort", "Вернуться в порт", new Vector2(0f, 25f), new Vector2(380f, 54f),
                () => { if (InTutorial()) { GameApplication.Instance?.RestartTutorial(); ApplyOpen(false); } else _confirm.SetActive(true); });
            _toPortLabel = _toPort.GetComponentInChildren<Text>();
            UiFactory.CreateButton(pr, "Settings", "Настройки", new Vector2(0f, -45f), new Vector2(380f, 54f), () => SettingsPanel.Show());
            UiFactory.CreateButton(pr, "ToMenu", "В главное меню", new Vector2(0f, -115f), new Vector2(380f, 54f),
                () => GameApplication.Instance?.OpenMenu());

            _confirm = UiFactory.CreatePanel(root, "Confirm", Vector2.zero, new Vector2(520f, 220f), new Color(0.1f, 0.08f, 0.08f, 0.98f)).gameObject;
            var cr = (RectTransform)_confirm.transform;
            UiFactory.CreateText(cr, "ConfirmText", "Вернуться в порт? Груз рейса будет потерян.", 24, TextAnchor.MiddleCenter, Color.white)
                .rectTransform.anchoredPosition = new Vector2(0f, 45f);
            UiFactory.CreateButton(cr, "Yes", "Да, вернуться", new Vector2(-120f, -45f), new Vector2(220f, 50f),
                () => { _confirm.SetActive(false); GameApplication.Instance?.ReturnToPortFromPause(); });
            UiFactory.CreateButton(cr, "No", "Отмена", new Vector2(120f, -45f), new Vector2(220f, 50f),
                () => _confirm.SetActive(false));
            _confirm.SetActive(false);
        }

        private void Update()
        {
            if (!GameplayInput.CancelPressed) return;
            if (SettingsPanel.IsOpen) return; // Settings handles Escape, including a pending rebind.
            if (GameApplication.Instance?.CanPause != true
                || UnityEngine.Object.FindAnyObjectByType<TutorialController>()?.IsModalOpen == true) return;
            if (_confirm.activeSelf) { _confirm.SetActive(false); return; }
            // ESC у станции сначала выводит игрока из неё: пауза не перехватывает этот кадр,
            // иначе Time.timeScale=0 замораживает выход со станции и ввод в рейсе.
            var player = UnityEngine.Object.FindFirstObjectByType<Player.PlayerController>();
            if (player != null && player.ActiveStation != null) return;
            ApplyOpen(!IsPaused);
        }

        private void ApplyOpen(bool open)
        {
            IsPaused = open;
            if (_root != null) _root.SetActive(open);
            if (open && _toPortLabel != null) _toPortLabel.text = InTutorial() ? "Перезапустить обучение" : "Вернуться в порт";
            if (open && _toPort != null) _toPort.gameObject.SetActive(InTutorial() || GameApplication.Instance.CanReturnToPortFromPause);
            if (!open)
            {
                if (_confirm != null) _confirm.SetActive(false);
                SettingsPanel.Hide();
            }
            Time.timeScale = open ? 0f : 1f;
        }

        // В обучении кнопка перезапускает обучение, а не возвращает в порт (ГД 2026-12-08).
        private static bool InTutorial() => UnityEngine.Object.FindFirstObjectByType<TutorialController>(FindObjectsInactive.Include) != null;

        private void OnDestroy()
        {
            if (_instance == this) { IsPaused = false; Time.timeScale = 1f; _instance = null; }
        }
    }
}
