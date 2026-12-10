using System;
using SecondCatch.Application;
using SecondCatch.Solo;
using UnityEngine;

namespace SecondCatch.Boat
{
    /// <summary>Places assigned crew at authored points on the active hull.</summary>
    [DisallowMultipleComponent]
    public sealed class CrewOnDeck : MonoBehaviour
    {
        [Serializable]
        private sealed class CrewPost
        {
            public string Station;
            public Vector3 Position;
            public float Yaw;
            [NonSerialized] public GameObject Visual;
        }

        [SerializeField] private HomeShallowsController _voyage;
        [SerializeField] private GameObject _model;
        [SerializeField] private RuntimeAnimatorController _animatorController;
        [SerializeField] private Material _material;
        [SerializeField, Min(0.01f)] private float _scale = 0.42f;
        [SerializeField] private CrewPost[] _posts;

        private long _revision = -1;

        private void LateUpdate()
        {
            SoloGameSession session = _voyage != null ? _voyage.Session : null;
            if (session == null || _model == null || _posts == null || session.Revision == _revision) return;
            _revision = session.Revision;

            foreach (CrewPost post in _posts)
            {
                string member = session.AtSea ? session.CrewAt(post.Station) : null;
                if (member != null && post.Visual == null)
                {
                    post.Visual = Instantiate(_model, transform);
                    post.Visual.transform.SetLocalPositionAndRotation(post.Position, Quaternion.Euler(0f, post.Yaw, 0f));
                    post.Visual.transform.localScale *= _scale;
                    var animator = post.Visual.GetComponentInChildren<Animator>();
                    if (animator != null && animator.isHuman)
                    {
                        animator.runtimeAnimatorController = _animatorController;
                        animator.applyRootMotion = false;
                    }

                    foreach (var renderer in post.Visual.GetComponentsInChildren<SkinnedMeshRenderer>())
                    {
                        var materials = renderer.sharedMaterials;
                        for (int i = 0; i < materials.Length; i++) materials[i] = _material;
                        renderer.sharedMaterials = materials;
                    }
                }

                if (post.Visual == null) continue;
                if (member != null) post.Visual.name = member;
                post.Visual.SetActive(member != null);
            }
        }
    }
}
