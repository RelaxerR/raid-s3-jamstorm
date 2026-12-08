using UnityEngine;
using UnityEngine.Serialization;

namespace SecondCatch.Boat
{
    /// <summary>Задаёт радиальное давление моря и амплитуду существующей поверхности OceanPro.</summary>
    [DefaultExecutionOrder(-200)]
    [DisallowMultipleComponent]
    public sealed class WaveController : MonoBehaviour
    {
        [SerializeField] private Transform _islandCenter;
        [SerializeField] private OceanSystem _ocean;
        [SerializeField, Min(0f)] private float _calmRadius = 12f;
        [SerializeField, Min(0.01f)] private float _maximumForceRadius = 200f;
        [SerializeField, Min(0f)] private float _minimumForce = 0.015f;
        [SerializeField, Min(0f)] private float _maximumForce = 1.2f;
        [SerializeField] private AnimationCurve _forceByDistance = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        [SerializeField, Min(0f)] private float _opposingResistance = 1.5f;
        [SerializeField, Min(0f)] private float _minimumDriftSpeed = 0.12f;
        // Течение у края моря должно пересиливать полную греблю (включая апгрейды 1.8), чтобы карту нельзя было покинуть.
        [SerializeField, Min(0f)] private float _maximumDriftSpeed = 2f;
        [FormerlySerializedAs("_returnMultiplier")]
        [SerializeField, Min(0f)] private float _driftSpeedMultiplier = 1f;
        [SerializeField, Min(0f)] private float _centerAmplitude = 0.08f;
        [SerializeField, Min(0f)] private float _outerAmplitude = 0.9f;

        public OceanSystem Ocean => _ocean;
        public Vector3 Center => _islandCenter != null ? _islandCenter.position : Vector3.zero;
        public Vector3 DirectionToCenter(Vector3 position) => Vector3.ProjectOnPlane(Center - position, Vector3.up).normalized;
        public float DistanceFactor(Vector3 position)
        {
            float distance = Vector3.ProjectOnPlane(position - Center, Vector3.up).magnitude;
            return Mathf.Clamp01((distance - _calmRadius) / Mathf.Max(0.01f, _maximumForceRadius - _calmRadius));
        }
        private float StrengthAt(Vector3 position)
        {
            float t = DistanceFactor(position);
            return _forceByDistance == null ? t : Mathf.Clamp01(_forceByDistance.Evaluate(t));
        }

        public float ForceAt(Vector3 position) => Mathf.Lerp(_minimumForce, Mathf.Max(_minimumForce, _maximumForce), StrengthAt(position));

        public Vector3 DriftVelocityAt(Vector3 position)
        {
            float speed = Mathf.Lerp(_minimumDriftSpeed, Mathf.Max(_minimumDriftSpeed, _maximumDriftSpeed), StrengthAt(position));
            return DirectionToCenter(position) * (speed * _driftSpeedMultiplier);
        }

        public float ResistanceAt(Vector3 position) => _opposingResistance * ForceAt(position);

        private void Awake() => ConfigureSurface();
        private void Update() => ConfigureSurface();
        private void ConfigureSurface()
        {
            if (_ocean != null)
                _ocean.ConfigureAmplitudeField(Center, _calmRadius, _maximumForceRadius, _centerAmplitude, _outerAmplitude);
        }
    }
}
