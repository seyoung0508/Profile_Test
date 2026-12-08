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
    }

    public static class EnemyDefs
    {
        public static readonly EnemyDef Zombie = new EnemyDef
        {
            Name = "Zombie", Model = "Zombie", Material = "M_Zombie",
            Hp = 70, Speed = 2.4f, Runs = false, Damage = 10, Tint = new Color(0.8f, 1f, 0.8f),
        };

        public static readonly EnemyDef Skeleton = new EnemyDef
        {
            Name = "Skeleton", Model = "Skeleton",
            Hp = 45, Speed = 5.0f, Runs = true, Damage = 7, AttackCooldown = 0.9f, Height = 1.75f, Tint = new Color(1f, 1f, 0.9f),
        };

        public static readonly EnemyDef Ghost = new EnemyDef
        {
            Name = "Ghost", Model = "Ghost",
            Hp = 55, Speed = 3.6f, Runs = false, Damage = 12, Height = 1.8f, Tint = new Color(0.8f, 0.9f, 1f),
        };

        public static readonly EnemyDef Pumpkinhead = new EnemyDef
        {
            Name = "Pumpkinhead", Model = "Pumpkinhead",
            Hp = 450, Speed = 2.1f, Runs = false, Damage = 25, AttackRange = 2.4f, AttackCooldown = 1.8f,
            Scale = 1.45f, Radius = 0.6f, Height = 2.1f, Tint = new Color(1f, 0.85f, 0.7f),
        };

        // ------------------------------------------------------------------ bosses (Tools~/blender/build_bosses.py)

        /// <summary>Stage 1 황야: 거대 선인장 괴물 (키 6.5m)</summary>
        public static readonly EnemyDef BossCactus = new EnemyDef
        {
            Name = "BossCactus", Model = "Boss_Cactus", Material = "M_Props", Title = "SAGUAROTH, THE THORN KING",
            Hp = 7000, Speed = 3.4f, Runs = false, Damage = 30, AttackRange = 4.6f, AttackCooldown = 1.9f,
            Radius = 1.3f, Height = 6.4f, IsBoss = true, CorpseSeconds = 6f, HitReactDamage = 400,
        };

        /// <summary>Stage 2 버려진 숲: 산군(山君) - 거대 호랑이</summary>
        public static readonly EnemyDef BossTiger = new EnemyDef
        {
            Name = "BossTiger", Model = "Boss_Tiger", Material = "M_Props", Title = "SANGUN, LORD OF THE MOUNTAIN",
            Hp = 10000, Speed = 6.8f, Runs = true, Damage = 34, AttackRange = 4.8f, AttackCooldown = 1.6f,
            Radius = 1.4f, Height = 3.8f, IsBoss = true, CorpseSeconds = 6f, HitReactDamage = 400,
            HitboxAlongZ = true, HitboxCenterY = 2.3f, HitboxCenterZ = 0.7f, HitboxLength = 6.4f,
        };

        /// <summary>Stage 3 외계 행성: 다리 8개, 눈 9개의 외계 생물</summary>
        public static readonly EnemyDef BossAlien = new EnemyDef
        {
            Name = "BossAlien", Model = "Boss_Alien", Material = "M_Props", Title = "XENOMATRIARCH",
            Hp = 14000, Speed = 4.6f, Runs = false, Damage = 40, AttackRange = 5.2f, AttackCooldown = 1.7f,
            Radius = 1.8f, Height = 4.6f, IsBoss = true, CorpseSeconds = 6f, HitReactDamage = 400,
            HitboxAlongZ = true, HitboxCenterY = 3.3f, HitboxCenterZ = -0.9f, HitboxLength = 6.6f,
        };

        public static readonly EnemyDef[] Regular = { Zombie, Skeleton, Ghost, Pumpkinhead };
        public static readonly EnemyDef[] Bosses = { BossCactus, BossTiger, BossAlien };
        public static readonly EnemyDef[] All = { Zombie, Skeleton, Ghost, Pumpkinhead, BossCactus, BossTiger, BossAlien };
    }
}
