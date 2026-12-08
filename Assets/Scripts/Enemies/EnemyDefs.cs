using UnityEngine;

namespace ProfileTest
{
    public sealed class EnemyDef
    {
        public string Name;
        public string Model;            // Assets/Resources/Monsters/<Model>.fbx
        public string Material = "M_Monster";
        public int Hp;
        public float Speed;
        public bool Runs;               // true: Run 애니메이션, false: Walk
        public int Damage;
        public float AttackRange = 1.8f;
        public float AttackCooldown = 1.3f;
        public float Scale = 1f;
        public float Radius = 0.45f;
        public float Height = 1.9f;
        public float ModelYaw = 0f;     // 모델 정면 보정(필요시)
        public Color Tint = Color.white;

        // ---- 보스용
        public bool IsBoss;
        public string Title;            // 보스 체력바 이름
        public float CorpseSeconds = 2.2f;
        public int HitReactDamage = 30; // 이 이상 피해를 받으면 Hit 모션
        public bool HitboxAlongZ;       // 네발/다리 많은 보스: 캡슐을 앞뒤로 눕힘
        public float HitboxCenterY;     // HitboxAlongZ 일 때 캡슐 중심 높이
        public float HitboxCenterZ;
        public float HitboxLength;

        // ---- 특수 몬스터
        public bool NoDrops;            // 회복 아이템을 떨어뜨리지 않음 (보스가 소환한 미니 선인장)
        public bool SelfDestruct;       // 플레이어에게 가까워지면 자폭 (거미 여왕의 새끼)
        public float SelfDestructRadius = 3f;
        public bool Summoned;           // 보스 패턴으로 소환됨 (시간 배율 미적용)
    }

    public static class EnemyDefs
    {
        // ================================================================== Stage 1  황야 (Wasteland)

        /// <summary>사막에 버려진 해골 무법자 (Vuena 스켈레톤, 모래빛 틴트)</summary>
        public static readonly EnemyDef Skeleton = new EnemyDef
        {
            Name = "Skeleton", Model = "Skeleton",
            Hp = 45, Speed = 4.6f, Runs = true, Damage = 7, AttackCooldown = 0.9f, Height = 1.75f, Tint = new Color(1f, 0.9f, 0.72f),
        };

        /// <summary>거대 사막 전갈 (Tools~/blender/build_monsters.py)</summary>
        public static readonly EnemyDef Scorpion = new EnemyDef
        {
            Name = "Scorpion", Model = "Scorpion", Material = "M_Props",
            Hp = 55, Speed = 4.8f, Runs = true, Damage = 8, AttackRange = 2.0f, AttackCooldown = 1.0f,
            Scale = 1.1f, Radius = 0.5f, Height = 1.0f,
            HitboxAlongZ = true, HitboxCenterY = 0.55f, HitboxCenterZ = 0.15f, HitboxLength = 2.2f,
        };

        /// <summary>걸어다니는 작은 선인장 (보스 모델 축소)</summary>
        public static readonly EnemyDef Cactling = new EnemyDef
        {
            Name = "Cactling", Model = "Boss_Cactus", Material = "M_Props",
            Hp = 150, Speed = 2.3f, Runs = false, Damage = 14, AttackRange = 2.1f, AttackCooldown = 1.5f,
            Scale = 0.3f, Radius = 1.5f, Height = 6.4f, HitReactDamage = 60,
        };

        /// <summary>보스 선인장이 소환하는 분신: 가시폭탄(3개, 5 피해)을 쓰고 회복 아이템을 떨어뜨리지 않음</summary>
        public static readonly EnemyDef MiniCactus = new EnemyDef
        {
            Name = "MiniCactus", Model = "Boss_Cactus", Material = "M_Props",
            Hp = 400, Speed = 2.6f, Runs = false, Damage = 12, AttackRange = 2.1f, AttackCooldown = 1.5f,
            Scale = 0.32f, Radius = 1.5f, Height = 6.4f, HitReactDamage = 80, NoDrops = true, Summoned = true,
            Tint = new Color(1f, 0.85f, 0.85f),
        };

