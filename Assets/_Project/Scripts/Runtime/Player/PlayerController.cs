using System.Collections.Generic;
using SecondCatch.Application;
using SecondCatch.Boat;
using SecondCatch.Input;
using SecondCatch.Fishing;
using SecondCatch.Stations;
using UnityEngine;

namespace SecondCatch.Player
{
    /// <summary>Перемещает игрока внутри палубы и направляет ввод в одну активную станцию.</summary>
    [DisallowMultipleComponent]
    public sealed class PlayerController : MonoBehaviour
    {
        [SerializeField] private BoatController _boat;
        [SerializeField] private Transform _movementReference;
        [SerializeField, Min(0f)] private float _walkSpeed = 1.5f;
        [SerializeField] private Vector2 _deckCenter = Vector2.zero;
        [SerializeField] private Vector2 _deckHalfExtents = new Vector2(1f, 2f);
        [SerializeField, Min(0f)] private float _edgePadding = 0.18f;
        [System.Serializable]
        private struct DeckSection
        {
            public float Z;
            public float Port;
            public float Starboard;
            public float HeightOffset;
        }

        [Tooltip("Walkable limits in boat space, sampled from stern to bow with the character radius inset.")]
        [SerializeField] private DeckSection[] _walkableSections;
        [SerializeField] private StationInteraction[] _stations;
        [SerializeField] private CargoHold[] _barrels;
        private PortZone Berth => _boat != null ? _boat.Berth : null;
        internal bool InBerth => Berth != null && Berth.InBerth;
        internal bool CanDock => Berth != null && Berth.CanDock;
        private CargoHold _releasingBarrel;
        private StationInteraction _activeStation;
        private float _deckHeight;
        private Vector3 _startPosition;
        private Quaternion _startRotation;

        public Vector3 LocalWalkDirection { get; private set; }
        public BoatController Boat => _boat;
        internal IReadOnlyList<CargoHold> Barrels => _barrels;
        public StationInteraction ActiveStation => _activeStation;
        public PlayerControlMode ControlMode { get; private set; } = PlayerControlMode.Walking;
        /// <summary>Множитель скорости для будущего бега; Shift пока не обрабатывается.</summary>
        public float MovementSpeedMultiplier { get; set; } = 1f;

        private void Awake()
        {
            if (_boat == null) _boat = GetComponentInParent<BoatController>();
            if (_boat == null)
            {
                Debug.LogError("Игроку нужна ссылка на лодку.", this);
                enabled = false;
                return;
            }
            transform.SetParent(_boat.transform, true);
            _deckHeight = transform.localPosition.y;
            ConstrainToDeck();
            _startPosition = transform.localPosition;
            _startRotation = transform.localRotation;
            CacheArmRest();
        }

        private void Update()
        {
            LocalWalkDirection = Vector3.zero;
            if (SecondCatch.UI.PauseMenu.IsPaused) return;
            HandleSailWheel();
            if (_boat == null || !_boat.isActiveAndEnabled || _boat.IsRespawning)
            {
                CancelBarrelRelease();
                ExitStation();
                return;
            }
            bool stationPressed = Berth != null ? Berth.ReadStationPress() : GameplayInput.InteractPressed;
            if (!_boat.isActiveAndEnabled) return; // Docking completed this frame.
            if (ControlMode != PlayerControlMode.Walking)
            {
                if (_activeStation == null || !_activeStation.isActiveAndEnabled || GameplayInput.CancelPressed)
                    ExitStation();
                else if (stationPressed && !_activeStation.TryInteract())
                    ExitStation();
                else
                    _activeStation.HandleInput(GameplayInput.Movement);
                return;
            }
            if (stationPressed)
            {
                _releasingBarrel = GetAvailableBarrel();
                if (_releasingBarrel == null && TryEnterNearestStation()) return;
            }
            Move(GameplayInput.Movement);
            if (_releasingBarrel != null && (!GameplayInput.InteractHeld
                || _releasingBarrel != GetAvailableBarrel() || _releasingBarrel.AdvanceRelease(Time.deltaTime)))
                CancelBarrelRelease();
        }

        private float _sailWheelCooldown;

