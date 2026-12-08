using System;
using UnityEngine;

namespace ProfileTest
{
    /// <summary>
    /// 아이템 정의 (데이터 + 효과). 새 아이템은 ItemDefs 에 ItemDef 하나만 추가하면 된다:
    ///   모델(Resources/Items/&lt;Model&gt;.fbx), 드랍 확률, 외형(크기/빛), 획득 조건, 획득 효과.
    /// 드랍/풀링/회전/획득 판정은 ItemManager 가 공통으로 처리한다.
    /// </summary>
    public sealed class ItemDef
    {
        public string Id;
        public string DisplayName;
        public string Model;                    // Resources/Items/<Model>
        public string Material = "M_Props";     // Resources/Materials/<Material>

        [Header("Drop")]
        public float DropChance;                // 일반 몬스터 처치 시 확률 (0~1)
        public bool DropFromBoss;               // 보스도 떨어뜨리는지

        [Header("Look")]
        public float Scale = 1f;
        public float HoverHeight = 0.35f;
        public float BobAmplitude = 0.12f;
        public float SpinSpeed = 140f;          // 도/초
        public Color LightColor = Color.white;
        public float LightIntensity = 2f;
        public float LightRange = 3f;

        [Header("Pickup")]
        public float PickupRadius = 1.4f;
        public float Lifetime = 25f;            // 초 (마지막 5초 깜빡임)
        public string PickupSfx = "SFX_Pickup";

        /// <summary>획득 가능 조건 (null = 항상). 예: 체력이 가득 차 있으면 하트를 먹지 않음.</summary>
        public Func<PlayerController, bool> CanPickup;

        /// <summary>자석처럼 날아올지 (null = 먹을 수 있으면 항상). 예: 하트는 25 이상 깎였을 때만 날아와서 조금 깎였을 때 낭비되지 않게.</summary>
        public Func<PlayerController, bool> AutoAttract;

        /// <summary>획득 효과. 반환값은 HUD 메시지 (null 이면 표시 안 함).</summary>
        public Func<PlayerController, string> Apply;
    }
}
