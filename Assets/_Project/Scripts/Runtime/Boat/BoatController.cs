using SecondCatch.Application;
using SecondCatch.Stations;
using UnityEngine;
using UnityEngine.Serialization;

namespace SecondCatch.Boat
{
    /// <summary>Проецирует силу паруса на корпус, объединяет греблю, инерцию и поворот рулём.</summary>
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public sealed class BoatController : MonoBehaviour
    {
        [SerializeField] private WindController _wind;
        [SerializeField] private WaveController _waves;
        [SerializeField] private BoxCollider _coastHull;
        [SerializeField] private LayerMask _coastLayers;
        private const float CoastSkin = 0.025f;
        private readonly System.Collections.Generic.List<BoatDamageSource> _reefContacts = new();
        private Collider[] _nearbyCoast = new Collider[8];
        internal bool SweepsLayer(int layer) => _coastHull != null && (_coastLayers.value & (1 << layer)) != 0;
        internal bool IsCoastHull(Collider other) => other == _coastHull;
        internal bool BeginReefContact(BoatDamageSource source)
        {
            if (_reefContacts.Contains(source)) return false;
            _reefContacts.Add(source);
            return true;
        }

        private Vector3 _waveVelocity;
        private Vector3 _propulsionVelocity;
        private Vector3 _lastHullDirection = Vector3.forward;
        internal float PropulsionMultiplier { get; set; } = 1f;
        internal float RowingUpgradeScale { get; set; } = 1f;
        internal float TurnUpgradeScale { get; set; } = 1f;
        internal PortZone Berth { get; set; }
        public bool IsRespawning { get; internal set; }
        public Vector3 TotalBoatVelocity => _propulsionVelocity + WaveDrift;
        public Vector3 Velocity => TotalBoatVelocity;
        public Vector3 WaveDrift => _waveVelocity;
        [Tooltip("Forward sail thrust above this value takes over from rowing.")]
        [SerializeField, Min(0f)] private float _sailThrustEpsilon = 0.001f;
        public float SailThrustEpsilon => Mathf.Max(0f, _sailThrustEpsilon);
        public float SailForwardThrust => SailSpeedContribution;
        public Vector3 SailThrust => SailForce;
        public bool RowingAvailable => !IsRespawning && SailForwardThrust <= SailThrustEpsilon;
        public float RowingInput => _helm != null ? _helm.RowingInput : 0f;
        public float RowingThrust => RowingSpeedContribution;
        public string RowingAvailabilityText => RowingAvailable ? "Гребля доступна"
            : IsRespawning ? "Гребля недоступна: возврат в порт" : "Гребля недоступна: работает парус";
        [SerializeField] private HelmStation _helm;
        [SerializeField] private SailStation _sail;
        [SerializeField, Min(0f)] private float _maxSpeed = 4f;
        [SerializeField, Min(0f)] private float _sailSpeedMultiplier = 1f;
        [FormerlySerializedAs("_speedWithoutSail")]
        [SerializeField, Min(0f)] private float _rowingSpeed = 0.6f;
        [SerializeField, Min(0f)] private float _reverseRowingSpeed = 0.4f;
        [SerializeField, Min(0f)] private float _accelerationTime = 2f;
        [SerializeField, Min(0f)] private float _decelerationTime = 24f;
        [SerializeField, Min(0f)] private float _turnSpeed = 12f;
        [SerializeField, Min(0.01f)] private float _fullSteeringSpeed = 0.6f;
        [SerializeField, Range(0f, 1f)] private float _reverseSteeringMultiplier = 0.35f;
        [SerializeField, Range(0f, 180f)] private float _maxSailAngle = 180f;
        [SerializeField, Min(0.01f)] private float _sailEfficiencyExponent = 1f;
        [SerializeField, Range(0f, 1f)] private float _minimumSailEfficiency;
        [SerializeField, Range(0f, 1f)] private float _sailDirectionInfluence = 0.35f;
        [SerializeField, HideInInspector] private bool _healthSettingsMigrated;
        [SerializeField, HideInInspector] private float _maxHitPoints = 100f;
        [SerializeField, HideInInspector] private float _hitPoints = 100f;
        private BoatHealth _health;
        public BoatHealth Health => _health != null ? _health : GetComponent<BoatHealth>();
        // Старые сцены передают сохранённые настройки станции при загрузке.
        [SerializeField, HideInInspector] private bool _sailRaised;
        [SerializeField, HideInInspector] private float _sailAngle;
        [SerializeField, HideInInspector] private bool _stationStateMigrated;
        [SerializeField, Min(1f)] private float _mass = 1000f;
        [SerializeField, Min(1f)] private float _referenceMass = 1000f;
        [SerializeField, Min(0.01f)] private float _turnInertiaMultiplier = 1.5f;
        [SerializeField, Min(0.01f)] private float _turnAccelerationTime = 1.8f;
        [SerializeField, Min(0.01f)] private float _turnDecelerationTime = 2.5f;
        [SerializeField, Min(0f)] private float _movementResistance = 0.06f;
        [SerializeField, Min(0f)] private float _lateralResistance = 2.5f;
        [FormerlySerializedAs("_waveDriftResistance")]
        [SerializeField, Min(0.01f)] private float _waveDriftResponse = 1f;
        private float _currentSpeed;
        private float _longitudinalSpeed;
        private float _yawSpeed;
        public float Mass => Mathf.Max(1f, _mass);
        public float YawSpeed => _yawSpeed;
        private float MassRatio => Mass / Mathf.Max(1f, _referenceMass);

        public WindController Wind => _wind != null && _wind.isActiveAndEnabled ? _wind : null;
        public float CurrentSpeed => _currentSpeed;
        public float LongitudinalSpeed => _longitudinalSpeed;
        public bool IsSailing => SailSpeedContribution > 0f || Mathf.Abs(RowingSpeedContribution) > 0f;
        public SailPosition SailPosition => _sail != null ? _sail.Position : SecondCatch.Stations.SailPosition.Folded;
        public bool SailRaised => SailPosition != SecondCatch.Stations.SailPosition.Folded;
        public float SailAngle => _sail != null ? _sail.Angle : 0f;
        public float SailDeployment => _sail != null ? _sail.Deployment : 0f;
        public float MaxSailAngle => _maxSailAngle;
        public Vector3 HullDirection
        {
            get
            {
                Vector3 direction = transform.forward;
                direction.y = 0f;
                return direction.sqrMagnitude > 0.0001f ? direction.normalized : _lastHullDirection;
            }
        }
        public Vector3 SailDirection => Quaternion.AngleAxis(SailAngle, Vector3.up) * HullDirection;
        public Vector3 MovementDirection => Velocity.normalized;
        public HelmStation Helm => _helm;
        public SailStation Sail => _sail;
        public WaveController Waves => _waves != null && _waves.isActiveAndEnabled ? _waves : null;
        public bool HelmActive => _helm != null && _helm.Active;
        public bool IsRowing => RowingAvailable && Mathf.Abs(RowingInput) > 0.001f;
        public float Steering => _helm != null ? _helm.Steering : 0f;
        public float RudderAngle => _helm != null ? _helm.RudderAngle : 0f;
        private float WindCapture(Vector3 sailDirection) => Mathf.Lerp(_minimumSailEfficiency, 1f,
            Mathf.Pow(Mathf.Clamp01(Vector3.Dot(Wind.Direction, sailDirection)), Mathf.Max(0.01f, _sailEfficiencyExponent)));
        private Vector3 ForceDirection(Vector3 sailDirection) =>
            Vector3.Lerp(Wind.Direction, sailDirection, _sailDirectionInfluence).normalized;
        private float SailEfficiencyFor(Vector3 sailDirection) => Wind == null ? 0f
            : Wind.SailExposure * WindCapture(sailDirection) * Mathf.Max(0f, Vector3.Dot(ForceDirection(sailDirection), HullDirection));
        // A reachable trim depends on the wind relative to the hull, independently of the current sail angle.
        private float _lastTrimWindAngle = float.NaN;
        private Vector2 _lastTrimLimits;
        private float _bestTrimAngle;
        private const float UsefulSailEfficiency = 0.02f;

        public bool SailCatchesWind => SailEfficiency >= UsefulSailEfficiency;

        internal bool TryFindWorkingTrim(out float angle)
        {
            Vector2 limits = _sail.AngleLimits;
            Vector3 hull = HullDirection;
            float relativeWindAngle = Vector3.SignedAngle(hull, Wind.Direction, Vector3.up);
            if (relativeWindAngle != _lastTrimWindAngle || limits != _lastTrimLimits)
            {
                float bestEfficiency = 0f;
                _bestTrimAngle = float.NaN;
                int steps = Mathf.Max(1, Mathf.CeilToInt((limits.y - limits.x) / 5f));
                for (int step = 0; step <= steps; step++)
                {
                    float candidate = Mathf.Lerp(limits.x, limits.y, (float)step / steps);
                    float efficiency = SailEfficiencyFor(Quaternion.AngleAxis(candidate, Vector3.up) * hull);
                    if (efficiency < UsefulSailEfficiency || efficiency <= bestEfficiency) continue;
                    bestEfficiency = efficiency;
                    _bestTrimAngle = candidate;
                }
                _lastTrimWindAngle = relativeWindAngle;
                _lastTrimLimits = limits;
            }
            angle = _bestTrimAngle;
            return !float.IsNaN(angle);
        }

        public float SailEfficiency => SailEfficiencyFor(SailDirection);
        public Vector3 SailForce => Wind == null || _sail == null ? Vector3.zero
            : ForceDirection(SailDirection) * (Wind.Speed * Wind.Strength * Wind.SailInfluence * Wind.SailExposure * Mathf.Max(0f, _sailSpeedMultiplier)
                * WindCapture(SailDirection) * _sail.ThrustMultiplier * PropulsionMultiplier);
        public float SailSpeedContribution => Mathf.Max(0f, Vector3.Dot(SailForce, HullDirection));
        public float ForwardRowingContribution => IsRowing ? Mathf.Max(0f, _helm.RowingInput) * _rowingSpeed * RowingUpgradeScale : 0f;
        public float ReverseRowingContribution => IsRowing ? Mathf.Max(0f, -_helm.RowingInput) * _reverseRowingSpeed * RowingUpgradeScale : 0f;
        public float RowingSpeedContribution => ForwardRowingContribution - ReverseRowingContribution;
        public float MaxHitPoints => Health != null ? Health.Maximum : Mathf.Max(1f, _maxHitPoints);
        public float HitPoints => Health != null ? Health.Current : Mathf.Clamp(_hitPoints, 0f, MaxHitPoints);

        private void Awake()
        {
            _health = GetComponent<BoatHealth>();
            if (_health == null) _health = gameObject.AddComponent<BoatHealth>();
            if (!_health.UsesVoyageState && GetComponent<BoatRespawnController>() == null)
                gameObject.AddComponent<BoatRespawnController>();
            if (!_healthSettingsMigrated)
            {
                _health.ImportLegacy(_maxHitPoints, _hitPoints);
                _healthSettingsMigrated = true;
            }
            if (_helm == null) _helm = GetComponentInChildren<HelmStation>(true);
            if (_sail == null) _sail = GetComponentInChildren<SailStation>(true);
            if (!_stationStateMigrated && _sail != null)
            {
                if (_sailRaised) _sail.SetPosition(SecondCatch.Stations.SailPosition.Full);
                if (_sailAngle != 0f) _sail.SetAngle(_sailAngle);
                _stationStateMigrated = true;
            }
        }

        public void SetHitPoints(float hitPoints)
        {
            if (Health != null) Health.SetCurrent(hitPoints);
            else _hitPoints = Mathf.Clamp(hitPoints, 0f, MaxHitPoints);
        }
        public void TakeDamage(float amount) { if (Health != null) Health.TakeDamage(amount); }
        public void SetHelmActive(bool active) { if (_helm != null) _helm.SetActive(active && !IsRespawning); }
        public void SetSteering(float steering) { if (_helm != null) _helm.SetSteering(IsRespawning ? 0f : steering); }
        public void SetRowing(bool rowing) { if (_helm != null) _helm.SetRowing(rowing && !IsRespawning ? 1f : 0f); }
        public void SetSailRaised(bool raised)
        {
            if (_sail != null) _sail.SetPosition(raised ? SecondCatch.Stations.SailPosition.Full : SecondCatch.Stations.SailPosition.Folded);
        }
        public void SetSailAngle(float angle) { if (_sail != null) _sail.SetAngle(angle); }

        private void Update() => AdvanceMotion(Time.deltaTime);

        private void AdvanceMotion(float dt)
        {
            if (IsRespawning || dt <= 0f || (Berth != null && Berth.HoldingDock))
            {
                _currentSpeed = 0f;
                return;
            }
            // Состояния хода и волн независимы; визуальная поверхность не владеет скоростью лодки.
            AdvancePropulsion(dt);
            AdvanceYaw(dt);
            ApplyWaveField(dt);
            _lastHullDirection = HullDirection;
            _longitudinalSpeed = Vector3.Dot(_propulsionVelocity, _lastHullDirection);
            Vector3 displacement = Velocity * dt;
            if (Berth != null)
                displacement = Berth.KeepClearOfPier(transform, transform.position + displacement, transform.rotation) - transform.position;
            Vector3 moved = MoveHull(displacement);
            _currentSpeed = IsRespawning ? 0f : moved.magnitude / dt;
        }

        private Vector3 CoastHalfSize => Vector3.Scale(_coastHull.size, _coastHull.transform.lossyScale) * 0.5f;

        private Vector3 MoveHull(Vector3 displacement)
        {
            float distance = displacement.magnitude;
            if (_coastHull == null || distance < 0.00001f)
            {
                transform.position += displacement;
                return displacement;
            }

            // Проверяем весь путь корпуса до перемещения, чтобы не перескочить через тонкий пирс.
            Transform hull = _coastHull.transform;
            Vector3 halfSize = CoastHalfSize;
            Vector3 direction = displacement / distance;
            Vector3 center = hull.TransformPoint(_coastHull.center);
            if (_reefContacts.Count > 0) ReleaseSeparatedReefs(center, halfSize, hull.rotation);
            // Waves can tilt a corner into the coast between two sweeps. PhysX's single-hit
            // sweep can miss a collider it already overlaps. Push just that contact clear
            // before sweeping so rowing away and turning work from the same position.
            Vector3 separation = SeparateFromShore(hull, center, halfSize);
            if (separation.sqrMagnitude > 0f)
            {
                transform.position += separation;
                center += separation;
            }
            if (Physics.BoxCast(center, halfSize, direction, out RaycastHit hit,
                hull.rotation, distance + CoastSkin, _coastLayers, QueryTriggerInteraction.Ignore))
            {
                Vector3 allowed = direction * Mathf.Max(0f, hit.distance - CoastSkin);
                transform.position += allowed;
                if (hit.collider.TryGetComponent<BoatDamageSource>(out var hazard) && hazard.isActiveAndEnabled)
                {
                    float closingSpeed = ClosingSpeed(hit.normal);
                    hazard.HitHull(_coastHull, hit.point, closingSpeed, this);
                }
                _propulsionVelocity = Vector3.zero;
                _waveVelocity = Vector3.zero;
                _longitudinalSpeed = 0f;
                return allowed;
            }
            transform.position += displacement;
            return displacement;
        }

        // Boat speed is horizontal. The slope of a rock above the waterline must not reduce
        // the measured closing speed of a head-on impact.
        internal float ClosingSpeed(Vector3 normal)
        {
            Vector3 horizontal = Vector3.ProjectOnPlane(normal, Vector3.up);
            if (horizontal.sqrMagnitude <= 0.01f) return 0f;
            float closing = -Vector3.Dot(Velocity, horizontal.normalized);
            // A sustained forward stroke is rated through the water. Count it even against
            // the ordinary counter-current, provided the vessel is making headway into the face.
            float stroke = ForwardRowingContribution;
            if (RowingInput >= 0.98f && stroke > 0f && _longitudinalSpeed >= 0.95f * stroke
                && Vector3.Dot(Velocity, HullDirection) >= 0.8f * stroke && closing >= 0.7f * Velocity.magnitude)
                return Mathf.Max(closing, stroke);
            return closing;
        }

        private Vector3 SeparateFromShore(Transform hull, Vector3 center, Vector3 halfSize)
        {
            int count = NearbyCoast(center, halfSize, hull.rotation, QueryTriggerInteraction.Ignore);
            Vector3 shift = Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                Collider other = _nearbyCoast[i];
                if (!Physics.ComputePenetration(_coastHull, hull.position + shift, hull.rotation,
                    other, other.transform.position, other.transform.rotation, out Vector3 normal, out float depth))
                    continue;

                Vector3 horizontal = Vector3.ProjectOnPlane(normal, Vector3.up);
                // Buoyancy owns vertical clearance above submerged ground.
                if (horizontal.sqrMagnitude < 0.25f) continue;
                if (other.TryGetComponent<BoatDamageSource>(out var hazard) && hazard.isActiveAndEnabled)
                    // ComputePenetration gives a separation direction, not a contact position.
                    // Resolve the impact from the obstacle collider just as on trigger entry.
                    hazard.HitHull(_coastHull, null, ClosingSpeed(normal), this);
                shift += horizontal * ((depth + CoastSkin) / horizontal.sqrMagnitude);
            }
            return shift;
        }

