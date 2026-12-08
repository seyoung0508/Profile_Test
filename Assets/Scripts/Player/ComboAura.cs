using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;

namespace ProfileTest
{
    /// <summary>
    /// 콤보 버프 단계마다 플레이어 주변에 피어오르는 오로라.
    ///   1단계 노랑 / 2단계 주황 / 3단계 빨강 / 4단계 흰색(무지갯빛 불티) / 5단계 검정(보랏빛 불티)
    /// 1인칭이라 몸이 보이지 않으므로 두 겹으로 보여준다.
    ///   - 월드: 발밑에서 소용돌이치며 솟아오르는 불꽃 줄기 + 불티 (조준을 가리지 않게 정면 130°는 비움)
    ///   - 화면: 좌우 가장자리에서 일렁이며 피어오르는 오로라 + 은은한 테두리 광
    /// 단계가 오르면 한 번에 터져 나오고, 피격으로 콤보가 끊기면 서서히 꺼진다.
    /// 같은 효과를 광자포 컷신(PhotonCinematic)에서도 캐릭터 뒤에 띄운다.
    /// </summary>
    public class ComboAura : MonoBehaviour
    {
        static readonly ProfilerMarker UpdateMarker = new ProfilerMarker("PT.ComboAura.Update");

        /// <summary>단계별 오로라 본색 (index = 단계, 0 은 없음)</summary>
        public static readonly Color[] LevelColors =
        {
            Color.clear,
            new Color(1.00f, 0.86f, 0.18f),  // 1 노랑
            new Color(1.00f, 0.50f, 0.08f),  // 2 주황
            new Color(1.00f, 0.12f, 0.08f),  // 3 빨강
            new Color(1.00f, 1.00f, 1.00f),  // 4 흰색
            new Color(0.02f, 0.01f, 0.03f),  // 5 검정
        };

        /// <summary>불티(작은 입자) 색</summary>
        static readonly Color[] SparkColors =
        {
            Color.clear,
            new Color(1.00f, 1.00f, 0.70f),
            new Color(1.00f, 0.80f, 0.30f),
            new Color(1.00f, 0.55f, 0.30f),
            Color.white,                      // 4단계는 무지갯빛 (아래 Rainbow)
            new Color(0.55f, 0.15f, 0.75f),   // 5단계 검은 불꽃 사이로 보랏빛 불티
        };

        /// <summary>화면 오로라 진하기 (검정은 어둡게 덮어야 보이므로 더 진하게)</summary>
        static readonly float[] ScreenAlpha = { 0f, 0.5f, 0.56f, 0.62f, 0.6f, 0.8f };

        ComboSystem combo;
        ParticleSystem flames, sparks;
        Canvas canvas;
        RawImage glow, sidesA, sidesB;
        int shownLevel;
        float alpha, targetAlpha, punch;
        Color color;
        float scrollA, scrollB;

        public void Init(ComboSystem c)
        {
            combo = c;
            var fx = Build(transform, "ComboAura", 0.75f, 130f, false);
            flames = fx.flames;
            sparks = fx.sparks;
            BuildOverlay();
        }

        // ------------------------------------------------------------------ 공용 빌더 (플레이어 / 컷신)

        public struct Fx
        {
            public ParticleSystem flames, sparks;
        }

        /// <summary>
        /// parent 의 발밑을 중심으로 반지름 radius 링에서 솟는 오로라. 정면(+Z) 쪽 frontGap 도는 비워 둔다.
        /// unscaled = true 면 Time.timeScale = 0 (컷신) 에서도 움직인다.
        /// </summary>
        public static Fx Build(Transform parent, string name, float radius, float frontGap, bool unscaled)
        {
            var fx = new Fx
            {
                flames = NewSystem(parent, name + "_Flames", radius, frontGap, unscaled, 220, AuraTextures.Wisp(), true),
                sparks = NewSystem(parent, name + "_Sparks", radius * 1.1f, frontGap, unscaled, 120, BeamTextures.Dot(), false),
            };
            return fx;
        }

        static ParticleSystem NewSystem(Transform parent, string name, float radius, float frontGap, bool unscaled, int max, Texture tex, bool flame)
        {
            var go = new GameObject(name);
            go.layer = Layers.IgnoreRaycast;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            // 원 모양은 XY 평면, 각도는 +X 에서 시작 → 눕히고(+Y→+Z) 정면이 빈 구간 가운데에 오도록 돌린다
            float arc = 360f - frontGap;
            float start = 90f + frontGap * 0.5f;
            go.transform.localRotation = Quaternion.Euler(0f, -start, 0f) * Quaternion.Euler(90f, 0f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = max;
            main.useUnscaledTime = unscaled;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.startSpeed = 0f;
            main.gravityModifier = 0f;
            if (flame)
            {
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.35f * radius / 0.75f, 0.85f * radius / 0.75f);
                main.startRotation = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            }
            else
            {
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.07f);
            }

            var em = ps.emission;
            em.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius;
            shape.radiusThickness = flame ? 0.25f : 0.6f;
            shape.arc = arc;

            // 위로 솟으며 몸 주위를 소용돌이
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.z = flame ? new ParticleSystem.MinMaxCurve(-1.2f, -2.2f) : new ParticleSystem.MinMaxCurve(-2f, -3.5f); // 로컬 -Z = 월드 위
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(flame ? 0.35f : 0.6f);   // 살짝만 돌아서 정면 빈 구간으로 넘어오지 않게
            vel.radial = new ParticleSystem.MinMaxCurve(flame ? 0.15f : 0.35f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = flame ? 0.45f : 0.9f;
            noise.frequency = 1.3f;
            noise.scrollSpeed = 0.8f;
            noise.damping = true;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, flame
                ? new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0.25f))
                : new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(flame ? 0.85f : 1f, 0.15f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = flame ? ParticleSystemRenderMode.VerticalBillboard : ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = new Material(Mats.Fx) { name = name + "_Mat", mainTexture = tex, renderQueue = 3000 };
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.maxParticleSize = 0.6f;
            return ps;
        }

