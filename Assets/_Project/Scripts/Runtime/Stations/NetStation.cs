using SecondCatch.Application;
using SecondCatch.Player;
using SecondCatch.Input;
using SecondCatch.Solo;
using UnityEngine;

namespace SecondCatch.Stations
{
    public enum NetState { Stowed, Lowering, Deployed, Raising }

    [DisallowMultipleComponent]
    public sealed class NetStation : StationInteraction
    {
        [SerializeField] private HomeShallowsController _voyage;
        [SerializeField] private Transform _netVisual;
        [SerializeField] private Transform _hullModel;
        [SerializeField] private GameObject[] _railNets;
        [SerializeField] private AudioClip _castSound;
        [SerializeField] private AudioClip _pullSound;
        [SerializeField] private AudioClip _fullSound;
        [SerializeField] private Vector3 _deployedOffset = new(-0.8f, -0.18f, -0.45f);
        [SerializeField, Min(1)] private int _capacity = 100;
        [SerializeField, Min(0.01f)] private float _lowerSeconds = 0.5f;
        [SerializeField, Min(0.01f)] private float _raiseSeconds = 1.5f;
        [SerializeField, Min(0.01f)] private float _minimumCaptureSpeed = 0.05f;
        [SerializeField, Min(0f)] private float _spillDelay = 3f;
        [SerializeField, Range(0, 100)] private int _spillPercentPerSecond = 10;
        [SerializeField, Min(0f)] private float _spillSpeed = 0.2f;

        private const float CrewHaulDelay = 2.5f;
        private Vector3 _stowedPosition;
        private SkinnedMeshRenderer[] _netSkins;
        private Bounds[] _deployedRails;
        private HarpoonStation _harpoon;
        private Collider[] _contacts = new Collider[16];
        private float _nextContactCheck;
        private float _hintUntil;
        public event System.Action LargeFishNeedsHarpoon;
        public string LargeFishHint => Time.time < _hintUntil
            ? "Крупная рыба не помещается в сеть. Купите гарпун в верфи." : null;
        private float _deployment;
        private float _raiseStartedAt;
        private float _movingWithFish;
        private float _spillSeconds;
        private int _crewLastCount;
        private float _crewLastCatchAt;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private bool _loggedSpill;
#endif

        public override PlayerControlMode ControlMode => PlayerControlMode.Net;
        public NetState State { get; private set; }
        public int Count => _voyage != null ? _voyage.Session?.NetFishCount ?? 0 : 0;
        public int Capacity => _capacity;
        public int SpilledThisHaul { get; private set; }
        public bool Deployed => State == NetState.Deployed;
        public bool CrewActive => Operator == null && _voyage != null && _voyage.Voyaging
            && _voyage.Session?.CrewAt(SoloGameSession.NET_ID) != null;
        public bool IsSpilling => State == NetState.Deployed && Count > 0 && Boat != null
            && Boat.CurrentSpeed >= _spillSpeed && _movingWithFish >= _spillDelay;
        // Сеть ловит только при течении через неё: на полном штиле хода нет — подсказка новичку вместо молчания.
        public bool LacksFlow => State == NetState.Deployed && Boat != null && Boat.CurrentSpeed < _minimumCaptureSpeed;
        public Transform CameraAnchor => _netVisual;
        public string Status => $"Сеть: {StateLabel} · {Count}/{_capacity}";
        public string ActionHint => State switch
        {
            NetState.Stowed => $"{StationBindings.GetLabel(StationAction.LowerNet)} — опустить · ПКМ — обзор",
            NetState.Deployed => $"{StationBindings.GetLabel(StationAction.RaiseNet)} — поднять · ПКМ — обзор",
            _ => "Дождитесь завершения"
        };
        private string StateLabel => State switch
        {
            NetState.Lowering => "опускается",
            NetState.Deployed when Count >= _capacity => "заполнена",
            NetState.Deployed => "в воде",
            NetState.Raising => "поднимается",
            _ => "поднята"
        };

