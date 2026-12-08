using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace ProfileTest
{
    public partial class Grenade : MonoBehaviour
    {
        public const float Fuse = 2.2f;
        public const float Radius = 7f;
        public const int Damage = 180;

        static readonly ProfilerMarker ExplodeMarker = new ProfilerMarker("PT.Grenade.Explode");
        static readonly Collider[] overlapBuffer = new Collider[256];
        static readonly HashSet<Enemy> damaged = new HashSet<Enemy>();
        static readonly HashSet<Rigidbody> pushed = new HashSet<Rigidbody>();

        Rigidbody rb;
        float explodeAt = -1f;

        void Awake() => rb = GetComponent<Rigidbody>();

        public void Launch(Vector3 velocity, bool optimizedPhysics)
        {
            if (rb == null) rb = GetComponent<Rigidbody>();
            gameObject.layer = optimizedPhysics ? Layers.Projectile : Layers.Default;
            rb.collisionDetectionMode = optimizedPhysics ? CollisionDetectionMode.ContinuousSpeculative : CollisionDetectionMode.ContinuousDynamic;
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = velocity;
#else
            rb.velocity = velocity;
#endif
            rb.angularVelocity = Random.insideUnitSphere * 10f;
            explodeAt = Time.time + Fuse;
        }

        void Update()
        {
            if (explodeAt > 0f && Time.time >= explodeAt) Explode();
        }

        void Explode()
        {
            explodeAt = -1f;
            Vector3 center = transform.position;
            using (ExplodeMarker.Auto())
            {
                FxManager.I?.Explosion(center);
                AudioManager.I?.Play("SFX_Explosion", center, 1f, Random.Range(0.9f, 1.05f));
                var player = PlayerController.I;
                if (player != null)
                {
                    float d = Vector3.Distance(player.transform.position, center);
                    player.Shake(Mathf.Clamp01(1f - d / 25f) * 0.6f, 0.4f);
                }

#if PT_UNOPTIMIZED
                if (!Opt.NonAllocQueries) LegacyExplode(center);
                else
#endif
                {
                    int n = Physics.OverlapSphereNonAlloc(center, Radius, overlapBuffer, ~0, QueryTriggerInteraction.Ignore);
                    damaged.Clear();
                    pushed.Clear();
                    for (int i = 0; i < n; i++)
                    {
                        var col = overlapBuffer[i];
                        var enemy = EnemyManager.I != null ? EnemyManager.I.Resolve(col) : null;
                        if (enemy != null)
                        {
                            if (enemy.Alive && damaged.Add(enemy)) ApplyDamage(enemy, center);
                            continue;
                        }
                        var body = col.attachedRigidbody;
                        if (body != null && !body.isKinematic && body != rb && pushed.Add(body))
                            body.AddExplosionForce(900f, center, Radius, 1.5f);
                    }
                }
            }
            var po = GetComponent<PooledObject>();
            if (po != null) po.Despawn(); else Destroy(gameObject);
        }

        static void ApplyDamage(Enemy enemy, Vector3 center)
        {
            float dist = Vector3.Distance(enemy.transform.position, center);
            float k = Mathf.Clamp01(1f - dist / Radius);
            int dmg = Mathf.RoundToInt(Damage * (0.35f + 0.65f * k) * ComboSystem.Damage * PlayerStatus.DamageFactor);
            bool killed = enemy.TakeDamage(dmg, enemy.transform.position + Vector3.up, (enemy.transform.position - center).normalized);
            Hud.I?.HitMarker(killed, false);
        }
    }
}
