using UnityEngine;

namespace ProfileTest
{
    public enum FireMode { Semi, Auto }

    public enum GunShape { Pistol, Smg, Shotgun, Rifle, Lmg, Sniper, Minigun, Magnum }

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
    /// 무기 테이블. 주무기(1번)는 킬 수에 따라 단계적으로 강화된다(건게임 방식).
    /// 권총 -> SMG -> 샷건 -> AK-47 -> LMG -> 저격총 -> 미니건
    /// </summary>
    public static class WeaponDefs
    {
        public static readonly WeaponDef[] PrimaryTiers =
        {
            new WeaponDef { Name = "PISTOL",   Shape = GunShape.Pistol,  Mode = FireMode.Semi, Damage = 26, RoundsPerSecond = 6f,  MagSize = 12,  ReserveMax = 72,  ReloadTime = 1.3f, Spread = 0.8f, Recoil = 1.2f, Sfx = "SFX_Pistol" },
            new WeaponDef { Name = "SMG",      Shape = GunShape.Smg,     Mode = FireMode.Auto, Damage = 18, RoundsPerSecond = 13f, MagSize = 30,  ReserveMax = 180, ReloadTime = 1.7f, Spread = 2.2f, Recoil = 0.6f, Sfx = "SFX_SMG" },
            new WeaponDef { Name = "SHOTGUN",  Shape = GunShape.Shotgun, Mode = FireMode.Semi, Damage = 14, RoundsPerSecond = 1.4f, MagSize = 8,  ReserveMax = 48,  ReloadTime = 2.4f, Spread = 5.5f, Pellets = 9, Range = 40f, Recoil = 4f, Sfx = "SFX_Shotgun" },
            new WeaponDef { Name = "AK-47",    Shape = GunShape.Rifle,   Mode = FireMode.Auto, Damage = 36, RoundsPerSecond = 10f, MagSize = 30,  ReserveMax = 180, ReloadTime = 2.1f, Spread = 1.4f, Recoil = 1.1f, Sfx = "SFX_Rifle" },
            new WeaponDef { Name = "LMG",      Shape = GunShape.Lmg,     Mode = FireMode.Auto, Damage = 32, RoundsPerSecond = 13f, MagSize = 100, ReserveMax = 300, ReloadTime = 3.6f, Spread = 2.0f, Recoil = 0.9f, Sfx = "SFX_LMG" },
            new WeaponDef { Name = "SNIPER",   Shape = GunShape.Sniper,  Mode = FireMode.Semi, Damage = 170, RoundsPerSecond = 1.2f, MagSize = 5,  ReserveMax = 40,  ReloadTime = 2.8f, Spread = 0.05f, Recoil = 6f, Pierce = true, Range = 250f, Sfx = "SFX_Sniper", TracerColor = new Color(0.5f, 0.9f, 1f, 1f) },
            new WeaponDef { Name = "MINIGUN",  Shape = GunShape.Minigun, Mode = FireMode.Auto, Damage = 30, RoundsPerSecond = 25f, MagSize = 200, ReserveMax = 800, ReloadTime = 4.5f, Spread = 2.6f, Recoil = 0.35f, Sfx = "SFX_SMG", TracerColor = new Color(1f, 0.5f, 0.3f, 1f) },
        };

        /// <summary>다음 무기로 강화되기 위해 필요한 킬 수 (tier i -> i+1)</summary>
        public static readonly int[] KillsToUpgrade = { 4, 5, 6, 7, 8, 10 };

        public static readonly WeaponDef Secondary =
            new WeaponDef { Name = "MAGNUM", Shape = GunShape.Magnum, Mode = FireMode.Semi, Damage = 60, RoundsPerSecond = 3f, MagSize = 7, ReserveMax = -1, ReloadTime = 1.6f, Spread = 0.6f, Recoil = 3f, Sfx = "SFX_Pistol" };

        public const int GrenadeStart = 3;
        public const int GrenadeMax = 5;
    }
}
