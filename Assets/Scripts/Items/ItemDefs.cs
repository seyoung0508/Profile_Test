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
            LightColor = new Color(1f, 0.25f, 0.35f),
            LightIntensity = 2.5f,
            CanPickup = p => p.Health.Current < p.Health.Max,
            // 조금만 깎였을 때 맵의 하트가 전부 날아와 몇 칸씩만 채우고 사라지던 문제: 회복량만큼 깎였을 때만 날아온다
            AutoAttract = p => p.Health.Max - p.Health.Current >= HeartHeal,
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
