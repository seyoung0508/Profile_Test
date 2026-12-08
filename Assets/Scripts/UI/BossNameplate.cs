using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;

namespace ProfileTest
{
    /// <summary>
    /// 보스 머리 위 명찰. 양 끝이 뿔처럼 위아래로 휘어진 장식 현판(검붉은 바탕 + 금색 테두리 + 아래쪽 가시 장식)에
    /// 보스 이름을 금색 글씨로 띄운다. 화면 공간 Canvas 하나, 보스 머리 위 월드 위치를 매 프레임 화면으로 투영한다.
    /// 멀리 있어도 보이도록 거리 축소에 하한을 두고, 화면 밖이면 숨긴다.
    /// </summary>
    public class BossNameplate : MonoBehaviour
    {
        static readonly ProfilerMarker UpdateMarker = new ProfilerMarker("PT.BossNameplate.Update");

        static readonly Vector2 PlateSize = new Vector2(420f, 105f);
        const float HeadGap = 3f;          // 머리 위 여백 (m)

        Canvas canvas;
        RectTransform plate;
        Text label;
        CanvasGroup group;
        Enemy shownFor;
        float alpha;

        static Sprite plateSprite;

        void Awake()
        {
            var go = new GameObject("BossNameplate Canvas");
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 7;   // 데미지 숫자(8), HUD(10) 아래
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            var pgo = new GameObject("Plate", typeof(RectTransform));
            pgo.transform.SetParent(go.transform, false);
            plate = pgo.GetComponent<RectTransform>();
            plate.sizeDelta = PlateSize;
            plate.pivot = new Vector2(0.5f, 0f);
            group = pgo.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            var img = pgo.AddComponent<Image>();
            img.sprite = PlateSprite();
            img.raycastTarget = false;

            var tgo = new GameObject("Name", typeof(RectTransform));
            tgo.transform.SetParent(pgo.transform, false);
            label = tgo.AddComponent<Text>();
            label.font = GameFont.Get();
            label.fontSize = 38;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.color = new Color(1f, 0.86f, 0.45f);
            label.raycastTarget = false;
            var outline = tgo.AddComponent<Outline>();
            outline.effectColor = new Color(0.12f, 0f, 0f, 1f);
            outline.effectDistance = new Vector2(2f, -2f);
            var lrt = label.rectTransform;
            lrt.anchorMin = new Vector2(0.2f, 0.26f); lrt.anchorMax = new Vector2(0.8f, 0.76f);
            lrt.offsetMin = Vector2.zero; lrt.offsetMax = Vector2.zero;

            pgo.SetActive(false);
        }

        void LateUpdate()
        {
            using (UpdateMarker.Auto())
            {
                var gm = GameManager.I;
                var boss = gm != null ? gm.Boss : null;
                var cam = PlayerController.I != null ? PlayerController.I.Cam : Camera.main;

                bool want = boss != null && boss.Alive && cam != null && !PhotonCannon.InCinematic;
                Vector3 sp = Vector3.zero;
                if (want)
                {
                    Vector3 head = boss.transform.position + Vector3.up * (boss.Def.Height * boss.Def.Scale + HeadGap);
                    sp = cam.WorldToScreenPoint(head);
                    if (sp.z < 1f || sp.x < -300f || sp.x > Screen.width + 300f || sp.y < -200f || sp.y > Screen.height + 300f) want = false;
                }

                // 나타날 때/죽을 때 부드럽게
                alpha = Mathf.MoveTowards(alpha, want ? 1f : 0f, Time.unscaledDeltaTime * 4f);
                if (alpha <= 0f)
                {
                    if (plate.gameObject.activeSelf) plate.gameObject.SetActive(false);
                    return;
                }
                if (!plate.gameObject.activeSelf) plate.gameObject.SetActive(true);
                group.alpha = alpha;

                if (boss != null && boss != shownFor)
                {
                    shownFor = boss;
                    label.text = !string.IsNullOrEmpty(boss.Def.PlateName) ? boss.Def.PlateName : boss.Def.Title;
                }
                if (want)
                {
                    float scale = Mathf.Clamp(45f / sp.z, 0.55f, 1.3f);   // 멀어도 0.55배 아래로는 줄지 않음
                    plate.position = new Vector3(sp.x, sp.y, 0f);
                    plate.localScale = new Vector3(scale, scale, 1f);
                }
            }
        }

        // ------------------------------------------------------------------ 명찰 텍스처

