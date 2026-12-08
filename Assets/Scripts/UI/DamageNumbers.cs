using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;

namespace ProfileTest
{
    /// <summary>풀링되는 데미지 숫자 하나의 UI 참조</summary>
    public class DamageNumberView : MonoBehaviour
    {
        public RectTransform Rect;
        public Text Main;
        public Text Label;        // 치명타: "CRITICAL!"
        public RawImage Burst;    // 치명타: 뒤에서 터지는 보라색 빛줄기
        public CanvasRenderer MainCr, LabelCr, BurstCr;

        // 애니메이션 상태
        public Vector3 World;
        public float Born, Life, DriftX, BaseScale, Spin;
        public int Amount;
        public bool Crit;
        public Color BaseColor;
    }

    /// <summary>
    /// 데미지 숫자. 화면 공간 Canvas 하나에 풀링된 Text 를 띄우고 매 프레임 월드 위치를 화면으로 투영한다.
    ///   일반: 회색 ~ 검정 (피해가 클수록 진하게), 위로 떠오르며 사라짐
    ///   치명타: 보라색 큰 숫자 + "CRITICAL!" + 뒤에서 터지는 빛줄기 + 흔들림 + 월드 보라 불티 + 치명타 효과음
    /// 최적화 포인트 (F2 / F6 로 Before/After 비교):
    ///   - Pool (F2 Object Pooling): 끄면 숫자마다 Instantiate/Destroy
    ///   - GC-free UI (F6): 켜면 숫자 문자열 캐시 + 생성 때 한 번만 text 설정 + 투명도는 CanvasRenderer.SetAlpha
    ///                       (메시 재생성 없음), 동시 표시 160개 상한. 끄면 매 프레임 ToString()/color 대입 (Unoptimized/DamageNumbers.Legacy.cs)
    /// </summary>
    public partial class DamageNumbers : MonoBehaviour
    {
        public static DamageNumbers I { get; private set; }

        static readonly ProfilerMarker UpdateMarker = new ProfilerMarker("PT.DamageNumbers.Update");
        static readonly ProfilerMarker ShowMarker = new ProfilerMarker("PT.DamageNumbers.Show");

        public const int MaxActive = 160;
        const float NormalLife = 0.75f, CritLife = 1.15f;
        const float Rise = 1.1f;

        static readonly Color CritColor = new Color(0.74f, 0.28f, 1f);
        static readonly Color CritOutline = new Color(0.12f, 0f, 0.2f, 1f);
        static readonly Color NormalLight = new Color(0.66f, 0.66f, 0.68f);   // 작은 피해: 회색
        static readonly Color NormalDark = new Color(0.06f, 0.06f, 0.07f);    // 큰 피해: 검정

        Canvas canvas;
        RectTransform root;
        Pool normalPool, critPool;
        readonly List<DamageNumberView> active = new List<DamageNumberView>(MaxActive);
        ParticleSystem critSparks;
        float lastCritSound;

        public int ActiveCount => active.Count;

        void Awake()
        {
            I = this;
            var go = new GameObject("DamageNumbers Canvas");
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 8;   // 오로라(5) 위, HUD(10) 아래
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            root = go.GetComponent<RectTransform>();

            var templates = new GameObject("DamageNumber Templates").transform;
            templates.SetParent(transform, false);
            normalPool = new Pool("DmgNumber", BuildTemplate(false, templates), root, 64);
            critPool = new Pool("DmgNumberCrit", BuildTemplate(true, templates), root, 16);
            critSparks = BuildSparks();
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        // ------------------------------------------------------------------ build

        static GameObject BuildTemplate(bool crit, Transform parent)
        {
            var go = new GameObject(crit ? "DmgNumberCrit" : "DmgNumber", typeof(RectTransform));
            go.SetActive(false);
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.sizeDelta = new Vector2(10f, 10f);
            var v = go.AddComponent<DamageNumberView>();
            v.Rect = rt;

            if (crit)
            {
                var b = new GameObject("Burst", typeof(RectTransform));
                var brt = b.GetComponent<RectTransform>();
                brt.SetParent(rt, false);
                brt.sizeDelta = new Vector2(190f, 190f);
                v.Burst = b.AddComponent<RawImage>();
                v.Burst.texture = UiTextures.Starburst();
                v.Burst.color = new Color(0.8f, 0.45f, 1f, 1f);
                v.Burst.raycastTarget = false;
                v.BurstCr = b.GetComponent<CanvasRenderer>();
            }

            v.Main = MakeText("Value", rt, crit ? 50 : 30, Vector2.zero);
            v.MainCr = v.Main.GetComponent<CanvasRenderer>();
            if (crit)
            {
                v.Main.fontStyle = FontStyle.BoldAndItalic;
                v.Main.color = CritColor;
                var o = v.Main.gameObject.AddComponent<Outline>();
                o.effectColor = CritOutline;
                o.effectDistance = new Vector2(2.5f, -2.5f);
                var glow = v.Main.gameObject.AddComponent<Shadow>();
                glow.effectColor = new Color(0.85f, 0.6f, 1f, 0.55f);
                glow.effectDistance = new Vector2(0f, 3f);

                v.Label = MakeText("Critical", rt, 22, new Vector2(0f, 42f));
                v.Label.fontStyle = FontStyle.BoldAndItalic;
                v.Label.text = "CRITICAL!";
                v.Label.color = new Color(1f, 0.86f, 1f);
                var lo = v.Label.gameObject.AddComponent<Outline>();
                lo.effectColor = new Color(0.45f, 0.05f, 0.7f, 1f);
                lo.effectDistance = new Vector2(1.5f, -1.5f);
                v.LabelCr = v.Label.GetComponent<CanvasRenderer>();
            }
            else
            {
                // 회색~검정 글씨가 어두운 바닥에서도 보이도록 옅은 테두리
                var o = v.Main.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(1f, 1f, 1f, 0.45f);
                o.effectDistance = new Vector2(1.2f, -1.2f);
            }
            return go;
        }

        static Text MakeText(string name, RectTransform parent, int size, Vector2 pos)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(300f, 70f);
            var t = go.AddComponent<Text>();
            t.font = GameFont.Get();
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = false;
            return t;
        }

