using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.AI;

namespace ProfileTest
{
    /// <summary>
    /// 스테이지별 몬스터 포탈 위치. 1스테이지 1개, 2스테이지 2개, 3스테이지 3개.
    /// 각도는 위에서 내려다봤을 때 +X 기준 반시계 (위쪽 = +Z, 플레이어가 처음 바라보는 방향).
    /// StageBuilder 도 이 위치를 읽어 포탈 주변 장애물을 비운다.
    /// </summary>
    public static class PortalLayout
    {
        public const float Distance = 60f;     // 맵 중앙(플레이어 시작점)에서 포탈까지
        public const float ClearRadius = 18f;  // 포탈 주변 장애물을 비우는 반경

        static readonly float[][] Angles =
        {
            new[] { 135f },              // 1스테이지: 왼쪽 위
            new[] { 135f, -45f },        // 2스테이지: 왼쪽 위, 오른쪽 아래
            new[] { 125f, 5f, -80f },    // 3스테이지: 왼쪽 위, 오른쪽, 아래
        };

        public static Vector3[] For(int stageNumber)
        {
            var a = Angles[Mathf.Clamp(stageNumber - 1, 0, Angles.Length - 1)];
            var result = new Vector3[a.Length];
            for (int i = 0; i < a.Length; i++)
            {
                float r = a[i] * Mathf.Deg2Rad;
                result[i] = new Vector3(Mathf.Cos(r) * Distance, 0f, Mathf.Sin(r) * Distance);
            }
            return result;
        }
    }

    /// <summary>
    /// 몬스터가 쏟아져 나오는 거대한 포탈 (보스급 크기, 높이 약 18m).
    /// 일반 스폰과 몬스터 웨이브는 모두 포탈 앞에서 나온다. 사방에서 나오지 않으니 콤보를 이어 가기 쉽고,
    /// 스테이지가 오를수록 포탈이 하나씩 늘어난다.
    /// 모양: 보라색 바깥 빛 + 어두운 보랏빛 공간 + 위로 흐르는 하늘빛 균열 + 소용돌이 + 가장자리에서 피어오르는 불꽃 + 바닥 빛.
    /// </summary>
    public class MonsterPortals : MonoBehaviour
    {
        public static MonsterPortals I { get; private set; }

        static readonly ProfilerMarker UpdateMarker = new ProfilerMarker("PT.Portals.Update");

        public const float Height = 18f, Width = 10f;
        static readonly Color Violet = new Color(0.62f, 0.25f, 1f);
        static readonly Color Sky = new Color(0.55f, 0.75f, 1f);

        sealed class Portal
        {
            public Transform Root, Swirl, Rift;
            public Light Light;
            public ParticleSystem Wisps;
            public float Flash, Phase;
        }

        readonly List<Portal> portals = new List<Portal>(3);
        Material voidMat, glowMat, riftMat, swirlMat, groundMat;
        int nextPortal;

        public int Count => portals.Count;

