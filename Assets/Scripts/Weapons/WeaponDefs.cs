using UnityEngine;

namespace ProfileTest
{
    public enum FireMode { Semi, Auto }

    public enum GunShape { Rifle, Magnum }

    public sealed class WeaponDef
    {
        public string Name;
        public GunShape Shape;
        public FireMode Mode;
        public int Damage;
        public float RoundsPerSecond;
        public int MagSize;
        public int ReserveMax;          // -1 = 무한
        public float ReloadTime;
        public float Spread;            // 도(degree)
        public int Pellets = 1;
        public float Range = 120f;
        public float Recoil = 1f;       // 카메라 반동 (도)
        public bool Pierce;             // 관통 (저격총)
        public string Sfx;
        public Color TracerColor = new Color(1f, 0.85f, 0.4f, 1f);
    }

    /// <summary>
    /// 무기 테이블. 주무기(1번)는 처음부터 돌격소총 고정 (모델: Resources/Weapons/Rifle.fbx).
    /// 예비 탄약은 무한 (재장전은 필요). 콤보 버프가 공격력/연사속도를 올려준다.
    /// </summary>
    public static class WeaponDefs
    {
        public static readonly WeaponDef Rifle =
            new WeaponDef { Name = "ASSAULT RIFLE", Shape = GunShape.Rifle, Mode = FireMode.Auto, Damage = 34, RoundsPerSecond = 10.5f, MagSize = 30, ReserveMax = -1, ReloadTime = 2.0f, Spread = 1.0f, Recoil = 0.9f, Sfx = "SFX_Rifle" };

        public static readonly WeaponDef Secondary =
            new WeaponDef { Name = "MAGNUM", Shape = GunShape.Magnum, Mode = FireMode.Semi, Damage = 60, RoundsPerSecond = 3f, MagSize = 7, ReserveMax = -1, ReloadTime = 1.6f, Spread = 0.6f, Recoil = 3f, Sfx = "SFX_Pistol" };

        public const int GrenadeStart = 3;
        public const int GrenadeMax = 5;
    }
}
