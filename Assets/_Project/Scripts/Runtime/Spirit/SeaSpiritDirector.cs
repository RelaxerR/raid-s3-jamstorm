using SecondCatch.Application;
using SecondCatch.Boat;
using SecondCatch.Solo;
using UnityEngine;

namespace SecondCatch.Spirit
{
    /// <summary>Создаёт одного духа на рейс при заполнении груза до 89–100% вместимости и ведёт его к лодке.</summary>
    public sealed class SeaSpiritDirector : MonoBehaviour
    {
        [SerializeField] private HomeShallowsController _voyage;
        [SerializeField] private BoatController _boat;
        [SerializeField] private GameObject _spiritPrefab;
        [SerializeField] private AudioClip _attackSound;
        [SerializeField, Min(1f)] private float _spawnDistance = 18f;
        [SerializeField, Min(0f)] private float _spawnHeight = 1.5f;
        [SerializeField, Min(0f)] private float _pursuitSpeed = 3.4f;
        [SerializeField, Min(0.1f)] private float _attackDistance = 1.5f;
        [SerializeField, Min(0.1f)] private float _attackInterval = 6f;
        [SerializeField, Min(1)] private int _attackDamage = 15;
        [SerializeField, Min(0f)] private float _retreatSeconds = 5f;

        public bool PursuitRequested { get; private set; }
        public bool IsPursuing => _activeSpirit != null && !_retreating;
        public int SpawnCount { get; private set; }
        public GameObject ActiveSpirit => _activeSpirit;

        private GameObject _activeSpirit;
        private AudioSource _spiritAudio;
        private Animator _spiritAnimator;
        private static readonly int AttackAnimation = Animator.StringToHash("Base Layer.Attack");
        private static readonly int SwimAnimation = Animator.StringToHash("Base Layer.Swim");
        private float _nextAttackTime;
        private bool _spawnedThisVoyage;
        private float _spawnThresholdRatio;
        private bool _retreating;
        private Vector3 _retreatDirection;
        private float _retreatRemaining;

        private void Awake()
        {
            if (_voyage == null) _voyage = GetComponent<HomeShallowsController>();
            if (_boat == null) _boat = FindAnyObjectByType<BoatController>();
        }

        private void OnEnable()
        {
            if (_voyage != null) _voyage.VoyageEnded += OnVoyageEnded;
        }

        private void OnDisable()
        {
            if (_voyage != null) _voyage.VoyageEnded -= OnVoyageEnded;
            EndVoyage();
        }

        // Гибель лодки тоже вызывает VoyageEnded: дух должен уплыть, а не исчезнуть мгновенно.
        private void OnVoyageEnded()
        {
            SoloGameSession session = _voyage != null ? _voyage.Session : GameApplication.Instance?.Session;
            if (session != null && session.Phase == VoyagePhase.AwaitingReturn && _activeSpirit != null)
            {
                PursuitRequested = false;
                StartRetreat();
                return;
            }
            EndVoyage();
        }

        private void EndVoyage()
        {
            PursuitRequested = false;
            ClearSpirit();
            _spawnedThisVoyage = false;
            _retreating = false;
            _spawnThresholdRatio = 0f;
        }

        private void Update()
        {
            var app = GameApplication.Instance;
            SoloGameSession session = _voyage != null ? _voyage.Session : app?.Session;
            // Окно гибели (AwaitingReturn) держим активным: дух должен уплыть, а не исчезнуть мгновенно.
            bool atSeaScene = session != null && (session.AtSea || session.Phase == VoyagePhase.AwaitingReturn);
            bool activeVoyage = app != null && !app.IsLoading && atSeaScene;
            if (!activeVoyage)
            {
                EndVoyage();
                return;
            }

            if (_retreating)
            {
                AdvanceRetreat();
                return;
            }

            // Порог появления духа случаен для каждого рейса (ГД 2026-12-09): 89–100% вместимости.
            if (_spawnThresholdRatio <= 0f)
                _spawnThresholdRatio = Random.Range(0.89f, 1f);

            float capacity = session.Cargo.Capacity;
            float fill = capacity > 0f ? session.Cargo.Count / capacity : 0f;
            bool destroyed = _voyage != null && _voyage.IsDestroyed;
            PursuitRequested = !destroyed && fill >= _spawnThresholdRatio;
            if (!PursuitRequested)
            {
                if (_activeSpirit != null) StartRetreat();
                return;
            }

            if (_boat == null) _boat = FindAnyObjectByType<BoatController>();
            if (!_spawnedThisVoyage && _boat != null && _spiritPrefab != null)
                SpawnSpirit();
            if (_activeSpirit != null && _boat != null)
                PursueBoat();
        }

