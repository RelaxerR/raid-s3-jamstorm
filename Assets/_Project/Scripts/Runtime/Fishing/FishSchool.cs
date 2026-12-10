using System.Collections;
using System.Collections.Generic;
using SecondCatch.Application;
using SecondCatch.Stations;
using SecondCatch.Solo;
using UnityEngine;

namespace SecondCatch.Fishing
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class FishSchool : MonoBehaviour
    {
        [SerializeField] private HomeShallowsController _voyage;
        [SerializeField] private NetStation _net;
        [SerializeField] private string _fishId = FishCargo.AzureFish;
        [SerializeField] private Material _markerMaterial;
        [SerializeField] private SchoolFishModels _models;
        [Tooltip("Optional grounds can be empty for this voyage. Leave the starter and contract routes guaranteed.")]
        [SerializeField] private bool _optionalGround;
        [Tooltip("Additional authored positions in world X/Z, at the same waterline as the school.")]
        [SerializeField] private Vector2[] _alternateSpots = System.Array.Empty<Vector2>();
        private Vector3? _authoredCenter;
        private bool _presentThisVoyage = true;
        private bool _takenOnPass;

        [Tooltip("Unique positive ID among the schools in HomeShallows.")]
        [SerializeField, Min(1)] private int _schoolId = 1;
        [SerializeField, Min(1)] private int _portion = 10;

        [SerializeField, Min(1f)] private float _respawnSeconds = 30f;
        [SerializeField, Min(0.05f)] private float _captureSeconds = 0.4f;

        internal float RespawnSeconds => _respawnSeconds;
        public int SchoolId => _schoolId;
        public string FishId => _fishId;
        public int Portion => _portion;

        private Transform[] _fish;
        private Vector3[] _restPos;
        private Quaternion[] _restRot;
        private Vector3[] _restScale;
        private bool _capturing;
        private MaterialPropertyBlock _rippleProperties;
        private Vector3 _rippleFootprint;

        private void Awake()
        {
            if (_markerMaterial != null)
                foreach (Renderer marker in GetComponentsInChildren<Renderer>())
                    marker.sharedMaterial = _markerMaterial;

            var size = GetComponent<BoxCollider>().bounds.size;
            _rippleFootprint = new Vector3(size.x, size.z, 1f);
            _rippleProperties = new MaterialPropertyBlock();
            Color tint = _fishId switch
            {
                FishCargo.AmberFish => new Color(1f, 0.76f, 0.34f),
                FishCargo.PredatorFish => new Color(0.5f, 0.95f, 0.63f),
                _ => new Color(0.53f, 0.87f, 1f)
            };
            _rippleProperties.SetColor("_Tint", tint);
            _rippleProperties.SetFloat("_Phase", _schoolId * 0.17f);

            var children = new List<Transform>();
            foreach (Transform child in transform) children.Add(child);
            _fish = children.ToArray();
            _restPos = new Vector3[_fish.Length];
            _restRot = new Quaternion[_fish.Length];
            _restScale = new Vector3[_fish.Length];
            for (int i = 0; i < _fish.Length; i++)
            {
                _models?.AttachSchoolFish(_fish[i], i, _fishId);
                _restPos[i] = _fish[i].localPosition;
                // Rest-ротация маркеров всегда 0 (ГД 2026-12-09): углы анимации не запекаются в сцену при сохранении в Play.
                _restRot[i] = Quaternion.identity;
                _fish[i].localRotation = Quaternion.identity;
                _restScale[i] = _fish[i].localScale;
                if (_fishId == FishCargo.PredatorFish)
                {
                    _fish[i].localScale *= 1.25f;
                    _restScale[i] = _fish[i].localScale;
                }
            }
        }

        private void Start()
        {
            if (_voyage != null && _voyage.WasSchoolCollected(_schoolId))
                gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_capturing || _fish == null) return;
            float t = Time.time;
            for (int i = 0; i < _fish.Length; i++)
            {
                if (_fish[i] == null) continue;
                float phase = i * 0.7f;
                // Амплитута увеличена (ГД 2026-12-08): рыба заметно шевелится и виляет хвостом.
                Vector3 wiggle = new(Mathf.Sin(t * 2.6f + phase) * 0.10f,
                    Mathf.Sin(t * 3.4f + phase) * 0.06f, Mathf.Cos(t * 2.1f + phase) * 0.10f);
                _fish[i].localPosition = _restPos[i] + wiggle;
                _fish[i].localRotation = _restRot[i] * Quaternion.Euler(Mathf.Sin(t * 5f + phase) * 4f,
                    Mathf.Sin(t * 3f + phase) * 12f, Mathf.Sin(t * 5.5f + phase) * 5f);
            }
        }

        private void LateUpdate()
        {
            if (_capturing || _models == null || _voyage == null || !_voyage.Voyaging) return;
            var ocean = _voyage.Ocean;
            if (ocean == null) return;
            Vector3 point = transform.position;
            point.y = ocean.GetWaterHeight(point, out Vector3 normal, out _) + 0.04f;
            _models.DrawRipples(point, normal, _rippleFootprint, _rippleProperties);
        }

        private void OnTriggerEnter(Collider other) => TryCollect(other);

        internal void StartVoyage(SoloGameSession session)
        {
            Vector3 center = _authoredCenter ??= transform.position;
            _presentThisVoyage = !_optionalGround || session.FishingSpotRoll(_schoolId) % 100 < session.OptionalSchoolPercent;
            int slot = (int)(session.FishingSpotRoll(_schoolId + 10000) % (uint)(_alternateSpots.Length + 1));
            if (slot != 0)
            {
                Vector2 spot = _alternateSpots[slot - 1];
                center = new Vector3(spot.x, center.y, spot.y);
            }
            transform.position = center;
            RefreshAvailability();
        }

        public void RefreshAvailability()
        {
            bool collected = _voyage != null && _voyage.WasSchoolCollected(_schoolId);
            gameObject.SetActive(_presentThisVoyage && !collected);
            _takenOnPass = false;
            if (!collected) RestoreVisual();
        }

        private void RestoreVisual()
        {
            _capturing = false;
            if (_fish == null) return;
            for (int i = 0; i < _fish.Length; i++)
            {
                if (_fish[i] == null) continue;
                _fish[i].localPosition = _restPos[i];
                _fish[i].localRotation = _restRot[i];
                _fish[i].localScale = _restScale[i];
            }
        }

        private void OnTriggerStay(Collider other) => TryCollect(other);

        private void OnTriggerExit(Collider other)
        {
            if (_voyage != null && _voyage.IsHull(other)) _takenOnPass = false;
        }

        public bool TryCollect(Collider contact)
        {
            if (_takenOnPass || _capturing || !isActiveAndEnabled || _voyage == null || !_voyage.IsHull(contact)
                || _net == null || !_net.TryCapture(_schoolId, _portion, _fishId))
                return false;

            _takenOnPass = true;
            if (_voyage.WasSchoolCollected(_schoolId)) StartCoroutine(CaptureAndHide());
            return true;
        }

        // Косяк стягивается к центру и уменьшается — видно, что рыба попала в сеть, а не просто исчезла.
        private IEnumerator CaptureAndHide()
        {
            _capturing = true;
            for (float elapsed = 0f; elapsed < _captureSeconds; elapsed += Time.deltaTime)
            {
                float t = Mathf.Clamp01(elapsed / _captureSeconds);
                for (int i = 0; i < _fish.Length; i++)
                {
                    if (_fish[i] == null) continue;
                    _fish[i].localPosition = Vector3.Lerp(_restPos[i], Vector3.zero, t);
                    _fish[i].localScale = Vector3.Lerp(_restScale[i], Vector3.zero, t);
                }
                yield return null;
            }
            gameObject.SetActive(false);
            _capturing = false;
        }
    }
}
