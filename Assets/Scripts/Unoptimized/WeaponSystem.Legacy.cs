#if PT_UNOPTIMIZED
// 최적화 전(Before) 코드 - PT_UNOPTIMIZED 일 때만 컴파일
using System.Linq;
using UnityEngine;

namespace ProfileTest
{
    public partial class WeaponSystem
    {
        /// <summary>
        /// [Before] RaycastAll(매번 배열 할당) + 모든 레이어 + LINQ OrderBy/ToArray(할당) + GetComponentInParent
        /// </summary>
        void LegacyShootRay(Vector3 origin, Vector3 dir, WeaponDef def)
        {
            RaycastHit[] hits = Physics.RaycastAll(origin, dir, def.Range);
            hits = hits.OrderBy(h => h.distance).ToArray();
            Vector3 end = origin + dir * def.Range;
            int pierced = 0;
            Enemy lastEnemy = null;
            foreach (var h in hits)
            {
                if (ProcessHit(h, dir, def, ref lastEnemy, ref pierced, ref end)) break;
            }
            var fx = FindFirstObjectByType<FxManager>();
            if (fx != null && muzzle != null) fx.Tracer(muzzle.position, end, def.TracerColor);
        }
    }

    public partial class Grenade
    {
        /// <summary>[Before] OverlapSphere(배열 할당) + List.Contains(O(n)) + LINQ</summary>
        void LegacyExplode(Vector3 center)
        {
            Collider[] cols = Physics.OverlapSphere(center, Radius);
            var hitEnemies = new System.Collections.Generic.List<Enemy>();
            foreach (var col in cols)
            {
                var enemy = col.GetComponentInParent<Enemy>();
                if (enemy != null && enemy.Alive && !hitEnemies.Contains(enemy)) hitEnemies.Add(enemy);
            }
            foreach (var enemy in hitEnemies.Where(e => e != null).ToList()) ApplyDamage(enemy, center);
            foreach (var body in cols.Select(c => c.attachedRigidbody).Where(b => b != null && !b.isKinematic).Distinct())
                body.AddExplosionForce(900f, center, Radius, 1.5f);
        }
    }

    public partial class AudioManager
    {
        /// <summary>[Before] 매번 Resources.Load + 새 GameObject/AudioSource 생성 후 Destroy</summary>
        void LegacyPlay(string name, Vector3 position, float volume, float pitch, bool spatial)
        {
            var clip = Opt.CachedLookups ? Clip(name) : Resources.Load<AudioClip>("Audio/" + name);
            if (clip == null) return;
            var go = new GameObject("OneShot_" + name);
            go.transform.position = position;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.spatialBlend = spatial ? 1f : 0f;
            src.volume = volume;
            src.pitch = pitch;
            src.Play();
            Destroy(go, clip.length / Mathf.Max(0.1f, pitch) + 0.1f);
        }
    }

    public partial class MapProps
    {
        /// <summary>[Before] 소품마다 머티리얼 인스턴스(색 변형) -> SRP Batcher/Static Batching 효과 없음</summary>
        void LegacyUniqueMaterials()
        {
            var rng = new System.Random(7);
            foreach (var r in props)
            {
                if (r == null) continue;
                var m = r.material; // 인스턴스 생성
                var c = Mats.GetColor(m);
                float k = 0.85f + (float)rng.NextDouble() * 0.3f;
                Mats.SetColor(m, new Color(c.r * k, c.g * k, c.b * k, c.a));
            }
        }
    }
}
#endif