        private int NearbyCoast(Vector3 center, Vector3 halfSize, Quaternion rotation, QueryTriggerInteraction triggers)
        {
            int count;
            while ((count = Physics.OverlapBoxNonAlloc(center, halfSize, _nearbyCoast, rotation, _coastLayers, triggers)) == _nearbyCoast.Length)
                System.Array.Resize(ref _nearbyCoast, count * 2);
            return count;
        }

        private void ReleaseSeparatedReefs(Vector3 center, Vector3 halfSize, Quaternion rotation)
        {
            // BoxCast stops a skin width short of the surface. Keep the latch across that gap.
            int count = NearbyCoast(center, halfSize + Vector3.one * (2f * CoastSkin), rotation, QueryTriggerInteraction.Collide);
            for (int contact = _reefContacts.Count - 1; contact >= 0; contact--)
            {
                bool touching = false;
                for (int i = 0; i < count && !touching; i++)
                    touching = _reefContacts[contact] != null && _nearbyCoast[i].gameObject == _reefContacts[contact].gameObject;
                if (!touching) _reefContacts.RemoveAt(contact);
            }
        }

        private void AdvancePropulsion(float dt)
        {
            Vector3 forward = HullDirection;
            float currentSpeed = Vector3.Dot(_propulsionVelocity, forward);
            Vector3 lateral = _propulsionVelocity - forward * currentSpeed;
            float maximumSpeed = Mathf.Max(0f, _maxSpeed) * PropulsionMultiplier;
            float targetSpeed = Mathf.Clamp(SailSpeedContribution + RowingSpeedContribution,
                -Mathf.Max(0f, _reverseRowingSpeed) * PropulsionMultiplier, maximumSpeed);
            bool reversing = currentSpeed * targetSpeed < 0f;
            bool accelerating = !reversing && Mathf.Abs(targetSpeed) > Mathf.Abs(currentSpeed);
            float responseTime = accelerating ? _accelerationTime : _decelerationTime;
            float intermediateTarget = reversing ? 0f : targetSpeed;
            // Apply drag before this frame's stroke so a sustained oar input can reach its
            // authored 1.2 m/s impact threshold at every frame rate.
            currentSpeed *= Mathf.Exp(-Mathf.Max(0f, _movementResistance) / MassRatio * dt);
            float speed = responseTime <= 0f ? intermediateTarget : Mathf.MoveTowards(currentSpeed,
                intermediateTarget, Mathf.Max(0.01f, maximumSpeed) / (responseTime * MassRatio) * dt);
            lateral *= Mathf.Exp(-Mathf.Max(0f, _lateralResistance) / MassRatio * dt);
            // Сохраняем рассчитанный разгон один раз. Дрейф не входит в обратную связь тяги.
            _propulsionVelocity = forward * speed + lateral;
            _longitudinalSpeed = speed;
        }

