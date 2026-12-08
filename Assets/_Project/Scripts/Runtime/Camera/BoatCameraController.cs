using SecondCatch.Input;
using SecondCatch.Player;
using SecondCatch.Stations;
using UnityEngine;
using UnityEngine.Serialization;

namespace SecondCatch.Camera
{
    /// <summary>Орбитальная камера с мировым горизонтом, обзором мышью и плавным возвратом за корму.</summary>
    [DisallowMultipleComponent]
    public sealed class BoatCameraController : MonoBehaviour
    {
        [SerializeField] private Transform _boat;
        [SerializeField] private PlayerController _player;
        [SerializeField] private float _defaultAzimuth;
        [SerializeField, Range(1f, 89f)] private float _defaultElevation = 42f;
        [FormerlySerializedAs("_distance")]
        [SerializeField, Min(0.1f)] private float _defaultDistance = 7.4f;
        [SerializeField, Range(0.5f, 1f)] private float _walkingDistanceScale = 0.85f;
        [SerializeField, Min(0.1f)] private float _harpoonBackDistance = 2.4f;
        [SerializeField, Min(0.1f)] private float _harpoonHeight = 1.5f;
        [SerializeField, Min(0.1f)] private float _harpoonLookAhead = 7f;
        [SerializeField, Min(0.1f)] private float _netBackDistance = 1.8f;
        [SerializeField, Min(0.1f)] private float _netHeight = 1.2f;
        [SerializeField, Min(0.1f)] private float _netLookAhead = 5f;
        [SerializeField, Min(0.1f)] private float _minimumDistance = 3f;
        [SerializeField, Min(0.1f)] private float _maximumDistance = 15f;
        [SerializeField, Min(0f)] private float _mouseSensitivity = 0.2f;
        [SerializeField, Min(0f)] private float _wheelSensitivity = 1.2f;
        [SerializeField, Range(1f, 89f)] private float _minimumElevation = 12f;
        [SerializeField, Range(1f, 89f)] private float _maximumElevation = 80f;
        [SerializeField, Min(0.01f)] private float _followSpeed = 8f;
        [SerializeField, Min(0.01f)] private float _returnSpeed = 4f;
        [SerializeField] private Vector3 _offset = new Vector3(0f, 0.4f, 0f);
        [SerializeField] private Vector3 _stationOffset = new Vector3(0f, 0.3f, 0.4f);
        [SerializeField, Min(0f)] private float _deckLookAhead;
        [SerializeField] private bool _invertVerticalAxis;
        private const float StationBlendTime = 0.4f;
        private const float StationBlendSpeed = 12f;
        private StationInteraction _station;
        private float _stationBlendRemaining;
        private float _azimuth;
        private float _elevation;
        private float _distance;
        private float _targetDistance;
        private Vector3 _focus;
        private Vector3 _lastBoatPosition;
        private bool _returning = true;

        private StationInteraction ActiveStation => _player != null && _player.isActiveAndEnabled
            && _player.Boat != null && _player.Boat.isActiveAndEnabled && !_player.Boat.IsRespawning
            ? _player.ActiveStation : null;

        private StationCameraProfile Profile
        {
            get
            {
                if (_station != null && _station.CameraProfile.Distance > 0f) return _station.CameraProfile;
                float distance = _station == null ? _defaultDistance * _walkingDistanceScale : _defaultDistance;
                return new StationCameraProfile { Azimuth = _defaultAzimuth, Elevation = _defaultElevation, Distance = distance };
            }
        }

        private float BoatHeading
        {
            get
            {
                Vector3 forward = Vector3.ProjectOnPlane(_boat.forward, Vector3.up);
                return forward.sqrMagnitude > 0.0001f ? Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg : _azimuth;
            }
        }
        private float ClampDistance(float distance) => Mathf.Clamp(distance,
            Mathf.Max(0.1f, _minimumDistance), Mathf.Max(_minimumDistance, _maximumDistance));
        private float ClampElevation(float angle) => Mathf.Clamp(angle,
            Mathf.Clamp(_minimumElevation, 1f, 89f), Mathf.Clamp(Mathf.Max(_minimumElevation, _maximumElevation), 1f, 89f));

        private void OnEnable()
        {
            if (_boat == null) return;
            if (transform.IsChildOf(_boat)) transform.SetParent(null, true);
            if (_player == null) _player = _boat.GetComponentInChildren<PlayerController>();
            _station = ActiveStation;
            _stationBlendRemaining = 0f;
            StationCameraProfile profile = Profile;
            _returning = true;
            _azimuth = BoatHeading + profile.Azimuth;
            _elevation = ClampElevation(profile.Elevation);
            _distance = _targetDistance = ClampDistance(profile.Distance);
            _lastBoatPosition = _boat.position;
            _focus = FocusPosition();
            transform.position = OrbitPosition();
            transform.rotation = Quaternion.LookRotation(_focus - transform.position, Vector3.up);
        }

        private Vector3 FocusPosition()
        {
            Vector3 offset = _offset;
            if (_station != null)
                offset += _stationOffset + _station.CameraOffset;
            else if (_deckLookAhead > 0f && _player != null && _player.isActiveAndEnabled
                && _player.Boat != null && !_player.Boat.IsRespawning)
            {
                Vector3 deckPosition = _player.transform.localPosition;
                deckPosition.y = 0f;
                offset += Vector3.ClampMagnitude(deckPosition * 0.15f + _player.LocalWalkDirection * _deckLookAhead, 0.55f);
            }
            // Используем только курс: крен корпуса не меняет горизонт и ось орбиты.
            return _boat.position + Quaternion.AngleAxis(BoatHeading, Vector3.up) * offset;
        }

