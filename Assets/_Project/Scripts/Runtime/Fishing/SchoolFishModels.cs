using UnityEngine;

namespace SecondCatch.Fishing
{
    public sealed class SchoolFishModels : ScriptableObject
    {
        [SerializeField] private GameObject[] _models;

        [SerializeField] private Material _rippleMaterial;
        [SerializeField] private Mesh _surfaceQuad;

        internal void DrawRipples(Vector3 point, Vector3 normal, Vector3 footprint, MaterialPropertyBlock properties)
        {
            if (_rippleMaterial == null || _surfaceQuad == null) return;
            var render = new RenderParams(_rippleMaterial) { matProps = properties };
            var plane = Matrix4x4.TRS(point, Quaternion.FromToRotation(Vector3.back, normal), footprint);
            Graphics.RenderMesh(render, _surfaceQuad, 0, plane);
        }

        internal void AttachSwimmer(Transform marker, int index)
        {
            if (!marker.TryGetComponent(out MeshFilter mesh) || !marker.TryGetComponent(out MeshRenderer previous))
                return;

            foreach (GameObject model in _models)
            {
                var source = model.GetComponentInChildren<SkinnedMeshRenderer>();
                if (source.sharedMesh != mesh.sharedMesh) continue;

                var swimmer = Instantiate(model, marker, false);
                // The delivered swimming rigs use centimetres, including their bone translations.
                swimmer.transform.localScale *= 0.01f;
                var skin = swimmer.GetComponentInChildren<SkinnedMeshRenderer>();
                skin.sharedMaterial = previous.sharedMaterial;
                var swim = swimmer.GetComponent<Animation>();
                swim.Play();
                swim[swim.clip.name].normalizedTime = (index * 0.19f) % 1f;
                swim.Sample();
                swimmer.transform.localPosition += mesh.sharedMesh.bounds.center - marker.InverseTransformPoint(skin.bounds.center);
                previous.enabled = false;
                return;
            }
        }
    }
}
