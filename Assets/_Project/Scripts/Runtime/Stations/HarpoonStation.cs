using SecondCatch.Application;
using SecondCatch.Fishing;
using SecondCatch.Input;
using SecondCatch.Player;
using SecondCatch.Solo;
using UnityEngine;

namespace SecondCatch.Stations
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(80)]
    public sealed class HarpoonStation : StationInteraction
    {
        [SerializeField] private HomeShallowsController _voyage;
        [SerializeField] private UnityEngine.Camera _camera;
        [SerializeField] private Transform _launcher;
        [SerializeField] private Collider _target;
        [SerializeField] private Transform _patrolBody;
        [SerializeField] private SchoolFishModels _fishModels;
        [Tooltip("Optional large fish on grounds placed by the level designer. The primary patrol is always available.")]
        [SerializeField] private Collider[] _crimsonGrounds = System.Array.Empty<Collider>();
        private Vector3[] _crimsonCenters;
        private int? _groundSeed;
        private Collider _patrolFish;
        private RaycastHit[] _fishHits = new RaycastHit[32];
        [SerializeField] private GameObject _carcass;
        [SerializeField] private OceanSystem _ocean;
        [SerializeField] private Material _lineMaterial;
        [SerializeField] private AudioSource _feedbackAudio;
        [SerializeField] private AudioClip _lossSound;
        [SerializeField] private AudioClip _lineSnapSound;
        [SerializeField] private AudioClip _aimSound;
        [SerializeField] private AudioClip _shotSound;
        [SerializeField] private AudioClip _hitSound;
        [SerializeField] private AudioClip _tensionSound;

        private const float ShotCooldown = 0.45f;
        private const float TraceSeconds = 0.23f;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private RaycastHit[] _obstacleHits = new RaycastHit[8];
        private MaterialPropertyBlock _lineProperties;
        private HarpoonLine _fight;
        private float _openingDistanceLeft;
        private Vector3 _openingDirection;
        private SkinnedMeshRenderer _bow;
        private int _drawShape;
        private LineRenderer _line;
        private LineRenderer _shotHead;
        private Color _normalLineColor;
        private Vector3 _patrolCenter;
        private Vector3 _shotOrigin;
        private Vector3 _shotEnd;
        private Vector3 _fixedOffset;
        private float _nextShot;
        private float _traceUntil;
        private float _feedbackUntil;
        private string _feedback;
        private bool _missed;
        private bool _cast;
        private bool _wasVoyaging;
        private bool _tensionWarning;

        public override PlayerControlMode ControlMode => PlayerControlMode.Harpoon;
        // Гарпун доступен только после покупки в верфи (ГД 2026-12-08).
        public override bool CanEnter(PlayerController player) => base.CanEnter(player)
            && _voyage != null && _voyage.Session?.HarpoonOwned == true;
        public bool TakingLine => _openingDistanceLeft > 0f;
        public override bool AllowsCameraOrbit => false;
        public Transform CameraAnchor => _launcher;
        public Transform FishTarget => _target != null ? _target.transform : null;
        // Прицел-пушка (ГД 2026-12-08): камера вращается мышью, выстрел по центру экрана.
        public float AimYaw { get; private set; }
        public float AimPitch { get; private set; }
        public Vector3 AimDirection => Quaternion.Euler(AimPitch, AimYaw, 0f) * Vector3.forward;
        public bool Fighting => _fight != null;
        public bool Secured { get; private set; }
        public bool CardOpen { get; private set; }
        public bool CaughtThisVoyage => _voyage?.Session?.UniqueFishCaughtThisVoyage == true;
        public bool WillReplace => _voyage?.Session?.UniqueFishFull == true;
        // Длина базовая; улучшение лески теперь даёт сопротивление натяжению (ГД 2026-12-08).
        public float LineLength => HarpoonLine.BaseMaximumLength;
        public bool Running => _fight?.Running == true;
        public int RunDirection { get; private set; }
        public float Tension => _fight?.Tension ?? 0f;
        public float Length => _fight?.Length ?? 0f;
        public float Progress => _fight?.Progress(Vector3.ProjectOnPlane(_target.transform.position - Muzzle, Vector3.up).magnitude) ?? 0f;
        public string RecentLoss { get; private set; }
        public bool OnTarget { get; private set; }
        public bool CrewActive => Operator == null && _voyage != null && _voyage.Voyaging
            && _voyage.Session?.HarpoonOwned == true && _voyage.Session.CrewAt(SoloGameSession.HARPOON_ID) != null;
        private float _crewStowAt;
        public string Status => TakingLine ? "Рыба отходит от борта" : Fighting ? (Running ? $"Рывок {(RunDirection < 0 ? "←" : "→")}" : "Рыба отдыхает")
            : Secured ? "Рыба зафиксирована у борта"
            : Time.time < _feedbackUntil ? _feedback
            : CaughtThisVoyage ? (WillReplace ? "Место занято. E — выйти" : "Место свободно. E — выйти")
            : OnTarget ? "Рыба в прицеле" : "Наведите курсор на багряную рыбу";

        // Start at the tip past the bow collision proxy so shots down toward the water clear the deck.
        internal Vector3 Muzzle => _launcher.TransformPoint(Vector3.forward * 0.85f);

        private void Awake()
        {
            if (_target == null || _launcher == null || _carcass == null || _camera == null || _voyage == null
                || Boat == null || _ocean == null || _lineMaterial == null || _feedbackAudio == null || _lossSound == null)
            {
                Debug.LogError("Гарпун: нужны лодка, рейс, камера, крепление, рыба, туша, вода, материал троса и звук потери.", this);
                enabled = false;
                return;
            }

            _patrolCenter = _target.transform.position;
            _patrolFish = _target;
            _crimsonCenters = new Vector3[_crimsonGrounds.Length];
            for (int i = 0; i < _crimsonGrounds.Length; i++)
            {
                var spot = _crimsonGrounds[i].transform;
                _crimsonCenters[i] = spot.position;
                if (spot.childCount > 0) _fishModels?.AttachSwimmer(spot.GetChild(0), i);
                spot.gameObject.SetActive(false);
            }
            if (_patrolBody != null) _fishModels?.AttachSwimmer(_patrolBody, 0);
            _bow = _launcher.GetComponentInChildren<SkinnedMeshRenderer>(true);
            _drawShape = _bow != null ? _bow.sharedMesh.GetBlendShapeIndex("Key 1") : -1;
            if (_drawShape >= 0) _bow.SetBlendShapeWeight(_drawShape, 100f);
            _lineProperties = new MaterialPropertyBlock();
            _line = gameObject.AddComponent<LineRenderer>();
            _line.sharedMaterial = _lineMaterial;
            _normalLineColor = _lineMaterial.GetColor(BaseColor);
            _line.widthMultiplier = 0.04f;
            _line.positionCount = 2;
            _line.enabled = false;

            var head = new GameObject("HarpoonShotHead");
            head.transform.SetParent(transform, false);
            _shotHead = head.AddComponent<LineRenderer>();
            _shotHead.sharedMaterial = _lineMaterial;
            _shotHead.widthMultiplier = 0.11f;
            _shotHead.positionCount = 2;
            _shotHead.enabled = false;
        }

        public override void HandleInput(Vector2 input) { }

        protected override void OnEntered()
        {
            _voyage.Audio?.Play(_aimSound, 0.35f);
            Vector3 f = Boat != null ? Boat.transform.forward : Vector3.forward;
            AimYaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            AimPitch = 0f;
        }

        private void UpdateAim()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null) return;
            Vector2 delta = mouse.delta.ReadValue();
            AimYaw += delta.x * 0.15f;
            AimPitch = Mathf.Clamp(AimPitch - delta.y * 0.15f, -60f, 60f);
        }

        protected override void OnExited()
        {
            CardOpen = false;
            OnTarget = false;
            if (!_cast && !TakingLine && !Fighting && !Secured) return;
            _cast = Secured = false;
            _openingDistanceLeft = _traceUntil = 0f;
            _fight = null;
            _line.enabled = _shotHead.enabled = false;
            if (_voyage.Voyaging) LoseFish("Рыба сорвалась · вы покинули гарпун");
        }

        private void LateUpdate()
        {
            var session = _voyage.Session;
            bool voyaging = _voyage.Voyaging;
            // Гарпун виден только после покупки в верфи (ГД 2026-12-08).
            bool owned = session?.HarpoonOwned == true;
            if (_launcher != null && _launcher.gameObject.activeSelf != owned) _launcher.gameObject.SetActive(owned);
            if (owned && _drawShape >= 0)
            {
                float draw = _bow.GetBlendShapeWeight(_drawShape);
                if (draw < 100f) _bow.SetBlendShapeWeight(_drawShape, Mathf.MoveTowards(draw, 100f, 100f * Time.deltaTime / ShotCooldown));
            }
            _carcass.SetActive(session?.UniqueFishCount > 0);
            _target.gameObject.SetActive(voyaging
                && (RecentLoss == null || Time.time >= _feedbackUntil));
            if (!voyaging || Boat.IsRespawning)
            {
                if (_wasVoyaging)
                {
                    foreach (var fish in _crimsonGrounds) fish.gameObject.SetActive(false);
                    _target = _patrolFish;
                    _groundSeed = null;
                    _fight = null;
                    _openingDistanceLeft = 0f;
                    Secured = CardOpen = _cast = false;
                    _traceUntil = 0f;
                    RecentLoss = null;
                    _feedbackUntil = 0f;
                }
                _wasVoyaging = false;
                _line.enabled = _shotHead.enabled = false;
                return;
            }

            if (_groundSeed != session.VoyageLayoutSeed)
            {
                _groundSeed = session.VoyageLayoutSeed;
                _target = _patrolFish;
                for (int i = 0; i < _crimsonGrounds.Length; i++)
                {
                    bool present = session.FishingSpotRoll(20000 + i) % 100 < session.OptionalCrimsonPercent;
                    _crimsonGrounds[i].gameObject.SetActive(present);
                }
            }
            _wasVoyaging = true;
            for (int i = 0; i < _crimsonGrounds.Length; i++)
            {
                var fish = _crimsonGrounds[i];
                if (!fish.gameObject.activeSelf || (fish == _target && (_cast || TakingLine || Fighting || Secured))) continue;
                float phase = Time.time * 0.7f + i;
                Vector3 offset = new Vector3(Mathf.Sin(phase), 0f, 0.8f * Mathf.Cos(phase));
                MoveFish(_crimsonCenters[i] + offset, new Vector3(Mathf.Cos(phase), 0f, -0.8f * Mathf.Sin(phase)), fish.transform);
            }
            if (Time.time >= _feedbackUntil) RecentLoss = null;
            if (TakingLine) AdvanceOpeningRun();
            else if (Fighting) AdvanceFight();
            else if (Secured)
            {
                MoveFish(Muzzle + Boat.transform.TransformDirection(_fixedOffset), Vector3.zero);
                if (Operator != null && !CardOpen && GameplayInput.TryGetPrimaryClick(out Vector2 pointer)
                    && TryAim(pointer, out Collider fish, out _) && fish == _target)
                    CardOpen = true;
                if (CrewActive && Time.time >= _crewStowAt) AutoStow();
            }
            else
            {
                if (_cast && Time.time >= _traceUntil)
                {
                    _cast = false;
                    AttachLine();
                }
                if (!Fighting && !TakingLine)
                {
                    Patrol();
                    if (Operator != null && RecentLoss == null) { UpdateAim(); Aim(); }
                    else if (CrewActive && RecentLoss == null) AutoShot();
                }
            }
            RenderLine();
        }

        private void Patrol()
        {
            if (_patrolFish == null || !_patrolFish.gameObject.activeSelf) return;
            float phase = Time.time * 0.7f;
            Vector3 position = _patrolCenter + new Vector3(Mathf.Sin(phase), 0f, 0.8f * Mathf.Cos(phase));
            MoveFish(position, new Vector3(Mathf.Cos(phase), 0f, -0.8f * Mathf.Sin(phase)), _patrolFish.transform);
        }

        private void MoveFish(Vector3 position, Vector3 direction, Transform fish = null)
        {
            // Процедурное плавание CrimsonFish (ГД 2026-12-08): виляние хвостом + покачивание.
            Transform t = fish != null ? fish : _target.transform;
            float swim = Time.time * 6f;
            position.y = _ocean.GetWaterHeight(position, out _, out _) + 0.18f + Mathf.Sin(swim * 0.7f) * 0.05f;
            t.position = position;
            if (direction.sqrMagnitude > 0.001f)
                t.rotation = Quaternion.LookRotation(direction)
                    * Quaternion.Euler(Mathf.Sin(swim) * 4f, Mathf.Sin(swim) * 10f, Mathf.Cos(swim * 0.8f) * 5f);
        }

        public bool IsLargeFish(Collider contact) => contact != null
            && (contact == _patrolFish || System.Array.IndexOf(_crimsonGrounds, contact) >= 0
                || contact.GetComponentInParent<LeviathanSwimmer>() != null);

        private bool TryAim(Vector2 pointer, out Collider fish, out Vector3 aimPoint)
        {
            fish = null;
            aimPoint = Vector3.zero;
            if (!_camera.pixelRect.Contains(pointer)) return false;
            Ray ray = _camera.ScreenPointToRay(pointer);
            Physics.SyncTransforms();
            bool blocked = TryHitObstacle(ray, _camera.farClipPlane, out RaycastHit obstacle);
            aimPoint = blocked ? obstacle.point : ray.GetPoint(LineLength + Vector3.Distance(ray.origin, Muzzle));
            // Гарпун бьёт любую CrimsonFish под прицелом (ГД 2026-12-08).
            float maxDist = blocked ? obstacle.distance : _camera.farClipPlane;
            RaycastHit impact = default;
            bool found = false;
            float best = float.MaxValue;
            int count = Physics.RaycastNonAlloc(ray, _fishHits, maxDist);
            // Полный буфер может потерять рыбу за коллайдерами оператора/лодки — расширяем, как для препятствий.
            while (count == _fishHits.Length)
            {
                _fishHits = new RaycastHit[_fishHits.Length * 2];
                count = Physics.RaycastNonAlloc(ray, _fishHits, maxDist);
            }
            for (int i = 0; i < count; i++)
            {
                var h = _fishHits[i];
                if (!IsLargeFish(h.collider) || !h.collider.gameObject.activeSelf) continue;
                if (h.distance < best) { best = h.distance; impact = h; found = true; }
            }
            if (!found) return false;
            fish = impact.collider;
            aimPoint = impact.point;
            return true;
        }

        // C2: попадание гарпуна по плавающей доске в радиусе лески.
        private bool TryHitPlank(Vector2 pointer, out FloatingPlank plank)
        {
            plank = null;
            if (!_camera.pixelRect.Contains(pointer)) return false;
            Ray ray = _camera.ScreenPointToRay(pointer);
            if (!Physics.Raycast(ray, out RaycastHit hit, _camera.farClipPlane)) return false;
            plank = hit.collider.GetComponentInParent<FloatingPlank>();
            if (plank == null || plank.Collected) { plank = null; return false; }
            return Vector3.Distance(Muzzle, hit.point) <= LineLength;
        }

        private bool TryHitObstacle(Ray ray, float distance, out RaycastHit obstacle)
        {
            const int layers = Physics.DefaultRaycastLayers;
            const QueryTriggerInteraction triggers = QueryTriggerInteraction.Ignore;
            if (!Physics.Raycast(ray, out obstacle, distance, layers, triggers)) return false;
            if (Operator == null || !obstacle.collider.transform.IsChildOf(Operator.transform)) return true;

            // The over-the-shoulder camera can see the operator in front of the fish.
            // Keep the nearest solid object beyond the operator, including other parts of the boat.
            int count = Physics.RaycastNonAlloc(ray, _obstacleHits, distance, layers, triggers);
            while (count == _obstacleHits.Length)
            {
                // A full buffer can omit the closest obstruction. Retry with room for every hit.
                _obstacleHits = new RaycastHit[_obstacleHits.Length * 2];
                count = Physics.RaycastNonAlloc(ray, _obstacleHits, distance, layers, triggers);
            }

            obstacle = default;
            for (int i = 0; i < count; i++)
            {
                var hit = _obstacleHits[i];
                if (hit.collider.transform.IsChildOf(Operator.transform)) continue;
                if (obstacle.collider == null || hit.distance < obstacle.distance) obstacle = hit;
            }
            return obstacle.collider != null;
        }

        private void Aim()
        {
            bool shot = GameplayInput.TryGetPrimaryClick(out Vector2 _);
            // Прицел-пушка: выстрел по центру экрана (ГД 2026-12-08).
            Vector2 pointer = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

            Vector3 muzzle = Muzzle;
            OnTarget = TryAim(pointer, out Collider fish, out Vector3 aimPoint)
                && Vector3.Distance(muzzle, aimPoint) <= LineLength
                && !TryHitObstacle(new Ray(muzzle, aimPoint - muzzle), Vector3.Distance(muzzle, aimPoint), out _);
            if (!shot || Time.time < _nextShot) return;
            BeginShot();
            _voyage.Audio?.Play(_shotSound, 0.5f);
            _shotOrigin = muzzle;
            _shotEnd = Vector3.MoveTowards(muzzle, aimPoint, LineLength);
            _missed = !OnTarget;
            _cast = OnTarget;
            if (_cast) _target = fish;
            if (TryHitPlank(pointer, out FloatingPlank plank))
            {
                plank.Collect();
                SetFeedback("Доска подтянута · +древесина");
            }
            else if (_missed) SetFeedback("Промах · подойдите ближе или наведите курсор");
        }

        private void AttachLine()
        {
            // The hit was checked at firing time. Account for the distance to the fish's centre as it takes the line.
            Vector3 muzzle = Muzzle;
            Vector3 position = Vector3.MoveTowards(muzzle, _target.transform.position, LineLength - 0.12f);
            MoveFish(position, Vector3.zero);
            Vector3 offset = _target.transform.position - muzzle;
            Vector3 horizontal = Vector3.ProjectOnPlane(offset, Vector3.up);
            _voyage.Audio?.Play(_hitSound, 0.45f);
            float distance = horizontal.magnitude;
            _openingDistanceLeft = Mathf.Max(0f, HarpoonLine.MinimumFightDistance - distance);
            if (TakingLine)
                _openingDirection = distance > 0.001f ? horizontal / distance
                    : Vector3.ProjectOnPlane(Boat.transform.forward, Vector3.up).normalized;
            else
                BeginFight(horizontal, offset.y);
        }

        private void AdvanceOpeningRun()
        {
            // Ход рывка относительно лодки сохраняется, даже если она продолжает идти под парусом.
            _openingDistanceLeft = Mathf.MoveTowards(_openingDistanceLeft, 0f, HarpoonLine.EscapeSpeed * Time.deltaTime);
            Vector3 horizontal = _openingDirection * (HarpoonLine.MinimumFightDistance - _openingDistanceLeft);
            Vector3 muzzle = Muzzle;
            MoveFish(muzzle + horizontal, _openingDirection);
            if (!TakingLine) BeginFight(horizontal, _target.transform.position.y - muzzle.y);
        }

        private void BeginFight(Vector3 horizontal, float height)
        {
            float resistance = _voyage.Session != null ? SoloGameSession.LineResistance[_voyage.Session.LineLevel] : 1f;
            _fight = new HarpoonLine(horizontal.magnitude, height, LineLength, resistance);
            _tensionWarning = false;
            UpdateRunDirection(horizontal);
        }

        private void AdvanceFight()
        {
            Vector3 muzzle = Muzzle;
            Vector3 position = _target.transform.position;
            Vector3 horizontal = Vector3.ProjectOnPlane(position - muzzle, Vector3.up);
            float vertical = position.y - muzzle.y;
            // Фома тянет против рывка и травит леску только на высоком натяжении — как проверенная ручная тактика.
            float mouse = Operator != null ? FightInput() : CrewActive ? -RunDirection : 0f;
            if (Mathf.Abs(mouse) < 0.01f) mouse = 0f;
            float reelInput = Operator != null ? GameplayInput.Movement.y
                : CrewActive ? (Running && Tension > 0.66f ? -1f : 1f) : 0f;

            HarpoonOutcome outcome = HarpoonOutcome.Fighting;
            for (float remaining = Time.deltaTime; outcome == HarpoonOutcome.Fighting && remaining > 0f;)
            {
                UpdateRunDirection(horizontal);
                float step = Mathf.Min(remaining, 0.05f);
                outcome = _fight.Advance(step, -mouse * RunDirection, reelInput, vertical, ref horizontal);
                remaining -= step;
            }

            UpdateRunDirection(horizontal);
            Vector3 destination = muzzle + horizontal;
            MoveFish(destination, Vector3.ProjectOnPlane(destination - position, Vector3.up));
            if (outcome == HarpoonOutcome.Fighting
                && Vector3.Distance(muzzle, _target.transform.position) >= LineLength)
                outcome = HarpoonOutcome.Escaped;
            if (outcome == HarpoonOutcome.Fighting)
            {
                if (!_tensionWarning && Tension >= HarpoonLine.WarningTension)
                {
                    _voyage.Audio?.Play(_tensionSound, 0.38f);
                    _tensionWarning = true;
                }
                else if (Tension < HarpoonLine.WarningTension - 0.1f)
                {
                    _tensionWarning = false;
                }
                return;
            }

            _fight = null;
            _nextShot = Time.time + ShotCooldown;
            if (outcome == HarpoonOutcome.Secured)
            {
                Secured = true;
                _crewStowAt = Time.time + 1.2f;
                _fixedOffset = Boat.transform.InverseTransformDirection(horizontal);
                LogTransition(Status);
            }
            else
            {
                if (outcome == HarpoonOutcome.Broken) LoseFish("Леска оборвалась", _lineSnapSound);
                else LoseFish("Рыба сорвалась на пределе лески");
            }
        }

        private void LoseFish(string reason, AudioClip sound = null)
        {
            RecentLoss = reason;
            SetFeedback(reason);
            _feedbackAudio.PlayOneShot(sound != null ? sound : _lossSound);
            _target.gameObject.SetActive(false);
            _target = _patrolFish;
            LogTransition(reason);
        }

        private void UpdateRunDirection(Vector3 horizontal)
        {
            Vector3 sideways = Vector3.Cross(Vector3.up, horizontal);
            int projection = Vector3.Dot(sideways, _camera.transform.right) < 0 ? -1 : 1;
            RunDirection = _fight.RunDirection * projection;
        }

        private float FightInput() => GameplayInput.Movement.x;

        public void ResolveCatch(bool keep)
        {
            if (Operator == null || !Secured || !CardOpen || !_voyage.Voyaging) return;
            bool replacing = keep && WillReplace;
            if (keep && !_voyage.Session.TryStowUniqueFish(replacing)) return;
            CardOpen = Secured = false;
            _nextShot = Time.time + ShotCooldown;
            if (keep)
            {
                // Повторная охота разрешена: новая рыба появляется сразу, замена — через карточку.
                _target = _patrolFish;
                if (_target != null) _target.gameObject.SetActive(true);
                _carcass.SetActive(true);
            }
            SetFeedback(keep ? (replacing ? "Туша заменена" : "Багряная рыба на палубе") : "Багряная рыба отпущена");
            LogTransition(_feedback);
        }

        private void AutoShot()
        {
            if (_cast || WillReplace || Time.time < _nextShot || !_target.gameObject.activeSelf) return;
            Vector3 muzzle = Muzzle;
            Vector3 fish = _target.bounds.center;
            Vector3 shot = fish - muzzle;
            if (shot.sqrMagnitude > LineLength * LineLength
                || TryHitObstacle(new Ray(muzzle, shot), shot.magnitude, out _)) return;
            BeginShot();
            _voyage.Audio?.Play(_shotSound, 0.5f);
            _shotOrigin = muzzle;
            _shotEnd = fish;
            _missed = false;
            _cast = true;
        }

        private void AutoStow()
        {
            if (!Secured || !_voyage.Voyaging) return;
            if (!_voyage.Session.TryStowUniqueFish()) return;
            CardOpen = Secured = false;
            _nextShot = Time.time + ShotCooldown;
            _target.gameObject.SetActive(true);
            _carcass.SetActive(true);
            SetFeedback("Багряная рыба на палубе");
            LogTransition(_feedback);
        }

        private void SetFeedback(string feedback)
        {
            _feedback = feedback;
            _feedbackUntil = Time.time + 2.5f;
        }

        private void BeginShot()
        {
            _nextShot = Time.time + ShotCooldown;
            _traceUntil = Time.time + TraceSeconds;
            if (_drawShape >= 0) _bow.SetBlendShapeWeight(_drawShape, 0f);
        }

        private void RenderLine()
        {
            bool attached = TakingLine || Fighting || Secured;
            _shotHead.enabled = !attached && Time.time < _traceUntil;
            _line.enabled = attached || _shotHead.enabled;
            if (!_line.enabled) return;
            _line.SetPosition(0, attached ? Muzzle : _shotOrigin);
            Vector3 tip = _target.transform.position;
            if (!attached)
            {
                float travel = Mathf.Clamp01(1f - (_traceUntil - Time.time) / TraceSeconds);
                tip = Vector3.Lerp(_shotOrigin, _shotEnd, Mathf.Min(1f, travel * 1.5f));
                Vector3 direction = (_shotEnd - _shotOrigin).normalized;
                if (_missed && travel > 0.67f)
                {
                    tip += Vector3.down * (travel - 0.67f) * 3f;
                    direction = Vector3.Slerp(direction, Vector3.down, (travel - 0.67f) * 3f);
                }
                _shotHead.SetPosition(0, tip);
                _shotHead.SetPosition(1, tip - direction * Mathf.Min(0.32f, Vector3.Distance(tip, _shotOrigin)));
            }
            _line.SetPosition(1, tip);
            Color color = Tension >= HarpoonLine.WarningTension ? Color.red : _normalLineColor;
            _lineProperties.SetColor(BaseColor, color);
            _line.SetPropertyBlock(_lineProperties);
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        private void LogTransition(string message) => Debug.Log($"Гарпун: {message}.", this);
    }
}
