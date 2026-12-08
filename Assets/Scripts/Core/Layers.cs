using UnityEngine;

namespace ProfileTest
{
    /// <summary>
    /// 레이어 번호 (ProfileTest > Setup 메뉴가 TagManager 에 이름을 등록한다).
    /// </summary>
    public static class Layers
    {
        public const int Default = 0;
        public const int IgnoreRaycast = 2;
        public const int Environment = 6;
        public const int Player = 7;
        public const int Enemy = 8;
        public const int Debris = 9;
        public const int Projectile = 10;

        public const int ShootMask = (1 << Default) | (1 << Environment) | (1 << Enemy);
        public const int EnemyMask = (1 << Enemy) | (1 << Default);
        public const int EnvironmentMask = (1 << Default) | (1 << Environment);

        static readonly int[] userLayers = { Default, Environment, Player, Enemy, Debris, Projectile };

        /// <summary>
        /// 충돌 매트릭스. optimized=false 이면 모든 레이어가 서로 충돌(최적화 전), true 면 필요한 쌍만 충돌.
        /// </summary>
        public static void ApplyCollisionMatrix(bool optimized)
        {
            foreach (var a in userLayers)
                foreach (var b in userLayers)
                    Physics.IgnoreLayerCollision(a, b, false);

            if (!optimized) return;

            Physics.IgnoreLayerCollision(Enemy, Enemy, true);       // 적끼리는 NavMesh 회피로 처리
            Physics.IgnoreLayerCollision(Debris, Debris, true);     // 탄피끼리
            Physics.IgnoreLayerCollision(Debris, Enemy, true);
            Physics.IgnoreLayerCollision(Debris, Player, true);
            Physics.IgnoreLayerCollision(Debris, Projectile, true);
            Physics.IgnoreLayerCollision(Projectile, Player, true); // 수류탄이 던진 사람에 걸리지 않게
            Physics.IgnoreLayerCollision(Projectile, Projectile, true);
        }

        public static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            var t = go.transform;
            for (int i = 0; i < t.childCount; i++) SetLayerRecursive(t.GetChild(i).gameObject, layer);
        }
    }
}
