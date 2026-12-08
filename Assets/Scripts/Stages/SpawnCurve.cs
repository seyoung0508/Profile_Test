using UnityEngine;

namespace ProfileTest
{
    /// <summary>
    /// 뱀파이어 서바이버식 시간 기반 지수 스폰 곡선: 처음엔 한산하다가 후반엔 화면을 뒤덮는다.
    ///   동시 최대  M(t) = 30 · e^(k·t)       (30 → 1분 61 → 2분 122 → 3분 246 → 4분 497 → 5분 1000 마리)
    ///   보충 속도  r(t) = 2 · e^(k2·t)       (2/s → 60/s)
    ///   포위 웨이브: 1:30 / 2:30 / 3:30 / 4:30 에 플레이어를 원형으로 둘러싸는 무리 (60 / 120 / 200 / 300)
    ///   1분마다 강화  체력 ×(1 + 0.45·분),  공격력 ×(1 + 0.15·분)
    ///   스테이지 배율  체력 ×1 / ×2 / ×3,  공격력 ×1 / ×1.2 / ×1.4,  방어력 +0 / +8 / +16 (레벨업 강화에 맞춘 값)
    /// 몬스터는 맵 가장자리가 아니라 플레이어 주변 22~38m (주로 시야 밖)에서 나타난다.
    /// </summary>
    public static class SpawnCurve
    {
        public const float StageSeconds = 300f;   // 5분 버티면 보스 등장
        public const int StartMaxAlive = 30;
        public const int EndMaxAlive = 1000;
        public const int HardCap = 1300;           // 포위 웨이브 포함 절대 상한
        public const float StartRate = 2f;
        public const float EndRate = 60f;
        public const int BossPhaseMaxAlive = 250; // 보스전 중 잡몹 상한 (보스 소환물은 별도)
        public const float BossPhaseRate = 12f;
        public const int SpawnPerFrame = 20;      // 한 프레임 최대 소환 수 (Instantiate 스파이크 완화)

        public const float SpawnMinDistance = 22f;
        public const float SpawnMaxDistance = 38f;

        /// <summary>포위 웨이브 (시각, 마리 수)</summary>
        public static readonly float[] HordeTimes = { 90f, 150f, 210f, 270f };
        public static readonly int[] HordeSizes = { 60, 120, 200, 300 };

        public const float HpPerMinute = 0.45f;
        public const float HpPerStage = 1.0f;
        public const int ArmorPerStage = 8;
        public const float DamagePerMinute = 0.15f;

        static readonly float K = Mathf.Log((float)EndMaxAlive / StartMaxAlive) / StageSeconds;   // 약 60초마다 2배
        static readonly float K2 = Mathf.Log(EndRate / StartRate) / StageSeconds;

        /// <summary>초당 보충 스폰 수</summary>
        public static float Rate(float t) => StartRate * Mathf.Exp(K2 * Mathf.Clamp(t, 0f, StageSeconds));

        /// <summary>동시에 살아 있을 수 있는 최대 수</summary>
        public static int MaxAlive(float t) => Mathf.Min(EndMaxAlive, Mathf.RoundToInt(StartMaxAlive * Mathf.Exp(K * Mathf.Clamp(t, 0f, StageSeconds))));

        /// <summary>경과한 분 (0 ~ 5). 1분마다 몬스터 강화 단계가 오른다</summary>
        public static int Minute(float t) => Mathf.Clamp(Mathf.FloorToInt(t / 60f), 0, 5);

        public static float HpMultiplier(float t, int stage) => (1f + HpPerMinute * Minute(t)) * (1f + HpPerStage * (stage - 1));

        /// <summary>일반 몬스터 방어력 추가치 (보스/소환수 제외)</summary>
        public static int ArmorBonus(int stage) => ArmorPerStage * (stage - 1);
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
