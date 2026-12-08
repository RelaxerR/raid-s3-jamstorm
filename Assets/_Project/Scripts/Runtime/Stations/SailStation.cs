using SecondCatch.Player;
using SecondCatch.Solo;
using UnityEngine;

namespace SecondCatch.Stations
{
    /// <summary>Три сохраняемых положения паруса.</summary>
    public enum SailPosition { Folded, Partial, Full }

    /// <summary>Парус: три положения и автоматический трим по ветру. Ручное вращение A/D убрано.</summary>
    [DefaultExecutionOrder(50)]
    public sealed class SailStation : StationInteraction
    {
        [SerializeField] private Transform _sailVisual;
        [SerializeField, Range(0.01f, 1f)] private float _loweredHeightRatio = 0.15f;
        [SerializeField, Min(0f)] private float _rotationSpeed = 45f;
        [SerializeField] private SailPosition _position;
        [SerializeField, Range(-180f, 180f)] private float _angle;
        [SerializeField, Range(0f, 1f)] private float _partialMultiplier = 0.5f;
        [SerializeField, Min(0.01f)] private float _stateChangeSpeed = 1f;
        [SerializeField, Min(0.01f)] private float _stepRepeatInterval = 0.4f;
        [SerializeField, Min(0.01f)] private float _rotationBrakingTime = 0.9f;
        [SerializeField] private Vector2 _angleRange = new Vector2(-180f, 180f);
        public float AngularVelocity { get; private set; }
        private Vector3 _raisedScale;
        private Quaternion _initialRotation;
        private int _previousStep;
        private float _repeatRemaining;
        private float _deployment;
        private SoloGameSession _session;

        public void BindSession(SoloGameSession session) => _session = session;
        public override PlayerControlMode ControlMode => PlayerControlMode.Sail;
        public bool CrewActive => Operator == null && _session?.AtSea == true
            && _session.CrewAt(SoloGameSession.SAIL_ID) != null;
        public SailPosition Position => _position;
        public float Angle => _angle;
        public float Deployment => _deployment;
        public float ThrustMultiplier => _deployment;
        private float TargetDeployment => _position == SailPosition.Full ? 1f
            : _position == SailPosition.Partial ? _partialMultiplier : 0f;

        private void Awake()
        {
            _deployment = TargetDeployment;
            if (_sailVisual != null)
            {
                _raisedScale = _sailVisual.localScale;
                _initialRotation = _sailVisual.localRotation;
            }
            UpdateVisual();
        }

        public void SetPosition(SailPosition position) => _position = (SailPosition)Mathf.Clamp((int)position, 0, 2);
        public void Raise() => SetPosition((SailPosition)((int)_position + 1));
        public void Lower() => SetPosition((SailPosition)((int)_position - 1));
        internal Vector2 AngleLimits
        {
            get
            {
                float limit = Boat != null ? Boat.MaxSailAngle : 180f;
                return new Vector2(Mathf.Clamp(Mathf.Min(_angleRange.x, _angleRange.y), -limit, limit),
                    Mathf.Clamp(Mathf.Max(_angleRange.x, _angleRange.y), -limit, limit));
            }
        }

        public void SetAngle(float angle)
        {
            Vector2 limits = AngleLimits;
            _angle = Mathf.Clamp(angle, limits.x, limits.y);
        }

        public override void HandleInput(Vector2 input)
        {
            int step = input.y > 0f ? 1 : input.y < 0f ? -1 : 0;
            _repeatRemaining -= Time.deltaTime;
            if (step != 0 && (step != _previousStep || _repeatRemaining <= 0f))
            {
                SetPosition((SailPosition)((int)_position + step));
                _repeatRemaining = Mathf.Max(0.01f, _stepRepeatInterval);
            }
            _previousStep = step;
        }

        protected override void OnExited()
        {
            _previousStep = 0;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            AngularVelocity = 0f;
        }

        private void Update() => Advance(Time.deltaTime);

        private void Advance(float dt)
        {
            // Анна ставит полный парус при рабочем ветре и складывает его в штиль, чтобы гребля была доступна.
            if (CrewActive && Boat != null && !Boat.IsRespawning)
            {
                var wind = Boat.Wind;
                bool useful = wind != null && wind.SailExposure > 0f && wind.SailInfluence > 0f && wind.Speed > 0.05f;
                SetPosition(useful ? SailPosition.Full : SailPosition.Folded);
            }
            // Парус сам держит рабочий трим по ветру, даже когда игрок у руля. Ручное вращение A/D убрано.
            if (Boat != null && !Boat.IsRespawning && _position != SailPosition.Folded
                && Boat.Wind != null && Boat.TryFindWorkingTrim(out float target))
            {
                float next = Mathf.MoveTowardsAngle(_angle, target, Mathf.Max(0f, _rotationSpeed) * dt);
                AngularVelocity = dt > 0f ? Mathf.DeltaAngle(_angle, next) / dt : 0f;
                SetAngle(next);
            }
            else
            {
                AngularVelocity = Mathf.MoveTowards(AngularVelocity, 0f,
                    Mathf.Max(0f, _rotationSpeed) / Mathf.Max(0.01f, _rotationBrakingTime) * dt);
            }
            _deployment = Mathf.MoveTowards(_deployment, TargetDeployment,
                Mathf.Max(0.01f, _stateChangeSpeed) * dt);
        }

        private void LateUpdate() => UpdateVisual();

        private void UpdateVisual()
        {
            if (_sailVisual == null) return;
            Vector3 scale = _raisedScale;
            scale.y *= Mathf.Lerp(_loweredHeightRatio, 1f, _deployment);
            _sailVisual.localScale = scale;
            _sailVisual.localRotation = Quaternion.AngleAxis(_angle, Vector3.up) * _initialRotation;
        }
    }
}