        ParticleSystem BuildSparks()
        {
            var go = new GameObject("CritSparks");
            go.transform.SetParent(transform, false);
            go.layer = Layers.IgnoreRaycast;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = 400;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            main.gravityModifier = 0.6f;
            var em = ps.emission;
            em.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = false;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.04f;
            r.lengthScale = 1.5f;
            r.sharedMaterial = new Material(Mats.Fx) { name = "CritSparks_Mat", mainTexture = BeamTextures.Dot(), renderQueue = 3000 };
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        // ------------------------------------------------------------------ show

        public void Show(Vector3 worldPos, int amount, bool crit)
        {
            using (ShowMarker.Auto())
            {
                bool cachedUi = Opt.CachedUI;
                // 상한: 가장 오래된 숫자부터 재활용 (Before 는 상한 없음 → Canvas 재빌드 폭증)
                int cap = cachedUi ? MaxActive : 4000;
                if (active.Count >= cap) Release(OldestIndex());

                var pool = crit ? critPool : normalPool;
                var go = pool.Spawn(Vector3.zero, Quaternion.identity);
                if (go.transform.parent != root) go.transform.SetParent(root, false);   // 풀 미사용(Before) 시 새로 만든 것
                var v = go.GetComponent<DamageNumberView>();
                v.World = worldPos + new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(0.1f, 0.45f), Random.Range(-0.25f, 0.25f));
                v.Born = Time.time;
                v.Life = crit ? CritLife : NormalLife;
                v.DriftX = Random.Range(-40f, 40f);
                v.Amount = amount;
                v.Crit = crit;
                v.Spin = Random.Range(-90f, 90f);

                if (crit)
                {
                    v.BaseColor = CritColor;
                    v.BaseScale = 1f + Mathf.Clamp01(Mathf.Log10(Mathf.Max(1, amount)) / 4f) * 0.35f;
                    EmitSparks(v.World);
                    if (Time.time - lastCritSound > 0.06f)
                    {
                        lastCritSound = Time.time;
                        AudioManager.I?.Play("SFX_Crit", worldPos, 0.45f, Random.Range(0.95f, 1.1f), false);
                    }
                }
                else
                {
                    // 피해가 클수록 회색 → 검정 (10 → 회색, 1000+ → 거의 검정)
                    float k = Mathf.Clamp01((Mathf.Log10(Mathf.Max(1, amount)) - 1f) / 2.2f);
                    v.BaseColor = Color.Lerp(NormalLight, NormalDark, k);
                    v.BaseScale = 0.85f + k * 0.35f;
                }

#if PT_UNOPTIMIZED
                if (!cachedUi) { v.Main.text = amount.ToString(); v.Main.color = v.BaseColor; }
                else
#endif
                {
                    v.Main.text = NumberString(amount);   // 캐시된 문자열: 할당 없음
                    v.Main.color = v.BaseColor;           // 생성 때 한 번만 (이후 투명도는 CanvasRenderer.SetAlpha)
                }
                active.Add(v);
                Place(v, Time.time, cachedUi);
            }
        }