        private void Start()
        {
            if (_netVisual != null) _stowedPosition = _netVisual.localPosition;
            if (_hullModel != null && _railNets != null)
            {
                // The artist exported the pair together, relative to the centre of BoatV1.
                Vector3 netOriginInHull = new(-19.2f, 0f, 46f);
                _netSkins = new SkinnedMeshRenderer[_railNets.Length];
                _deployedRails = new Bounds[_railNets.Length];
                _harpoon = Boat.GetComponentInChildren<HarpoonStation>(true);
                for (int i = 0; i < _railNets.Length; i++)
                {
                    var rail = Instantiate(_railNets[i], _hullModel, false);
                    rail.transform.localPosition += netOriginInHull;
                    _netSkins[i] = rail.GetComponent<SkinnedMeshRenderer>();
                    // The zero blend shape is the deployed net. Measure its authored volume once in boat space.
                    var skin = _netSkins[i];
                    skin.SetBlendShapeWeight(0, 0f);
                    var mesh = new Mesh();
                    skin.BakeMesh(mesh);
                    var vertices = mesh.vertices;
                    for (int v = 0; v < vertices.Length; v++)
                    {
                        Vector3 point = Boat.transform.InverseTransformPoint(skin.transform.TransformPoint(vertices[v]));
                        if (v == 0) _deployedRails[i] = new Bounds(point, Vector3.zero);
                        else _deployedRails[i].Encapsulate(point);
                    }
                    Destroy(mesh);
                }
                UpdateVisual();
            }
            if (Count == 0) return;
            // Возвращаем улов после продолжения рейса из меню.
            State = NetState.Deployed;
            _deployment = 1f;
            UpdateVisual();
        }

        protected override void OnEntered() => Operator.FacePortRailAt(InteractionPosition);

        public override bool TryInteract() => false;

        public override void HandleInput(Vector2 input)
        {
            if (Operator == null || _voyage == null || !_voyage.Voyaging) return;
            if (input.y > 0.1f && State == NetState.Stowed)
            {
                State = NetState.Lowering;
                SpilledThisHaul = 0;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                _loggedSpill = false;
#endif
                _voyage.Audio?.Play(_castSound, 0.45f);
            }
            else if (input.y < -0.1f && State == NetState.Deployed)
            {
                State = NetState.Raising;
                _raiseStartedAt = _voyage.Session.VoyageSeconds;
                _voyage.Audio?.Play(_pullSound, 0.45f);
            }
        }

        /// <summary>Экипаж управляет сетью издалека. Без экипажа команда занимает ближайшую станцию сети.</summary>
        public void RemoteToggle()
        {
            if (_voyage == null || !_voyage.Voyaging || Time.timeScale <= 0f) return;
            if (!CrewActive)
            {
                if (Operator == null && Boat != null) TryEnter(Boat.GetComponentInChildren<PlayerController>());
                return;
            }
            if (State == NetState.Stowed)
            {
                State = NetState.Lowering;
                SpilledThisHaul = 0;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                _loggedSpill = false;
#endif
                _voyage.Audio?.Play(_castSound, 0.45f);
            }
            else if (State == NetState.Deployed)
            {
                State = NetState.Raising;
                _raiseStartedAt = _voyage.Session.VoyageSeconds;
                _voyage.Audio?.Play(_pullSound, 0.45f);
            }
        }

        public bool TryCapture(int schoolId, int portion, string fishId)
        {
            if (!isActiveAndEnabled || State != NetState.Deployed || Boat == null
                || Boat.CurrentSpeed < _minimumCaptureSpeed || _voyage == null || !_voyage.Voyaging) return false;
            if (_voyage.Session.TakeSchoolIntoNet(schoolId, portion, _capacity, fishId) <= 0) return false;
            if (Count >= _capacity) _voyage.Audio?.Play(_fullSound, 0.5f);
            return true;
        }

        private void Update()
        {
            if (_voyage == null || !_voyage.Voyaging) return;
            Advance(Time.deltaTime);
            if (Deployed && _deployedRails != null && _harpoon != null && !_voyage.Session.HarpoonOwned
                && Time.time >= _nextContactCheck) CheckLargeFishContact();
            if (CrewActive) AutoNet();
        }

