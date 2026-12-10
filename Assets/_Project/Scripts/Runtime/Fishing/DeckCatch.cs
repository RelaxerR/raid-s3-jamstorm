using System.Collections.Generic;
using SecondCatch.Application;
using SecondCatch.Input;
using SecondCatch.Player;
using SecondCatch.Solo;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;

namespace SecondCatch.Fishing
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(200)]
    public sealed class DeckCatch : MonoBehaviour
    {
        [SerializeField] private HomeShallowsController _voyage;
        [SerializeField] private PlayerController _player;
        [SerializeField] private UnityEngine.Camera _camera;
        [SerializeField] private FishOnDeck _fishPrefab;
        [SerializeField] private Material _amberMaterial;
        [SerializeField] private Material _predatorMaterial;
        [SerializeField] private AudioSource _feedbackAudio;
        [SerializeField] private AudioClip _pickupSound;
        [SerializeField] private AudioClip _fullSound;
        [SerializeField] private AudioClip _escapeSound;
        [SerializeField] private AudioClip _incompatibleSound;
        [SerializeField] private AudioMixerGroup _incompatibleMixerGroup;
        [SerializeField] private AudioClip[] _flopSounds;
        [SerializeField, Min(0.01f)] private float _lossCheckInterval = 1f;
        [SerializeField, Min(0f)] private float _lossEdgeDistance = 0.5f;
        [SerializeField, Range(0f, 0.3f)] private float _lossChance = 0.3f;

        private const float EscapeDeadline = 20f;
        private readonly List<FishOnDeck> _fish = new();
        private readonly HashSet<LooseFish> _visible = new();
        private readonly HashSet<int> _occupied = new();
        private readonly List<int> _freePoints = new();
        private long _deckRevision = -1;
        private float _feedbackUntil;
        private string _feedback;
        private float _nextLossCheck;
        private float _lossFeedbackUntil;
        private float _nextFlop;
        private AudioMixerGroup _defaultMixerGroup;

        private void Awake()
        {
            if (_feedbackAudio != null) _defaultMixerGroup = _feedbackAudio.outputAudioMixerGroup;
        }

        public int Count => _voyage != null ? _voyage.Session?.DeckFishCount ?? 0 : 0;
        public string Feedback => Time.time < _feedbackUntil ? _feedback : null;
        public bool HasRecentLoss => Time.time < _lossFeedbackUntil;
        public event System.Action<FishOnDeck> FishLost;

        private void LateUpdate()
        {
            if (_voyage == null || _voyage.Session == null || _fishPrefab == null) return;
            if (_deckRevision != _voyage.Session.Revision)
            {
                RefreshDeck(_voyage.Session);
                _deckRevision = _voyage.Session.Revision;
            }
            if (!_voyage.Voyaging) return;
            if (Count > 0 && Time.time >= _nextFlop)
            {
                _voyage.Audio?.PlayVariation(_flopSounds, 0.16f);
                _nextFlop = Time.time + 2.4f;
            }
            if (Time.timeScale > 0f && GameplayInput.TryGetPrimaryClick(out Vector2 position)
                && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
                TryPickFish(position);
            CheckForLoss(static () => Random.value);
        }

        private void CheckForLoss(System.Func<float> roll)
        {
            if (Count == 0 || _player == null || _player.Boat == null)
            {
                _nextLossCheck = 0f;
                return;
            }

            if (_nextLossCheck == 0f) _nextLossCheck = Time.time + _lossCheckInterval;
            bool tick = Time.time >= _nextLossCheck;
            if (tick) _nextLossCheck = Time.time + _lossCheckInterval;

            bool escaped = false;
            foreach (FishOnDeck fish in _fish)
            {
                if (fish == null || fish.IsResolved) continue;
                float age = _voyage.Session.VoyageSeconds - fish.Catch.RaisedAt;
                bool mustJump = age >= EscapeDeadline - FishOnDeck.EscapeDuration;
                if (!mustJump && (!tick || _lossChance <= 0f)) continue;
                Vector3 position = fish.transform.position;
                float distance = _player.GetNearestDeckEdge(position, out Vector3 outward);
                if (!mustJump)
                {
                    float edgeRisk = _lossEdgeDistance > 0f ? Mathf.Clamp01(1f - distance / _lossEdgeDistance) : 0f;
                    float timeRisk = Mathf.Clamp01(age / EscapeDeadline);
                    float chance = _lossChance * Mathf.Lerp(edgeRisk, 1f, timeRisk * timeRisk);
                    if (roll() >= chance) continue;
                }

                Vector3 overboard = position + outward * (Mathf.Max(0f, distance) + 0.55f);
                if (!fish.TryLose(_voyage.Session, overboard)) continue;
                escaped = true;
                _lossFeedbackUntil = Time.time + 2.5f;
                FishLost?.Invoke(fish);
            }
            if (escaped) _voyage.Audio?.Play(_escapeSound, 0.4f);
        }

        private void RefreshDeck(SoloGameSession session)
        {
            _visible.Clear();
            _occupied.Clear();
            // Make room for the entire catch in one frame, including a second haul
            // that arrives before the first has been gathered.
            int columns = Mathf.Max(4, Mathf.CeilToInt(Mathf.Sqrt(session.DeckFishCount * 0.8f)));
            int rows = Mathf.Max(5, Mathf.CeilToInt((float)session.DeckFishCount / columns));
            // This patch sits amidships, leaving room for the model and its lateral flop.
            const float width = 0.78f, length = 1.22f;
            const float centerX = -0.065f, centerZ = 0.4f;
            for (int i = _fish.Count - 1; i >= 0; i--)
            {
                FishOnDeck fish = _fish[i];
                if (fish != null && !fish.IsResolved && fish.Catch.OnDeck)
                {
                    _visible.Add(fish.Catch);
                    Vector3 pos = fish.transform.localPosition;
                    int x = Mathf.Clamp(Mathf.FloorToInt(((pos.x - centerX) / width + 0.5f) * columns), 0, columns - 1);
                    int z = Mathf.Clamp(Mathf.FloorToInt(((pos.z - centerZ) / length + 0.5f) * rows), 0, rows - 1);
                    _occupied.Add(z * columns + x);
                    continue;
                }
                if (fish != null && !fish.IsResolved)
                {
                    fish.gameObject.SetActive(false);
                    Destroy(fish.gameObject);
                }
                _fish.RemoveAt(i);
            }
            if (_visible.Count == session.DeckFishCount) return;

            _freePoints.Clear();
            for (int i = 0; i < columns * rows; i++)
                if (!_occupied.Contains(i)) _freePoints.Add(i);
            foreach (LooseFish landed in session.DeckFish)
            {
                if (_visible.Contains(landed)) continue;
                int choice = Random.Range(0, _freePoints.Count);
                int cell = _freePoints[choice];
                int last = _freePoints.Count - 1;
                _freePoints[choice] = _freePoints[last];
                _freePoints.RemoveAt(last);
                float x = centerX + ((cell % columns + Random.Range(0.42f, 0.58f)) / columns - 0.5f) * width;
                float z = centerZ + ((cell / columns + Random.Range(0.44f, 0.56f)) / rows - 0.5f) * length;
                FishOnDeck fish = Instantiate(_fishPrefab, transform);
                float riseAtBow = Mathf.InverseLerp(0.65f, 1.05f, z) * 0.14f;
                fish.transform.SetLocalPositionAndRotation(new Vector3(x, riseAtBow, z),
                    Quaternion.Euler(0f, Random.Range(-25f, 25f), 0f));
                fish.Configure(landed, _amberMaterial, _predatorMaterial, _player.Barrels);
                _fish.Add(fish);
            }
        }

        /// <summary>Авто-сбор одной рыбы с палубы в бочку (матрос, action bar).</summary>
        public bool TryAutoStoreOne()
        {
            if (_voyage == null || _voyage.Session == null || !_voyage.Voyaging) return false;
            foreach (FishOnDeck fish in _fish)
            {
                if (fish == null || fish.IsResolved) continue;
                DeckFishStoreResult result = fish.TryStore(_voyage.Session);
                if (result == DeckFishStoreResult.Stored)
                {
                    if (_feedbackAudio != null && _pickupSound != null)
                    {
                        _feedbackAudio.spatialBlend = 1f;
                        _feedbackAudio.outputAudioMixerGroup = _defaultMixerGroup;
                        _feedbackAudio.clip = _pickupSound;
                        _feedbackAudio.Play();
                    }
                    return true;
                }
                if (result == DeckFishStoreResult.Full) return false;
            }
            return false;
        }

        private void TryPickFish(Vector2 position)
        {
            if (_camera == null || _player == null || !_player.isActiveAndEnabled
                || _player.ControlMode != PlayerControlMode.Walking || _player.Boat.IsRespawning
                || !_camera.pixelRect.Contains(position)) return;

            // Камера, палуба и рыба меняют Transform в этом же кадре.
            Physics.SyncTransforms();
            Ray ray = _camera.ScreenPointToRay(position);
            FishOnDeck fish = null;
            float fishDistance = float.PositiveInfinity;
            float worldDistance = float.PositiveInfinity;
            foreach (var hit in Physics.RaycastAll(ray, _camera.farClipPlane, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (!hit.collider.transform.IsChildOf(_player.Boat.transform))
                    worldDistance = Mathf.Min(worldDistance, hit.distance);
                else if (hit.distance < fishDistance && hit.collider.TryGetComponent(out FishOnDeck candidate)
                    && !candidate.IsResolved && candidate.transform.parent == transform)
                {
                    fish = candidate;
                    fishDistance = hit.distance;
                }
            }
            if (fish == null || worldDistance < fishDistance) return;

            DeckFishStoreResult result = fish.TryStore(_voyage.Session);
            // Чешуя (ГД 2026-12-08): 30% шанс +1 при ручном клик-сборе рыбы.
            if (result == DeckFishStoreResult.Stored && Random.value < 0.3f)
                _voyage.Session.AddScales(1);
            _feedback = result switch
            {
                DeckFishStoreResult.Full => "Бочка заполнена",
                DeckFishStoreResult.Incompatible => "Этот вид рыбы требует свободной бочки.\nОдна бочка — один вид. Продайте улов в порту.",
                _ => null
            };
            _feedbackUntil = Time.time + 2.5f;

            AudioClip sound = result switch
            {
                DeckFishStoreResult.Stored => _pickupSound,
                DeckFishStoreResult.Full => _fullSound,
                DeckFishStoreResult.Incompatible => _incompatibleSound,
                _ => null
            };
            if (_feedbackAudio != null && sound != null)
            {
                _feedbackAudio.spatialBlend = result == DeckFishStoreResult.Stored ? 1f : 0f;
                _feedbackAudio.outputAudioMixerGroup = result == DeckFishStoreResult.Incompatible
                    ? _incompatibleMixerGroup ?? _defaultMixerGroup : _defaultMixerGroup;
                _feedbackAudio.clip = sound;
                _feedbackAudio.Play();
            }
        }
    }
}