        // ================================================================== Stage 2  버려진 숲 (Abandoned Forest)

        /// <summary>숲에 버려진 시체 (Vuena 좀비)</summary>
        public static readonly EnemyDef Zombie = new EnemyDef
        {
            Name = "Zombie", Model = "Zombie", Material = "M_Zombie",
            Hp = 70, Speed = 2.4f, Runs = false, Damage = 10, Tint = new Color(0.8f, 1f, 0.8f),
        };

        public static readonly EnemyDef Wolf = new EnemyDef
        {
            Name = "Wolf", Model = "Wolf", Material = "M_Props",
            Hp = 50, Speed = 5.8f, Runs = true, Damage = 8, AttackRange = 2.0f, AttackCooldown = 0.9f,
            Scale = 1.15f, Radius = 0.4f, Height = 1.35f,
            HitboxAlongZ = true, HitboxCenterY = 0.9f, HitboxCenterZ = 0.0f, HitboxLength = 2.4f,
        };

        public static readonly EnemyDef Boar = new EnemyDef
        {
            Name = "Boar", Model = "Boar", Material = "M_Props",
            Hp = 170, Speed = 3.8f, Runs = true, Damage = 16, AttackRange = 2.2f, AttackCooldown = 1.4f,
            Scale = 1.2f, Radius = 0.5f, Height = 1.3f, HitReactDamage = 60,
            HitboxAlongZ = true, HitboxCenterY = 0.75f, HitboxCenterZ = 0.1f, HitboxLength = 2.3f,
        };

        /// <summary>숲의 원혼 (Vuena 유령)</summary>
        public static readonly EnemyDef Ghost = new EnemyDef
        {
            Name = "Ghost", Model = "Ghost",
            Hp = 55, Speed = 3.6f, Runs = false, Damage = 12, Height = 1.8f, Tint = new Color(0.8f, 0.9f, 1f),
        };

        // ================================================================== Stage 3  외계 행성 (Alien Planet)

        public static readonly EnemyDef Crawler = new EnemyDef
        {
            Name = "Crawler", Model = "Crawler", Material = "M_Props",
            Hp = 80, Speed = 4.3f, Runs = true, Damage = 11, AttackRange = 2.1f, AttackCooldown = 1.1f,
            Scale = 1.1f, Radius = 0.55f, Height = 1.4f,
            HitboxAlongZ = true, HitboxCenterY = 0.95f, HitboxCenterZ = -0.35f, HitboxLength = 2.7f,
        };

        /// <summary>외계 보스의 어린 개체 (보스 모델 축소)</summary>
        public static readonly EnemyDef Spiderling = new EnemyDef
        {
            Name = "Spiderling", Model = "Boss_Alien", Material = "M_Props",
            Hp = 35, Speed = 6.2f, Runs = true, Damage = 6, AttackRange = 1.8f, AttackCooldown = 0.8f,
            Scale = 0.22f, Radius = 1.8f, Height = 4.6f, Tint = new Color(1f, 0.9f, 1f),
            HitboxAlongZ = true, HitboxCenterY = 3.3f, HitboxCenterZ = -0.9f, HitboxLength = 6.6f,
        };

        public static readonly EnemyDef AlienBrute = new EnemyDef
        {
            Name = "AlienBrute", Model = "Boss_Alien", Material = "M_Props",
            Hp = 450, Speed = 3.2f, Runs = false, Damage = 22, AttackRange = 2.8f, AttackCooldown = 1.6f,
            Scale = 0.45f, Radius = 1.8f, Height = 4.6f, HitReactDamage = 80, Tint = new Color(0.8f, 1f, 0.85f),
            HitboxAlongZ = true, HitboxCenterY = 3.3f, HitboxCenterZ = -0.9f, HitboxLength = 6.6f,
        };