        void Awake()
        {
            I = this;
            var dot = BeamTextures.Dot();
            var noise = BeamTextures.Noise();
            var ellipse = EllipseTexture(false);
            voidMat = new Material(Mats.Fx) { name = "M_PortalVoid", mainTexture = EllipseTexture(true) };
            Mats.SetColor(voidMat, new Color(0.1f, 0.03f, 0.18f, 0.88f));
            voidMat.renderQueue = 2990;   // 어두운 공간을 먼저 그리고 그 위에 빛을 더함
            glowMat = GlowFx.Additive("M_PortalGlow", dot, noise, Violet * 1.3f, 0.35f, new Vector2(0.05f, 0.3f));
            riftMat = GlowFx.Additive("M_PortalRift", ellipse, noise, new Color(0.9f, 1.3f, 2.4f, 1f), 0.75f, new Vector2(0.12f, 0.55f));
            swirlMat = GlowFx.Additive("M_PortalSwirl", SpiralTexture(), noise, new Color(0.9f, 0.45f, 2f, 1f), 0.4f, new Vector2(0f, 0.4f));
            groundMat = GlowFx.Additive("M_PortalGround", dot, Texture2D.whiteTexture, Violet * 0.9f, 0f, Vector2.zero);
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        /// <summary>스테이지 시작: 그 스테이지의 포탈을 만든다 (이전 포탈은 지움)</summary>
        public void Activate(int stageNumber)
        {
            foreach (var p in portals) if (p.Root != null) Destroy(p.Root.gameObject);
            portals.Clear();
            nextPortal = 0;
            var spots = PortalLayout.For(stageNumber);
            for (int i = 0; i < spots.Length; i++) portals.Add(Build(spots[i], i));
        }

        /// <summary>몬스터 소환 위치: 포탈을 돌아가며 골라 포탈 앞쪽 바닥. wave 면 더 넓게 퍼짐.</summary>
        public Vector3 SpawnPoint(bool wave = false)
        {
            if (portals.Count == 0) return Vector3.zero;
            var p = portals[nextPortal++ % portals.Count];
            var t = p.Root;
            float fwd = wave ? Random.Range(2f, 14f) : Random.Range(2f, 8f);
            float side = Random.Range(-Width * 0.45f, Width * 0.45f) * (wave ? 1.4f : 1f);
            p.Flash = Mathf.Max(p.Flash, wave ? 1f : 0.35f);
            return t.position + t.forward * fwd + t.right * side;
        }

        /// <summary>몬스터 웨이브 시작: 모든 포탈이 크게 번쩍이며 불꽃을 뿜는다</summary>
        public void Surge()
        {
            foreach (var p in portals)
            {
                p.Flash = 2.2f;
                EmitWisps(p, 120, 3f);
                AudioManager.I?.Play("SFX_BossRoar", p.Root.position + Vector3.up * 6f, 1f, 1.7f);
            }
        }

        public Vector3 NearestTo(Vector3 pos)
        {
            Vector3 best = Vector3.zero; float bestSq = float.MaxValue;
            foreach (var p in portals)
            {
                float d = (p.Root.position - pos).sqrMagnitude;
                if (d < bestSq) { bestSq = d; best = p.Root.position; }
            }
            return best;
        }

        // ------------------------------------------------------------------ build

        Portal Build(Vector3 spot, int index)
        {
            // 바닥 높이 + NavMesh 위로 맞춤
            Vector3 pos = Hazards.Ground(spot);
            if (NavMesh.SamplePosition(pos, out var hit, 10f, NavMesh.AllAreas)) pos = hit.position;
            Vector3 toCenter = -new Vector3(pos.x, 0f, pos.z);
            if (toCenter.sqrMagnitude < 0.01f) toCenter = Vector3.forward;

            var root = new GameObject("MonsterPortal_" + (index + 1)).transform;
            root.SetParent(transform, false);
            root.SetPositionAndRotation(pos, Quaternion.LookRotation(toCenter.normalized, Vector3.up));

            var p = new Portal { Root = root, Phase = index * 1.7f };
            float cy = Height * 0.5f + 0.2f;

            Quad(root, "Glow", glowMat, new Vector3(0f, cy, -0.15f), new Vector3(Width * 2.4f, Height * 1.45f, 1f));
            Quad(root, "Void", voidMat, new Vector3(0f, cy, 0.1f), new Vector3(Width * 0.92f, Height * 0.94f, 1f));
            p.Rift = Quad(root, "Rift", riftMat, new Vector3(0f, cy, 0f), new Vector3(Width, Height, 1f));
            p.Swirl = Quad(root, "Swirl", swirlMat, new Vector3(0f, cy, -0.05f), new Vector3(Width * 0.85f, Width * 0.85f, 1f));
            var ground = Quad(root, "GroundGlow", groundMat, new Vector3(0f, 0.08f, 3f), new Vector3(Width * 2.6f, Width * 2.6f, 1f));
            ground.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(root, false);
            lightGo.transform.localPosition = new Vector3(0f, cy, 3f);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = Violet;
            l.range = 38f;
            l.intensity = 5f;
            l.shadows = LightShadows.None;
            p.Light = l;

            p.Wisps = BuildWisps(root);
            return p;
        }

        static Transform Quad(Transform parent, string name, Material mat, Vector3 localPos, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.layer = Layers.IgnoreRaycast;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        static ParticleSystem BuildWisps(Transform root)
        {
            var go = new GameObject("Wisps");
            go.transform.SetParent(root, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 900;
            main.startLifetime = 1.6f;
            var em = ps.emission;
            em.enabled = false;   // 코드에서 직접 Emit
            var shape = ps.shape;
            shape.enabled = false;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0f)));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Sky, 0f), new GradientColorKey(Violet, 0.5f), new GradientColorKey(new Color(0.3f, 0.05f, 0.6f), 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = GlowFx.Dot();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        /// <summary>포탈 가장자리(타원)에서 위로 피어오르는 불꽃</summary>
        static void EmitWisps(Portal p, int count, float speedScale)
        {
            var t = p.Root;
            float cy = Height * 0.5f + 0.2f;
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f);
                Vector3 local = new Vector3(Mathf.Cos(a) * Width * 0.5f, cy + Mathf.Sin(a) * Height * 0.5f, Random.Range(-0.4f, 0.4f));
                ep.position = t.TransformPoint(local);
                Vector3 outward = t.TransformDirection(new Vector3(Mathf.Cos(a) * 0.6f, 0f, 0f));
                ep.velocity = (Vector3.up * Random.Range(1.5f, 4.5f) + outward + t.forward * Random.Range(0f, 1.2f)) * speedScale;
                ep.startSize = Random.Range(0.6f, 1.8f);
                ep.startLifetime = Random.Range(1.0f, 2.0f);
                ep.startColor = Color.white;
                p.Wisps.Emit(ep, 1);
            }
        }

