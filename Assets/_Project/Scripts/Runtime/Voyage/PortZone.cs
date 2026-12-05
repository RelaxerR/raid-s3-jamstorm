using SecondCatch.Input;
using UnityEngine;
using UnityEngine.Rendering;

namespace SecondCatch.Application
{
    /// <summary>Швартовка по удержанию E: лодка должна сначала полностью выйти из зоны, затем вернуться и удерживать E.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class PortZone : MonoBehaviour
    {
        [SerializeField] private HomeShallowsController _voyage;
        [SerializeField] private Collider _hull;
        [SerializeField] private Material _markerMaterial;
        private BoxCollider _zone;
        private bool _dockPress;
        private bool _boatInZone;
        private float _heldFor;
        private const float DockHoldSeconds = 0.3f;
        public bool ReadyToDock { get; private set; }
        public bool InBerth => _boatInZone && _voyage.Voyaging;
        public bool CanDock => ReadyToDock && InBerth && _zone.bounds.Contains(_hull.bounds.center);
        internal bool HoldingDock => CanDock && _dockPress;

        private void Awake()
        {
            _zone = GetComponent<BoxCollider>();
            CreateMarker();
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

        // После выхода в рейс швартовка доступна сразу: случайный «В рейс» не заставляет выплывать из зоны.
        internal void ArmForDepart() => ReadyToDock = true;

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
