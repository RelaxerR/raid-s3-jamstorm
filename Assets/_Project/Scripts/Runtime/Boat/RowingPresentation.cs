using UnityEngine;

namespace SecondCatch.Boat
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoatController))]
    public sealed class RowingPresentation : MonoBehaviour
    {
        [SerializeField] private Material _wood;
        [SerializeField] private Mesh _shaftMesh;
        [SerializeField] private Mesh _bladeMesh;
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

        private readonly Transform[] _locks = new Transform[2];
        private readonly Wake[] _wake = new Wake[20];
        private MaterialPropertyBlock _properties;
        private BoatController _boat;
        private Vector3 _previous;
        private int _nextWake;
        private float _travel;
        private float _stroke;
        private float _weight;

        private void Awake()
        {
            _boat = GetComponent<BoatController>();
            _properties = new MaterialPropertyBlock();
            for (int i = 0; i < _locks.Length; i++)
            {
                int side = i == 0 ? -1 : 1;
                var pivot = new GameObject(side < 0 ? "PortOar" : "StarboardOar").transform;
                pivot.SetParent(transform, false);
                pivot.localPosition = new Vector3(side * 0.44f, -0.27f, -0.85f);
                _locks[i] = pivot;
                AddPart(pivot, "Shaft", _shaftMesh, side * 0.48f, new Vector3(1.65f, 0.055f, 0.055f));
                AddPart(pivot, "Blade", _bladeMesh, side * 1.38f, new Vector3(0.63f, 0.08f, 0.22f));
            }
            _previous = transform.position;
        }

        private void AddPart(Transform pivot, string partName, Mesh mesh, float x, Vector3 size)
        {
            var part = new GameObject(partName);
            part.transform.SetParent(pivot, false);
            part.transform.localPosition = Vector3.right * x;
            part.transform.localScale = size;
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = _wood;
        }

        private void LateUpdate()
        {
            float input = _boat.enabled && _boat.IsRowing ? _boat.RowingInput : 0f;
            _weight = Mathf.MoveTowards(_weight, Mathf.Abs(input), Time.deltaTime * 3f);
            _stroke += Time.deltaTime * input * 4.8f;
            for (int i = 0; i < _locks.Length; i++)
            {
                int side = i == 0 ? -1 : 1;
                float sweep = Mathf.Lerp(76f, 35f * Mathf.Sin(_stroke), _weight);
                float dip = Mathf.Lerp(2f, -12f - 16f * Mathf.Cos(_stroke), _weight);
                _locks[i].localRotation = Quaternion.Euler(0f, side * sweep, 0f)
                    * Quaternion.Euler(0f, 0f, side * dip);
            }
            UpdateWake();
        }

        private void UpdateWake()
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
