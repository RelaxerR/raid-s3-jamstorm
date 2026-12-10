using System.Collections;
using SecondCatch.Boat;
using SecondCatch.Fishing;
using SecondCatch.Player;
using SecondCatch.Solo;
using SecondCatch.Stations;
using SecondCatch.UI;
using UnityEngine;

namespace SecondCatch.Application
{
    /// <summary>Связывает физическую лодку и сигналы рейса с одиночной сессией.</summary>
    public sealed class HomeShallowsController : MonoBehaviour
    {
        [SerializeField] private BoatController _boat;
        [SerializeField] private Collider _hull;
        [SerializeField] private BoatRepairController _repair;
        [SerializeField] private VoyageAudio _audio;
        [SerializeField] private SeaPortHub _port;
        [SerializeField] private NetStation _net;
        [SerializeField] private PortZone _portZone;

        private PlayerController _player;
        private FishSchool[] _schools;
        private GameApplication _application;
        private SoloGameSession _session;
        public SoloGameSession Session => _session;
        internal bool CanDock => _portZone != null && _portZone.CanDock;
        internal System.Collections.Generic.IReadOnlyList<FishSchool> Schools => _schools ?? System.Array.Empty<FishSchool>();
        public BoatRepairController Repair => _repair;
        internal VoyageAudio Audio => _audio;
        internal OceanSystem Ocean => _boat != null ? _boat.Waves?.Ocean : null;
        public NetStation Net => _net;

        internal bool Docking { get; private set; }
        public bool Voyaging => !Docking && _session != null && _session.AtSea && !_application.IsLoading;

        private Rigidbody _body;
        private RigidbodyConstraints _seaConstraints;
        private Pose _berth;
        private BoatBuoyancy _buoyancy;
        public bool IsDestroyed => _session?.Phase == VoyagePhase.AwaitingReturn;
        public int LastCargoLost => _session?.LastCargoLost ?? 0;
        public event System.Action Destroyed;
        internal event System.Action VoyageEnded;

        private void Awake()
        {
            _application = GameApplication.Instance;
            _session = _application != null ? _application.Session : null;
            if (_session == null || _boat == null || _port == null) return;
            // Сессия уже существует при загрузке моря. До завершения загрузки её команды закрыты.
            _schools = Object.FindObjectsByType<FishSchool>(FindObjectsInactive.Include);
            _berth = new Pose(_boat.transform.position, _boat.transform.rotation);
            _body = _boat.GetComponent<Rigidbody>();
            if (_body != null) _seaConstraints = _body.constraints;
            _buoyancy = _boat.GetComponent<BoatBuoyancy>();
            _application.BindVoyage(this);
            _player = _boat.GetComponentInChildren<PlayerController>();
            _boat.Berth = _portZone;
            _boat.Helm?.BindSession(_session);
            _boat.Sail?.BindSession(_session);
            _boat.Health.BindVoyage(_session.Boat, ApplyDamage);
            ApplyUpgradeScales(_boat, _session.Boat);
            SecondCatch.UI.PauseMenu.Ensure();
            if (Debug.isDebugBuild || UnityEngine.Application.isEditor)
                SecondCatch.UI.DevCheatPanel.Ensure();
            SecondCatch.UI.ArtelProgressPanel.Ensure();
            SecondCatch.Camera.CameraOcclusionMask.Ensure();
        }

        // Гребля 1.2/1.4/1.6/1.8 м/с и поворот ~15→25°/с по уровням скорости; парус масштабируется отдельно.
        private static void ApplyUpgradeScales(BoatController boat, BoatState state)
        {
            boat.PropulsionMultiplier = state.SpeedMultiplier * state.TierSpeedBonus;
            float[] rowing = { 1f, 1.4f / 1.2f, 1.6f / 1.2f, 1.8f / 1.2f };
            boat.RowingUpgradeScale = rowing[Mathf.Clamp(state.SpeedLevel, 0, 3)];
            boat.TurnUpgradeScale = Mathf.Lerp(1f, 25f / 15f, state.SpeedLevel / (float)BoatState.MaxSpeedLevel);
        }

        private void Start()
        {
            if (_session == null || _port == null) return;
            SetBoatPhase();
            _port.SetPortVisible(_session.InPort);
        }

        private void Update()
        {
            if (!Voyaging || _schools == null) return;
            _session.AdvanceVoyageTime(Time.deltaTime);
            foreach (FishSchool school in _schools)
                if (!school.gameObject.activeSelf && _session.TryRepopulateSchool(school.SchoolId, school.RespawnSeconds))
                    school.RefreshAvailability();
        }

