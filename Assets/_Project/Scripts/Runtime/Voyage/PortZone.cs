using SecondCatch.Input;
using UnityEngine;

namespace SecondCatch.Application
{
    /// <summary>Швартовка по удержанию E: лодка должна сначала полностью выйти из зоны, затем вернуться и удерживать E.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class PortZone : MonoBehaviour
    {
        [SerializeField] private HomeShallowsController _voyage;
        [SerializeField] private Collider _hull;
        private BoxCollider _zone;
        private bool _boatInZone;
        private float _heldFor;
        private const float DockHoldSeconds = 0.3f;
        public bool ReadyToDock { get; private set; }
        public bool CanDock => ReadyToDock && _boatInZone;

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
            Object.Destroy(marker.GetComponent<Collider>());
            var renderer = marker.GetComponent<Renderer>();
            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            material.SetFloat("_Surface", 1);
            material.SetFloat("_Blend", 0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = 3000;
            material.color = new Color(0.3f, 0.9f, 0.6f, 0.3f);
            renderer.sharedMaterial = material;
        }

        private void FixedUpdate()
        {
            // В порту лодка стоит в зоне: готовность взводится только после выхода в рейс.
            if (GameApplication.Instance != null && GameApplication.Instance.PortMode)
            {
                ReadyToDock = false;
                return;
            }
            if (!ReadyToDock && !_zone.bounds.Intersects(_hull.bounds)) ReadyToDock = true;
        }

        private void Update()
        {
            // Касание E выходит со станции; швартует только удержание.
            _heldFor = CanDock && GameplayInput.InteractHeld ? _heldFor + Time.deltaTime : 0f;
            if (_heldFor >= DockHoldSeconds) _voyage.ReturnToPort();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other == _hull) _boatInZone = true;
        }

        private void OnTriggerExit(Collider other)
        {
            if (other == _hull) _boatInZone = false;
        }
    }
}