        // Свободное колесо мыши поднимает/опускает парус из любого режима, даже с руля.
        private void HandleSailWheel()
        {
            _sailWheelCooldown -= Time.deltaTime;
            float wheel = GameplayInput.SailWheelDelta;
            if (wheel == 0f || _sailWheelCooldown > 0f || _boat == null
                || !_boat.isActiveAndEnabled || _boat.IsRespawning) return;
            SailStation sail = _boat.Sail;
            // Колесо у станции паруса — ручное; вне станции — только с нанятым парусником (ГД 2026-12-09).
            if (sail == null || (!sail.CrewActive && _activeStation != sail)) return;
            if (wheel > 0f) sail.Raise(); else sail.Lower();
            _sailWheelCooldown = 0.18f;
        }

        private static readonly int WalkSpeed = Animator.StringToHash("Speed");
        private static readonly int Strafe = Animator.StringToHash("Strafe");
        private static readonly int MirrorStrafe = Animator.StringToHash("MirrorStrafe");
        private Animator _animator;

        // Generic-клип ходьбы проигрывает мах рук без muscle-ограничений Humanoid-ретаргета —
        // без гашения амплитуды руки входят в торс (ГД 2026-12-11). Масштаб крутится в Inspector.
        [SerializeField, Range(0f, 1f)] private float _armSwingScale = 0.55f;
        private Transform[] _armBones;
        private Quaternion[] _armRest;

        private void CacheArmRest()
        {
            var animator = GetComponentInChildren<Animator>(true);
            if (animator == null) return;
            var names = new[] { "shoulder.l", "shoulder.r", "arm_stretch.l", "arm_stretch.r", "forearm_stretch.l", "forearm_stretch.r" };
            var bones = new System.Collections.Generic.List<Transform>();
            var rests = new System.Collections.Generic.List<Quaternion>();
            foreach (var t in animator.GetComponentsInChildren<Transform>(true))
            {
                if (System.Array.IndexOf(names, t.name) < 0) continue;
                bones.Add(t);
                rests.Add(t.localRotation);
            }
            _armBones = bones.ToArray();
            _armRest = rests.ToArray();
        }

        private void LateUpdate()
        {
            if (_animator == null || _armBones == null || _armBones.Length == 0) return;
            if (!_animator.GetCurrentAnimatorStateInfo(0).IsName("Walk")) return;
            for (int i = 0; i < _armBones.Length; i++)
                _armBones[i].localRotation = Quaternion.SlerpUnclamped(_armRest[i], _armBones[i].localRotation, _armSwingScale);
        }

        private void Move(Vector2 input)
        {
            Vector3 forward = _movementReference != null ? Vector3.ProjectOnPlane(_movementReference.forward, Vector3.up).normalized : Vector3.forward;
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 direction = Vector3.ClampMagnitude(right * input.x + forward * input.y, 1f);
            float strafe = Mathf.Abs(input.x) > 0.1f && Mathf.Abs(input.y) < 0.1f ? input.x : 0f;
            if (direction.sqrMagnitude > 0.01f)
            {
                Vector3 facing = _boat.transform.InverseTransformDirection(strafe == 0f ? direction : forward);
                facing.y = 0f;
                if (facing.sqrMagnitude > 0.01f) transform.localRotation = Quaternion.LookRotation(facing);
            }
            Vector3 before = transform.localPosition;
            transform.position += direction * (_walkSpeed * Mathf.Max(0f, MovementSpeedMultiplier) * Time.deltaTime);
            ConstrainToDeck();
            Vector3 localStep = transform.localPosition - before;
            localStep.y = 0f;
            LocalWalkDirection = Vector3.ClampMagnitude(localStep / Mathf.Max(0.001f, _walkSpeed * Time.deltaTime), 1f);
            SetLocomotion(LocalWalkDirection.magnitude, strafe);
        }

        private void SetLocomotion(float speed, float strafe)
        {
            if (_animator == null) _animator = GetComponentInChildren<Animator>();
            if (_animator == null || _animator.runtimeAnimatorController == null) return;
            _animator.SetFloat(WalkSpeed, speed);
            _animator.SetFloat(Strafe, strafe);
            _animator.SetBool(MirrorStrafe, strafe < 0f);
        }

