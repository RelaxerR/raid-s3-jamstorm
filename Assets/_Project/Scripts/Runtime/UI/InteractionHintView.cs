using SecondCatch.Boat;
using SecondCatch.Fishing;
using SecondCatch.Player;
using SecondCatch.Stations;
using UnityEngine;
using UnityEngine.UI;

namespace SecondCatch.UI
{
    /// <summary>Выбирает подсказки по режиму и общей с контроллером доступной станции.</summary>
    public sealed class InteractionHintView : MonoBehaviour
    {
        [SerializeField] private Text _label;

        private const string CameraHint = "\nПКМ + мышь — обзор · V — вернуть камеру";

        private static string SailHint(BoatController boat)
        {
            var wind = boat.Wind;
            if (wind != null && wind.IsInOuterCalm) return "Внешний штиль. У руля гребите к острову";
            if (wind == null || wind.SailInfluence <= 0f || wind.Speed * wind.Strength <= 0f)
                return "Нет ветра. Перейдите к рулю для гребли";
            if (!boat.SailRaised) return "Парус сложен. Поднимите: W или колесо мыши";
            if (wind.SailExposure < 1f) return "После внешнего штиля тяга постепенно возвращается";
            if (boat.SailCatchesWind) return "Ветер наполняет парус";
            return "Парус не тянет вперёд. Измените курс у руля";
        }

        public void Render(PlayerController player, DeckCatch deckCatch = null, HarpoonStation stationFeedback = null)
        {
            if (_label == null) return;
            _label.text = GetHint(player, deckCatch, stationFeedback);
            if (transform is RectTransform panel)
                panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, _label.preferredHeight + 16f);
        }

        private static string GetHint(PlayerController player, DeckCatch deckCatch, HarpoonStation stationFeedback)
        {
            if (player == null) return "Управление недоступно";
            if (player.CanDock)
            {
                string tap = player.ActiveStation != null ? "Короткое E / Esc — выйти со станции"
                    : player.GetAvailableStation() != null ? "Короткое E — занять станцию" : "WASD — перемещение";
                return "Удержание E — пришвартоваться\n" + tap;
            }
            if (player.ActiveStation is HarpoonStation harpoon)
            {
                string controls = harpoon.TakingLine ? "Следите за направлением рывка" : harpoon.Fighting
                    ? (harpoon.Running
                        ? (harpoon.RunDirection < 0 ? "Тяни вправо (D)" : "Тяни влево (A)") + " · S — ослабить леску"
                        : "Удерживайте W — подтянуть · S — ослабить леску")
                    : harpoon.CardOpen ? "Выберите действие"
                    : harpoon.Secured ? "ЛКМ по рыбе — открыть карточку"
                    : "ЛКМ — выстрел";
                return harpoon.Status + "\n" + controls + " · Esc / E — выйти";
            }
            string lossHint = deckCatch != null && deckCatch.HasRecentLoss ? "Рыба упала за борт · " : "";
            if (stationFeedback?.RecentLoss is string loss) lossHint += loss + " · ";
            if (player.ActiveStation is NetStation net)
            {
                return lossHint + net.Status + "\n" + net.ActionHint + " · E — выйти" + CameraHint;
            }
            switch (player.ControlMode)
            {
                case PlayerControlMode.Helm:
                    // Колесо паруса доступно только с нанятым парусником (ГД 2026-12-09); зум в игре не упоминаем.
                    string sailControl = player.Boat.Sail != null && player.Boat.Sail.CrewActive
                        ? "ЛКМ по «Парус» или колесо — сменить парус" : "ЛКМ по «Парус» — сменить парус";
                    string drive = player.Boat.RowingAvailable
                        ? "W — грести вперёд · S — назад" : "Ход под ветром · сложите парус для гребли";
                    return lossHint + player.Boat.RowingAvailabilityText + "\n" + drive + "\nA/D — руль · "
                        + player.Boat.Helm.ExitHint + "\n" + sailControl + CameraHint;
                case PlayerControlMode.Sail:
                    return lossHint + SailHint(player.Boat)
                        + "\nW/S или колесо — поднять / сложить · авто-трим · Esc / E — выйти" + CameraHint;
            }
            StationInteraction station = player.GetAvailableStation();
            string action = station == null ? "" : station is HelmStation ? "\nE — управлять рулём"
                : station is SailStation ? "\nE — управлять парусом"
                : station is HarpoonStation ? "\nE — занять гарпун"
                : station is NetStation ? "\nE — занять станцию сетей" : "\nE — взаимодействовать";
            CargoHold barrel = player.GetAvailableBarrel();
            if (barrel != null) action = "\n" + barrel.ReleaseHint;
            if (player.Boat.Helm != null && player.Boat.Helm.CrewSteering)
                action += "\nИван держит угол руля. E у руля — взять управление";
            if (deckCatch != null && deckCatch.Count > 0)
            {
                string catchHint = deckCatch.Feedback ?? $"Клик по рыбе — в бочку · На палубе {deckCatch.Count}";
                return lossHint + "WASD — перемещение" + action + "\n" + catchHint + CameraHint;
            }
            return lossHint + "WASD — перемещение" + action + CameraHint;
        }
    }
}