        private void SpawnSpirit()
        {
            Vector3 direction = _boat.HullDirection;
            if (direction.sqrMagnitude < 0.001f) direction = Vector3.forward;
            Vector3 position = _boat.transform.position - direction.normalized * Mathf.Max(1f, _spawnDistance);
            position.y += _spawnHeight;
            _activeSpirit = Instantiate(_spiritPrefab, position,
                Quaternion.LookRotation(direction, Vector3.up), transform);
            _spiritAudio = _activeSpirit.GetComponent<AudioSource>();
            _spiritAnimator = _activeSpirit.GetComponentInChildren<Animator>();
            _nextAttackTime = Time.time;
            _spawnedThisVoyage = true;
            SpawnCount++;
        }

        private void PursueBoat()
        {
            Vector3 target = _boat.transform.position + Vector3.up * _spawnHeight;
            Vector3 offset = target - _activeSpirit.transform.position;
            if (offset.sqrMagnitude > 0.001f)
            {
                _activeSpirit.transform.position = Vector3.MoveTowards(
                    _activeSpirit.transform.position, target, Mathf.Max(0f, _pursuitSpeed) * Time.deltaTime);
                _activeSpirit.transform.rotation = Quaternion.LookRotation(offset, Vector3.up);
            }

            if (offset.magnitude <= Mathf.Max(0.1f, _attackDistance) && Time.time >= _nextAttackTime)
            {
                if (_spiritAnimator != null) _spiritAnimator.CrossFadeInFixedTime(AttackAnimation, 0.08f);
                if (_spiritAudio != null && _attackSound != null)
                    _spiritAudio.PlayOneShot(_attackSound, 0.8f);
                _boat.TakeDamage(Mathf.Max(1, _attackDamage));
                _nextAttackTime = Time.time + Mathf.Max(0.1f, _attackInterval);
            }
        }

        // Гибель лодки или сброшенный груз: дух уплывает в случайную сторону и исчезает через 5 с.
        private void StartRetreat()
        {
            _retreating = true;
            if (_spiritAnimator != null)
            {
                _spiritAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;
                _spiritAnimator.CrossFadeInFixedTime(SwimAnimation, 0.08f);
            }
            _retreatRemaining = Mathf.Max(0f, _retreatSeconds);
            Vector2 dir = Random.insideUnitCircle.normalized;
            if (dir.sqrMagnitude < 0.001f) dir = Vector2.right;
            _retreatDirection = new Vector3(dir.x, 0f, dir.y);
            if (_activeSpirit != null)
                _activeSpirit.transform.rotation = Quaternion.LookRotation(_retreatDirection, Vector3.up);
        }

        private void AdvanceRetreat()
        {
            // Несжатое время: дух уплывает и под окном гибели, где игра на паузе.
            float dt = Time.unscaledDeltaTime;
            _retreatRemaining -= dt;
            if (_activeSpirit != null)
                _activeSpirit.transform.position += _retreatDirection * (Mathf.Max(0f, _pursuitSpeed) * dt);
            if (_retreatRemaining <= 0f)
            {
                ClearSpirit();
                _retreating = false;
            }
        }

        private void ClearSpirit()
        {
            if (_activeSpirit == null) return;
            _activeSpirit.SetActive(false);
            Destroy(_activeSpirit);
            _activeSpirit = null;
            _spiritAudio = null;
            _spiritAnimator = null;
        }
    }
}
