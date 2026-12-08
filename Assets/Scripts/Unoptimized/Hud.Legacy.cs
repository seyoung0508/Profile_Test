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
                ammoText.text = gun.Mag + "<size=32> / " + (gun.Reserve < 0 || ws.InfiniteAmmo ? "무한" : gun.Reserve.ToString()) + "</size>";
            }

            var h = player.GetComponent<PlayerHealth>();
            healthText.text = string.Format("{0}<size=32> / {1}</size>", h.Current, h.Max);
            healthText.color = h.Current <= 30 ? new Color(1f, 0.35f, 0.3f) : h.Current <= 60 ? Yellow : new Color(0.6f, 1f, 0.6f);

            waveText.text = (gm.Benchmark ? "BENCHMARK" : "STAGE " + gm.Stage.Number + "  <color=#ffcc44>" + gm.Stage.Name + "</color>") +
                            "    <size=24>ALIVE " + gm.AliveCount + "</size>";
            int sec = Mathf.CeilToInt(gm.TimeToBoss);
            timerText.text = gm.BossActive || gm.StageCleared ? "" : string.Format("<size=30>남은시간</size>  {0:00}:{1:00}", sec / 60, sec % 60);
            timerText.color = sec <= 30 ? new Color(1f, 0.4f, 0.3f) : Color.white;
            bool bossShown = gm.BossActive;
            bossNameText.enabled = bossBg.enabled = bossFill.enabled = bossShown;
            if (bossShown)
            {
                bossNameText.text = gm.Boss.Def.Title;
                bossFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01((float)gm.Boss.Hp / Mathf.Max(1, gm.Boss.MaxHp)), 1f);
                bossFill.rectTransform.sizeDelta = Vector2.zero;
            }

            var combo = player.GetComponent<ComboSystem>();
            killsText.text = "KILLS " + ws.TotalKills + "\n<size=20>BEST COMBO " + combo.BestCombo + "</size>";
            comboText.text = combo.Combo > 0 ? "<size=64>" + combo.Combo + "</size> COMBO" : "";
            buffText.text = combo.Level > 0
                ? string.Format("<color=#ffcc44>BUFF Lv.{0}</color>   ATK +{1:0}%   RATE +{2:0}%   MOVE +{3:0}%\n<size=18><color=#aaaaaa>next Lv in {4}   (taking damage resets)</color></size>",
                    combo.Level, (combo.DamageMultiplier - 1f) * 100f, (combo.FireRateMultiplier - 1f) * 100f, (combo.MoveMultiplier - 1f) * 100f, combo.ToNextLevel)
                : combo.Combo > 0 ? "<size=18><color=#aaaaaa>BUFF at " + ComboSystem.ComboPerLevel + " combo  (" + combo.ToNextLevel + " left)</color></size>" : "";

            string s = "";
            s += Slot(1, ws.Primary.Def.Name, ws.CurrentSlot == 0) + "     ";
            s += Slot(2, ws.Secondary.Def.Name, ws.CurrentSlot == 1) + "     ";
            s += Slot(3, "GRENADE x" + ws.Grenades, ws.CurrentSlot == 2);
            slotsText.text = s;

            // 매번 잘못된 캐시로 만들어서 최적화 모드로 돌아갈 때 전부 다시 그리게 함
            cMag = cRes = int.MinValue; cStatus = -1; cHp = cStage = cKills = cBest = cSlot = cSeconds = cBossHp = cCombo = -1; cBossShown = !gm.BossActive;
        }

        static string Slot(int key, string name, bool selected)
        {
            return string.Format(selected ? "<color=#ffcc44>[{0}] {1}</color>" : "<color=#aaaaaa>[{0}] {1}</color>", key, name);
        }
    }
}
#endif
