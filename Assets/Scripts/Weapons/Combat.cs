using Unity.Profiling;
using UnityEngine;

namespace ProfileTest
{
    /// <summary>
    /// 플레이어 → 몬스터 피해 계산 한 곳 (총 / 수류탄 / 광자포 공통).
    ///   피해 = 기본 × 콤보 버프 × 독(-30%) × 공격력 강화 × (헤드샷 2배) × (치명타 배율) × 방어력 보정
    ///   방어력 보정 = 100 / (100 + 방어력)   (방어력 50 → 33% 감소, 100 → 50% 감소)
    /// 그리고 데미지 숫자 표시, 치명타 효과, 생명력 흡수까지 처리한다.
    /// </summary>
    public static class Combat
    {
        static readonly ProfilerMarker HitMarker = new ProfilerMarker("PT.Combat.Hit");

        /// <returns>이번 피해로 죽었으면 true</returns>
        public static bool Hit(Enemy enemy, float baseDamage, Vector3 point, Vector3 direction, bool headshot = false)
        {
            if (enemy == null || !enemy.Alive) return false;
            using (HitMarker.Auto())
            {
                var lv = PlayerLevel.I;
                float dmg = baseDamage * ComboSystem.Damage * PlayerStatus.DamageFactor;
                if (lv != null) dmg *= lv.AttackMultiplier;
                if (headshot) dmg *= 2f;
                float critChance = lv != null ? lv.CritChance : Upgrades.BaseCritChance;
                bool crit = Random.value < critChance;
                if (crit) dmg *= lv != null ? lv.CritMultiplier : Upgrades.BaseCritDamage;
                dmg *= 100f / (100f + Mathf.Max(0, enemy.Armor));

                int amount = Mathf.Max(1, Mathf.RoundToInt(dmg));
                int hpBefore = enemy.Hp;
                bool killed = enemy.TakeDamage(amount, point, direction);
                if (lv != null) lv.OnDamageDealt(Mathf.Min(amount, hpBefore));
                DamageNumbers.I?.Show(point, amount, crit);
                Hud.I?.HitMarker(killed, headshot, crit);
                return killed;
            }
        }
    }
}
