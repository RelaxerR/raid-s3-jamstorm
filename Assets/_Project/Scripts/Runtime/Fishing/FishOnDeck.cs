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
        [SerializeField] private Transform _codModel;
        [SerializeField] private GameObject _amberModel;
        [SerializeField] private GameObject _predatorModel;
        private Vector3 _restPosition;
        private Quaternion _restRotation;
        private float _phase;
        internal const float EscapeDuration = 0.55f;
        internal LooseFish Catch { get; private set; }
        private IReadOnlyList<CargoHold> _barrels;

        internal bool IsResolved { get; private set; }
        private bool IsAvailable => !IsResolved && isActiveAndEnabled;

        internal void Configure(LooseFish fish, Material amberMaterial, Material predatorMaterial, IReadOnlyList<CargoHold> barrels)
        {
            Catch = fish;
            _fishId = fish.FishId;
            if (_fishId == FishCargo.AmberFish)
                UseDeckModel(_amberModel, amberMaterial);
            else if (_fishId == FishCargo.PredatorFish)
            {
                // This model has its own UV atlas and material. Keep the artist's texture.
                var skin = UseDeckModel(_predatorModel, null);
                if (skin != null && predatorMaterial != null)
                {
                    var tint = new MaterialPropertyBlock();
                    tint.SetColor("_BaseColor", predatorMaterial.color);
                    skin.SetPropertyBlock(tint);
                }
                transform.localScale *= 1.25f;
            }
            _barrels = barrels;
        }

        private SkinnedMeshRenderer UseDeckModel(GameObject model, Material material)
        {
            if (model == null || _codModel == null) return null;
            _codModel.gameObject.SetActive(false);
            var visual = Instantiate(model, _codModel.parent, false);
            visual.transform.SetLocalPositionAndRotation(_codModel.localPosition, _codModel.localRotation);
            visual.transform.localScale = _codModel.localScale;
            var skin = visual.GetComponentInChildren<SkinnedMeshRenderer>();
            SchoolFishModels.ConfigureRigBounds(skin, visual.transform);
            if (material != null) skin.sharedMaterial = material;
            var animation = visual.GetComponent<Animation>();
            animation.Play("OutWater");
            animation.Sample();
            return skin;
        }

        private void Start()
        {
            _restPosition = transform.localPosition;
            _restRotation = transform.localRotation;
            _phase = Random.Range(0f, Mathf.PI * 2f);
        }

        private void Update()
        {
            if (IsResolved) return;
            float hop = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Time.time * 5f + _phase)), 4);
            Vector3 wiggle = new(Mathf.Sin(Time.time * 2.4f + _phase) * 0.065f,
                hop * 0.18f, Mathf.Sin(Time.time * 1.8f - _phase) * 0.055f);
            transform.localPosition = _restPosition + wiggle;
            transform.localRotation = _restRotation * Quaternion.Euler(0f, 0f, hop * 19f);
        }

        public DeckFishStoreResult TryStore(SoloGameSession session)
        {
            if (!IsAvailable || session == null) return DeckFishStoreResult.Unavailable;
            DeckFishStoreResult result = session.StoreDeckFish(_fishId, Catch, out int barrelIndex);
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
            if (!IsAvailable || session == null || !session.TryLoseDeckFish(_fishId, Catch)) return false;

            Resolve();
            Vector3 destination = transform.parent != null ? transform.parent.InverseTransformPoint(overboard) : overboard;
            StartCoroutine(JumpOverboard(destination));
            return true;
        }

        private IEnumerator JumpOverboard(Vector3 destination)
        {
            Vector3 start = transform.localPosition;
            Quaternion rotation = transform.localRotation;
            for (float elapsed = 0f; elapsed < EscapeDuration; elapsed += Time.deltaTime)
            {
                float progress = elapsed / EscapeDuration;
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
