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

        private const string CameraHint = "\nПКМ + мышь — обзор · колесо — приближение · V — вернуть камеру";

        private static string SailHint(BoatController boat)
        {
            var wind = boat.Wind;
            if (wind != null && wind.IsInOuterCalm) return "Внешний штиль. У руля гребите к острову";
            if (wind == null || wind.SailInfluence <= 0f || wind.Speed * wind.Strength <= 0f)
                return "Нет ветра. Перейдите к рулю для гребли";
            if (!boat.SailRaised) return "Парус сложен. Нажмите W, чтобы поднять";
            if (wind.SailExposure < 1f) return "После внешнего штиля тяга постепенно возвращается";
            if (boat.SailEfficiency >= 0.02f) return "Ветер наполняет парус";
            float windAngle = Vector3.SignedAngle(boat.HullDirection, wind.Direction, Vector3.up);
            // Halfway between wind and heading, the sail can catch a crosswind and still pull forward.
            float trim = windAngle * 0.5f;
            Vector3 direction = Quaternion.AngleAxis(trim, Vector3.up) * boat.HullDirection;
            if (boat.SailEfficiencyFor(direction) < 0.02f)
                return "Ветер встречный. Измените курс у руля";
            return boat.SailAngle > trim ? "Нет тяги. A — поверните парус влево" : "Нет тяги. D — поверните парус вправо";
        }

        public void Render(PlayerController player, DeckCatch deckCatch = null, HarpoonStation stationFeedback = null)
        {
            if (_label == null) return;
            if (player == null) { _label.text = "Управление недоступно"; return; }
            if (player.ActiveStation is HarpoonStation harpoon)
            {
                if (harpoon.CaughtThisVoyage)
                {
                    _label.text = "Рыба этого рейса поймана. За следующей вернитесь в порт и выйдите в новый рейс.\nEsc / E — выйти";
                    return;
                }
                string controls = harpoon.TakingLine ? "Следите за направлением рывка" : harpoon.Fighting
                    ? (harpoon.Running
                        ? (harpoon.RunDirection < 0 ? "Ведите мышь вправо →" : "Ведите мышь влево ←") + " · S — ослабить трос"
                        : "Удерживайте W — подтянуть · S — ослабить трос")
                    : harpoon.CardOpen ? "Выберите действие"
                    : harpoon.Secured ? "ЛКМ по рыбе — открыть карточку"
                    : "ЛКМ — выстрел" + CameraHint;
                _label.text = harpoon.Status + "\n" + controls + " · Esc / E — выйти";
                return;
            }
            string lossHint = deckCatch != null && deckCatch.HasRecentLoss ? "Рыба упала за борт · " : "";
            if (stationFeedback?.RecentLoss is string loss) lossHint += loss + " · ";
            if (player.ActiveStation is NetStation net)
            {
                _label.text = lossHint + net.Status + "\n" + net.ActionHint + " · Esc — выйти" + CameraHint;
                return;
            }
            switch (player.ControlMode)
            {
                case PlayerControlMode.Helm:
                    _label.text = lossHint + "W/S — гребля · A/D — руль · " + player.Boat.RowingAvailabilityText
                        + "\n" + player.Boat.Helm.ExitHint + "\nПКМ — обзор · колесо — приближение · V — вернуть камеру";
                    return;
                case PlayerControlMode.Sail:
                    _label.text = lossHint + SailHint(player.Boat)
                        + "\nW/S — поднять / сложить · A/D — повернуть · Esc / E — выйти" + CameraHint;
                    return;
            }
            StationInteraction station = player.GetAvailableStation();
            string action = station == null ? "" : station is HelmStation ? "\nE — управлять рулём"
                : station is SailStation ? "\nE — управлять парусом"
                : station is HarpoonStation ? "\nE — занять гарпун"
                : station is NetStation ? "\nE — занять станцию сетей" : "\nE — взаимодействовать";
            CargoHold barrel = player.GetAvailableBarrel();
            if (barrel != null) action = "\n" + barrel.ReleaseHint;
            if (deckCatch != null && deckCatch.Count > 0)
            {
                string catchHint = deckCatch.Feedback ?? $"ЛКМ по рыбе — в бочку · На палубе {deckCatch.Count}";
                _label.text = lossHint + "WASD — перемещение" + action + "\n" + catchHint + CameraHint;
                return;
            }
            _label.text = lossHint + "WASD — перемещение" + action + CameraHint;
        }
    }
}
