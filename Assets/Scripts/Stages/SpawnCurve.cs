using UnityEngine;

namespace ProfileTest
{
    /// <summary>
    /// 시간 기반 지수 스폰 곡선.
    ///   시작 시 150마리를 한꺼번에 투입한 뒤
    ///   동시 최대  M(t) = 150 · e^(k·t)       (150 → 5분에 320 마리)
    ///   보충 속도  r(t) = r0 · e^(k2·t)       (3/s → 16/s)
    ///   1분마다 강화  체력 ×(1 + 0.25·분),  공격력 ×(1 + 0.15·분)   (스테이지마다 추가 배율)
    /// 처음부터 많고, 시간이 지날수록 지수함수로 더 많아지고 더 강해진다.
    /// </summary>
    public static class SpawnCurve
    {
        public const float StageSeconds = 300f;   // 5분 버티면 보스 등장
        public const int InitialCount = 150;      // 스테이지 시작 시 투입되는 몬스터 수
        public const int InitialPerFrame = 25;    // 시작 투입을 여러 프레임에 나눔 (Instantiate 스파이크 완화)
        public const int StartMaxAlive = 150;
        public const int EndMaxAlive = 320;
        public const float StartRate = 3f;
        public const float EndRate = 16f;
        public const int BossPhaseMaxAlive = 120; // 보스전 중 잡몹 상한 (보스 소환물은 별도)
        public const float BossPhaseRate = 4f;

        public const float HpPerMinute = 0.25f;
        public const float DamagePerMinute = 0.15f;

        static readonly float K = Mathf.Log((float)EndMaxAlive / StartMaxAlive) / StageSeconds;
        static readonly float K2 = Mathf.Log(EndRate / StartRate) / StageSeconds;

        /// <summary>초당 보충 스폰 수</summary>
        public static float Rate(float t) => StartRate * Mathf.Exp(K2 * Mathf.Clamp(t, 0f, StageSeconds));

        /// <summary>동시에 살아 있을 수 있는 최대 수</summary>
        public static int MaxAlive(float t) => Mathf.Min(EndMaxAlive, Mathf.RoundToInt(StartMaxAlive * Mathf.Exp(K * Mathf.Clamp(t, 0f, StageSeconds))));

        /// <summary>경과한 분 (0 ~ 5). 1분마다 몬스터 강화 단계가 오른다</summary>
        public static int Minute(float t) => Mathf.Clamp(Mathf.FloorToInt(t / 60f), 0, 5);

        public static float HpMultiplier(float t, int stage) => (1f + HpPerMinute * Minute(t)) * (1f + 0.3f * (stage - 1));
        public static float DamageMultiplier(float t, int stage) => (1f + DamagePerMinute * Minute(t)) * (1f + 0.2f * (stage - 1));

        /// <summary>스테이지(맵) 컨셉에 맞는 일반 몬스터 구성</summary>
        public static EnemyDef Pick(float t, int stageIndex)
        {
            float r = Random.value;
            switch (stageIndex)
            {
                case 0: // 황야: 해골 무법자 → 사막 전갈 → 걸어다니는 선인장
                    if (t > 60f && r < 0.14f) return EnemyDefs.Cactling;
                    if (r < 0.55f) return EnemyDefs.Scorpion;
                    return EnemyDefs.Skeleton;
                case 1: // 버려진 숲: 좀비 → 늑대 → 멧돼지 → 원혼
                    if (t > 90f && r < 0.08f) return EnemyDefs.Ghost;
                    if (t > 60f && r < 0.22f) return EnemyDefs.Boar;
                    if (t > 15f && r < 0.6f) return EnemyDefs.Wolf;
                    return EnemyDefs.Zombie;
                default: // 외계 행성: 크롤러 → 어린 거미 → 성체 외계 생물
                    if (t > 90f && r < 0.07f) return EnemyDefs.AlienBrute;
                    if (r < 0.4f) return EnemyDefs.Spiderling;
                    return EnemyDefs.Crawler;
            }
        }
    }
}
