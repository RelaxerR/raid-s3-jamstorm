using System.Collections.Generic;
using SecondCatch.Player;
using UnityEngine;

namespace SecondCatch.Camera
{
    /// <summary>Маска окклюзии (ГД 2026-12-08): скрывает объекты, перекрывающие персонажа и обзор по центру экрана.</summary>
    [DisallowMultipleComponent]
    public sealed class CameraOcclusionMask : MonoBehaviour
    {
        private Transform _target;
        private readonly List<Renderer> _hidden = new();
        private readonly RaycastHit[] _hits = new RaycastHit[32];
        private static readonly int LayerBoat = LayerMask.NameToLayer("VoyageCoast");

        public static void Ensure()
        {
            var cam = UnityEngine.Camera.main;
            if (cam == null || cam.GetComponent<CameraOcclusionMask>() != null) return;
            cam.gameObject.AddComponent<CameraOcclusionMask>();
        }

        private void LateUpdate()
        {
            foreach (var r in _hidden) if (r != null) r.enabled = true;
            _hidden.Clear();
            if (_target == null)
            {
                var p = Object.FindFirstObjectByType<PlayerController>();
                if (p != null) _target = p.transform;
            }
            if (_target == null) return;

            Vector3 from = transform.position;
            Vector3 to = _target.position + Vector3.up * 1.2f;
            Vector3 delta = to - from;
            float dist = delta.magnitude;
            if (dist < 0.1f) return;
            int count = Physics.RaycastNonAlloc(from, delta / dist, _hits, dist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var h = _hits[i];
                if (h.collider.transform.IsChildOf(_target)) continue;
                if (h.collider.gameObject.layer == LayerBoat) continue;
                var r = h.collider.GetComponentInParent<Renderer>();
                if (r == null || !r.enabled) continue;
                r.enabled = false;
                _hidden.Add(r);
            }
        }
    }
}
