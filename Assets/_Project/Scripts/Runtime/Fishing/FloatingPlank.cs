using SecondCatch.Application;
using SecondCatch.Boat;
using UnityEngine;

namespace SecondCatch.Fishing
{
    /// <summary>Плавающая доска (C2, ГД 2026-12-08): гарпун подтягивает её к лодке (анимация пролёта) и пополняет древесину на 1–2.</summary>
    [DisallowMultipleComponent]
    public sealed class FloatingPlank : MonoBehaviour
    {
        [SerializeField, Min(1)] private int _woodMin = 1;
        [SerializeField, Min(1)] private int _woodMax = 2;
        [SerializeField, Min(0.1f)] private float _flyDuration = 0.55f;
        private HomeShallowsController _voyage;
        private Transform _boat;
        private Vector3 _flyFrom;
        private Vector3 _baseScale;
        private float _flyT;
        private bool _flying;
        public bool Collected { get; private set; }

        private void Awake()
        {
            _voyage = Object.FindFirstObjectByType<HomeShallowsController>();
            _baseScale = transform.localScale;
        }

        public void Collect()
        {
            if (Collected) return;
            Collected = true;
            var session = _voyage != null ? _voyage.Session : null;
            session?.AddWood(Random.Range(_woodMin, _woodMax + 1));
            var boat = Object.FindFirstObjectByType<BoatController>();
            _boat = boat != null ? boat.transform : null;
            _flyFrom = transform.position;
            _flyT = 0f;
            _flying = true;
        }

        private void Update()
        {
            if (!_flying) return;
            _flyT += Time.deltaTime / _flyDuration;
            Vector3 target = _boat != null ? _boat.position + Vector3.up * 0.6f : _flyFrom + Vector3.up * 2f;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_flyT));
            transform.position = Vector3.Lerp(_flyFrom, target, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.8f;
            transform.localScale = Vector3.Lerp(_baseScale, _baseScale * 0.3f, t);
            transform.Rotate(0f, 360f * Time.deltaTime, 0f, Space.Self);
            if (_flyT >= 1f)
            {
                _flying = false;
                gameObject.SetActive(false);
            }
        }
    }
}
