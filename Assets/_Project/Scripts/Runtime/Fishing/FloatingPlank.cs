using SecondCatch.Application;
using UnityEngine;

namespace SecondCatch.Fishing
{
    /// <summary>Плавающая доска (C2, ГД 2026-12-08): гарпун подтягивает её к лодке и пополняет древесину для ремонта на 1–2.</summary>
    [DisallowMultipleComponent]
    public sealed class FloatingPlank : MonoBehaviour
    {
        [SerializeField, Min(1)] private int _woodMin = 1;
        [SerializeField, Min(1)] private int _woodMax = 2;
        private HomeShallowsController _voyage;
        public bool Collected { get; private set; }

        private void Awake() => _voyage = Object.FindFirstObjectByType<HomeShallowsController>();

        public void Collect()
        {
            if (Collected) return;
            Collected = true;
            var session = _voyage != null ? _voyage.Session : null;
            session?.AddWood(Random.Range(_woodMin, _woodMax + 1));
            gameObject.SetActive(false);
        }
    }
}
