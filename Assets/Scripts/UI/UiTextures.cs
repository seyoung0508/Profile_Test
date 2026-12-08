using UnityEngine;

namespace ProfileTest
{
    /// <summary>
    /// 레벨업 카드 / 치명타 효과용 텍스처를 런타임에 그린다 (외부 에셋 없음, 흰색 + 알파 → Image 색으로 착색).
    /// 아이콘: 공격력(검), 관통(고리를 꿰뚫는 화살), 생명력 흡수(핏방울), 치명타 확률(조준경), 치명타 피해(별 폭발)
    /// </summary>
    public static class UiTextures
    {
        static Sprite rounded, roundedOutline;
        static Texture2D starburst;
        static readonly Texture2D[] icons = new Texture2D[5];

        // ------------------------------------------------------------------ 카드 배경 (9-slice)

        /// <summary>둥근 모서리 사각형 (Image.type = Sliced)</summary>
        public static Sprite Rounded()
        {
            if (rounded == null) rounded = MakeRounded("UI_Rounded", false);
            return rounded;
        }

        /// <summary>둥근 모서리 테두리만</summary>
        public static Sprite RoundedOutline()
        {
            if (roundedOutline == null) roundedOutline = MakeRounded("UI_RoundedOutline", true);
            return roundedOutline;
        }

