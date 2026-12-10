using SecondCatch.Boat;
using SecondCatch.Input;
using UnityEngine;
using UnityEngine.Rendering;

namespace SecondCatch.Application
{
    /// <summary>Швартовка по удержанию E вдоль всего главного пирса со стороны моря (ГД 2026-12-09).</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class PortZone : MonoBehaviour
    {
        [SerializeField] private HomeShallowsController _voyage;
        [SerializeField] private Collider _hull;
        [SerializeField] private Material _markerMaterial;
        [SerializeField] private Transform _pierDeck;
        private BoxCollider _zone;
        private Vector3 _seaDir = Vector3.forward;
        private bool _dockPress;
        private bool _boatInZone;
        private float _heldFor;
        private const float DockHoldSeconds = 0.3f;
        private const float ZoneWidth = 5f;
        public bool ReadyToDock { get; private set; }
        public bool InBerth => _boatInZone && _voyage.Voyaging;
        // Швартовка всегда доступна в зоне причаливания (ГД 2026-12-08), без требования выйти и зайти.
        public bool CanDock => InBerth && _zone.bounds.Contains(_hull.bounds.center);
        internal bool HoldingDock => CanDock && _dockPress;
        internal Vector3 SeaDirection => _seaDir;

        private void Awake()
        {
            _zone = GetComponent<BoxCollider>();
            FitToPier();
            CreateMarker();
        }

        // BoatV1's lamp and rudder extend 0.40 m beyond the two ends of its contact box.
        private const float HullOverhang = 0.42f;

        internal Vector3 KeepClearOfPier(Transform boat, Vector3 position, Quaternion rotation)
        {
            if (_pierDeck == null || (!_boatInZone && !_voyage.Docking) || _hull is not BoxCollider hull)
                return position;

            Vector3 edge = transform.position - _seaDir * (_zone.size.z * 0.5f);
            Vector3 currentCenter = hull.transform.TransformPoint(hull.center);
            if (Vector3.Dot(currentCenter - edge, _seaDir) < 0f) return position;

            Quaternion turn = rotation * Quaternion.Inverse(boat.rotation);
            Vector3 center = position + turn * (currentCenter - boat.position);
            Vector3 half = Vector3.Scale(hull.size, hull.transform.lossyScale) * 0.5f;
            half.z += HullOverhang;
            Vector3 right = turn * hull.transform.right * half.x;
            Vector3 up = turn * hull.transform.up * half.y;
            Vector3 forward = turn * hull.transform.forward * half.z;
            float Reach(Vector3 axis) => Mathf.Abs(Vector3.Dot(axis, right))
                + Mathf.Abs(Vector3.Dot(axis, up)) + Mathf.Abs(Vector3.Dot(axis, forward));

            Vector3 offset = center - edge;
            if (Mathf.Abs(Vector3.Dot(offset, transform.right)) >= _zone.size.x * 0.5f + Reach(transform.right))
                return position;
            float clearance = Vector3.Dot(offset, _seaDir) - Reach(_seaDir);
            return clearance < 0f ? position - _seaDir * clearance : position;
        }

        // Зона растягивается вдоль дека со стороны моря; при сдвиге дека ГД зона следует за ним.
        private void FitToPier()
        {
            if (_pierDeck == null) return;
            var renderer = _pierDeck.GetComponentInChildren<Renderer>();
            if (renderer == null) return;
            Bounds b = renderer.bounds;
            var waves = Object.FindAnyObjectByType<WaveController>();
            Vector3 island = waves != null ? waves.Center : Vector3.zero;
            // Ось зоны — длинная сторона дека; морская сторона — перпендикуляр, направленный от острова.
            Vector3 axis = b.size.x >= b.size.z ? Vector3.right : Vector3.forward;
            Vector3 perp = Vector3.Cross(Vector3.up, axis);
            Vector3 toDeck = Vector3.ProjectOnPlane(b.center - island, Vector3.up);
            if (Vector3.Dot(perp, toDeck) < 0f) perp = -perp;
            if (perp.sqrMagnitude < 0.001f) perp = Vector3.forward;
            _seaDir = perp.normalized;
            float length = Mathf.Max(b.size.x, b.size.z);
            float halfWidth = Mathf.Min(b.size.x, b.size.z) * 0.5f;
            transform.position = new Vector3(b.center.x, transform.position.y, b.center.z)
                + _seaDir * (halfWidth + ZoneWidth * 0.5f);
            transform.rotation = Quaternion.LookRotation(_seaDir);
            _zone.center = Vector3.zero;
            _zone.size = new Vector3(length, 6f, ZoneWidth);
        }

        // Ближайшая точка стоянки вдоль пирса; нос перпендикулярно деку, к морю.
        internal Pose GetBerthPose(Vector3 current)
        {
            Vector3 center = transform.position;
            Vector3 axis = transform.right;
            float half = _zone.size.x * 0.5f;
            Vector3 offset = Vector3.ProjectOnPlane(current - center, Vector3.up);
            float along = Mathf.Clamp(Vector3.Dot(offset, axis), -half, half);
            Vector3 pos = center + axis * along;
            pos.y = center.y;
            return new Pose(pos, Quaternion.LookRotation(_seaDir));
        }

        private void CreateMarker()
        {
            var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            marker.name = "DockZoneMarker";
            marker.transform.SetParent(transform, false);
            marker.transform.localPosition = _zone.center;
            marker.transform.localScale = new Vector3(_zone.size.x, 0.15f, _zone.size.z);
            var collider = marker.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            var renderer = marker.GetComponent<Renderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.sharedMaterial = _markerMaterial;
        }

        private void FixedUpdate()
        {
            if (!_voyage.Voyaging) return;
            if (!ReadyToDock && !_zone.bounds.Intersects(_hull.bounds)) ReadyToDock = true;
        }

        internal void ResetForPort()
        {
            ReadyToDock = false;
            CancelHold();
        }

        internal void CancelHold()
        {
            _dockPress = false;
            _heldFor = 0f;
        }

        // In the return zone a short tap is delivered to the station on release.
        internal bool ReadStationPress()
        {
            if (!CanDock)
            {
                CancelHold();
                return GameplayInput.InteractPressed;
            }

            if (GameplayInput.InteractPressed) _dockPress = true;
            if (!_dockPress) return false;
            if (!GameplayInput.InteractHeld)
            {
                CancelHold();
                return true;
            }

            _heldFor += Time.deltaTime;
            if (_heldFor >= DockHoldSeconds) _voyage.ReturnToPort();
            return false;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other == _hull) _boatInZone = true;
        }

        private void OnTriggerExit(Collider other)
        {
            if (other != _hull) return;
            _boatInZone = false;
            CancelHold();
        }
    }
}
