using UnityEngine;

namespace ProfileTest
{
    /// <summary>
    /// 아이템 목록 (드랍 테이블). 새 아이템 추가 예:
    /// <code>
    /// public static readonly ItemDef Ammo = new ItemDef {
    ///     Id = "ammo", DisplayName = "AMMO BOX", Model = "AmmoBox", DropChance = 0.03f,
    ///     Apply = p => { p.Weapons.RefillAll(); return "AMMO REFILLED"; } };
    /// </code>
    /// 를 추가하고 All 배열에 넣으면 끝. (모델 파일: Assets/Resources/Items/AmmoBox.fbx)
    /// </summary>
    public static class ItemDefs
    {
        public const int HeartHeal = 25;

        public static readonly ItemDef Heart = new ItemDef
        {
            Id = "heart",
            DisplayName = "HEART",
            Model = "HeartPickup",
            DropChance = 0.05f,                 // 몬스터 처치 시 5%
            Scale = 0.55f,
            // 자동 획득 없음: 떨어진 자리에서 플레이어 머리 높이에 둥둥 떠서 노랗게 반짝이며 세로축으로 회전
            HoverHeight = 1.5f,
            BobAmplitude = 0.18f,
            SpinSpeed = 160f,
            LightColor = new Color(1f, 0.85f, 0.2f),
            LightIntensity = 3.5f,
            LightRange = 5f,
            Sparkle = new Color(1f, 0.85f, 0.25f),
            Lifetime = 40f,
            CanPickup = p => p.Health.Current < p.Health.Max,
            Apply = p =>
            {
                int before = p.Health.Current;
                p.Health.Heal(HeartHeal);
                return "+" + (p.Health.Current - before) + " HP";
            },
        };

        /// <summary>드랍 테이블 순서대로 굴린다 (한 마리당 최대 1개).</summary>
        public static readonly ItemDef[] All = { Heart };
    }
}