        private void AdvanceYaw(float dt)
        {
            float steering = _helm != null ? _helm.CourseCorrection : 0f;
            float authority = Mathf.Clamp01(Velocity.magnitude / Mathf.Max(0.01f, _fullSteeringSpeed));
            float reverseFactor = _longitudinalSpeed < 0f ? _reverseSteeringMultiplier : 1f;
            float inertia = Mathf.Max(0.01f, _turnInertiaMultiplier * MassRatio);
            float maximumYaw = Mathf.Max(0f, _turnSpeed) * TurnUpgradeScale / Mathf.Sqrt(inertia);
            float targetYaw = steering * maximumYaw * authority * reverseFactor;
            bool buildingTurn = _yawSpeed * targetYaw >= 0f && Mathf.Abs(targetYaw) > Mathf.Abs(_yawSpeed);
            float turnTime = buildingTurn ? _turnAccelerationTime : _turnDecelerationTime;
            _yawSpeed = Mathf.MoveTowards(_yawSpeed, targetYaw,
                Mathf.Max(0.01f, maximumYaw) / (Mathf.Max(0.01f, turnTime) * inertia) * dt);
            // Поворачивается корпус; оба мировых вектора скорости сохраняют свой импульс.
            float angle = _yawSpeed * dt;
            if (Mathf.Abs(angle) < 0.00001f) return;
            Quaternion turn = Quaternion.AngleAxis(angle, Vector3.up);
            if (_coastHull != null)
            {
                Transform hull = _coastHull.transform;
                Vector3 center = hull.TransformPoint(_coastHull.center);
                Vector3 nextCenter = transform.position + turn * (center - transform.position);
                if (Physics.CheckBox(nextCenter, CoastHalfSize, turn * hull.rotation, _coastLayers,
                    QueryTriggerInteraction.Ignore))
                {
                    _yawSpeed = 0f;
                    return;
                }
            }
            transform.rotation = turn * transform.rotation;
        }

