using SecondCatch.Fishing;
using SecondCatch.Solo;
using UnityEngine;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    /// <summary>Показывает груз и дополнительные индикаторы при поступлении данных.</summary>
    public sealed class FutureGameplayIndicators : MonoBehaviour
    {
        [SerializeField] private Text _cargo;
        [SerializeField] private Image _cargoFill;
        [SerializeField] private Text _wood;
        [SerializeField] private Text _tension;
        [SerializeField] private Text _reeling;
        [SerializeField] private Text _lowHitPoints;
        [SerializeField] private Text _fishReceived;
        [SerializeField] private Text _spiritAppeared;

        private int _woodCount;
        private int _scales;
        private float _woodWidth = -1f;
        private float _woodPixelsPerUnit;
        private Text _scalesPlate;

        public void HideAll()
        {
            SetVisible(_cargo, false);
            SetVisible(_wood, false);
            SetVisible(_tension, false);
            SetVisible(_reeling, false);
            SetVisible(_lowHitPoints, false);
            SetVisible(_fishReceived, false);
            SetVisible(_spiritAppeared, false);
        }

        public void SetCargo(SoloGameSession session)
        {
            if (_cargoFill != null)
            {
                _cargoFill.fillAmount = (float)session.Cargo.Count / session.Cargo.Capacity;
                UiSprites.Apply(_cargoFill, "hud_cargo_fill_strip");
            }
            EnsureCargoIcon();
            string text = $"Улов · Бочка 1 {DescribeBarrel(session.Cargo.First)}";
            if (session.Cargo.HasSecondBarrel) text += $"\nБочка 2 {DescribeBarrel(session.Cargo.Second)}";
            if (session.Cargo.HasExtraBarrel) text += $"\nБочка 3 {DescribeBarrel(session.Cargo.Extra)}";
            text += $"\nТуша {session.UniqueFishCount}/{session.UniqueFishCapacity}";
            // Чек-лист активного контракта (ГД 2026-12-08).
            var contract = session.Contract;
            if (contract.State == FishContractState.Active)
            {
                int progress = session.ContractProgress;
                bool done = progress >= contract.TargetCount;
                text += $"\nКонтракт: {contract.DisplayName} {progress}/{contract.TargetCount}"
                    + (done ? " ✓ Вернитесь в порт и сдайте контракт!" : "");
            }
            else if (contract.State == FishContractState.Available)
                text += $"\nКонтракт: {contract.DisplayName} ×{contract.TargetCount} — примите в порту";
            Show(_cargo, text);
            // Высота под фактическое число строк (бочки тира + чек-лист контракта), иначе текст обрезается.
            if (_cargo != null)
                _cargo.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, _cargo.preferredHeight + 4f);
        }

        internal static string DescribeBarrel(FishBarrel barrel) =>
            barrel == null ? "—" : $"{barrel.Count}/{barrel.Capacity} · {FishCargo.SpeciesName(barrel.FishId)}";
        public void SetWood(int count, int scales)
        {
            if (_wood == null) return;
            SetVisible(_wood, true);
            float width = _wood.rectTransform.rect.width;
            float pixelsPerUnit = _wood.pixelsPerUnit;
            if (_woodCount == count && _scales == scales && _woodWidth == width && _woodPixelsPerUnit == pixelsPerUnit)
                return;

            _woodCount = count;
            _scales = scales;
            _woodWidth = width;
            _woodPixelsPerUnit = pixelsPerUnit;
            // Две отдельные плашки в панели улова (ГД 2026-12-09).
            if (_scalesPlate == null)
            {
                var go = new GameObject("ScalesPlate", typeof(RectTransform), typeof(Text));
                go.layer = gameObject.layer;
                var rect = (RectTransform)go.transform;
                rect.SetParent(_wood.transform.parent, false);
                rect.anchorMin = _wood.rectTransform.anchorMin;
                rect.anchorMax = _wood.rectTransform.anchorMax;
                rect.pivot = _wood.rectTransform.pivot;
                rect.sizeDelta = new Vector2(150f, _wood.rectTransform.rect.height);
                _scalesPlate = go.GetComponent<Text>();
                _scalesPlate.font = _wood.font;
                _scalesPlate.fontSize = _wood.fontSize;
                _scalesPlate.color = _wood.color;
                _scalesPlate.alignment = _wood.alignment;
                _scalesPlate.raycastTarget = false;
            }
            _wood.text = $"Древесина: {count}";
            _scalesPlate.text = $"Чешуя: {scales}";
            _scalesPlate.rectTransform.anchoredPosition = _wood.rectTransform.anchoredPosition
                + new Vector2(_wood.rectTransform.rect.width + 12f, 0f);
            _wood.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, _wood.preferredHeight + 4f);
            _scalesPlate.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, _scalesPlate.preferredHeight + 4f);
            AddPlateIcon(_wood.rectTransform, "icon_resource_wood");
            AddPlateIcon(_scalesPlate.rectTransform, "icon_resource_scales");
        }
        public void SetHarpoonLine(float tension, float length, float progress, float maxLength)
        {
            if (_tension != null)
                _tension.color = tension >= HarpoonLine.WarningTension ? new Color(1f, 0.42f, 0.38f) : new Color(0.9f, 0.97f, 1f);
            Show(_tension, $"Натяжение лески: {Mathf.Clamp01(tension):0%}");
            Show(_reeling, $"Леска: {length:0.0}/{maxLength:0} · Вываживание: {Mathf.Clamp01(progress):0%}");
        }

        public void HideHarpoonLine()
        {
            SetVisible(_tension, false);
            SetVisible(_reeling, false);
        }
        public void SetLowHitPoints(bool visible) => SetVisible(_lowHitPoints, visible);
        public void SetFishNotification(bool visible) => SetVisible(_fishReceived, visible);
        public void SetSpiritNotification(bool visible) => SetVisible(_spiritAppeared, visible);

        private void EnsureCargoIcon()
        {
            if (_cargo == null) return;
            var parent = _cargo.transform.parent;
            for (int i = 0; i < parent.childCount; i++)
                if (parent.GetChild(i).name == "CargoIcon") return;
            var go = new GameObject("CargoIcon", typeof(RectTransform), typeof(Image));
            go.layer = gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-6f, -6f);
            UiSprites.Apply(go.GetComponent<Image>(), "hud_cargo_fill_icon", 44f);
        }

        private static void AddPlateIcon(RectTransform plate, string sprite)
        {
            for (int i = 0; i < plate.childCount; i++)
                if (plate.GetChild(i).name == "Icon") return;
            var go = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            go.layer = plate.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(plate, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.anchoredPosition = new Vector2(-6f, 0f);
            UiSprites.Apply(go.GetComponent<Image>(), sprite, 28f);
        }

        private static void Show(Text label, string value)
        {
            if (label == null) return;
            if (label.text != value) label.text = value;
            SetVisible(label, true);
        }

        private static void SetVisible(Text label, bool visible)
        {
            if (label != null) label.transform.parent.gameObject.SetActive(visible);
        }
    }
}