        private void CheckLargeFishContact()
        {
            _nextContactCheck = Time.time + 0.2f;
            foreach (var rail in _deployedRails)
            {
                Transform boat = Boat.transform;
                Vector3 center = boat.TransformPoint(rail.center);
                Vector3 extents = Vector3.Scale(rail.extents, boat.lossyScale);
                int count;
                while ((count = Physics.OverlapBoxNonAlloc(center, extents, _contacts, boat.rotation,
                           Physics.AllLayers, QueryTriggerInteraction.Collide)) == _contacts.Length)
                    System.Array.Resize(ref _contacts, _contacts.Length * 2);
                for (int i = 0; i < count; i++)
                {
                    if (!_harpoon.IsLargeFish(_contacts[i])) continue;
                    _hintUntil = Time.time + 4f;
                    _nextContactCheck = Time.time + 10f;
                    LargeFishNeedsHarpoon?.Invoke();
                    return;
                }
            }
        }

        /// <summary>Нанятый сетевик держит сеть в воде и поднимает улов, когда косяк пройден или сеть полна.</summary>
        private void AutoNet()
        {
            if (Count != _crewLastCount)
            {
                _crewLastCount = Count;
                _crewLastCatchAt = Time.time;
            }
            if (State == NetState.Stowed) RemoteToggle();
            else if (State == NetState.Deployed && Count > 0
                && (Count >= _capacity || Time.time - _crewLastCatchAt >= CrewHaulDelay))
                RemoteToggle();
        }

        private void Advance(float dt)
        {
            switch (State)
            {
                case NetState.Lowering:
                    _deployment = Mathf.MoveTowards(_deployment, 1f, dt / _lowerSeconds);
                    if (_deployment == 1f) State = NetState.Deployed;
                    break;
                case NetState.Deployed:
                    SpillWhileMoving(dt);
                    break;
                case NetState.Raising:
                    _deployment = Mathf.MoveTowards(_deployment, 0f, dt / _raiseSeconds);
                    if (_deployment == 0f)
                    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                        int landed = Count;
#endif
                        _voyage.Session.LandNetCatch(_raiseStartedAt);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                        Debug.Log($"Сети: подъём завершён, на палубу выложено рыб: {landed}.", this);
#endif
                        State = NetState.Stowed;
                        ResetSpill();
                    }
                    break;
            }
            UpdateVisual();
        }

        private void SpillWhileMoving(float dt)
        {
            if (Count == 0) { ResetSpill(); return; }
            if (Boat.CurrentSpeed < _spillSpeed || _spillPercentPerSecond <= 0) return;

            float beforeDelay = Mathf.Max(0f, _spillDelay - _movingWithFish);
            _movingWithFish = Mathf.Min(_spillDelay, _movingWithFish + dt);
            _spillSeconds += Mathf.Max(0f, dt - beforeDelay);
            while (_spillSeconds >= 1f && Count > 0)
            {
                _spillSeconds -= 1f;
                // Каждая секунда использует текущий остаток и округляет потерю вверх до целой рыбы.
                int lost = (int)(((long)Count * _spillPercentPerSecond + 99) / 100);
                int beforeSpill = Count;
                _voyage.Session.SpillNetFish(lost);
                SpilledThisHaul += beforeSpill - Count;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if (!_loggedSpill)
                {
                    _loggedSpill = true;
                    Debug.Log($"Сети: началась потеря улова, потеряно рыб: {lost}, осталось: {Count}.", this);
                }
#endif
            }
            if (Count == 0) ResetSpill();
        }

        internal void ResetForPort()
        {
            State = NetState.Stowed;
            _deployment = 0f;
            SpilledThisHaul = 0;
            _hintUntil = _nextContactCheck = 0f;
            ResetSpill();
            UpdateVisual();
        }

        private void ResetSpill()
        {
            _movingWithFish = 0f;
            _spillSeconds = 0f;
        }

        private void UpdateVisual()
        {
            if (_netVisual != null) _netVisual.localPosition = _stowedPosition + _deployedOffset * _deployment;
            if (_netSkins == null) return;
            // Key 1 folds each net against the gunwale. The base mesh hangs in the water.
            foreach (var skin in _netSkins)
                skin.SetBlendShapeWeight(0, (1f - _deployment) * 100f);
        }
    }
}