        internal bool TryDepart()
        {
            if (Docking || !_session.Depart()) return false;
            ApplyUpgradeScales(_boat, _session.Boat);
            SetBoatPhase();
            foreach (FishSchool school in _schools)
                school.StartVoyage(_session);
            _port.SetPortVisible(false);
            return true;
        }

        internal bool TryDock()
        {
            bool recovering = IsDestroyed;
            bool approach = !recovering && _portZone.InBerth;
            if (!_session.Dock()) return false;
            Docking = approach;
            if (!recovering) VoyageEnded?.Invoke();
            _player?.ExitStation();
            _net.ResetForPort();
            _portZone.ResetForPort();
            SetBoatPhase();
            if (approach)
                StartCoroutine(ApproachBerth());
            else
            {
                // При гибели лодку не доворачиваем (ГД 2026-12-09): курс/крен сохраняются.
                PlaceBoat(_berth.position, recovering ? _boat.transform.rotation : _berth.rotation);
                if (recovering) _player?.ReturnToBoatStart();
                _port.SetPortVisible(true);
            }
            return true;
        }

        private IEnumerator ApproachBerth()
        {
            var start = new Pose(_boat.transform.position, _boat.transform.rotation);
            // Кратчайшая траектория к ближайшей точке вдоль пирса, нос перпендикулярно деку (ГД 2026-12-09).
            Pose berth = _portZone.GetBerthPose(start.position);
            float distance = Vector3.Distance(start.position, berth.position);
            float turn = Quaternion.Angle(start.rotation, berth.rotation);
            float duration = Mathf.Max(0.35f, distance / 3.5f, turn / 95f);
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
                PlaceBoat(Vector3.Lerp(start.position, berth.position, t),
                    Quaternion.Slerp(start.rotation, berth.rotation, t));
                yield return null;
            }
            PlaceBoat(berth.position, berth.rotation);
            Docking = false;
            _port.SetPortVisible(true);
        }

        private void PlaceBoat(Vector3 position, Quaternion rotation)
        {
            if (Docking) position = _portZone.KeepClearOfPier(_boat.transform, position, rotation);
            _boat.transform.SetPositionAndRotation(position, rotation);
            if (_body == null) return;
            _body.position = position;
            _body.rotation = rotation;
        }

        private void SetBoatPhase()
        {
            _boat.IsRespawning = IsDestroyed;
            _boat.enabled = _session.AtSea;
            if (_buoyancy != null) _buoyancy.enabled = _session.AtSea;
            if (_body == null) return;
            if (!_session.AtSea && !_body.isKinematic)
            {
                _body.linearVelocity = Vector3.zero;
                _body.angularVelocity = Vector3.zero;
            }
            _body.constraints = _session.AtSea ? _seaConstraints : RigidbodyConstraints.FreezeAll;
        }

        /// <summary>Принимает одну рыбу от источника улова и сообщает, поместилась ли она в бочку.</summary>
        public bool CollectFish() => Voyaging && _session.CatchFish(FishCargo.AzureFish);

        public bool IsHull(Collider contact) => contact != null && contact == _hull;

        public bool WasSchoolCollected(int schoolId) => _session != null && _session.WasSchoolCollected(schoolId);

        public void ReturnToPort()
        {
            if (Voyaging) _application.ReturnToPort();
        }

        /// <summary>Подтверждение возврата в порт после гибели. Штраф уже применён один раз в сессии.</summary>
        public void ConfirmReturnToPort()
        {
            if (IsDestroyed) _application.ReturnToPort();
        }

        /// <summary>Обучение: респавн на старте чекпоинта вместо возврата в порт.</summary>
        internal void ResumeAtCheckpoint(Vector3 position, Quaternion rotation)
        {
            if (_session == null || !_session.ResumeTutorialVoyage()) return;
            PlaceBoat(position, rotation);
            _boat.ResetMotion();
            if (_buoyancy != null) _buoyancy.ResetMotion();
            SetBoatPhase();
            _player?.ReturnToBoatStart();
            if (_schools != null)
                foreach (FishSchool school in _schools) school.RefreshAvailability();
        }

        internal bool TryRepair(BoatZone zone)
        {
            if (!Voyaging || !_session.TryRepairZone(zone)) return false;
            _boat.Health.NotifyVoyageRepair();
            return true;
        }

        private int ApplyDamage(int amount, Vector3? worldImpact)
        {
            if (!Voyaging) return 0;
            int before = _session.Boat.Hp;
            BoatZone? zone = worldImpact.HasValue && _repair != null ? _repair.ZoneAt(worldImpact.Value) : null;
            if (!_session.Damage(amount, zone)) return before - _session.Boat.Hp;

            _player?.ExitStation();
            SetBoatPhase();
            VoyageEnded?.Invoke();
            _application.PlayGameOverMusic();
            Destroyed?.Invoke();
            return before;
        }
    }
}
