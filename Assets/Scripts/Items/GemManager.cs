using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace ProfileTest
{
    /// <summary>필드의 경험치 보석 하나 (풀링). 동작은 GemManager 가 일괄 처리한다.</summary>
    public class XpGem : MonoBehaviour
    {
        public MeshRenderer Renderer;
        public int Value;
        public int Tier;
        public Vector3 From, Rest;
        public float Born, Phase, Speed;
        public bool Attracted, Settled;
    }

    /// <summary>
    /// 경험치 보석 (뱀파이어 서바이버식).
    ///   몬스터를 잡으면 경험치(EnemyDef.Xp × 스테이지 배율 1 / 1.5 / 2) 보석이 튀어나온다.
    ///   값에 따라 색이 다르다: 파랑(1~4) / 초록(5~24) / 빨강(25+). 보스는 빨간 보석 25개를 흩뿌린다.
    ///   플레이어가 자석 반경(4m)에 들어오면 빨려 들어와 경험치가 된다. 보스를 잡으면 맵 전체 보석을 빨아들인다.
    /// 최적화: Pool(F2) + 매니저 일괄 Update + 거리 제곱 비교(물리/트리거 없음) + 멀리 있는 보석은 회전 생략 +
    ///         동시 700개 상한(넘치면 기존 보석에 값을 합침) + 조명 없이 발광 머티리얼 + 공유 머티리얼 3종.
    /// </summary>
    public class GemManager : MonoBehaviour
    {
        public static GemManager I { get; private set; }

        static readonly ProfilerMarker UpdateMarker = new ProfilerMarker("PT.Gems.Update");

        public const int MaxGems = 700;
        public const float MagnetRadius = 4f;
        /// <summary>편의성: 튀어나온 뒤 거리와 상관없이 모든 보석이 자석처럼 플레이어에게 날아온다</summary>
        public const bool AutoCollect = true;
        const float CollectRadius = 0.8f;
        const float PopTime = 0.35f;
        const float AnimateDistance = 30f;   // 이보다 멀면 회전/흔들림 생략

        static readonly int[] TierMin = { 0, 5, 25 };
        static readonly float[] TierScale = { 0.26f, 0.34f, 0.46f };
        static readonly Color[] TierColor =
        {
            new Color(0.25f, 0.6f, 1f),
            new Color(0.3f, 1f, 0.45f),
            new Color(1f, 0.22f, 0.3f),
        };

        Pool pool;
        readonly Material[] tierMats = new Material[3];
        readonly List<XpGem> active = new List<XpGem>(512);
        bool subscribed, vacuum;
        int mergeCursor, chain;
        float lastPickupSound;

        public int ActiveCount => active.Count;

        void Awake()
        {
            I = this;
            var mesh = BuildMesh();
            for (int i = 0; i < 3; i++)
            {
                var m = new Material(Mats.Lit) { name = "M_XpGem_" + i };
                Mats.SetColor(m, TierColor[i]);
                Mats.SetEmission(m, TierColor[i] * 2.2f);   // Bloom 으로 빛나 보이게 (Light 없음)
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.9f);
                tierMats[i] = m;
            }
            var templates = new GameObject("Gem Template").transform;
            templates.SetParent(transform, false);
            var go = new GameObject("XpGem");
            go.SetActive(false);
            go.layer = Layers.IgnoreRaycast;
            go.transform.SetParent(templates, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = tierMats[0];
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            var gem = go.AddComponent<XpGem>();
            gem.Renderer = r;
            pool = new Pool("XpGem", go, transform, 64);
        }

        void Start() => TrySubscribe();

        void TrySubscribe()
        {
            if (subscribed || EnemyManager.I == null) return;
            EnemyManager.I.Killed += OnEnemyKilled;
            subscribed = true;
        }

        void OnDestroy()
        {
            if (subscribed && EnemyManager.I != null) EnemyManager.I.Killed -= OnEnemyKilled;
            if (I == this) I = null;
        }

        /// <summary>위아래로 뾰족한 팔면체 보석 메시</summary>
        static Mesh BuildMesh()
        {
            var top = new Vector3(0f, 0.75f, 0f);
            var bottom = new Vector3(0f, -0.75f, 0f);
            var ring = new Vector3[6];
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                ring[i] = new Vector3(Mathf.Cos(a) * 0.5f, 0.12f, Mathf.Sin(a) * 0.5f);
            }
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i < 6; i++)
            {
                Vector3 a = ring[i], b = ring[(i + 1) % 6];
                int v = verts.Count;
                verts.Add(top); verts.Add(b); verts.Add(a);           // 윗면 (평면 셰이딩용으로 정점 분리)
                tris.Add(v); tris.Add(v + 1); tris.Add(v + 2);
                v = verts.Count;
                verts.Add(bottom); verts.Add(a); verts.Add(b);        // 아랫면
                tris.Add(v); tris.Add(v + 1); tris.Add(v + 2);
            }
            var mesh = new Mesh { name = "XpGem" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------------------------ drop

        static int TierOf(int value) => value >= TierMin[2] ? 2 : value >= TierMin[1] ? 1 : 0;

        void OnEnemyKilled(Enemy e)
        {
            if (e == null || e.Def == null || e.Def.Xp <= 0) return;
            var gm = GameManager.I;
            if (gm != null && gm.Benchmark) return;   // 벤치마크 조건을 일정하게
            int stage = gm != null ? gm.Stage.Number : 1;
            int value = Mathf.Max(1, Mathf.RoundToInt(e.Def.Xp * (1f + 0.5f * (stage - 1))));
            Vector3 p = e.transform.position;
            if (e.Def.IsBoss)
            {
                // 보스: 빨간 보석 25개를 사방으로 흩뿌림
                const int n = 25;
                int each = Mathf.Max(1, value / n);
                for (int i = 0; i < n; i++)
                {
                    float a = i * 137.5f * Mathf.Deg2Rad;
                    float r = 1.5f + (i % 5) * 0.9f;
                    Spawn(p + Vector3.up, p + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), Mathf.Max(each, TierMin[2]));
                }
                return;
            }
            Vector2 d = Random.insideUnitCircle * 0.8f;
            Spawn(p + Vector3.up * 0.8f, p + new Vector3(d.x, 0f, d.y), value);
        }

        public void Spawn(Vector3 from, Vector3 rest, int value)
        {
            // 상한: 새로 만들지 않고 기존 보석(돌아가며)에 값을 합친다 → 보석 수가 무한정 늘지 않음
            if (active.Count >= MaxGems)
            {
                mergeCursor = (mergeCursor + 1) % active.Count;
                var g = active[mergeCursor];
                g.Value += value;
                SetTier(g, TierOf(g.Value));
                return;
            }
            rest.y = Hazards.Ground(rest).y + 0.45f;
            var go = pool.Spawn(from, Quaternion.identity);
            var gem = go.GetComponent<XpGem>();
            gem.Value = value;
            gem.From = from;
            gem.Rest = rest;
            gem.Born = Time.time;
            gem.Phase = Random.value * 6.28f;
            gem.Speed = 0f;
            gem.Attracted = vacuum;
            gem.Settled = false;
            gem.Tier = -1;
            SetTier(gem, TierOf(value));
            active.Add(gem);
        }

        void SetTier(XpGem g, int tier)
        {
            if (g.Tier == tier) return;
            g.Tier = tier;
            g.Renderer.sharedMaterial = tierMats[tier];
            g.transform.localScale = Vector3.one * TierScale[tier];
        }

        /// <summary>보스 처치 후: 맵의 모든 보석이 플레이어에게 빨려 온다</summary>
        public void VacuumAll()
        {
            vacuum = true;
            for (int i = 0; i < active.Count; i++) active[i].Attracted = true;
        }

        /// <summary>스테이지 이동 직전: 남은 보석의 경험치를 모두 지급하고 정리</summary>
        public void CollectAll()
        {
            int total = 0;
            for (int i = active.Count - 1; i >= 0; i--) { total += active[i].Value; Release(i); }
            vacuum = false;
            if (total > 0) PlayerLevel.I?.AddXp(total);
        }

        public void DespawnAll()
        {
            for (int i = active.Count - 1; i >= 0; i--) Release(i);
            vacuum = false;
        }

        void Release(int index)
        {
            var g = active[index];
            active[index] = active[active.Count - 1];
            active.RemoveAt(active.Count - 1);
            pool.Despawn(g.gameObject);
        }

        // ------------------------------------------------------------------ update

        void Update()
        {
            if (active.Count == 0) return;
            using (UpdateMarker.Auto())
            {
                var player = PlayerController.I;
                if (player == null) return;
                float dt = Time.deltaTime;
                if (dt <= 0f) return;   // 레벨업 선택 중(일시정지)
                float now = Time.time;
                Vector3 target = player.transform.position + Vector3.up * 0.9f;
                bool canTake = !player.Health.Dead;
                float magnetSq = MagnetRadius * MagnetRadius, collectSq = CollectRadius * CollectRadius, animSq = AnimateDistance * AnimateDistance;
                int gained = 0;

                for (int i = active.Count - 1; i >= 0; i--)
                {
                    var g = active[i];
                    var t = g.transform;
                    float age = now - g.Born;

                    // 튀어나오는 포물선
                    if (age < PopTime && !g.Attracted)
                    {
                        float k = age / PopTime;
                        Vector3 p = Vector3.Lerp(g.From, g.Rest, k);
                        p.y += Mathf.Sin(k * Mathf.PI) * 1.2f;
                        t.position = p;
                        continue;
                    }

                    Vector3 pos = g.Attracted ? t.position : g.Rest;
                    Vector3 to = target - pos;
                    float dSq = to.sqrMagnitude;

                    if (!g.Attracted && canTake && (AutoCollect || dSq <= magnetSq)) g.Attracted = true;

                    if (g.Attracted)
                    {
                        // 가속하며 빨려 들어옴 (처음엔 살짝 튕겨 나갔다가)
                        g.Speed = Mathf.Min(g.Speed + 45f * dt, vacuum ? 60f : 40f);
                        float d = Mathf.Sqrt(dSq);
                        if (canTake && (d <= CollectRadius || g.Speed * dt >= d))
                        {
                            gained += g.Value;
                            Release(i);
                            continue;
                        }
                        Vector3 dir = to / Mathf.Max(0.001f, d);
                        float back = g.Speed < 4f ? -3f * (1f - g.Speed / 4f) : 0f;
                        t.position = pos + dir * ((g.Speed + back) * dt);
                        continue;
                    }

                    // 대기: 가까운 보석만 회전/흔들림 (멀리 있는 수백 개는 Transform 갱신 생략)
                    if (!g.Settled) { g.Settled = true; t.position = g.Rest; }
                    if (dSq > animSq) continue;
                    float y = Mathf.Sin(now * 3f + g.Phase) * 0.08f;
                    t.SetPositionAndRotation(g.Rest + new Vector3(0f, y, 0f), Quaternion.Euler(0f, (now * 120f + g.Phase * 57f) % 360f, 0f));
                }

                if (gained > 0)
                {
                    PlayerLevel.I?.AddXp(gained);
                    // 연속으로 주우면 음이 점점 올라감
                    if (now - lastPickupSound > 0.6f) chain = 0;
                    if (now - lastPickupSound > 0.045f)
                    {
                        lastPickupSound = now;
                        chain = Mathf.Min(chain + 1, 20);
                        AudioManager.I?.Play("SFX_Gem", target, 0.35f, 1f + chain * 0.03f, false);
                    }
                }
            }
        }
    }
}