        static Sprite MakeRounded(string name, bool outline)
        {
            const int s = 64; const float r = 18f, line = 4f;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    // 모서리 원까지의 부호 거리
                    float cx = Mathf.Clamp(x + 0.5f, r, s - r), cy = Mathf.Clamp(y + 0.5f, r, s - r);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy)) - r;
                    float a = Mathf.Clamp01(0.5f - d);
                    if (outline) a *= Mathf.Clamp01(d + line + 0.5f);
                    px[y * s + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(24, 24, 24, 24));
        }

        // ------------------------------------------------------------------ 치명타 폭발

        /// <summary>뾰족한 빛줄기 12개 + 가운데 광 (치명타 숫자 뒤)</summary>
        public static Texture2D Starburst()
        {
            if (starburst != null) return starburst;
            const int s = 128;
            starburst = new Texture2D(s, s, TextureFormat.RGBA32, true) { name = "T_CritBurst", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = (x + 0.5f) / s * 2f - 1f, dy = (y + 0.5f) / s * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float rays = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 6f)), 18f);                 // 12 갈래
                    float rays2 = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 6f + 0.26f)), 40f) * 0.6f;  // 사이사이 가는 줄기
                    float len = 1f - r;
                    float a = Mathf.Max(rays, rays2) * Mathf.Clamp01(len * 1.6f) + Mathf.Exp(-r * r * 9f) * 0.9f;
                    a *= Mathf.Clamp01(len * 6f);
                    px[y * s + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255));
                }
            starburst.SetPixels32(px);
            starburst.Apply(true, true);
            return starburst;
        }

        // ------------------------------------------------------------------ 강화 아이콘

        public static Texture2D Icon(UpgradeId id)
        {
            int i = (int)id;
            if (icons[i] != null) return icons[i];
            const int s = 128, ss = 3;   // 3x3 슈퍼샘플링 안티에일리어싱
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, true) { name = "T_Icon_" + id, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    int hit = 0;
                    for (int sy = 0; sy < ss; sy++)
                        for (int sx = 0; sx < ss; sx++)
                        {
                            float u = (x + (sx + 0.5f) / ss) / s, v = (y + (sy + 0.5f) / ss) / s;
                            if (Inside(id, u, v)) hit++;
                        }
                    px[y * s + x] = new Color32(255, 255, 255, (byte)(255 * hit / (ss * ss)));
                }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            icons[i] = tex;
            return tex;
        }

        static bool Inside(UpgradeId id, float u, float v)
        {
            switch (id)
            {
                case UpgradeId.Attack:
                {
                    // 45도 기울인 검
                    Vector2 p = Rotate(new Vector2(u, v), new Vector2(0.5f, 0.5f), -45f);
                    if (Seg(p, new Vector2(0.5f, 0.36f), new Vector2(0.5f, 0.8f)) < 0.065f) return true;          // 칼날
                    if (Tri(p, new Vector2(0.435f, 0.8f), new Vector2(0.565f, 0.8f), new Vector2(0.5f, 0.93f))) return true; // 칼끝
                    if (Seg(p, new Vector2(0.3f, 0.34f), new Vector2(0.7f, 0.34f)) < 0.04f) return true;          // 코등이
                    if (Seg(p, new Vector2(0.5f, 0.14f), new Vector2(0.5f, 0.32f)) < 0.035f) return true;         // 손잡이
                    return Circle(p, new Vector2(0.5f, 0.11f)) < 0.055f;                                         // 폼멜
                }
                case UpgradeId.Pierce:
                {
                    var p = new Vector2(u, v);
                    if (Seg(p, new Vector2(0.08f, 0.5f), new Vector2(0.86f, 0.5f)) < 0.032f) return true;          // 화살대
                    if (Tri(p, new Vector2(0.95f, 0.5f), new Vector2(0.76f, 0.62f), new Vector2(0.76f, 0.38f))) return true; // 촉
                    if (Seg(p, new Vector2(0.08f, 0.5f), new Vector2(0.0f, 0.6f)) < 0.025f) return true;          // 깃
                    if (Seg(p, new Vector2(0.08f, 0.5f), new Vector2(0.0f, 0.4f)) < 0.025f) return true;
                    float r1 = Circle(p, new Vector2(0.36f, 0.5f)), r2 = Circle(p, new Vector2(0.6f, 0.5f));
                    return Mathf.Abs(r1 - 0.15f) < 0.03f || Mathf.Abs(r2 - 0.15f) < 0.03f;                       // 꿰뚫린 고리 2개
                }
                case UpgradeId.Lifesteal:
                {
                    // 핏방울 (아래 원 + 위 뾰족) 안에 하이라이트 구멍
                    var p = new Vector2(u, v);
                    var c = new Vector2(0.5f, 0.38f);
                    const float r = 0.27f;
                    if (Circle(p, new Vector2(0.42f, 0.33f)) < 0.07f) return false;
                    if (Circle(p, c) < r) return true;
                    if (v < c.y || v > 0.92f) return false;
                    float k = (v - c.y) / (0.92f - c.y);
                    float half = r * Mathf.Pow(1f - k, 1.3f) * (k < 0.18f ? Mathf.Lerp(1f, 0.92f, k / 0.18f) : 0.92f);
                    return Mathf.Abs(u - 0.5f) < half;
                }
                case UpgradeId.CritChance:
                {
                    // 조준경: 고리 + 십자 눈금 + 가운데 점
                    var p = new Vector2(u, v);
                    var c = new Vector2(0.5f, 0.5f);
                    float d = Circle(p, c);
                    if (Mathf.Abs(d - 0.3f) < 0.035f) return true;
                    if (d < 0.06f) return true;
                    if (Seg(p, new Vector2(0.5f, 0.06f), new Vector2(0.5f, 0.3f)) < 0.032f) return true;
                    if (Seg(p, new Vector2(0.5f, 0.7f), new Vector2(0.5f, 0.94f)) < 0.032f) return true;
                    if (Seg(p, new Vector2(0.06f, 0.5f), new Vector2(0.3f, 0.5f)) < 0.032f) return true;
                    return Seg(p, new Vector2(0.7f, 0.5f), new Vector2(0.94f, 0.5f)) < 0.032f;
                }
                default: // CritDamage
                {
                    // 8각 별 폭발
                    float dx = u - 0.5f, dy = v - 0.5f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx) + Mathf.PI / 8f;
                    float t = Mathf.Abs(Mathf.Repeat(ang / (Mathf.PI / 4f), 1f) * 2f - 1f);   // 0 = 꼭짓점, 1 = 오목
                    float lim = Mathf.Lerp(0.46f, 0.2f, Mathf.Pow(t, 0.7f));
                    if (r < 0.1f) return false;   // 가운데 구멍
                    return r < lim;
                }
            }
        }

        static Vector2 Rotate(Vector2 p, Vector2 c, float deg)
        {
            float a = deg * Mathf.Deg2Rad, cs = Mathf.Cos(a), sn = Mathf.Sin(a);
            Vector2 d = p - c;
            return c + new Vector2(d.x * cs - d.y * sn, d.x * sn + d.y * cs);
        }

        static float Circle(Vector2 p, Vector2 c) => Vector2.Distance(p, c);

        static float Seg(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        static bool Tri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross(p, a, b), d2 = Cross(p, b, c), d3 = Cross(p, c, a);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }

        static float Cross(Vector2 p, Vector2 a, Vector2 b) => (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
    }
}
