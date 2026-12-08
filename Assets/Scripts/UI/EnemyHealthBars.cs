using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;

namespace ProfileTest
{
    /// <summary>
    /// 몬스터 머리 위 체력바. 이름/숫자 없이 타원형 검정 바탕 위에 빨간색으로 남은 체력만 표시한다.
    /// 화면 공간 Canvas 하나에 바를 미리 만들어 두고, 매 프레임 가까운 몬스터에게 나눠 준다 (몬스터마다 Canvas 를 만들지 않음).
    ///   - 거리 MaxDistance 이내, 화면 안에 있는 몬스터만 (최대 MaxBars 개)
    ///   - 체력 비율이 바뀔 때만 fillAmount 갱신 (UI 메시 재생성 최소화)
    ///   - 보스는 화면 위쪽 보스 체력바가 따로 있어서 제외
    /// 최적화 전(F8 끔) 에는 Enemy.Legacy.cs 의 몬스터별 World Space Canvas 가 같은 모양으로 대신 그린다.
    /// </summary>
    public class EnemyHealthBars : MonoBehaviour
    {
        public static EnemyHealthBars I { get; private set; }

        static readonly ProfilerMarker UpdateMarker = new ProfilerMarker("PT.EnemyHealthBars.Update");

        public const int MaxBars = 150;
        const float MaxDistance = 45f;
        public static readonly Vector2 BarSize = new Vector2(64f, 11f);
        public const float Border = 2f;
        public static readonly Color BackColor = new Color(0f, 0f, 0f, 0.85f);
        public static readonly Color FillColor = new Color(0.9f, 0.08f, 0.08f, 1f);

        sealed class Bar
        {
            public RectTransform Rect;
            public Image Fill;
            public float LastFill = -1f;
            public bool On;
        }

        Canvas canvas;
        RectTransform root;
        readonly List<Bar> bars = new List<Bar>(MaxBars);
        int shown;

        static Sprite ellipse;

        /// <summary>가장자리가 부드러운 흰색 타원 (Image 색으로 착색)</summary>
        public static Sprite Ellipse()
        {
            if (ellipse != null) return ellipse;
            const int w = 128, h = 24;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "UI_HpEllipse", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            float rx = w * 0.5f, ry = h * 0.5f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f - rx) / rx, dy = (y + 0.5f - ry) / ry;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);          // 1 = 타원 경계
                    float edge = 1.5f / ry;                            // 약 1.5px 안티앨리어싱
                    float a = Mathf.Clamp01((1f - d) / edge);
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            ellipse = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            ellipse.name = "UI_HpEllipse";
            return ellipse;
        }

        /// <summary>바 하나 (검정 타원 + 안쪽 빨간 타원, 왼쪽부터 채움). 레거시 World Space 버전도 같이 쓴다.</summary>
        public static Image BuildBar(Transform parent, out RectTransform rect)
        {
            var go = new GameObject("HpBar", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = BarSize;

            var bg = go.AddComponent<Image>();
            bg.sprite = Ellipse();
            bg.color = BackColor;
            bg.raycastTarget = false;

            var fillGo = new GameObject("Fill", typeof(RectTransform));
            fillGo.transform.SetParent(go.transform, false);
            var fill = fillGo.AddComponent<Image>();
            fill.sprite = Ellipse();
            fill.color = FillColor;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            fill.fillAmount = 1f;
            fill.raycastTarget = false;
            var frt = fill.rectTransform;
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
            frt.offsetMin = new Vector2(Border, Border); frt.offsetMax = new Vector2(-Border, -Border);
            return fill;
        }

        void Awake()
        {
            I = this;
            var go = new GameObject("EnemyHealthBars Canvas");
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 7;   // 오로라(5) 위, 데미지 숫자(8) 아래
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            root = go.GetComponent<RectTransform>();

            for (int i = 0; i < MaxBars; i++)
            {
                var b = new Bar();
                b.Fill = BuildBar(root, out b.Rect);
                b.Rect.gameObject.SetActive(false);
                bars.Add(b);
            }
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        void LateUpdate()
        {
            using (UpdateMarker.Auto())
            {
                int used = 0;
                var cam = PlayerController.I != null ? PlayerController.I.Cam : Camera.main;
                var em = EnemyManager.I;
                bool visible = cam != null && em != null && !PhotonCannon.InCinematic && !LegacyBarsActive;

                if (visible)
                {
                    Vector3 camPos = cam.transform.position;
                    float maxSq = MaxDistance * MaxDistance;
                    float sw = Screen.width, sh = Screen.height;
                    float scale = canvas.scaleFactor;
                    var list = em.Active;
                    for (int i = 0; i < list.Count && used < MaxBars; i++)
                    {
                        var e = list[i];
                        if (e == null || !e.Alive || e.Def.IsBoss || e.MaxHp <= 0) continue;
                        Vector3 head = e.transform.position;
                        head.y += e.Def.Height * e.Def.Scale + 0.35f;
                        if ((head - camPos).sqrMagnitude > maxSq) continue;
                        Vector3 sp = cam.WorldToScreenPoint(head);
                        if (sp.z < 0.5f || sp.x < -50f || sp.x > sw + 50f || sp.y < -50f || sp.y > sh + 50f) continue;

                        var b = bars[used++];
                        if (!b.On) { b.Rect.gameObject.SetActive(true); b.On = true; }
                        float size = Mathf.Clamp(14f / sp.z, 0.45f, 1.1f);
                        b.Rect.position = new Vector3(sp.x, sp.y, 0f);
                        b.Rect.localScale = new Vector3(size, size, 1f);
                        float f = Mathf.Clamp01((float)e.Hp / e.MaxHp);
                        f = Mathf.Round(f * 64f) / 64f;   // 미세한 변화로 메시를 다시 만들지 않게
                        if (f != b.LastFill) { b.Fill.fillAmount = f; b.LastFill = f; }
                    }
                }

                for (int i = used; i < shown; i++)
                {
                    var b = bars[i];
                    if (b.On) { b.Rect.gameObject.SetActive(false); b.On = false; }
                }
                shown = used;
            }
        }

        /// <summary>최적화 전 모드에서 몬스터별 World Space 체력바를 쓰는 중이면 이 화면 체력바는 숨긴다 (두 개가 겹치지 않게)</summary>
        static bool LegacyBarsActive
        {
            get
            {
#if PT_UNOPTIMIZED
                return !Opt.LightsAndCanvases;
#else
                return false;
#endif
            }
        }
    }
}