        /// <summary>거미 여왕의 새끼: 체력 1, 플레이어 근처에서 자폭(20 피해 + 독). 5% 회복 아이템 드랍</summary>
        public static readonly EnemyDef Brood = new EnemyDef
        {
            Name = "Brood", Model = "Boss_Alien", Material = "M_Props",
            Hp = 1, Speed = 7.2f, Runs = true, Damage = 20, AttackRange = 2.0f, AttackCooldown = 99f,
            Scale = 0.15f, Radius = 1.8f, Height = 4.6f, SelfDestruct = true, SelfDestructRadius = 3f, Summoned = true,
            Tint = new Color(1f, 0.7f, 1f), CorpseSeconds = 1.2f,
            HitboxAlongZ = true, HitboxCenterY = 3.3f, HitboxCenterZ = -0.9f, HitboxLength = 6.6f,
        };

        // ================================================================== bosses (Tools~/blender/build_bosses.py)

        /// <summary>Stage 1 황야: 거대 선인장 괴물 (키 6.5m) - 가시폭탄 / 사막에 물을 / 미니 선인장 소환</summary>
        public static readonly EnemyDef BossCactus = new EnemyDef
        {
            Name = "BossCactus", Model = "Boss_Cactus", Material = "M_Props", Title = "사구아로스, 가시의 왕",
            Hp = 7000, Speed = 3.4f, Runs = false, Damage = 30, AttackRange = 4.6f, AttackCooldown = 1.9f,
            Radius = 1.3f, Height = 6.4f, IsBoss = true, CorpseSeconds = 6f, HitReactDamage = 400,
        };

        /// <summary>Stage 2 버려진 숲: 산군(山君) - 돌진+물어뜯기 / 울부짖기 / 앞발 치기</summary>
        public static readonly EnemyDef BossTiger = new EnemyDef
        {
            Name = "BossTiger", Model = "Boss_Tiger", Material = "M_Props", Title = "산군 (山君), 산의 주인",
            Hp = 10000, Speed = 6.8f, Runs = true, Damage = 34, AttackRange = 4.8f, AttackCooldown = 1.6f,
            Radius = 1.4f, Height = 3.8f, IsBoss = true, CorpseSeconds = 6f, HitReactDamage = 400,
            HitboxAlongZ = true, HitboxCenterY = 2.3f, HitboxCenterZ = 0.7f, HitboxLength = 6.4f,
        };

        /// <summary>Stage 3 외계 행성: 거미 여왕 - 거미줄 / 새끼 100마리 / 독 웅덩이</summary>
        public static readonly EnemyDef BossAlien = new EnemyDef
        {
            Name = "BossAlien", Model = "Boss_Alien", Material = "M_Props", Title = "제노매트리아크, 거미 여왕",
            Hp = 14000, Speed = 4.6f, Runs = false, Damage = 40, AttackRange = 5.2f, AttackCooldown = 1.7f,
            Radius = 1.8f, Height = 4.6f, IsBoss = true, CorpseSeconds = 6f, HitReactDamage = 400,
            HitboxAlongZ = true, HitboxCenterY = 3.3f, HitboxCenterZ = -0.9f, HitboxLength = 6.6f,
        };

        /// <summary>스테이지별 일반 몬스터 (맵 컨셉 통일)</summary>
        public static readonly EnemyDef[][] StageRegular =
        {
            new[] { Skeleton, Scorpion, Cactling },
            new[] { Zombie, Wolf, Boar, Ghost },
            new[] { Crawler, Spiderling, AlienBrute },
        };

        public static readonly EnemyDef[] Bosses = { BossCactus, BossTiger, BossAlien };

        /// <summary>풀(템플릿)을 만들 전체 목록</summary>
        public static readonly EnemyDef[] All =
        {
            Skeleton, Scorpion, Cactling, MiniCactus,
            Zombie, Wolf, Boar, Ghost,
            Crawler, Spiderling, AlienBrute, Brood,
            BossCactus, BossTiger, BossAlien,
        };
    }
}
