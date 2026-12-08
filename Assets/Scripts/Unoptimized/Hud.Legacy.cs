#if PT_UNOPTIMIZED
// 최적화 전(Before) 코드 - PT_UNOPTIMIZED 일 때만 컴파일
using UnityEngine;

namespace ProfileTest
{
    public partial class Hud
    {
        /// <summary>
        /// [Before] 값이 바뀌지 않아도 매 프레임 모든 Text 를 문자열 연결/Format 으로 다시 만든다.
        /// -> 매 프레임 GC Alloc + Canvas 메시 재생성(Canvas.SendWillRenderCanvases)
        /// </summary>
        void LegacyRefresh()
        {
            var gm = FindFirstObjectByType<GameManager>();
            var ws = FindFirstObjectByType<WeaponSystem>();
            var player = FindFirstObjectByType<PlayerController>();
            if (gm == null || ws == null || player == null) return;

            if (gm.CurrentState != cState) { cState = gm.CurrentState; RefreshOverlay(gm); }

            if (PhotonCannon.I != null && PhotonCannon.I.Active)
            {
                weaponNameText.text = "<color=#66ddff>PHOTON CANNON</color>";
                ammoText.text = "<color=#66ddff>EX</color>";
            }
            else if (ws.CurrentSlot == WeaponSystem.SlotGrenade)
            {
                weaponNameText.text = "GRENADE";
                ammoText.text = ws.Grenades.ToString() + "<size=30> LEFT</size>";
            }
            else
            {
                var gun = ws.CurrentGun;
                weaponNameText.text = gun.Def.Name + (ws.Reloading ? "  <color=#ffcc44>RELOADING...</color>" : "");
                ammoText.text = gun.Mag + "<size=32> / " + (gun.Reserve < 0 || ws.InfiniteAmmo ? "INF" : gun.Reserve.ToString()) + "</size>";
            }

            var h = player.GetComponent<PlayerHealth>();
            healthText.text = string.Format("{0}<size=32> / {1}</size>", h.Current, h.Max);
            healthText.color = h.Current <= 30 ? new Color(1f, 0.35f, 0.3f) : h.Current <= 60 ? Yellow : new Color(0.6f, 1f, 0.6f);

            waveText.text = (gm.Benchmark ? "BENCHMARK" : "WAVE " + gm.Wave) + "    <size=26>ENEMIES " + gm.EnemiesRemaining + "</size>";

            killsText.text = "KILLS " + ws.TotalKills + "\n" + (ws.IsMaxTier
                ? "<color=#ffcc44>MAX WEAPON</color>"
                : "NEXT  <color=#ffcc44>" + ws.NextWeaponName + "</color>  in " + (ws.KillsNeeded - ws.KillsTowardNext) + " kills");

            string s = "";
            s += Slot(1, ws.Primary.Def.Name, ws.CurrentSlot == 0) + "     ";
            s += Slot(2, ws.Secondary.Def.Name, ws.CurrentSlot == 1) + "     ";
            s += Slot(3, "GRENADE x" + ws.Grenades, ws.CurrentSlot == 2);
            slotsText.text = s;

            // 매번 잘못된 캐시로 만들어서 최적화 모드로 돌아갈 때 전부 다시 그리게 함
            cMag = cRes = int.MinValue; cHp = cWave = cKills = cTier = cSlot = cSlotsTier = cAmmoTier = -1;
        }

        static string Slot(int key, string name, bool selected)
        {
            return string.Format(selected ? "<color=#ffcc44>[{0}] {1}</color>" : "<color=#aaaaaa>[{0}] {1}</color>", key, name);
        }
    }
}
#endif
