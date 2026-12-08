using UnityEngine;

namespace ProfileTest
{
    /// <summary>콤보 오로라용 텍스처를 런타임에 생성 (흰색 + 알파, 색은 파티클/이미지 색으로 착색)</summary>
    public static class AuraTextures
    {
        static Texture2D wisp, sides;

        /// <summary>위로 갈수록 가늘어지며 일렁이는 불꽃 혀 하나 (파티클용)</summary>
        public static Texture2D Wisp()
        {
            if (wisp != null) return wisp;
            const int w = 64, h = 128;
            wisp = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "T_AuraWisp", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;                                   // 0 = 아래, 1 = 위
                float center = 0.5f + 0.12f * Mathf.Sin(v * 7.5f) * v;      // 휘어지는 중심선
                float width = Mathf.Lerp(0.30f, 0.04f, Mathf.Pow(v, 0.8f));  // 위로 갈수록 가늘게
                float along = Mathf.Clamp01(v / 0.18f) * Mathf.Clamp01((1f - v) / 0.45f);
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float d = Mathf.Abs(u - center) / width;
                    float body = Mathf.Exp(-d * d * 2.2f);
                    float core = Mathf.Exp(-d * d * 9f) * 0.5f;              // 가운데가 더 밝은 심지
                    float a = Mathf.Clamp01((body * 0.75f + core) * along);
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            }
            wisp.SetPixels32(px);
            wisp.Apply(true, true);
            return wisp;
        }

        /// <summary>
        /// 화면 좌우 가장자리에서 안쪽으로 날름거리는 불꽃 (세로로 이음매 없이 반복 → uv 스크롤로 피어오름)
        /// </summary>
        public static Texture2D Sides()
        {
            if (sides != null) return sides;
            const int w = 256, h = 256;
            sides = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "T_AuraSides", wrapMode = TextureWrapMode.Repeat };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w, v = (float)y / h;
                    float d = Mathf.Min(u, 1f - u);                         // 가까운 옆 가장자리까지 거리 (0 ~ 0.5)
                    // 가로로 촘촘하고 세로로 긴 노이즈 → 세로 불꽃 줄기
                    float n = 0.55f * Noise(u * 14f, v * 3f, 3) + 0.3f * Noise(u * 28f + 7f, v * 6f, 6) + 0.15f * Noise(u * 56f + 3f, v * 12f, 12);
                    float reach = 0.06f + 0.42f * n * n;                    // 불꽃이 안쪽으로 뻗는 길이
                    float a = Mathf.Clamp01(1f - d / reach);
                    a = Mathf.Pow(a, 1.4f) * (0.6f + 0.4f * n);
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a * 1.3f) * 255));
                }
            sides.SetPixels32(px);
            sides.Apply(false, true);
            return sides;
        }

        /// <summary>y 방향 주기 py 로 반복되는 값 노이즈</summary>
        static float Noise(float x, float y, int py)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Hash(xi, yi, py), b = Hash(xi + 1, yi, py), c = Hash(xi, yi + 1, py), d = Hash(xi + 1, yi + 1, py);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Hash(int x, int y, int py)
        {
            y = ((y % py) + py) % py;
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFF) / 65535f;
        }
    }
}