        /// <summary>단계(0~5)에 맞게 색/양을 바꾼다. 0 이면 방출을 멈춘다.</summary>
        public static void Apply(Fx fx, int level, float rateScale = 1f)
        {
            level = Mathf.Clamp(level, 0, LevelColors.Length - 1);
            SetRate(fx.flames, level == 0 ? 0f : (26f + 8f * level) * rateScale);
            SetRate(fx.sparks, level == 0 ? 0f : (10f + 5f * level) * rateScale);
            if (level == 0) return;

            Color c = LevelColors[level];
            var fm = fx.flames.main;
            fm.startColor = new ParticleSystem.MinMaxGradient(c, level == 5 ? new Color(0.12f, 0.02f, 0.14f) : Color.Lerp(c, Color.white, 0.35f));

            var sm = fx.sparks.main;
            if (level == 4) sm.startColor = new ParticleSystem.MinMaxGradient(Rainbow()) { mode = ParticleSystemGradientMode.RandomColor };
            else sm.startColor = new ParticleSystem.MinMaxGradient(SparkColors[level], Color.Lerp(SparkColors[level], c, 0.5f));
        }

        /// <summary>단계가 올랐을 때 한 번에 터져 나오는 오로라</summary>
        public static void Burst(Fx fx, int level)
        {
            if (level <= 0) return;
            fx.flames.Emit(40 + 10 * level);
            fx.sparks.Emit(40 + 10 * level);
        }

        static void SetRate(ParticleSystem ps, float rate)
        {
            var em = ps.emission;
            em.rateOverTime = rate;
            if (rate > 0f && !ps.isPlaying) ps.Play(true);
            else if (rate <= 0f && ps.isPlaying) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        static Gradient rainbow;

        static Gradient Rainbow()
        {
            if (rainbow != null) return rainbow;
            rainbow = new Gradient();
            rainbow.SetKeys(new[]
            {
                new GradientColorKey(new Color(1f, 0.6f, 0.9f), 0f),
                new GradientColorKey(new Color(0.75f, 0.6f, 1f), 0.25f),
                new GradientColorKey(new Color(0.55f, 0.9f, 1f), 0.5f),
                new GradientColorKey(new Color(0.8f, 1f, 0.7f), 0.75f),
                new GradientColorKey(Color.white, 1f),
            }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return rainbow;
        }

        // ------------------------------------------------------------------ 화면 오로라

        void BuildOverlay()
        {
            var go = new GameObject("ComboAura Canvas");
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5;   // HUD(10) 아래
            canvas.enabled = false;
            var root = go.GetComponent<RectTransform>();
            glow = MakeRaw("AuraGlow", root, StatusTextures.Vignette());
            sidesA = MakeRaw("AuraSidesA", root, AuraTextures.Sides());
            sidesB = MakeRaw("AuraSidesB", root, AuraTextures.Sides());
        }

        static RawImage MakeRaw(string name, RectTransform parent, Texture tex)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.sizeDelta = Vector2.zero;
            var img = go.AddComponent<RawImage>();
            img.texture = tex;
            img.raycastTarget = false;
            img.color = Color.clear;
            return img;
        }

        void Update()
        {
            using (UpdateMarker.Auto())
            {
                int level = combo != null ? combo.Level : 0;
                if (level != shownLevel)
                {
                    var fx = new Fx { flames = flames, sparks = sparks };
                    Apply(fx, level);
                    if (level > shownLevel) { Burst(fx, level); punch = 1f; }
                    shownLevel = level;
                }

                float dt = Time.deltaTime;
                targetAlpha = ScreenAlpha[Mathf.Clamp(level, 0, ScreenAlpha.Length - 1)];
                if (level > 0) color = LevelColors[level];
                alpha = Mathf.MoveTowards(alpha, targetAlpha, dt * (level > 0 ? 1.5f : 0.6f));
                punch = Mathf.MoveTowards(punch, 0f, dt * 1.8f);

                bool show = alpha > 0.002f && !PhotonCannon.InCinematic;
                if (canvas.enabled != show) canvas.enabled = show;
                if (!show) return;

                // 불꽃이 위로 피어오르도록 uv 를 아래로 흘림 (두 겹을 다른 속도/좌우 반전으로 겹쳐 일렁임)
                scrollA = Mathf.Repeat(scrollA - dt * 0.45f, 1f);
                scrollB = Mathf.Repeat(scrollB - dt * 0.75f, 1f);
                sidesA.uvRect = new Rect(0f, scrollA, 1f, 1f);
                sidesB.uvRect = new Rect(1f, scrollB, -1f, 1.6f);

                float t = Time.time;
                float breathe = 0.85f + 0.15f * Mathf.Sin(t * 3.1f) + 0.06f * Mathf.Sin(t * 7.3f);
                float a = Mathf.Clamp01(alpha * breathe + punch * 0.35f);
                Color c = color;
                sidesA.color = new Color(c.r, c.g, c.b, a);
                sidesB.color = new Color(c.r, c.g, c.b, a * 0.7f);
                glow.color = new Color(c.r, c.g, c.b, a * 0.45f);
            }
        }
    }
}
