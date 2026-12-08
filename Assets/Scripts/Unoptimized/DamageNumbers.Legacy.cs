#if PT_UNOPTIMIZED
// 최적화 전(Before) 코드 - PT_UNOPTIMIZED 일 때만 컴파일
using UnityEngine;

namespace ProfileTest
{
    public partial class DamageNumbers
    {
        /// <summary>
        /// [Before] 숫자마다 매 프레임 text 에 새 문자열(ToString + 연결)을 넣고 color 를 대입한다.
        /// -> 매 프레임 GC Alloc + Text 메시 재생성 + Canvas 재빌드 (Canvas.SendWillRenderCanvases / Canvas.BuildBatch).
        ///    동시 표시 상한도 없어서 광자포/관통으로 수백 개가 한꺼번에 뜨면 급격히 느려진다.
        /// </summary>
        void LegacyRefresh(DamageNumberView v, float alpha, float age)
        {
            v.MainCr.SetAlpha(1f);
            v.Main.text = v.Amount.ToString();
            var c = v.BaseColor;
            v.Main.color = new Color(c.r, c.g, c.b, alpha);
            if (!v.Crit) return;
            v.LabelCr.SetAlpha(1f);
            v.Label.text = "CRITICAL" + "!";
            v.Label.color = new Color(1f, 0.86f, 1f, alpha);
            float bk = Mathf.Clamp01(age / 0.35f);
            v.BurstCr.SetAlpha(1f);
            v.Burst.color = new Color(0.8f, 0.45f, 1f, (1f - bk) * 0.95f);
            v.Burst.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.3f, 1.7f, 1f - (1f - bk) * (1f - bk));
            v.Burst.rectTransform.localRotation = Quaternion.Euler(0f, 0f, v.Spin * age);
        }
    }
}
#endif
