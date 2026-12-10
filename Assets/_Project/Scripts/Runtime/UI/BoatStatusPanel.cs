using SecondCatch.Boat;
using SecondCatch.Stations;
using SecondCatch.Solo;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    /// <summary>Показывает движение, парус, ветер и урон; HP-бар с числом живёт отдельно внизу HUD (ГД 2026-12-09).</summary>
    public sealed class BoatStatusPanel : MonoBehaviour
    {
        [SerializeField] private Text _status;
        [SerializeField] private Image _hitPointsFill;

        [SerializeField] private Color _healthyColor = new Color(0.2f, 0.8f, 0.65f);
        [SerializeField] private Color _criticalColor = new Color(0.95f, 0.25f, 0.2f);
        [SerializeField] private Color _damageColor = new Color(1f, 0.65f, 0.15f);

        private RectTransform _root;
        private RectTransform _track;
        private Text _hpText;
        private Text _header;
        private bool _collapsed;
        private SoloGameSession _timerSession;
        private float _nextTimerUpdate;
        private long _timerRevision;
        private string _crewTimers = "";
        private readonly StringBuilder _timerText = new();

        private void Awake() => EnsureInit();

        // Render может прийти до Awake на неактивном объекте (тесты HUD) — инициализация ленивая.
        private void EnsureInit()
        {
            if (_root != null) return;
            // В тестах HUD компонент может жить на GameObject без RectTransform.
            _root = transform as RectTransform;
            if (_root == null) _root = gameObject.AddComponent<RectTransform>();
            if (_hitPointsFill != null) _track = (RectTransform)_hitPointsFill.transform.parent;
            var rootImage = GetComponent<Image>();
            if (rootImage == null)
            {
                rootImage = gameObject.AddComponent<Image>();
                rootImage.color = new Color(0.07f, 0.1f, 0.13f, 0.85f);
            }
            // Без raycastTarget кнопка сворачивания не получала клики ЛКМ (ГД 2026-12-10).
            rootImage.raycastTarget = true;
            UiSprites.Apply(rootImage, "panel_bg");
            rootImage.type = Image.Type.Sliced;
            rootImage.pixelsPerUnitMultiplier = 5f;
            rootImage.color = Color.white;
            var toggle = gameObject.AddComponent<Button>();
            toggle.transition = Selectable.Transition.None;
            toggle.onClick.AddListener(() => _collapsed = !_collapsed);
            _header = CreateChildText("Header", 28, Vector2.zero, Vector2.zero);
            _header.rectTransform.anchorMin = new Vector2(0f, 1f);
            _header.rectTransform.offsetMin = new Vector2(24f, -48f);
            _header.rectTransform.offsetMax = new Vector2(-24f, -12f);
            _header.alignment = TextAnchor.UpperLeft;
            _header.fontStyle = FontStyle.Bold;
            _header.color = UiSprites.PanelInk;
            if (_status != null)
            {
                UiFactory.Stretch(_status.rectTransform);
                _status.rectTransform.offsetMin = new Vector2(24f, 18f);
                _status.rectTransform.offsetMax = new Vector2(-24f, -48f);
                _status.alignment = TextAnchor.UpperLeft;
                _status.color = UiSprites.PanelInk;
                _status.horizontalOverflow = HorizontalWrapMode.Wrap;
                _status.verticalOverflow = VerticalWrapMode.Overflow;
            }
        }

        /// <summary>HP-бар с числовым значением — в нижнюю центральную часть HUD (ГД 2026-12-09).</summary>
        public void RelocateHP(RectTransform hudRoot)
        {
            EnsureInit();
            if (_track == null || hudRoot == null) return;
            _track.SetParent(hudRoot, false);
            _track.anchorMin = _track.anchorMax = new Vector2(0.5f, 0f);
            _track.pivot = new Vector2(0.5f, 0f);
            _track.anchoredPosition = new Vector2(0f, 50f);
            _track.sizeDelta = new Vector2(420f, 26f);
            var trackImage = _track.GetComponent<Image>();
            if (trackImage != null)
            {
                UiSprites.Apply(trackImage, "hud_hp_bar");
                trackImage.type = Image.Type.Sliced;
            }
            if (_hitPointsFill != null) UiSprites.Apply(_hitPointsFill, "hud_hp_bar_strip");
            var hullIcon = new GameObject("HullIcon", typeof(RectTransform), typeof(Image));
            hullIcon.layer = gameObject.layer;
            var iconRect = (RectTransform)hullIcon.transform;
            iconRect.SetParent(hudRoot, false);
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0.5f, 0f);
            iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.anchoredPosition = new Vector2(-240f, 63f);
            UiSprites.Apply(hullIcon.GetComponent<Image>(), "icon_upgrade_hp", 40f);
            _hpText = CreateChildText("HpValue", 18, Vector2.zero, Vector2.zero, _track);
            _hpText.alignment = TextAnchor.MiddleCenter;
            _hpText.color = Color.white;
            _hpText.fontStyle = FontStyle.Bold;
        }

        private Text CreateChildText(string name, int size, Vector2 offsetMin, Vector2 offsetMax, RectTransform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.layer = gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent != null ? parent : _root, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            var text = go.GetComponent<Text>();
            text.font = UiFactory.DefaultFont;
            text.fontSize = size;
            text.raycastTarget = false;
            return text;
        }

        public void Render(BoatController boat, SoloGameSession session = null)
        {
            EnsureInit();
            BoatHealth health = boat != null ? boat.Health : null;
            float fraction = boat != null ? boat.HitPoints / boat.MaxHitPoints : 0f;
            if (_hitPointsFill != null)
            {
                _hitPointsFill.rectTransform.anchorMax = new Vector2(fraction, 1f);
                _hitPointsFill.color = health != null && health.DamageFeedbackActive ? _damageColor
                    : Color.Lerp(_criticalColor, _healthyColor, fraction);
            }
            if (_hpText != null)
                _hpText.text = boat != null ? $"HP {boat.HitPoints:0}/{boat.MaxHitPoints:0}" : "HP —";
            if (_header != null)
                _header.text = _collapsed ? "Лодка ▸" : "Лодка ▾";
            if (_status == null) return;
            _status.gameObject.SetActive(!_collapsed);
            if (_collapsed)
            {
                _root.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 60f);
                return;
            }
            if (boat == null)
            {
                _status.text = "Лодка недоступна";
                _root.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Ceil(_status.preferredHeight) + 68f);
                return;
            }
            bool sail = boat.SailSpeedContribution > 0f;
            bool rowing = Mathf.Abs(boat.RowingSpeedContribution) > 0f;
            string rowingSource = boat.RowingSpeedContribution < 0f ? "гребля назад" : "гребля вперёд";
            string source = sail && rowing ? "Парус + " + rowingSource : sail ? "Парус" : rowing ? rowingSource
                : boat.CurrentSpeed > 0.005f ? "Инерция и волны" : "Стоянка";
            string steering = Mathf.Abs(boat.RudderAngle) < 0.1f ? "прямо" : boat.RudderAngle < 0f ? "влево" : "вправо";
            string sailPosition = boat.SailPosition == SailPosition.Full ? "полностью"
                : boat.SailPosition == SailPosition.Partial ? "частично" : "сложен";
            string wind = "Ветер недоступен";
            if (boat.Wind != null)
            {
                WindController currentWind = boat.Wind;
                Vector3 direction = currentWind.Direction;
                int heading = Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg, 360f)) % 360;
                string type = currentWind.Type == WindType.Calm ? "штиль" : currentWind.Type == WindType.Storm ? "шторм" : "обычный";
                string color = ColorUtility.ToHtmlStringRGB(currentWind.VisualColor);
                wind = $"Ветер <color=#{color}>{type}</color> → {heading:000}°\n" +
                    (currentWind.IsInOuterCalm ? "Внешний штиль · тяга 0"
                        : $"Ветер {currentWind.Speed:0.0} ед/с · сила ×{currentWind.Strength:0.0}");
            }
            string damage = health != null && health.DamageFeedbackActive ? $" · −{health.LastDamage:0} HP" : "";
            string movement = boat.IsRespawning ? "Лодка возвращается в порт"
                : boat.Wind != null && boat.Wind.IsInOuterCalm ? "К острову на вёслах · W у руля" : $"Движение {source}";
            string helmsman = boat.HelmActive ? "игрок" : boat.Helm != null && boat.Helm.CrewSteering ? "Иван" : "свободен";
            UpdateCrewTimers(session);
            _status.text = $"Скорость {boat.LongitudinalSpeed:+0.0;-0.0;0.0} · ход {boat.CurrentSpeed:0.0} ед/с{damage}\n" +
                $"Парус {sailPosition} · {boat.SailAngle:+0;-0;0}°\n" +
                $"Эффективность вперёд {boat.SailEfficiency:0%}\n{wind}\n" +
                $"{movement}\n{boat.RowingAvailabilityText}\nРуль · {helmsman} · {steering} {boat.RudderAngle:+0;-0;0}°{_crewTimers}";
            _root.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Ceil(_status.preferredHeight) + 68f);
        }
        private void UpdateCrewTimers(SoloGameSession session)
        {
            long revision = session?.Revision ?? -1;
            if (ReferenceEquals(_timerSession, session) && _timerRevision == revision
                && Time.unscaledTime < _nextTimerUpdate) return;
            _timerSession = session;
            _timerRevision = revision;
            _nextTimerUpdate = Time.unscaledTime + 1f;
            _timerText.Clear();
            if (session != null)
            {
                foreach (var member in CrewRoster.All)
                {
                    if (!session.TryGetCrewHireStatus(member.Id, out int seconds, out bool untilDock)) continue;
                    string remaining = untilDock ? "до конца рейса" : $"{seconds / 60}:{seconds % 60:00}";
                    _timerText.Append('\n').Append(member.Name).Append(" · ").Append(remaining);
                }
            }
            _crewTimers = _timerText.ToString();
        }
    }
}