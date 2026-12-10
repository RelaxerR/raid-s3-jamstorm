using System.Collections.Generic;
using UnityEngine;

namespace SecondCatch.Boat
{
    public enum BoatObstacleType { Reef, Rock, Debris }

    /// <summary>Определяет урон от удара корпуса о риф и контактный урон остальных препятствий.</summary>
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

        [SerializeField, Min(0f)] private float _minimumReefImpactSpeed = 1.2f;
        internal bool IsReef => _type == BoatObstacleType.Reef;
        private Collider _obstacle;

        private void Awake()
        {
            _obstacle = GetComponent<Collider>();
            // Keep the damage trigger for sustained contact while the hull sweep uses the visible solid.
            if (_obstacle != null && _obstacle.isTrigger && gameObject.layer == LayerMask.NameToLayer("VoyageCoast")
                && TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh != null)
                gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
        }
        private void OnTriggerEnter(Collider other)
        {
            var boat = other.GetComponentInParent<BoatController>();
            if (IsReef && boat != null && boat.SweepsLayer(gameObject.layer))
            {
                // A query hull can raise a trigger event against a solid mesh. Its sweep is
                // authoritative there (ClosestPoint is unsupported on a non-convex MeshCollider).
                if (!_obstacle.isTrigger || !boat.IsCoastHull(other)) return;
                Vector3 center = other.bounds.center;
                Vector3 point = _obstacle.ClosestPoint(center);
                Vector3 inward = Vector3.ProjectOnPlane(point - center, Vector3.up);
                if (inward.sqrMagnitude < 0.000001f)
                    inward = Vector3.ProjectOnPlane(_obstacle.bounds.center - center, Vector3.up);
                HitHull(other, point, boat.ClosingSpeed(-inward), boat);
                return;
            }
            TryDamage(other);
        }
        private void OnTriggerStay(Collider other) => TryDamage(other);
        private void OnCollisionEnter(Collision collision) => DamageOnContact(collision);
        private void OnCollisionStay(Collision collision) => DamageOnContact(collision);

        internal void HitHull(Collider hull, Vector3? contact, float closingSpeed, BoatController boat)
        {
            if (IsReef && (closingSpeed + 0.0001f < _minimumReefImpactSpeed || !boat.BeginReefContact(this))) return;
            ApplyDamage(hull, contact, !IsReef);
        }

        private void DamageOnContact(Collision collision) => DamageFromPhysics(collision.collider,
            collision.contactCount > 0 ? collision.GetContact(0).point : (Vector3?)null);

        private void TryDamage(Collider other) => DamageFromPhysics(other, null);

        private void DamageFromPhysics(Collider other, Vector3? contact)
        {
            // У рифа учитываем вход основного корпуса в триггер либо удар его sweep о поверхность.
            if (IsReef && other.GetComponentInParent<BoatController>() is { } boat
                && boat.SweepsLayer(gameObject.layer)) return;
            ApplyDamage(other, contact, true);
        }

        private void ApplyDamage(Collider other, Vector3? contact, bool useCooldown)
        {
            BoatHealth health = other.GetComponentInParent<BoatHealth>();
            if (health == null || health.IsDestroyed || health.IsRespawning || !health.isActiveAndEnabled) return;
            if (useCooldown)
            {
                if (_nextDamageTimes.TryGetValue(health, out float nextTime) && Time.time < nextTime) return;
                _nextDamageTimes[health] = Time.time + Mathf.Max(0.01f, _cooldown);
            }
            if (health.UsesVoyageState)
            {
                Vector3 source = contact ?? (_obstacle is MeshCollider { convex: false }
                    ? other.bounds.ClosestPoint(_obstacle.bounds.center)
                    : _obstacle != null ? _obstacle.ClosestPoint(other.bounds.center) : transform.position);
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