        private void ApplyWaveField(float dt)
        {
            bool hasWaves = _waves != null && _waves.isActiveAndEnabled;
            Vector3 position = transform.position;
            Vector3 driftTarget = hasWaves ? _waves.DriftVelocityAt(position) : Vector3.zero;
            float response = 1f - Mathf.Exp(-Mathf.Max(0.01f, _waveDriftResponse) / MassRatio * dt);
            _waveVelocity = Vector3.Lerp(_waveVelocity, driftTarget, response);
            if (!hasWaves) return;
            Vector3 inward = _waves.DirectionToCenter(position);
            float outwardSpeed = Mathf.Max(0f, -Vector3.Dot(Velocity, inward));
            float reduction = outwardSpeed * (1f - Mathf.Exp(-_waves.ResistanceAt(position) / MassRatio * dt));
            // Уменьшаем только наружный ход каждого источника; не переносим дрейф обратно в тягу.
            float propulsionOutward = Mathf.Max(0f, -Vector3.Dot(_propulsionVelocity, inward));
            float waveOutward = Mathf.Max(0f, -Vector3.Dot(_waveVelocity, inward));
            float totalOutward = propulsionOutward + waveOutward;
            if (totalOutward <= 0f) return;
            Vector3 correction = inward * reduction;
            _propulsionVelocity += correction * (propulsionOutward / totalOutward);
            _waveVelocity += correction * (waveOutward / totalOutward);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>По явному запросу печатает один снимок цепочки движения без постоянного лога.</summary>
        [ContextMenu("Диагностика движения лодки")]
        private void LogMotionSnapshot()
        {
            Rigidbody body = GetComponent<Rigidbody>();
            WindController wind = Wind;
            Vector3 driftTarget = _waves != null && _waves.isActiveAndEnabled
                ? _waves.DriftVelocityAt(transform.position) : Vector3.zero;
            string bodyState = body == null ? "нет" : $"kinematic={body.isKinematic}, constraints={body.constraints}, sleeping={body.IsSleeping()}";
            Debug.Log($"Лодка: active={isActiveAndEnabled}, respawn={IsRespawning}, dt={Time.deltaTime:0.0000}, " +
                $"massRatio={MassRatio:0.000}, helm={HelmActive}, rowingInput={(_helm != null ? _helm.RowingInput : 0f):0.000}, " +
                $"rowing={RowingSpeedContribution:0.000}, sail={SailSpeedContribution:0.000}, " +
                $"outerCalm={(wind != null && wind.IsInOuterCalm)}, sailExposure={(wind != null ? wind.SailExposure : 0f):0.000}, " +
                $"deployment={SailDeployment:0.000}, projection={Vector3.Dot(SailForce, HullDirection):0.000}, " +
                $"waveTarget={driftTarget}, propulsion={_propulsionVelocity}, drift={_waveVelocity}, " +
                $"velocity={Velocity}, body=[{bodyState}]", this);
        }
#endif

        /// <summary>Сбрасывает инерцию и команды руля при возврате в порт.</summary>
        public void ResetMotion()
        {
            if (_helm != null) _helm.ResetMotion();
            _currentSpeed = 0f;
            _longitudinalSpeed = 0f;
            _yawSpeed = 0f;
            _waveVelocity = Vector3.zero;
            _propulsionVelocity = Vector3.zero;
        }

        private void OnDisable()
        {
            ResetMotion();
        }
    }
}
