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

        public static readonly EnemyDef[] All = { Zombie, Skeleton, Ghost, Pumpkinhead };
    }
}
