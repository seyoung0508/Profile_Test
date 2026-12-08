using UnityEngine;

namespace ProfileTest
{
    /// <summary>상태이상 화면 효과용 텍스처를 런타임에 생성 (외부 에셋 없음)</summary>
    public static class StatusTextures
    {
        static Texture2D vignette, droplets;

        /// <summary>가운데 투명, 가장자리로 갈수록 진해지는 테두리 (흰색, Image 색으로 착색)</summary>
        public static Texture2D Vignette()
        {
            if (vignette != null) return vignette;
            const int w = 256, h = 144;
            vignette = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "T_StatusVignette", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f) / w * 2f - 1f, dy = (y + 0.5f) / h * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx * 0.85f + dy * dy * 1.1f);
                    float a = Mathf.Clamp01((r - 0.55f) / 0.6f);
                    a = a * a * (3f - 2f * a);
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            vignette.SetPixels32(px);
            vignette.Apply(false, true);
            return vignette;
        }

        /// <summary>화면에 맺힌 물방울 + 흘러내린 자국 (세로 반복)</summary>
        public static Texture2D Droplets()
        {
            if (droplets != null) return droplets;
            const int w = 512, h = 288;
            droplets = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "T_WetDroplets", wrapMode = TextureWrapMode.Repeat };
            var a = new float[w * h];
            var rng = new System.Random(1234);
            for (int i = 0; i < 160; i++)
            {
                float cx = (float)rng.NextDouble() * w, cy = (float)rng.NextDouble() * h;
                float rad = 3f + (float)rng.NextDouble() * (i < 20 ? 18f : 8f);
                bool trail = rng.NextDouble() < 0.35;
                float trailLen = trail ? rad * (3f + (float)rng.NextDouble() * 6f) : 0f;
                int x0 = (int)(cx - rad - 2), x1 = (int)(cx + rad + 2);
                int y0 = (int)(cy - rad - 2), y1 = (int)(cy + rad + trailLen + 2);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        int wx = ((x % w) + w) % w, wy = ((y % h) + h) % h;
                        float dx = x - cx, dy = y - cy;
                        float d = Mathf.Sqrt(dx * dx + dy * dy) / rad;
                        float v = 0f;
                        if (d < 1f)
                        {
                            // 가장자리가 진하고 가운데는 맑은 물방울 + 하이라이트
                            v = Mathf.Lerp(0.25f, 0.85f, Mathf.Pow(d, 3f));
                            float hx = dx / rad + 0.35f, hy = dy / rad + 0.35f;
                            if (hx * hx + hy * hy < 0.06f) v = 1f;
                        }
                        if (trail && dy > 0f && dy < trailLen)
                        {
                            float width = rad * 0.35f * (1f - dy / trailLen);
                            if (Mathf.Abs(dx) < width) v = Mathf.Max(v, 0.35f * (1f - Mathf.Abs(dx) / Mathf.Max(0.5f, width)));
                        }
                        int idx = wy * w + wx;
                        if (v > a[idx]) a[idx] = v;
                    }
            }
            var px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++)
            {
                // 가장자리 쪽에 물기가 더 많이 남도록
                int x = i % w, y = i / w;
                float ex = Mathf.Abs(x / (float)w * 2f - 1f), ey = Mathf.Abs(y / (float)h * 2f - 1f);
                float film = Mathf.Clamp01(Mathf.Max(ex, ey) - 0.55f) * 0.5f;
                px[i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a[i] + film) * 255));
            }
            droplets.SetPixels32(px);
            droplets.Apply(true, true);
            return droplets;
        }
    }
}
