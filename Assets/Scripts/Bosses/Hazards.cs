using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace ProfileTest
{
    /// <summary>
    /// 보스 패턴이 만드는 바닥 위험 요소와 투사체를 한곳에서 관리한다 (모두 풀링, 텍스처는 런타임 생성).
    ///  - 경고 표시(텔레그래프): 원형 / 직사각형. 빨강 = 공격 범위, 보라 = 독 웅덩이 생성 예정. 안쪽이 차오르면 발동
    ///  - 가시 (선인장 가시폭탄): 포물선으로 날아와 바닥에 꽂힘
    ///  - 해일 (사막에 물을): 보스에서 플레이어 쪽으로 밀려오는 물벽
    ///  - 거미줄 (거미줄에선 거미만 안전하지): 위에 있으면 이동속도 -50%
    ///  - 독 웅덩이: 위에 있으면 독 상태이상
    /// </summary>
    public class Hazards : MonoBehaviour
    {
        public static Hazards I { get; private set; }

        static readonly ProfilerMarker UpdateMarker = new ProfilerMarker("PT.Hazards.Update");

        public static readonly Color Red = new Color(1f, 0.12f, 0.06f, 1f);
        public static readonly Color Purple = new Color(0.72f, 0.22f, 1f, 1f);

        // ------------------------------------------------------------------ types

        public sealed class Telegraph
        {
            public GameObject Go;
            public Transform Outline, Fill;
            public Material OutlineMat, FillMat;
            public bool Circle, Active;
            public float Start, Duration, Size, Length;
            public Color Color;
        }

        sealed class Spike
        {
            public Transform T;
            public Vector3 From, To;
            public float Start, Flight, Radius, RemoveAt;
            public int Damage;
            public bool Landed, Active;
        }

        sealed class Wave
        {
            public GameObject Go;
            public Material Mat;
            public Vector3 Origin, Dir, Right;
            public float Start, Speed, Length, Width, Height;
            public int Damage;
            public bool Hit, Active;
        }

        sealed class Area
        {
            public GameObject Go;
            public Material Mat;
            public Vector3 Center;
            public float Radius, Born, Until, ActiveAt;
            public bool Poison, Active;
        }

        // ------------------------------------------------------------------ state

        Mesh quadCentered, quadAnchored, spikeMesh, waveMesh;
        Texture2D circleTex, rectTex, webTex, poolTex, waterTex;
        Material spikeMat;
        ParticleSystem burst, fountain;
        readonly List<Telegraph> telegraphs = new List<Telegraph>(32);
        readonly List<Spike> spikes = new List<Spike>(48);
        readonly List<Wave> waves = new List<Wave>(2);
        readonly List<Area> areas = new List<Area>(32);
        float fountainUntil, nextBubble;

        void Awake()
        {
            I = this;
            quadCentered = BuildQuad(false);
            quadAnchored = BuildQuad(true);
            spikeMesh = BuildSpikeMesh();
            waveMesh = BuildWaveMesh();
            circleTex = CircleTexture();
            rectTex = RectTexture();
            webTex = WebTexture();
            poolTex = PoolTexture();
            waterTex = WaterTexture();
            spikeMat = Mats.Get("M_Spike", new Color(0.92f, 0.88f, 0.68f));
            burst = NewParticles("FX_HazardBurst", 1200, false);
            fountain = NewParticles("FX_WaterFountain", 800, true);
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>지형 높이 (Environment 레이어만 검사)</summary>
        public static Vector3 Ground(Vector3 p)
        {
            if (Physics.Raycast(new Vector3(p.x, p.y + 30f, p.z), Vector3.down, out var hit, 80f, 1 << Layers.Environment, QueryTriggerInteraction.Ignore))
                return hit.point;
            return new Vector3(p.x, 0f, p.z);
        }

        static PlayerController Player => PlayerController.I;

        Material NewFxMaterial(string name, Texture tex, Color color)
        {
            var m = new Material(Mats.Fx) { name = name, mainTexture = tex, color = color };
            m.renderQueue = 3000;
            return m;
        }

        GameObject NewQuad(string name, Mesh mesh, Material mat, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.layer = Layers.IgnoreRaycast;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        ParticleSystem NewParticles(string name, int max, bool fountainShape)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.35f);
            main.gravityModifier = 1.2f;
            var em = ps.emission;
            em.rateOverTime = 0f;
            var shape = ps.shape;
            if (fountainShape)
            {
                main.loop = true;
                main.startSpeed = new ParticleSystem.MinMaxCurve(9f, 15f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.35f, 0.65f, 1f, 0.9f), new Color(0.85f, 0.95f, 1f, 0.9f));
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 28f;
                shape.radius = 0.6f;
                go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            }
            else
            {
                shape.enabled = false;
            }
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = NewFxMaterial(name + "_Mat", BeamTextures.Dot(), Color.white);
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        void Emit(Vector3 p, int count, Color a, Color b, float speedMin, float speedMax, float up = 2f)
        {
            var ep = new ParticleSystem.EmitParams { position = p, applyShapeToPosition = false };
            for (int i = 0; i < count; i++)
            {
                ep.velocity = Random.insideUnitSphere * Random.Range(speedMin, speedMax) + Vector3.up * up;
                ep.startColor = Color.Lerp(a, b, Random.value);
                burst.Emit(ep, 1);
            }
        }

        // ------------------------------------------------------------------ telegraphs

        Telegraph GetTelegraph(bool circle)
        {
            foreach (var t in telegraphs)
                if (!t.Active && t.Circle == circle) return t;
            var tg = new Telegraph { Circle = circle };
            tg.Go = new GameObject(circle ? "Telegraph_Circle" : "Telegraph_Rect");
            tg.Go.transform.SetParent(transform, false);
            var tex = circle ? circleTex : rectTex;
            var mesh = circle ? quadCentered : quadAnchored;
            tg.OutlineMat = NewFxMaterial("M_TelegraphOutline", tex, Red);
            tg.FillMat = NewFxMaterial("M_TelegraphFill", tex, Red);
            tg.FillMat.renderQueue = 3001;
            tg.Outline = NewQuad("Outline", mesh, tg.OutlineMat, tg.Go.transform).transform;
            tg.Fill = NewQuad("Fill", mesh, tg.FillMat, tg.Go.transform).transform;
            tg.Fill.localPosition = Vector3.up * 0.01f;
            telegraphs.Add(tg);
            return tg;
        }

        /// <summary>원형 경고 (중심에서 바깥으로 차오름)</summary>
        public Telegraph Circle(Vector3 center, float radius, float duration, Color color)
        {
            var t = GetTelegraph(true);
            Vector3 g = Ground(center);
            t.Go.transform.SetPositionAndRotation(g + Vector3.up * 0.06f, Quaternion.identity);
            t.Outline.localScale = new Vector3(radius * 2f, 1f, radius * 2f);
            t.Fill.localScale = Vector3.zero;
            Begin(t, duration, color, radius, 0f);
            return t;
        }

        /// <summary>직사각형 경고: origin 에서 dir 방향으로 length 만큼 (원점 쪽에서 앞으로 차오름)</summary>
        public Telegraph Rect(Vector3 origin, Vector3 dir, float length, float width, float duration, Color color)
        {
            var t = GetTelegraph(false);
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
            Vector3 g = Ground(origin);
            t.Go.transform.SetPositionAndRotation(g + Vector3.up * 0.07f, Quaternion.LookRotation(dir.normalized));
            t.Outline.localScale = new Vector3(width, 1f, length);
            t.Fill.localScale = new Vector3(width, 1f, 0f);
            Begin(t, duration, color, width, length);
            return t;
        }

        void Begin(Telegraph t, float duration, Color color, float size, float length)
        {
            t.Active = true;
            t.Start = Time.time;
            t.Duration = Mathf.Max(0.05f, duration);
            t.Color = color;
            t.Size = size;
            t.Length = length;
            t.Go.SetActive(true);
            UpdateTelegraph(t, Time.time);
        }

        public void Release(Telegraph t)
        {
            if (t == null) return;
            t.Active = false;
            t.Go.SetActive(false);
        }

        void UpdateTelegraph(Telegraph t, float now)
        {
            float k = Mathf.Clamp01((now - t.Start) / t.Duration);
            float pulse = 0.5f + 0.5f * Mathf.Sin(now * (8f + 18f * k));
            var c = t.Color;
            c.a = 0.55f + 0.25f * pulse;
            t.OutlineMat.color = c;
            c.a = 0.35f + 0.25f * k;
            t.FillMat.color = c;
            if (t.Circle) t.Fill.localScale = new Vector3(t.Size * 2f * k, 1f, t.Size * 2f * k);
            else t.Fill.localScale = new Vector3(t.Size, 1f, t.Length * k);
            if (now >= t.Start + t.Duration + 0.12f) Release(t);
        }

        /// <summary>플레이어가 직사각형 범위 안에 있는지 (수평)</summary>
        public static bool InRect(Vector3 p, Vector3 origin, Vector3 dir, float length, float width, float margin = 0.35f)
        {
            dir.y = 0f; dir.Normalize();
            Vector3 rel = p - origin; rel.y = 0f;
            float along = Vector3.Dot(rel, dir);
            float side = Mathf.Abs(Vector3.Dot(rel, Vector3.Cross(Vector3.up, dir)));
            return along >= -margin && along <= length + margin && side <= width * 0.5f + margin;
        }

        public static bool InCircle(Vector3 p, Vector3 center, float radius)
        {
            float dx = p.x - center.x, dz = p.z - center.z;
            return dx * dx + dz * dz <= radius * radius;
        }

        // ------------------------------------------------------------------ spikes (가시폭탄)

        /// <summary>가시 1개 발사: 떨어질 바닥에 빨간 원 표시 → flight 초 뒤 착탄</summary>
        public void LaunchSpike(Vector3 from, Vector3 target, float flight, float radius, int damage)
        {
            Spike s = null;
            foreach (var x in spikes) if (!x.Active) { s = x; break; }
            if (s == null)
            {
                s = new Spike();
                var go = NewQuad("Spike", spikeMesh, spikeMat, transform);
                s.T = go.transform;
                s.T.localScale = new Vector3(1.4f, 1.4f, 1.4f);
                spikes.Add(s);
            }
            Vector3 to = Ground(target);
            s.From = from; s.To = to;
            s.Start = Time.time; s.Flight = flight;
            s.Radius = radius; s.Damage = damage;
            s.Landed = false; s.Active = true;
            s.T.gameObject.SetActive(true);
            s.T.position = from;
            Circle(to, radius, flight, Red);
            AudioManager.I?.Play("SFX_SpikeLaunch", from, 0.5f, Random.Range(0.9f, 1.2f));
        }

        static Vector3 SpikePos(Spike s, float k)
        {
            float apex = 3.5f + Vector3.Distance(s.From, s.To) * 0.18f;
            return Vector3.Lerp(s.From, s.To, k) + Vector3.up * (4f * apex * k * (1f - k));
        }

        void UpdateSpike(Spike s, float now)
        {
            if (s.Landed)
            {
                if (now >= s.RemoveAt) { s.Active = false; s.T.gameObject.SetActive(false); }
                return;
            }
            float k = Mathf.Clamp01((now - s.Start) / s.Flight);
            Vector3 p = SpikePos(s, k);
            Vector3 ahead = SpikePos(s, Mathf.Min(1f, k + 0.02f)) - p;
            s.T.position = p;
            if (ahead.sqrMagnitude > 0.00001f) s.T.rotation = Quaternion.LookRotation(ahead);
            if (k < 1f) return;

            // 착탄
            s.Landed = true;
            s.RemoveAt = now + 1.4f;
            s.T.position = s.To + Vector3.up * 0.25f;
            Emit(s.To + Vector3.up * 0.2f, 14, new Color(0.8f, 0.7f, 0.5f, 1f), new Color(0.55f, 0.45f, 0.3f, 1f), 2f, 6f, 3f);
            AudioManager.I?.Play("SFX_SpikeImpact", s.To, 0.7f, Random.Range(0.9f, 1.15f));
            var player = Player;
            if (player != null && InCircle(player.transform.position, s.To, s.Radius) && player.transform.position.y < s.To.y + 2.2f)
            {
                player.Health.TakeDamage(s.Damage);
                player.Shake(0.25f, 0.15f);
            }
        }

        // ------------------------------------------------------------------ tidal wave (사막에 물을)

        /// <summary>origin 에서 dir 방향으로 밀려오는 물벽. 맞으면 체력 -damage, 젖음 상태이상</summary>
        public void TidalWave(Vector3 origin, Vector3 dir, float width, float length, float speed, int damage)
        {
            dir.y = 0f; dir.Normalize();
            Wave w = null;
            foreach (var x in waves) if (!x.Active) { w = x; break; }
            if (w == null)
            {
                w = new Wave();
                w.Mat = NewFxMaterial("M_TidalWave", waterTex, new Color(1f, 1f, 1f, 0.85f));
                w.Go = NewQuad("TidalWave", waveMesh, w.Mat, transform);
                waves.Add(w);
            }
            w.Origin = Ground(origin);
            w.Dir = dir;
            w.Right = Vector3.Cross(Vector3.up, dir);
            w.Start = Time.time;
            w.Speed = speed; w.Length = length; w.Width = width; w.Height = 4.2f;
            w.Damage = damage;
            w.Hit = false; w.Active = true;
            w.Go.SetActive(true);
            AudioManager.I?.Play("SFX_WaterWave", w.Origin, 1f, 1f);
        }

        void UpdateWave(Wave w, float now)
        {
            float t = now - w.Start;
            float s = t * w.Speed;
            if (s >= w.Length) { w.Active = false; w.Go.SetActive(false); return; }
            float grow = Mathf.Clamp01(t / 0.6f);
            float fade = Mathf.Clamp01((w.Length - s) / (w.Length * 0.15f));
            Vector3 pos = w.Origin + w.Dir * s;
            pos.y = Ground(pos).y - 0.2f;
            w.Go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(w.Dir));
            w.Go.transform.localScale = new Vector3(w.Width, w.Height * grow * (0.6f + 0.4f * fade), 1f + 0.5f * grow);
            var c = w.Mat.color; c.a = 0.85f * fade; w.Mat.color = c;

            // 물마루 물보라
            if (Random.value < 0.8f)
            {
                Vector3 crest = pos + w.Right * Random.Range(-w.Width * 0.5f, w.Width * 0.5f) + Vector3.up * w.Height * grow * 0.95f + w.Dir * 0.6f;
                Emit(crest, 3, new Color(0.75f, 0.9f, 1f, 0.9f), Color.white, 1f, 4f, 2f);
            }

            var player = Player;
            if (w.Hit || player == null) return;
            Vector3 rel = player.transform.position - pos;
            float along = Vector3.Dot(rel, w.Dir);
            float side = Mathf.Abs(Vector3.Dot(rel, w.Right));
            if (along > -2.6f && along < 1.4f && side < w.Width * 0.5f && rel.y < w.Height * grow)
            {
                w.Hit = true;
                player.Health.TakeDamage(w.Damage);
                player.Status.ApplyWet(6f);
                player.Shake(0.9f, 0.6f);
                player.Knockback(w.Dir * 9f + Vector3.up * 3f);
                Hud.I?.WaterSplash();
                AudioManager.I?.Play("SFX_Splash", player.transform.position, 1f, 1f, false);
                Emit(player.transform.position + Vector3.up, 40, new Color(0.6f, 0.85f, 1f, 1f), Color.white, 3f, 9f, 4f);
            }
        }

        /// <summary>보스 몸에서 뿜어져 나오는 물줄기</summary>
        public void PlayFountain(Vector3 position, float seconds)
        {
            fountain.transform.position = position;
            var em = fountain.emission;
            em.rateOverTime = 260f;
            if (!fountain.isPlaying) fountain.Play(true);
            fountainUntil = Time.time + seconds;
        }

        // ------------------------------------------------------------------ webs / poison pools

        Area GetArea(bool poison)
        {
            foreach (var a in areas)
                if (!a.Active && a.Poison == poison) return a;
            var area = new Area { Poison = poison };
            area.Mat = NewFxMaterial(poison ? "M_PoisonPool" : "M_Web", poison ? poolTex : webTex, Color.white);
            area.Mat.renderQueue = poison ? 2990 : 2995;
            area.Go = NewQuad(poison ? "PoisonPool" : "Web", quadCentered, area.Mat, transform);
            areas.Add(area);
            return area;
        }

        /// <summary>거미줄: 위에 있는 동안 이동속도 -50%</summary>
        public void SpawnWeb(Vector3 center, float radius, float life)
        {
            var a = GetArea(false);
            Place(a, center, radius, 0f, life);
            a.Go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        }

        /// <summary>독 웅덩이: delay 동안 보라색 경고 → 웅덩이 생성, 위에 있으면 독</summary>
        public void SpawnPoisonPool(Vector3 center, float radius, float delay, float life)
        {
            Circle(center, radius, delay, Purple);
            var a = GetArea(true);
            Place(a, center, radius, delay, delay + life);
            a.Go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            a.Go.SetActive(false); // 경고가 끝나면 나타남
        }

        void Place(Area a, Vector3 center, float radius, float delay, float life)
        {
            Vector3 g = Ground(center);
            a.Center = g;
            a.Radius = radius;
            a.Born = Time.time;
            a.ActiveAt = Time.time + delay;
            a.Until = Time.time + life;
            a.Active = true;
            a.Go.SetActive(true);
            a.Go.transform.position = g + Vector3.up * (a.Poison ? 0.04f : 0.05f);
            a.Go.transform.localScale = new Vector3(radius * 2f, 1f, radius * 2f);
            a.Mat.color = new Color(1f, 1f, 1f, 0f);
        }

        void UpdateArea(Area a, float now, Vector3 playerPos, bool hasPlayer)
        {
            if (now >= a.Until) { a.Active = false; a.Go.SetActive(false); return; }
            if (now < a.ActiveAt) return;
            if (!a.Go.activeSelf)
            {
                a.Go.SetActive(true);
                AudioManager.I?.Play("SFX_PoisonBubble", a.Center, 0.6f, Random.Range(0.85f, 1.1f));
            }
            float fadeIn = Mathf.Clamp01((now - a.ActiveAt) / 0.5f);
            float fadeOut = Mathf.Clamp01((a.Until - now) / 1.5f);
            float alpha = fadeIn * fadeOut;
            if (a.Poison)
            {
                float s = 0.92f + 0.08f * fadeIn + 0.02f * Mathf.Sin(now * 3f + a.Center.x);
                a.Go.transform.localScale = new Vector3(a.Radius * 2f * s, 1f, a.Radius * 2f * s);
            }
            a.Mat.color = new Color(1f, 1f, 1f, alpha * (a.Poison ? 0.9f : 0.85f));
            if (!hasPlayer || alpha < 0.5f) return;
            if (InCircle(playerPos, a.Center, a.Radius * 0.9f) && playerPos.y < a.Center.y + 1.2f)
            {
                var status = PlayerStatus.I;
                if (status == null) return;
                if (a.Poison) status.ApplyPoison(4f);
                else status.TouchWeb();
            }
        }

        // ------------------------------------------------------------------ fx

        /// <summary>거미 새끼 자폭: 보라/연두 독 파편</summary>
        public void SpiderBurst(Vector3 p)
        {
            Emit(p, 26, new Color(0.75f, 0.25f, 1f, 1f), new Color(0.5f, 1f, 0.35f, 1f), 3f, 8f, 3f);
        }

        // ------------------------------------------------------------------ update / clear

        void Update()
        {
            using (UpdateMarker.Auto())
            {
                float now = Time.time;
                for (int i = 0; i < telegraphs.Count; i++) if (telegraphs[i].Active) UpdateTelegraph(telegraphs[i], now);
                for (int i = 0; i < spikes.Count; i++) if (spikes[i].Active) UpdateSpike(spikes[i], now);
                for (int i = 0; i < waves.Count; i++) if (waves[i].Active) UpdateWave(waves[i], now);

                var player = Player;
                bool hasPlayer = player != null && !player.Health.Dead;
                Vector3 pp = hasPlayer ? player.transform.position : Vector3.zero;
                int poolCount = 0;
                for (int i = 0; i < areas.Count; i++)
                {
                    var a = areas[i];
                    if (!a.Active) continue;
                    UpdateArea(a, now, pp, hasPlayer);
                    if (a.Active && a.Poison && now >= a.ActiveAt) poolCount++;
                }

                // 독 웅덩이 기포
                if (poolCount > 0 && now >= nextBubble)
                {
                    nextBubble = now + 0.05f;
                    var a = areas[Random.Range(0, areas.Count)];
                    if (a.Active && a.Poison && now >= a.ActiveAt)
                    {
                        Vector2 r = Random.insideUnitCircle * a.Radius * 0.8f;
                        Emit(a.Center + new Vector3(r.x, 0.1f, r.y), 1, new Color(0.7f, 0.3f, 1f, 0.9f), new Color(0.45f, 1f, 0.4f, 0.9f), 0f, 0.3f, 1.8f);
                    }
                }

                if (fountainUntil > 0f && now >= fountainUntil)
                {
                    fountainUntil = 0f;
                    fountain.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }
        }

        /// <summary>보스 처치 / 스테이지 전환 / 벤치마크 시작 시 전부 제거</summary>
        public void ClearAll()
        {
            foreach (var t in telegraphs) Release(t);
            foreach (var s in spikes) { s.Active = false; s.T.gameObject.SetActive(false); }
            foreach (var w in waves) { w.Active = false; w.Go.SetActive(false); }
            foreach (var a in areas) { a.Active = false; a.Go.SetActive(false); }
            fountainUntil = 0f;
            fountain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            burst.Clear(true);
        }

        // ------------------------------------------------------------------ procedural meshes

        static Mesh BuildQuad(bool anchored)
        {
            float z0 = anchored ? 0f : -0.5f, z1 = anchored ? 1f : 0.5f;
            var m = new Mesh { name = anchored ? "Quad_Anchored" : "Quad_Centered" };
            m.vertices = new[] { new Vector3(-0.5f, 0, z0), new Vector3(0.5f, 0, z0), new Vector3(-0.5f, 0, z1), new Vector3(0.5f, 0, z1) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            m.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>6각뿔 가시 (+Z 방향이 끝)</summary>
        static Mesh BuildSpikeMesh()
        {
            const int n = 6;
            const float r = 0.09f, back = -0.55f, tip = 0.55f;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                var p0 = new Vector3(Mathf.Cos(a0) * r, Mathf.Sin(a0) * r, back);
                var p1 = new Vector3(Mathf.Cos(a1) * r, Mathf.Sin(a1) * r, back);
                int b = verts.Count;
                verts.Add(p0); verts.Add(p1); verts.Add(new Vector3(0, 0, tip));
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
                b = verts.Count;
                verts.Add(p1); verts.Add(p0); verts.Add(new Vector3(0, 0, back));
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
            }
            var m = new Mesh { name = "Spike" };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>
        /// 해일 단면: 앞면은 위로 갈수록 앞으로 기울어 말려 들어가고(물마루), 뒷면은 완만하게 내려간다.
        /// 너비 1, 높이 1, 앞쪽 = +Z. V 좌표 0(바닥) → 1(물마루) 를 물 텍스처 그라디언트에 대응.
        /// </summary>
        static Mesh BuildWaveMesh()
        {
            var profile = new List<Vector3>(); // (z, y, v)
            const int front = 10;
            for (int i = 0; i <= front; i++)
            {
                float u = i / (float)front;
                float y = Mathf.Sin(u * Mathf.PI * 0.5f);
                float z = 0.9f * u * u * u - 0.2f * u;
                profile.Add(new Vector3(z, y, u));
            }
            profile.Add(new Vector3(0.95f, 0.88f, 1f));          // 말려 내려오는 물마루 끝
            for (int i = 1; i <= 6; i++)
            {
                float u = i / 6f;
                profile.Add(new Vector3(0.6f - u * 3.2f, 1f - u * u, 1f - u * 0.8f)); // 뒷면
            }
            const int cols = 9;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int r = 0; r < profile.Count; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    float x = c / (float)(cols - 1) - 0.5f;
                    float bend = -0.35f * (x * x * 4f);   // 가장자리가 살짝 뒤처짐
                    verts.Add(new Vector3(x, profile[r].y, profile[r].x + bend));
                    uvs.Add(new Vector2(c / (float)(cols - 1) * 4f, profile[r].z));
                }
            }
            for (int r = 0; r < profile.Count - 1; r++)
                for (int c = 0; c < cols - 1; c++)
                {
                    int a = r * cols + c, b = a + 1, d = a + cols, e = d + 1;
                    tris.Add(a); tris.Add(d); tris.Add(b);
                    tris.Add(b); tris.Add(d); tris.Add(e);
                }
            var m = new Mesh { name = "TidalWave" };
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------------ procedural textures

        static Texture2D NewTex(string name, int w, int h, TextureWrapMode wrap)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, true) { name = name, wrapMode = wrap, filterMode = FilterMode.Bilinear };
        }

        /// <summary>원형 경고: 밝은 테두리 + 반투명 안쪽</summary>
        static Texture2D CircleTexture()
        {
            const int s = 128;
            var tex = NewTex("T_TelegraphCircle", s, s, TextureWrapMode.Clamp);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = (x + 0.5f) / s * 2f - 1f, dy = (y + 0.5f) / s * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float rim = Mathf.Clamp01(1f - Mathf.Abs(r - 0.94f) / 0.05f);
                    float inner = r < 0.94f ? 0.38f + 0.2f * r : 0f;
                    float a = r > 1f ? 0f : Mathf.Max(rim, inner);
                    px[y * s + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        /// <summary>직사각형 경고: 테두리 + 진행 방향 줄무늬</summary>
        static Texture2D RectTexture()
        {
            const int s = 64;
            var tex = NewTex("T_TelegraphRect", s, s, TextureWrapMode.Clamp);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s, v = (y + 0.5f) / s;
                    float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                    float border = edge < 0.06f ? 1f : 0f;
                    float a = Mathf.Max(border, 0.4f);
                    px[y * s + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        /// <summary>거미줄: 방사형 실 + 동심 다각형</summary>
        static Texture2D WebTexture()
        {
            const int s = 256;
            const int spokes = 14;
            var tex = NewTex("T_Web", s, s, TextureWrapMode.Clamp);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = (x + 0.5f) / s * 2f - 1f, dy = (y + 0.5f) / s * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float seg = Mathf.PI * 2f / spokes;
                    float local = Mathf.Repeat(ang, seg) - seg * 0.5f;
                    float spokeDist = Mathf.Sin(seg * 0.5f - Mathf.Abs(local)) * r * s * 0.5f;   // 칸 경계 = 방사형 실
                    float spoke = Mathf.Clamp01(1.4f - spokeDist);
                    // 다각형 링: 각 칸 안에서 반지름을 cos 로 보정해 직선처럼 보이게
                    float pr = r * Mathf.Cos(local);
                    float ring = Mathf.Repeat(pr * 9f + 0.15f * Mathf.Sin(ang * 3f), 1f);
                    float ringLine = Mathf.Clamp01(1.3f - Mathf.Min(ring, 1f - ring) / 9f * s * 0.5f);
                    float a = Mathf.Max(spoke, ringLine * (r > 0.08f ? 1f : 0f)) * Mathf.Clamp01((1f - r) * 8f);
                    a = Mathf.Max(a, Mathf.Clamp01(1f - r) * 0.12f);
                    px[y * s + x] = new Color32(235, 240, 245, (byte)(Mathf.Clamp01(a) * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        /// <summary>독 웅덩이: 울퉁불퉁한 가장자리의 보라색 액체 + 밝은 반점</summary>
        static Texture2D PoolTexture()
        {
            const int s = 128;
            var tex = NewTex("T_PoisonPool", s, s, TextureWrapMode.Clamp);
            var px = new Color32[s * s];
            var rng = new System.Random(77);
            var ph = new float[5];
            for (int i = 0; i < ph.Length; i++) ph[i] = (float)rng.NextDouble() * 6.28f;
            var spots = new Vector3[14];
            for (int i = 0; i < spots.Length; i++)
                spots[i] = new Vector3((float)rng.NextDouble() * 1.2f - 0.6f, (float)rng.NextDouble() * 1.2f - 0.6f, 0.04f + (float)rng.NextDouble() * 0.08f);
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = (x + 0.5f) / s * 2f - 1f, dy = (y + 0.5f) / s * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float edge = 0.82f + 0.06f * Mathf.Sin(ang * 3f + ph[0]) + 0.04f * Mathf.Sin(ang * 7f + ph[1]) + 0.03f * Mathf.Sin(ang * 13f + ph[2]);
                    float a = Mathf.Clamp01((edge - r) * 14f);
                    float depth = Mathf.Clamp01(1f - r / edge);
                    var c = Color.Lerp(new Color(0.35f, 0.05f, 0.5f), new Color(0.75f, 0.25f, 1f), depth * 0.8f);
                    foreach (var sp in spots)
                    {
                        float d = Mathf.Sqrt((dx - sp.x) * (dx - sp.x) + (dy - sp.y) * (dy - sp.y));
                        if (d < sp.z) c = Color.Lerp(c, new Color(0.55f, 1f, 0.45f), Mathf.Clamp01((sp.z - d) / sp.z * 2f) * 0.8f);
                    }
                    float rimGlow = Mathf.Clamp01(1f - Mathf.Abs(edge - r) * 25f) * 0.5f;
                    c += new Color(0.3f, 0.1f, 0.4f) * rimGlow;
                    px[y * s + x] = new Color(c.r, c.g, c.b, a * 0.92f);
                }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        /// <summary>해일: 아래(진한 청록) → 위(흰 거품), 가로 물결 줄무늬</summary>
        static Texture2D WaterTexture()
        {
            const int w = 128, h = 64;
            var tex = NewTex("T_TidalWave", w, h, TextureWrapMode.Repeat);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w, v = y / (float)(h - 1);
                    float streak = 0.5f + 0.5f * Mathf.Sin(u * Mathf.PI * 2f * 3f + v * 9f + Mathf.Sin(u * Mathf.PI * 2f * 7f) * 0.8f);
                    var deep = new Color(0.05f, 0.32f, 0.55f, 0.78f);
                    var mid = new Color(0.2f, 0.62f, 0.85f, 0.75f);
                    var foam = new Color(0.92f, 0.97f, 1f, 0.95f);
                    var c = v < 0.7f ? Color.Lerp(deep, mid, v / 0.7f) : Color.Lerp(mid, foam, (v - 0.7f) / 0.3f);
                    c = Color.Lerp(c, foam, streak * 0.25f * v);
                    px[y * w + x] = c;
                }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }
    }
}
