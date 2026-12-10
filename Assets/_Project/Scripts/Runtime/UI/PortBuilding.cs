using UnityEngine;

namespace SecondCatch.UI
{
    public enum PortService { Trader, Shipyard, Crew, Contracts, Pier }

    [DisallowMultipleComponent]
    public sealed class PortBuilding : MonoBehaviour
    {
        [SerializeField] private PortService _service;
        public PortService Service => _service;

        private void Awake()
        {
            if (_service != PortService.Pier || !TryGetComponent<MeshCollider>(out var deck) || deck.sharedMesh == null)
                return;
            // A thin deck on piles leaves gaps at hull height. Block its entire footprint through the wave crest.
            Bounds bounds = deck.sharedMesh.bounds;
            float crest = 1.4f / Mathf.Abs(transform.lossyScale.y);
            var barrier = gameObject.AddComponent<BoxCollider>();
            barrier.center = bounds.center + Vector3.up * (crest * 0.5f);
            // The rudder projects 0.40 m aft of the hull sweep. Keep its blade outside the deck.
            Vector3 scale = transform.lossyScale;
            Vector3 clearance = bounds.size.x * Mathf.Abs(scale.x) > bounds.size.z * Mathf.Abs(scale.z)
                ? Vector3.forward * (0.8f / Mathf.Abs(scale.z))
                : Vector3.right * (0.8f / Mathf.Abs(scale.x));
            barrier.size = bounds.size + Vector3.up * crest + clearance;
        }
    }
}