        private void ConstrainToDeck()
        {
            Vector3 position = transform.localPosition;
            position.y = _deckHeight;
            if (_walkableSections != null && _walkableSections.Length >= 2)
            {
                position.z = Mathf.Clamp(position.z, _walkableSections[0].Z, _walkableSections[_walkableSections.Length - 1].Z);
                for (int i = 1; i < _walkableSections.Length; i++)
                {
                    DeckSection start = _walkableSections[i - 1];
                    DeckSection end = _walkableSections[i];
                    if (position.z > end.Z) continue;
                    float t = Mathf.InverseLerp(start.Z, end.Z, position.z);
                    position.x = Mathf.Clamp(position.x, Mathf.Lerp(start.Port, end.Port, t),
                        Mathf.Lerp(start.Starboard, end.Starboard, t));
                    position.y += Mathf.Lerp(start.HeightOffset, end.HeightOffset, t);
                    break;
                }
            }
            else
            {
                float width = Mathf.Max(0f, _deckHalfExtents.x - _edgePadding);
                float length = Mathf.Max(0f, _deckHalfExtents.y - _edgePadding);
                position.x = Mathf.Clamp(position.x, _deckCenter.x - width, _deckCenter.x + width);
                position.z = Mathf.Clamp(position.z, _deckCenter.y - length, _deckCenter.y + length);
            }
            transform.localPosition = position;
        }

        public CargoHold GetAvailableBarrel()
        {
            if (InBerth || ControlMode != PlayerControlMode.Walking || _barrels == null) return null;
            StationInteraction station = GetAvailableStation();
            float bestDistance = station != null ? station.DistanceSquared(this) : float.PositiveInfinity;
            CargoHold nearest = null;
            foreach (CargoHold barrel in _barrels)
            {
                if (barrel == null || !barrel.CanReleaseNear(this, out float distance) || distance >= bestDistance)
                    continue;
                bestDistance = distance;
                nearest = barrel;
            }
            return nearest;
        }

        private void CancelBarrelRelease()
        {
            if (_releasingBarrel != null) _releasingBarrel.CancelRelease();
            _releasingBarrel = null;
        }

        internal float GetNearestDeckEdge(Vector3 worldPosition, out Vector3 outward)
        {
            Vector3 local = _boat.transform.InverseTransformPoint(worldPosition);
            float x = local.x - _deckCenter.x;
            float z = local.z - _deckCenter.y;
            float sideDistance = _deckHalfExtents.x - Mathf.Abs(x);
            float endDistance = _deckHalfExtents.y - Mathf.Abs(z);
            Vector3 direction = sideDistance <= endDistance
                ? Vector3.right * Mathf.Sign(x)
                : Vector3.forward * Mathf.Sign(z);
            outward = _boat.transform.TransformVector(direction);
            return Mathf.Min(sideDistance, endDistance);
        }

        private bool TryEnterNearestStation()
        {
            StationInteraction nearest = GetAvailableStation();
            return nearest != null && nearest.TryEnter(this);
        }

        /// <summary>Возвращает ту же доступную станцию, которую выберет взаимодействие по E.</summary>
        public StationInteraction GetAvailableStation()
        {
            if (!isActiveAndEnabled || ControlMode != PlayerControlMode.Walking || _stations == null) return null;
            StationInteraction nearest = null;
            float distance = float.PositiveInfinity;
            foreach (StationInteraction station in _stations)
            {
                if (station == null || !station.CanEnter(this)) continue;
                float candidateDistance = station.DistanceSquared(this);
                if (candidateDistance >= distance) continue;
                nearest = station;
                distance = candidateDistance;
            }
            return nearest;
        }

        /// <summary>Фиксирует режим после проверки доступности станции.</summary>
        internal void BeginStation(StationInteraction station)
        {
            CancelBarrelRelease();
            SetLocomotion(0f, 0f);
            _activeStation = station;
            ControlMode = station.ControlMode;
        }

        /// <summary>Возвращает ходьбу и освобождает ввод станции, сохраняя позицию на палубе.</summary>
        public void ExitStation()
        {
            StationInteraction station = _activeStation;
            _activeStation = null;
            ControlMode = PlayerControlMode.Walking;
            if (station != null) station.Release(this);
        }

        /// <summary>Освобождает станцию и возвращает игрока к исходной позиции палубы.</summary>
        public void ReturnToBoatStart()
        {
            ExitStation();
            transform.SetParent(_boat.transform, false);
            transform.localPosition = _startPosition;
            transform.localRotation = _startRotation;
            ConstrainToDeck();
        }

        private void OnDisable()
        {
            Berth?.CancelHold();
            CancelBarrelRelease();
            ExitStation();
        }
    }
}
