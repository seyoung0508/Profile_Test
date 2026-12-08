using UnityEngine;

namespace ProfileTest
{
    /// <summary>
    /// 빛나는 이펙트 공용 도우미: 가산(Additive) 머티리얼과 반짝이 파티클.
    /// 광자포와 같은 ProfileTest/BeamAdditive 셰이더를 쓴다 (없으면 Sprites/Default).
    /// </summary>
    public static class GlowFx
    {
        static Material dotMat;

        public static Material Additive(string name, Texture mask, Texture noise, Color color, float noiseStrength, Vector2 scroll)
        {
            var shader = Shader.Find("ProfileTest/BeamAdditive");
            if (shader == null) shader = Mats.Fx;
            var m = new Material(shader) { name = name };
            m.mainTexture = mask;
            if (m.HasProperty("_NoiseTex")) m.SetTexture("_NoiseTex", noise != null ? noise : Texture2D.whiteTexture);
            if (m.HasProperty("_NoiseStrength")) m.SetFloat("_NoiseStrength", noiseStrength);
            if (m.HasProperty("_Scroll")) m.SetVector("_Scroll", new Vector4(scroll.x, scroll.y, 0, 0));
            m.color = color;
            return m;
        }

        /// <summary>파티클용 동그란 빛 (색은 파티클 색으로)</summary>
        public static Material Dot()
        {
            if (dotMat == null) dotMat = Additive("M_GlowDot", BeamTextures.Dot(), Texture2D.whiteTexture, new Color(1.6f, 1.6f, 1.6f, 1f), 0f, Vector2.zero);
            return dotMat;
        }

        /// <summary>
        /// 계속 반짝이는 작은 빛 알갱이 + 은은한 후광 (로컬 공간이라 부모를 따라다님).
        /// </summary>
        public static void AddSparkles(Transform parent, Vector3 localPos, Color color, float radius)
        {
            // 반짝이: 주변 구 표면에서 잠깐 생겼다가 커졌다 작아지며 사라짐
            var go = new GameObject("Sparkles");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = true;
            main.loop = true;
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f * radius * 2f, 0.16f * radius * 2f);
            main.startColor = color;
            main.maxParticles = 40;
            main.gravityModifier = -0.05f;
            var em = ps.emission;
            em.rateOverTime = 18f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius;
            shape.radiusThickness = 0.3f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0f)));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Dot();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;

            // 후광: 큰 빛 하나가 계속 겹쳐 나와 맥박처럼 보임
            var hgo = new GameObject("Halo");
            hgo.transform.SetParent(parent, false);
            hgo.transform.localPosition = localPos;
            var hs = hgo.AddComponent<ParticleSystem>();
            hs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var hm = hs.main;
            hm.playOnAwake = true;
            hm.loop = true;
            hm.duration = 1f;
            hm.simulationSpace = ParticleSystemSimulationSpace.Local;
            hm.startLifetime = 0.9f;
            hm.startSpeed = 0f;
            hm.startSize = radius * 3.2f;
            hm.startColor = new Color(color.r, color.g, color.b, 0.45f);
            hm.maxParticles = 6;
            var hem = hs.emission;
            hem.rateOverTime = 3f;
            var hsh = hs.shape;
            hsh.enabled = false;
            var hsize = hs.sizeOverLifetime;
            hsize.enabled = true;
            hsize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0.7f)));
            var hcol = hs.colorOverLifetime;
            hcol.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.45f), new GradientAlphaKey(0f, 1f) });
            hcol.color = g;
            var hr = hgo.GetComponent<ParticleSystemRenderer>();
            hr.sharedMaterial = Dot();
            hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            hr.receiveShadows = false;
        }
    }
}
