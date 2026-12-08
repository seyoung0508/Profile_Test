using UnityEngine;

namespace ProfileTest
{
    /// <summary>
    /// HUD 폰트. 한글 메시지(남은시간, 보스 경고 등)를 위해 Resources/Fonts 의 나눔고딕(서브셋, OFL)을 쓰고,
    /// 없으면 OS 한글 폰트 → 기본 LegacyRuntime 순으로 대체한다.
    /// </summary>
    public static class GameFont
    {
        static Font cached;

        public static Font Get()
        {
            if (cached != null) return cached;
            cached = Resources.Load<Font>("Fonts/NanumGothicBold_KR");
            if (cached == null)
            {
                try
                {
                    cached = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "AppleGothic", "Noto Sans CJK KR", "NanumGothic", "Arial" }, 32);
                }
                catch (System.Exception) { cached = null; }
            }
            if (cached == null) cached = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return cached;
        }
    }
}
