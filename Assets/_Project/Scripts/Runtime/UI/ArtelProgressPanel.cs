using SecondCatch.Application;
using SecondCatch.Solo;
using UnityEngine;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    /// <summary>Панель цели «Лестница к артели» (ГД 2026-12-08, F2): видимые вехи прогресса к хозяину артели.</summary>
    public sealed class ArtelProgressPanel : MonoBehaviour
    {
        private GameObject _root;
        private Text _body;

        public static void Ensure()
        {
            if (Object.FindFirstObjectByType<ArtelProgressPanel>() != null) return;
            var go = new GameObject("ArtelProgressPanel");
            DontDestroyOnLoad(go);
            go.AddComponent<ArtelProgressPanel>().Build();
        }

        private void Build()
        {
            var canvas = UiFactory.CreateCanvas("ArtelCanvas", 490);
            canvas.transform.SetParent(transform, false);
            _root = canvas.gameObject;
            var root = (RectTransform)_root.transform;
            UiFactory.Stretch(root);
            var panel = UiFactory.CreatePanel(root, "ArtelPanel", Vector2.zero, new Vector2(460f, 420f),
                new Color(0.06f, 0.07f, 0.1f, 0.97f));
            var pr = panel.rectTransform;
            UiFactory.CreateText(pr, "Title", "Путь к артели · F2", 24, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.5f))
                .rectTransform.anchoredPosition = new Vector2(0f, 180f);
            _body = UiFactory.CreateText(pr, "Body", "", 18, TextAnchor.UpperLeft, Color.white);
            _body.rectTransform.anchoredPosition = new Vector2(0f, -20f);
            _body.rectTransform.sizeDelta = new Vector2(420f, 320f);
            _root.SetActive(false);
        }

        private void Update()
        {
            if (UnityEngine.Input.GetKeyDown(KeyCode.F2) && _root != null)
            {
                bool show = !_root.activeSelf;
                _root.SetActive(show);
                if (show) Render();
            }
            if (_root != null && _root.activeSelf) Render();
        }

        private void Render()
        {
            var s = GameApplication.Instance != null && !GameApplication.Instance.IsLoading
                ? GameApplication.Instance.Session : null;
            if (s == null || _body == null) return;
            int hired = 0;
            foreach (var m in CrewRoster.All) if (s.IsHired(m.Id)) hired++;
            bool shipMax = s.Boat.ShipTier >= BoatState.MaxShipTier;
            bool trophy = s.CrimsonFins > 0;
            bool done = shipMax && trophy;
            _body.text =
                $"Контракты сданы: {s.ContractsDelivered}/{FishContract.StageCount}\n"
                + $"Корабль: {BoatState.TierNames[s.Boat.ShipTier]} {(shipMax ? "✓" : "→ Шхуна")}\n"
                + $"Экипаж нанят: {hired}/{CrewRoster.All.Length}\n"
                + $"Гарпун: {(s.HarpoonOwned ? "куплен ✓" : "нет")}\n"
                + $"Багряные плавники: {s.CrimsonFins} {(trophy ? "✓" : "")}\n"
                + $"Чешуя: {s.Scales}\n\n"
                + (done ? "★ Вы — хозяин артели! ★"
                        : "Цель: Шхуна + багряный трофей.\nЛовите рыбу, сдавайте контракты,\nнанимайте экипаж и растите до артели.");
        }
    }
}
