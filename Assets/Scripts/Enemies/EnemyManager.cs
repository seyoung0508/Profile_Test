using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.AI;

namespace ProfileTest
{
    /// <summary>
    /// 적 생성/반환, 콜라이더→적 캐시, 일괄 Tick(최적화 후).
    /// </summary>
    public class EnemyManager : MonoBehaviour
    {
        public static EnemyManager I { get; private set; }

        static readonly ProfilerMarker TickMarker = new ProfilerMarker("PT.EnemyManager.Tick");

        readonly List<Enemy> active = new List<Enemy>(256);
        readonly Dictionary<Collider, Enemy> colliderMap = new Dictionary<Collider, Enemy>(512);
        readonly Dictionary<EnemyDef, Pool> pools = new Dictionary<EnemyDef, Pool>();
        readonly Dictionary<Enemy, List<Collider>> ownedColliders = new Dictionary<Enemy, List<Collider>>();
        Transform templateRoot;
        int repathCursor;
        const float RepathInterval = 0.25f;

        public int AliveCount { get; private set; }
        public int ActiveCount => active.Count;
        public IReadOnlyList<Enemy> Active => active;

        public event System.Action<Enemy> Killed;

        void Awake()
        {
            I = this;
            templateRoot = new GameObject("Enemy Templates").transform;
            templateRoot.SetParent(transform, false);
            foreach (var def in EnemyDefs.All)
            {
                var template = Enemy.BuildTemplate(def, templateRoot);
                pools[def] = new Pool("Enemy_" + def.Name, template, transform, 0);
            }
            Opt.Changed += OnOptChanged;
            NavMesh.pathfindingIterationsPerFrame = 1000; // 대규모 무리의 경로 요청이 밀리지 않게 (기본 100)
        }

        void OnDestroy()
        {
            Opt.Changed -= OnOptChanged;
            if (I == this) I = null;
        }

        void OnOptChanged()
        {
            for (int i = 0; i < active.Count; i++)
                if (active[i] != null && active[i].Alive) active[i].ApplyOptimizationState();
        }

        // ------------------------------------------------------------------ colliders

        public void Register(Collider c, Enemy e)
        {
            if (c == null) return;
            colliderMap[c] = e;
            if (!ownedColliders.TryGetValue(e, out var list)) ownedColliders[e] = list = new List<Collider>(4);
            if (!list.Contains(c)) list.Add(c);
        }

        public void UnregisterAll(Enemy e)
        {
            if (!ownedColliders.TryGetValue(e, out var list)) return;
            foreach (var c in list) if (c != null) colliderMap.Remove(c);
            ownedColliders.Remove(e);
        }

        /// <summary>콜라이더가 속한 적 찾기 (최적화 전: GetComponentInParent 매번 호출)</summary>
        public Enemy Resolve(Collider c)
        {
            if (c == null) return null;
#if PT_UNOPTIMIZED
            if (!Opt.CachedLookups) return c.GetComponentInParent<Enemy>();
#endif
            return colliderMap.TryGetValue(c, out var e) ? e : null;
        }

        // ------------------------------------------------------------------ spawn

        public Enemy Spawn(EnemyDef def, Vector3 position, float hpMultiplier, float damageMultiplier = 1f, int armorBonus = 0)
        {
            if (!NavMesh.SamplePosition(position, out var hit, 6f, NavMesh.AllAreas)) return null;
            if (hit.position.y > 0.6f) return null; // 지붕/상자 위 NavMesh 섬에는 소환하지 않음
            var go = pools[def].Spawn(hit.position, Quaternion.identity);
            var e = go.GetComponent<Enemy>();
            if (!e.Initialized) e.Init(def, this);
            e.Spawn(hit.position, hpMultiplier, damageMultiplier, armorBonus);
            active.Add(e);
            AliveCount++;
            return e;
        }

        public void OnEnemyKilled(Enemy e, bool notify = true)
        {
            AliveCount = Mathf.Max(0, AliveCount - 1);
            if (!notify) return;
            if (WeaponSystem.I != null) WeaponSystem.I.RegisterKill();
            Killed?.Invoke(e);
        }

        /// <summary>살아 있는 몬스터 전부 쓰러뜨리기 (이벤트 없음, 스테이지 클리어 연출)</summary>
        public void DismissAll()
        {
            for (int i = active.Count - 1; i >= 0; i--)
                if (active[i] != null && active[i].Alive) active[i].Dismiss();
        }

        public void Despawn(Enemy e)
        {
            int idx = active.IndexOf(e);
            if (idx >= 0)
            {
                // 순서가 중요하지 않으므로 마지막 원소와 교체 후 제거 (O(1))
                active[idx] = active[active.Count - 1];
                active.RemoveAt(active.Count - 1);
            }
            if (e.Alive) AliveCount = Mathf.Max(0, AliveCount - 1);
            e.ResetForPool();
            pools[e.Def].Despawn(e.gameObject);
        }

        public void DespawnAll()
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var e = active[i];
                if (e != null) { e.ResetForPool(); pools[e.Def].Despawn(e.gameObject); }
            }
            active.Clear();
            AliveCount = 0;
        }

        // ------------------------------------------------------------------ tick

        void Update()
        {
            if (!Opt.CentralUpdate) return; // 최적화 전에는 각 Enemy.Update 에서 처리
            var player = PlayerController.I;
            if (player == null) return;

            using (TickMarker.Auto())
            {
                Vector3 playerPos = player.transform.position;
                var health = player.Health;
                int n = active.Count;
                if (n == 0) return;

                // 경로 재계산은 각 적이 약 0.25초에 한 번씩 오도록 프레임마다 나눠서 (후반 700마리 대응)
                int repathBudget = Mathf.Clamp(Mathf.CeilToInt(n * Time.deltaTime / RepathInterval), 1, n);
                int start = repathCursor % n;
                for (int i = 0; i < n; i++)
                {
                    int rel = (i - start + n) % n;
                    bool repath = rel < repathBudget;
                    active[i].Tick(playerPos, health, repath);
                }
                repathCursor = (start + repathBudget) % Mathf.Max(1, n);
            }
        }
    }
}
