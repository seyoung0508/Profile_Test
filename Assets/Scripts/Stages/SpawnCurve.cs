using UnityEngine;

namespace ProfileTest
{
    /// <summary>
    /// 시간 기반 지수 스폰 곡선.
    ///   스폰 속도  r(t) = r0 · e^(k·t)        (r0 = 0.4/s → 5분에 6/s, 15배)
    ///   동시 최대  M(t) = m0 · e^(k2·t)       (12 → 120 마리)
    ///   체력 배율  H(t) = 1 + 0.5·(t/T) + 0.35·(stage-1)
    /// 처음엔 띄엄띄엄 나오다가 시간이 지날수록 급격하게 늘어난다.
    /// </summary>
    public static class SpawnCurve
    {
        public const float StageSeconds = 300f;   // 5분 버티면 보스 등장
        public const float StartRate = 0.4f;
        public const float EndRate = 6f;
        public const int StartMaxAlive = 12;
        public const int EndMaxAlive = 120;
        public const float BossPhaseRate = 1.2f;  // 보스전 중 잡몹 스폰 속도 (고정)

        static readonly float K = Mathf.Log(EndRate / StartRate) / StageSeconds;
        static readonly float K2 = Mathf.Log((float)EndMaxAlive / StartMaxAlive) / StageSeconds;

        /// <summary>초당 스폰 수</summary>
        public static float Rate(float t) => StartRate * Mathf.Exp(K * Mathf.Clamp(t, 0f, StageSeconds));

        /// <summary>동시에 살아 있을 수 있는 최대 수</summary>
        public static int MaxAlive(float t) => Mathf.Min(EndMaxAlive, Mathf.RoundToInt(StartMaxAlive * Mathf.Exp(K2 * Mathf.Clamp(t, 0f, StageSeconds))));

        /// <summary>0초 ~ t초 동안 누적 스폰 수(상한이 없을 때) = r0/k · (e^(kt) - 1)</summary>
        public static float Cumulative(float t) => StartRate / K * (Mathf.Exp(K * Mathf.Clamp(t, 0f, StageSeconds)) - 1f);

        public static float HpMultiplier(float t, int stage) => 1f + 0.5f * Mathf.Clamp01(t / StageSeconds) + 0.35f * (stage - 1);

        /// <summary>시간대별 몬스터 구성: 초반 좀비 → 스켈레톤 → 유령 → 호박머리</summary>
        public static EnemyDef Pick(float t)
        {
            float r = Random.value;
            if (t > 150f && r < 0.04f) return EnemyDefs.Pumpkinhead;
            if (t > 90f && r < 0.30f) return EnemyDefs.Ghost;
            if (t > 30f && r < 0.55f) return EnemyDefs.Skeleton;
            return EnemyDefs.Zombie;
        }
    }
}