        void EmitSparks(Vector3 p)
        {
            var ep = new ParticleSystem.EmitParams { position = p, applyShapeToPosition = false };
            for (int i = 0; i < 14; i++)
            {
                ep.velocity = Random.insideUnitSphere * Random.Range(3f, 7f) + Vector3.up * 1.5f;
                ep.startColor = Color.Lerp(new Color(0.75f, 0.35f, 1f), new Color(1f, 0.85f, 1f), Random.value);
                critSparks.Emit(ep, 1);
            }
        }

        // ------------------------------------------------------------------ update

        void LateUpdate()
        {
            if (active.Count == 0) return;
            using (UpdateMarker.Auto())
            {
                bool visible = !PhotonCannon.InCinematic;
                if (canvas.enabled != visible) canvas.enabled = visible;
                bool cachedUi = Opt.CachedUI;
                float now = Time.time;
                for (int i = active.Count - 1; i >= 0; i--)
                {
                    var v = active[i];
                    if (now - v.Born >= v.Life) { Release(i); continue; }
                    Place(v, now, cachedUi);
                }
            }
        }

        void Place(DamageNumberView v, float now, bool cachedUi)
        {
            var cam = PlayerController.I != null ? PlayerController.I.Cam : null;
            if (cam == null) return;
            float age = now - v.Born, k = age / v.Life;
            float rise = 1f - (1f - k) * (1f - k) * (1f - k);   // ease-out
            Vector3 world = v.World + Vector3.up * (Rise * rise);
            Vector3 sp = cam.WorldToScreenPoint(world);
            if (sp.z <= 0.1f)
            {
                // 카메라 뒤: 숨김 (SetActive 대신 스케일 0 → 계층 변경 없음)
                v.Rect.localScale = Vector3.zero;
                return;
            }
            float dist = Mathf.Clamp(14f / sp.z, 0.55f, 1.25f);
            float shake = 0f;
            float scale;
            if (v.Crit)
            {
                // 크게 튀어나왔다가 자리를 잡고, 처음 0.18초 동안 좌우로 떨림
                float pop = Mathf.Clamp01(age / 0.16f);
                scale = Mathf.Lerp(2.5f, 1.15f, 1f - (1f - pop) * (1f - pop));
                if (age < 0.18f) shake = Mathf.Sin(age * 120f) * 9f * (1f - age / 0.18f);
            }
            else
            {
                float pop = Mathf.Clamp01(age / 0.1f);
                scale = Mathf.Lerp(1.4f, 1f, pop);
            }
            v.Rect.position = new Vector3(sp.x + (v.DriftX * k + shake) * canvas.scaleFactor, sp.y, 0f);
            v.Rect.localScale = Vector3.one * (scale * v.BaseScale * dist);

            float alpha = k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f;
#if PT_UNOPTIMIZED
            if (!cachedUi) { LegacyRefresh(v, alpha, age); return; }
#endif
            v.MainCr.SetAlpha(alpha);
            if (v.Crit)
            {
                v.LabelCr.SetAlpha(alpha);
                if (v.Burst.color.a < 0.99f) v.Burst.color = new Color(0.8f, 0.45f, 1f, 1f);   // Before 모드에서 바뀐 색 복구
                float bk = Mathf.Clamp01(age / 0.35f);
                v.BurstCr.SetAlpha((1f - bk) * 0.95f);
                v.Burst.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.3f, 1.7f, 1f - (1f - bk) * (1f - bk));
                v.Burst.rectTransform.localRotation = Quaternion.Euler(0f, 0f, v.Spin * age);
            }
        }

        int OldestIndex()
        {
            int idx = 0;
            float oldest = float.MaxValue;
            for (int i = 0; i < active.Count; i++)
                if (active[i].Born < oldest) { oldest = active[i].Born; idx = i; }
            return idx;
        }

        void Release(int index)
        {
            var v = active[index];
            active[index] = active[active.Count - 1];
            active.RemoveAt(active.Count - 1);
            (v.Crit ? critPool : normalPool).Despawn(v.gameObject);
        }

        public void ClearAll()
        {
            for (int i = active.Count - 1; i >= 0; i--) Release(i);
        }

        // ------------------------------------------------------------------ string cache

        const int CacheSize = 20000;
        static readonly string[] numberCache = new string[CacheSize];

        /// <summary>0 ~ 19999 는 한 번 만든 문자열을 재사용 (GC 할당 없음)</summary>
        static string NumberString(int n)
        {
            if (n < 0 || n >= CacheSize) return n.ToString();
            return numberCache[n] ?? (numberCache[n] = n.ToString());
        }
    }
}
