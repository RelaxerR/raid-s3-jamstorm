using System.Collections;
using System.Collections.Generic;
using SecondCatch.Solo;
using UnityEngine;

namespace SecondCatch.Fishing
{
    /// <summary>Одна доступная для клика рыба из улова на палубе.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class FishOnDeck : MonoBehaviour
    {
        [SerializeField] private string _fishId = FishCargo.AzureFish;
        private Vector3 _restPosition;
        private Quaternion _restRotation;
        private float _phase;
        private IReadOnlyList<CargoHold> _barrels;

        internal bool IsResolved { get; private set; }
        private bool IsAvailable => !IsResolved && isActiveAndEnabled;

        internal int Species { get; private set; }

        internal void Configure(int species, Material amberMaterial, IReadOnlyList<CargoHold> barrels)
        {
            Species = species;
            _fishId = species == 0 ? FishCargo.AzureFish : FishCargo.AmberFish;
            if (species == 1 && amberMaterial != null)
                GetComponentInChildren<Renderer>().sharedMaterial = amberMaterial;
            _barrels = barrels;
        }

        private void Start()
        {
            _restPosition = transform.localPosition;
            _restRotation = transform.localRotation;
            _phase = _restPosition.x + _restPosition.z;
        }

        private void Update()
        {
            if (IsResolved) return;
            float hop = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Time.time * 5f + _phase)), 4);
            transform.localPosition = _restPosition + Vector3.up * (hop * 0.06f);
            transform.localRotation = _restRotation * Quaternion.Euler(0f, 0f, hop * 19f);
        }

        public DeckFishStoreResult TryStore(SoloGameSession session)
        {
            if (!IsAvailable || session == null) return DeckFishStoreResult.Unavailable;
            DeckFishStoreResult result = session.StoreDeckFish(_fishId, out int barrelIndex);
            if (result != DeckFishStoreResult.Stored) return result;

            Resolve();
            CargoHold hold = FindHold(barrelIndex);
            if (hold == null || !hold.TryAnimateTransfer(this, session.Cargo.GetBarrel(barrelIndex).Count - 1))
                Remove();
            return result;
        }

        private CargoHold FindHold(int index)
        {
            if (_barrels != null)
                foreach (CargoHold hold in _barrels)
                    if (hold != null && hold.BarrelIndex == index) return hold;
            return null;
        }

        public bool TryLose(SoloGameSession session, Vector3 overboard)
        {
            if (!IsAvailable || session == null || !session.TryLoseDeckFish(_fishId)) return false;

            Resolve();
            Vector3 destination = transform.parent != null ? transform.parent.InverseTransformPoint(overboard) : overboard;
            StartCoroutine(JumpOverboard(destination));
            return true;
        }

        private IEnumerator JumpOverboard(Vector3 destination)
        {
            const float duration = 0.55f;
            Vector3 start = transform.localPosition;
            Quaternion rotation = transform.localRotation;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                float progress = elapsed / duration;
                float height = progress * (1.8f - 2.7f * progress);
                transform.SetLocalPositionAndRotation(
                    Vector3.Lerp(start, destination, progress) + Vector3.up * height,
                    rotation * Quaternion.Euler(0f, 0f, -150f * progress));
                yield return null;
            }
            Remove();
        }

        private void Resolve()
        {
            IsResolved = true;
            GetComponent<BoxCollider>().enabled = false;
        }

        private void Remove()
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }
}
