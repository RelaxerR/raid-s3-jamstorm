using System.Collections.Generic;
using UnityEngine;

namespace SecondCatch.Boat
{
    public enum BoatObstacleType { Reef, Rock, Debris }

    /// <summary>Наносит контактный урон с отдельной задержкой для каждой лодки.</summary>
    [DisallowMultipleComponent]
    public sealed class BoatDamageSource : MonoBehaviour
    {
        [SerializeField] private BoatObstacleType _type;
        [SerializeField, Min(0f)] private float _reefDamage = 15f;
        [SerializeField, Min(0f)] private float _rockDamage = 25f;
        [SerializeField, Min(0f)] private float _debrisDamage = 5f;
        [SerializeField, Min(0.01f)] private float _cooldown = 1f;
        private readonly Dictionary<BoatHealth, float> _nextDamageTimes = new Dictionary<BoatHealth, float>();
        public float Damage => Mathf.Max(0f, _type == BoatObstacleType.Reef ? _reefDamage
            : _type == BoatObstacleType.Rock ? _rockDamage : _debrisDamage);

        private Collider _obstacle;

        private void Awake()
        {
            _obstacle = GetComponent<Collider>();
            // Keep the damage trigger for sustained contact while the hull sweep uses the visible solid.
            if (_obstacle != null && _obstacle.isTrigger && gameObject.layer == LayerMask.NameToLayer("VoyageCoast")
                && TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh != null)
                gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
        }
        private void OnTriggerEnter(Collider other) => TryDamage(other);
        private void OnTriggerStay(Collider other) => TryDamage(other);
        private void OnCollisionEnter(Collision collision) => DamageOnContact(collision);
        private void OnCollisionStay(Collision collision) => DamageOnContact(collision);

        internal void HitHull(Collider hull, Vector3 contact) => ApplyDamage(hull, contact);

        private void DamageOnContact(Collision collision) => ApplyDamage(collision.collider,
            collision.contactCount > 0 ? collision.GetContact(0).point : (Vector3?)null);

        private void TryDamage(Collider other) => ApplyDamage(other, null);

        private void ApplyDamage(Collider other, Vector3? contact)
        {
            BoatHealth health = other.GetComponentInParent<BoatHealth>();
            if (health == null || health.IsDestroyed || health.IsRespawning || !health.isActiveAndEnabled) return;
            if (_nextDamageTimes.TryGetValue(health, out float nextTime) && Time.time < nextTime) return;
            _nextDamageTimes[health] = Time.time + Mathf.Max(0.01f, _cooldown);
            if (health.UsesVoyageState)
            {
                Vector3 source = contact ?? (_obstacle != null ? _obstacle.ClosestPoint(other.bounds.center) : transform.position);
                health.TakeDamage(Damage, source, _type);
            }
            else
            {
                health.TakeDamage(Damage, null, _type);
            }
        }
        private void OnDisable() => _nextDamageTimes.Clear();
    }
}