        // ------------------------------------------------------------------ animate

        void Update()
        {
            if (portals.Count == 0) return;
            using (UpdateMarker.Auto())
            {
                float dt = Time.deltaTime, now = Time.time;
                foreach (var p in portals)
                {
                    if (p.Root == null) continue;
                    p.Flash = Mathf.MoveTowards(p.Flash, 0f, dt * 1.6f);
                    float breathe = 1f + 0.03f * Mathf.Sin(now * 1.7f + p.Phase);
                    p.Rift.localScale = new Vector3(Width * breathe * (1f + p.Flash * 0.06f), Height * (2f - breathe), 1f);
                    p.Swirl.localRotation = Quaternion.Euler(0f, 0f, now * 45f + p.Phase * 30f);
                    p.Light.intensity = 4f + 1.5f * Mathf.Sin(now * 3.1f + p.Phase) + p.Flash * 8f;
                    if (dt > 0f)
                    {
                        int n = Mathf.FloorToInt(dt * 45f * (1f + p.Flash * 2f) + Random.value);
                        if (n > 0) EmitWisps(p, n, 1f);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ textures

        /// <summary>
        /// 세로 타원. soft=false: 가장자리가 밝게 빛나는 균열 (안쪽은 은은하게, 테두리는 울퉁불퉁).
        /// soft=true: 알파만 있는 채운 타원 (어두운 공간용).
        /// </summary>
        static Texture2D EllipseTexture(bool fill)
        {
            const int w = 128, h = 256;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = fill ? "T_PortalVoid" : "T_PortalRift", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f) / w * 2f - 1f, dy = (y + 0.5f) / h * 2f - 1f;
                    float ang = Mathf.Atan2(dy, dx);
                    float ragged = 1f + 0.05f * Mathf.Sin(ang * 7f + 1.3f) + 0.035f * Mathf.Sin(ang * 13f + 0.4f);
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / (0.92f * ragged);
                    float v;
                    if (fill) v = Mathf.Clamp01((1f - r) * 6f);
                    else
                    {
                        float rim = Mathf.Exp(-Mathf.Pow((r - 0.93f) * 9f, 2f));
                        float inner = r < 1f ? 0.38f * (1f - r * r) + 0.12f : 0f;
                        float outer = r >= 1f ? Mathf.Exp(-(r - 1f) * 14f) * 0.6f : 0f;
                        v = Mathf.Clamp01(rim + inner + outer);
                    }
                    byte b = (byte)(v * 255f);
                    px[y * w + x] = fill ? new Color32(255, 255, 255, b) : new Color32(b, b, b, b);
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>세 갈래 소용돌이 (회전시켜 빨려 들어가는 느낌)</summary>
        static Texture2D SpiralTexture()
        {
            const int s = 128;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { name = "T_PortalSwirl", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = (x + 0.5f) / s * 2f - 1f, dy = (y + 0.5f) / s * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float arm = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(ang * 3f + r * 11f), 3f);
                    float fade = Mathf.Clamp01(1f - r) * Mathf.Clamp01(r * 4f);
                    float v = Mathf.Clamp01(arm * fade * 1.4f);
                    byte b = (byte)(v * 255f);
                    px[y * s + x] = new Color32(b, b, b, b);
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
