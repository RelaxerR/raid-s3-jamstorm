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
            barrier.size = bounds.size + Vector3.up * crest;
        }
    }
}