        private Vector3 OrbitPosition() => _focus + Quaternion.Euler(_elevation, _azimuth, 0f) * Vector3.back * _distance;

        private void LateUpdate()
        {
            bool orbit = GameplayInput.OrbitHeld && ActiveStation?.AllowsCameraOrbit != false;
            Advance(orbit ? GameplayInput.LookDelta : Vector2.zero,
                GameplayInput.ZoomDelta, GameplayInput.CameraResetPressed, Time.deltaTime);
        }

        private void Advance(Vector2 look, float zoom, bool reset, float dt)
        {
            if (_boat == null || dt <= 0f) return;
            // Carry the orbit with the hull while smoothing only changes in the view relative to it.
            Vector3 boatStep = _boat.position - _lastBoatPosition;
            _lastBoatPosition = _boat.position;
            _focus += boatStep;
            transform.position += boatStep;
            StationInteraction station = ActiveStation;
            bool stationChanged = !ReferenceEquals(_station, station);
            if (stationChanged)
            {
                _station = station;
                _stationBlendRemaining = StationBlendTime;
            }
            StationCameraProfile profile = Profile;
            if (reset || stationChanged)
            {
                _returning = true;
                _targetDistance = ClampDistance(profile.Distance);
            }
            if (station is HarpoonStation harpoonStation && harpoonStation.CameraAnchor != null)
            {
                Vector3 forward = Vector3.ProjectOnPlane(_boat.forward, Vector3.up);
                forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
                Vector3 anchor = harpoonStation.CameraAnchor.position;
                // Прицел-пушка (ГД 2026-12-08): камера от лица пушки, прицел в центре; после попадания — общий план.
                bool fighting = harpoonStation.Fighting || harpoonStation.TakingLine || harpoonStation.Secured;
                Vector3 aimDir = harpoonStation.AimDirection;
                Vector3 fish = harpoonStation.FishTarget != null
                    ? harpoonStation.FishTarget.position : anchor + aimDir * _harpoonLookAhead;
                // Ближе к гарпуну при прицеливании (ГД 2026-12-08).
                float back = fighting ? _harpoonBackDistance * 1.8f : _harpoonBackDistance * 0.5f;
                float height = fighting ? _harpoonHeight * 1.4f : _harpoonHeight * 0.7f;
                Vector3 desiredPosition = anchor - aimDir * back + Vector3.up * height;
                Vector3 desiredFocus = fighting ? Vector3.Lerp(anchor, fish, 0.5f) + Vector3.up * 0.3f : anchor + aimDir * _harpoonLookAhead;
                float harpoonFollow = 1f - Mathf.Exp(-StationBlendSpeed * dt);
                transform.position = Vector3.Lerp(transform.position, desiredPosition, harpoonFollow);
                transform.rotation = Quaternion.Slerp(transform.rotation,
                    Quaternion.LookRotation(desiredFocus - transform.position, Vector3.up), harpoonFollow);
                _focus = desiredFocus;
                return;
            }
            if (station is NetStation netStation && netStation.CameraAnchor != null)
            {
                Vector3 anchor = netStation.CameraAnchor.position;
                Vector3 outward = Vector3.ProjectOnPlane(anchor - _boat.position, Vector3.up);
                outward = outward.sqrMagnitude > 0.0001f ? outward.normalized : _boat.right;
                Vector3 desiredPosition = anchor - outward * _netBackDistance + Vector3.up * _netHeight;
                Vector3 desiredFocus = anchor + outward * _netLookAhead + Vector3.up * 0.1f;
                float netFollow = 1f - Mathf.Exp(-StationBlendSpeed * dt);
                transform.position = Vector3.Lerp(transform.position, desiredPosition, netFollow);
                transform.rotation = Quaternion.Slerp(transform.rotation,
                    Quaternion.LookRotation(desiredFocus - transform.position, Vector3.up), netFollow);
                _focus = desiredFocus;
                return;
            }
            if (look.sqrMagnitude > 0f || Mathf.Abs(zoom) > 0.001f) _returning = false;
            _azimuth = Mathf.Repeat(_azimuth + look.x * _mouseSensitivity, 360f);
            _elevation = ClampElevation(_elevation + look.y * _mouseSensitivity * (_invertVerticalAxis ? 1f : -1f));
            _targetDistance = ClampDistance(_targetDistance - zoom * _wheelSensitivity);
            bool blending = _stationBlendRemaining > 0f;
            _stationBlendRemaining -= dt;
            float returnSpeed = blending ? StationBlendSpeed : _returnSpeed;
            float returning = 1f - Mathf.Exp(-Mathf.Max(0.01f, returnSpeed) * dt);
            if (_returning)
            {
                _azimuth = Mathf.LerpAngle(_azimuth, BoatHeading + profile.Azimuth, returning);
                _elevation = Mathf.Lerp(_elevation, ClampElevation(profile.Elevation), returning);
            }
            _distance = Mathf.Lerp(_distance, _targetDistance, returning);
            float followSpeed = blending ? StationBlendSpeed : _followSpeed;
            float following = 1f - Mathf.Exp(-Mathf.Max(0.01f, followSpeed) * dt);
            _focus = Vector3.Lerp(_focus, FocusPosition(), following);
            transform.position = Vector3.Lerp(transform.position, OrbitPosition(), following);
            Quaternion rotation = Quaternion.LookRotation(_focus - transform.position, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, rotation, following);
        }
    }
}