        /// <summary>
        /// 현판 모양 (가로 512 x 세로 128). 가운데 띠 + 양 끝 위로 휘어 올라간 뿔 + 아래로 뻗은 갈고리 + 아래 가장자리 가시.
        /// 다각형 안쪽은 위가 붉고 아래로 갈수록 검은 그라데이션, 가장자리에는 금색 테두리와 검은 외곽선.
        /// </summary>
        public static Sprite PlateSprite()
        {
            if (plateSprite != null) return plateSprite;
            const int W = 512, H = 128;
            var poly = BuildOutline();
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { name = "UI_BossNameplate", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[W * H];
            var top = new Color(0.42f, 0.05f, 0.04f);
            var bottom = new Color(0.08f, 0.0f, 0.0f);
            var gold = new Color(1f, 0.78f, 0.32f);
            var goldDark = new Color(0.62f, 0.38f, 0.08f);
            var edgeDark = new Color(0.05f, 0.0f, 0.0f);
            const float goldW = 4.5f, darkW = 2f, aa = 1.2f;

            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    var p = new Vector2((x + 0.5f), (y + 0.5f));
                    bool inside = Inside(poly, p, W, H);
                    float d = EdgeDistance(poly, p, W, H);
                    float sd = inside ? -d : d;   // 음수 = 안쪽

                    Color c;
                    float a;
                    if (sd > darkW) { px[y * W + x] = new Color32(0, 0, 0, 0); continue; }
                    if (sd > 0f) { c = edgeDark; a = Mathf.Clamp01((darkW - sd) / aa); }
                    else if (-sd < goldW)
                    {
                        float k = -sd / goldW;                                   // 0 = 바깥쪽, 1 = 안쪽
                        c = Color.Lerp(gold, goldDark, Mathf.Abs(k - 0.35f) * 1.4f);
                        a = 1f;
                    }
                    else
                    {
                        float v = y / (float)(H - 1);
                        c = Color.Lerp(bottom, top, Mathf.SmoothStep(0.15f, 0.85f, v));
                        // 안쪽 금색 실선 하나 더 (장식)
                        if (Mathf.Abs(-sd - goldW - 5f) < 0.8f) c = Color.Lerp(c, gold, 0.55f);
                        a = 1f;
                    }
                    px[y * W + x] = new Color32((byte)(c.r * 255f), (byte)(c.g * 255f), (byte)(c.b * 255f), (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            plateSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0f), 100f);
            plateSprite.name = "UI_BossNameplate";
            return plateSprite;
        }

        /// <summary>왼쪽 절반 외곽선(정규화 좌표, y 위쪽 +)을 그리고 오른쪽은 좌우 반전해서 이어 붙인다.</summary>
        static List<Vector2> BuildOutline()
        {
            // 위 가장자리 가운데 -> 왼쪽 뿔 -> 왼쪽 갈고리 -> 아래 가장자리 가시 -> 아래 가운데
            var left = new List<Vector2>
            {
                new Vector2(0.50f, 0.74f),
                new Vector2(0.24f, 0.74f),
                new Vector2(0.205f, 0.77f),
                new Vector2(0.18f, 0.83f),   // 뿔이 솟기 시작
                new Vector2(0.13f, 0.90f),
                new Vector2(0.075f, 0.95f),
                new Vector2(0.02f, 0.985f),  // 위 뿔 끝
                new Vector2(0.06f, 0.90f),
                new Vector2(0.085f, 0.80f),
                new Vector2(0.10f, 0.68f),   // 안쪽으로 휘어 들어오는 곡선
                new Vector2(0.10f, 0.55f),
                new Vector2(0.085f, 0.43f),
                new Vector2(0.06f, 0.30f),
                new Vector2(0.03f, 0.18f),   // 아래 갈고리 끝
                new Vector2(0.075f, 0.22f),
                new Vector2(0.115f, 0.25f),
                new Vector2(0.135f, 0.15f),  // 가시 1
                new Vector2(0.15f, 0.25f),
                new Vector2(0.17f, 0.10f),   // 가시 2 (가장 김)
                new Vector2(0.19f, 0.25f),
                new Vector2(0.21f, 0.17f),   // 가시 3
                new Vector2(0.225f, 0.26f),
                new Vector2(0.50f, 0.26f),
            };
            var poly = new List<Vector2>(left);
            // 오른쪽: 아래 가운데에서 거꾸로 올라가며 좌우 반전
            for (int i = left.Count - 2; i >= 1; i--) poly.Add(new Vector2(1f - left[i].x, left[i].y));
            return poly;
        }

        static bool Inside(List<Vector2> poly, Vector2 p, int w, int h)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                Vector2 a = new Vector2(poly[i].x * w, poly[i].y * h), b = new Vector2(poly[j].x * w, poly[j].y * h);
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside;
        }

        static float EdgeDistance(List<Vector2> poly, Vector2 p, int w, int h)
        {
            float best = float.MaxValue;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                Vector2 a = new Vector2(poly[i].x * w, poly[i].y * h), b = new Vector2(poly[j].x * w, poly[j].y * h);
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
                float d = (a + ab * t - p).sqrMagnitude;
                if (d < best) best = d;
            }
            return Mathf.Sqrt(best);
        }
    }
}
