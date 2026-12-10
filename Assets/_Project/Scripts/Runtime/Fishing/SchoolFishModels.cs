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

        internal static void ConfigureRigBounds(SkinnedMeshRenderer skin, Transform model)
        {
            // The legacy FBX rig converts centimetres on Fish_Rig. Use the model pivot
            // so animated culling bounds stay in the same units as the imported mesh.
            skin.rootBone = model;
            Bounds bounds = skin.sharedMesh.bounds;
            bounds.Expand(new Vector3(0.06f, 0.06f, 0.3f));
            skin.localBounds = bounds;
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
                var skin = swimmer.GetComponentInChildren<SkinnedMeshRenderer>();
                skin.sharedMaterial = previous.sharedMaterial;
                ConfigureRigBounds(skin, swimmer.transform);
                var swim = swimmer.GetComponent<Animation>();
                swim.Play("Swim");
                swim["Swim"].normalizedTime = (index * 0.19f) % 1f;
                swim.Sample();
                previous.enabled = false;
                return;
            }
        }
    }
}
