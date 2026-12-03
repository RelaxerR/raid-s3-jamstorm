using UnityEngine;

namespace SecondCatch.UI
{
    public enum PortService { Trader, Shipyard, Crew, Contracts, Pier }

    [DisallowMultipleComponent]
    public sealed class PortBuilding : MonoBehaviour
    {
        [SerializeField] private PortService _service;
        public PortService Service => _service;
    }
}
