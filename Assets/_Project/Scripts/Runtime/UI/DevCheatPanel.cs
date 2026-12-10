using SecondCatch.Application;
using SecondCatch.Solo;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    /// <summary>Чит-панель разработчика (ГД 2026-12-08): F1 — валюты/апгрейды/найм/контракты/трюм для быстрой проверки механик.</summary>
    public sealed class DevCheatPanel : MonoBehaviour
    {
        private GameObject _root;

        public static void Ensure()
        {
            if ((!Debug.isDebugBuild && !UnityEngine.Application.isEditor)
                || Object.FindFirstObjectByType<DevCheatPanel>() != null) return;
            var go = new GameObject("DevCheatPanel");
            DontDestroyOnLoad(go);
            go.AddComponent<DevCheatPanel>().Build();
        }

        private void Build()
        {
            var canvas = UiFactory.CreateCanvas("DevCheatCanvas", 500);
            canvas.transform.SetParent(transform, false);
            _root = canvas.gameObject;
            var root = (RectTransform)_root.transform;
            UiFactory.Stretch(root);
            var panel = UiFactory.CreatePanel(root, "DevPanel", Vector2.zero, new Vector2(420f, 560f),
                new Color(0.05f, 0.05f, 0.08f, 0.97f));
            var pr = panel.rectTransform;
            UiFactory.CreateText(pr, "Title", "ЧИТЫ · F1", 24, TextAnchor.MiddleCenter, Color.yellow)
                .rectTransform.anchoredPosition = new Vector2(0f, 250f);
            float y = 200f;
            Btn(pr, "+1000 монет", ref y, () => S()?.CheatCoins(1000));
            Btn(pr, "+10 плавников", ref y, () => S()?.CheatFins(10));
            Btn(pr, "+10 чешуи", ref y, () => S()?.CheatScales(10));
            Btn(pr, "+10 древесины", ref y, () => S()?.AddWood(10));
            Btn(pr, "Открыть гарпун", ref y, () => S()?.CheatUnlockHarpoon());
            Btn(pr, "Макс. апгрейды + бочки", ref y, () => S()?.CheatMaxUpgrades());
            Btn(pr, "Нанять весь экипаж", ref y, () => S()?.CheatHireAll());
            Btn(pr, "Заполнить бочки (дух)", ref y, () => S()?.CheatFillCargo());
            Btn(pr, "Подготовить сдачу контракта", ref y, () => S()?.CheatCompleteContract());
            Btn(pr, "Закрыть", ref y, () => _root.SetActive(false));
            _root.SetActive(false);
        }

        private SoloGameSession S() => GameApplication.Instance != null && !GameApplication.Instance.IsLoading
            ? GameApplication.Instance.Session : null;

        private void Btn(RectTransform pr, string label, ref float y, UnityAction action)
        {
            UiFactory.CreateButton(pr, label, label, new Vector2(0f, y), new Vector2(380f, 40f), action);
            y -= 46f;
        }

        private void Update()
        {
            if (UnityEngine.Input.GetKeyDown(KeyCode.F1) && _root != null) _root.SetActive(!_root.activeSelf);
        }
    }
}
