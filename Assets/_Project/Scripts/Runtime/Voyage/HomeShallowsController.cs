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
        private GameApplication _application;
        private SoloGameSession _session;
        public SoloGameSession Session => _session;
        internal bool DockArmed => _portZone.ReadyToDock;
        public BoatRepairController Repair => _repair;
        internal VoyageAudio Audio => _audio;

        public bool Voyaging => _session != null && _session.AtSea && !_application.IsLoading;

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
            _berth = new Pose(_boat.transform.position, _boat.transform.rotation);
            _body = _boat.GetComponent<Rigidbody>();
            if (_body != null) _seaConstraints = _body.constraints;
            _buoyancy = _boat.GetComponent<BoatBuoyancy>();
            _application.BindVoyage(this);
            _player = _boat.GetComponentInChildren<PlayerController>();
            _boat.Berth = _portZone;
            _boat.Helm?.BindSession(_session);
            _boat.Health.BindVoyage(_session.Boat, ApplyDamage);
            _boat.PropulsionMultiplier = _session.Boat.SpeedMultiplier;
        }

        private void Start()
        {
            if (_session == null || _port == null) return;
            SetBoatPhase();
            _port.SetPortVisible(_session.InPort);
        }

        internal bool TryDepart()
        {
            if (!_session.Depart()) return false;
            _boat.PropulsionMultiplier = _session.Boat.SpeedMultiplier;
            SetBoatPhase();
            foreach (var school in Object.FindObjectsByType<FishSchool>(FindObjectsInactive.Include))
                school.RefreshAvailability();
            _port.SetPortVisible(false);
            return true;
        }

        internal bool TryDock()
        {
            bool recovering = IsDestroyed;
            if (!_session.Dock()) return false;
            if (!recovering) VoyageEnded?.Invoke();
            _player?.ExitStation();
            _net.ResetForPort();
            _portZone.ResetForPort();
            SetBoatPhase();
            if (recovering)
            {
                _boat.transform.SetPositionAndRotation(_berth.position, _berth.rotation);
                if (_body != null)
                {
                    _body.position = _berth.position;
                    _body.rotation = _berth.rotation;
                }
                _player?.ReturnToBoatStart();
            }
            _port.SetPortVisible(true);
            return true;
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
            Destroyed?.Invoke();
            return before;
        }
    }
}
