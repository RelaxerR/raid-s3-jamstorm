using UnityEngine;

namespace SecondCatch.Boat
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoatController))]
    public sealed class BoatWake : MonoBehaviour
    {
        [SerializeField] private Mesh _waterQuad;
        [SerializeField] private Material _foam;

        private const float WakeLifetime = 3.2f;
        private struct Wake
        {
            public Vector3 Position;
            public Vector3 Across;
            public float Born;
            public float Strength;
        }

        private readonly Wake[] _wake = new Wake[20];
        private MaterialPropertyBlock _properties;
        private BoatController _boat;
        private Vector3 _previous;
        private int _nextWake;
        private float _travel;

        private void Awake()
        {
            _boat = GetComponent<BoatController>();
            _properties = new MaterialPropertyBlock();
            _previous = transform.position;
        }

        private void LateUpdate()
        {
            Vector3 delta = Vector3.ProjectOnPlane(transform.position - _previous, Vector3.up);
            _previous = transform.position;
            var ocean = _boat.Waves?.Ocean;
            if (!_boat.enabled || ocean == null || delta.sqrMagnitude > 16f)
            {
                System.Array.Clear(_wake, 0, _wake.Length);
                _travel = 0f;
                return;
            }

            _travel += delta.magnitude;
            if (_travel >= 0.48f && _boat.CurrentSpeed > 0.16f)
            {
                Vector3 heading = _boat.HullDirection;
                if (Vector3.Dot(delta, heading) < 0f) heading = -heading;
                _wake[_nextWake] = new Wake
                {
                    Position = transform.position - heading * 1.45f,
                    Across = Vector3.Cross(Vector3.up, heading),
                    Born = Time.time,
                    Strength = Mathf.Clamp01(_boat.CurrentSpeed / 1.2f)
                };
                _nextWake = (_nextWake + 1) % _wake.Length;
                _travel = 0f;
            }

            var render = new RenderParams(_foam) { matProps = _properties };
            foreach (var sample in _wake)
            {
                float age = (Time.time - sample.Born) / WakeLifetime;
                if (sample.Strength <= 0f || age >= 1f) continue;
                Vector3 pos = sample.Position;
                pos.y = ocean.GetWaterHeight(pos, out var normal, out _) + 0.035f;
                Vector3 across = Vector3.ProjectOnPlane(sample.Across, normal).normalized;
                Quaternion rotation = Quaternion.LookRotation(normal, Vector3.Cross(normal, across));
                Vector3 size = new Vector3(1.2f + age * 2.4f, 0.9f + age * 0.35f, 1f);
                _properties.SetFloat("_Foam", sample.Strength * (1f - age));
                Graphics.RenderMesh(render, _waterQuad, 0, Matrix4x4.TRS(pos, rotation, size));
            }
        }
    }
}
