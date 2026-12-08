using UnityEngine;

namespace ProfileTest
{
    /// <summary>강화 항목 (레벨업 때마다 5개 중 하나를 직접 고른다 - 랜덤 아님)</summary>
    public enum UpgradeId { Attack = 0, Pierce = 1, Lifesteal = 2, CritChance = 3, CritDamage = 4 }

    public sealed class UpgradeDef
    {
        public UpgradeId Id;
        public string Name;
        public string Desc;
        public Color Color;
        public int MaxLevel = 10;
        /// <summary>해당 레벨에서의 효과 수치를 사람이 읽는 문자열로</summary>
        public System.Func<int, string> Value;
    }

    /// <summary>
    /// 강화 수치 표. 단계당 효과 (최대 10단계):
    ///   공격력       +12%                       (10단계 +120%)
    ///   관통         적 +1마리 관통              (10단계 10마리)
    ///   생명력 흡수  입힌 피해의 0.8% 회복        (10단계 8%, 초당 회복 상한 3/단계)
    ///   치명타 확률  기본 5% + 6%                 (10단계 65%)
    ///   치명타 피해  기본 150% + 20%              (10단계 350%)
    /// </summary>
    public static class Upgrades
    {
        public const float AttackPerLevel = 0.12f;
        public const float LifestealPerLevel = 0.008f;
        public const float LifestealCapPerLevel = 3f;   // 초당 최대 회복량 (단계당)
        public const float BaseCritChance = 0.05f;
        public const float CritChancePerLevel = 0.06f;
        public const float BaseCritDamage = 1.5f;
        public const float CritDamagePerLevel = 0.2f;

        public static readonly UpgradeDef[] All =
        {
            new UpgradeDef
            {
                Id = UpgradeId.Attack, Name = "공격력", Desc = "모든 공격의 피해량이 증가합니다.\n몬스터의 방어력을 뚫는 데 필요합니다.",
                Color = new Color(1f, 0.42f, 0.22f), Value = l => "피해 +" + Mathf.RoundToInt(AttackPerLevel * 100f * l) + "%",
            },
            new UpgradeDef
            {
                Id = UpgradeId.Pierce, Name = "관통", Desc = "총알이 적을 꿰뚫고 뒤의 적까지 맞힙니다.\n몰려오는 무리에 강합니다.",
                Color = new Color(0.25f, 0.85f, 1f), Value = l => l == 0 ? "관통 없음" : "적 " + l + "마리 관통",
            },
            new UpgradeDef
            {
                Id = UpgradeId.Lifesteal, Name = "생명력 흡수", Desc = "입힌 피해의 일부만큼 체력을 회복합니다.\n(초당 회복 상한 있음)",
                Color = new Color(0.35f, 1f, 0.45f), Value = l => l == 0 ? "흡수 없음" : "피해의 " + (LifestealPerLevel * 100f * l).ToString("0.#") + "% 회복",
            },
            new UpgradeDef
            {
                Id = UpgradeId.CritChance, Name = "치명타 확률", Desc = "공격이 치명타로 터질 확률이 오릅니다.\n치명타는 보라색으로 표시됩니다.",
                Color = new Color(0.85f, 0.55f, 1f), Value = l => "확률 " + Mathf.RoundToInt((BaseCritChance + CritChancePerLevel * l) * 100f) + "%",
            },
            new UpgradeDef
            {
                Id = UpgradeId.CritDamage, Name = "치명타 피해", Desc = "치명타가 터졌을 때의 피해 배율이 오릅니다.\n치명타 확률과 함께 올리면 강력합니다.",
                Color = new Color(0.62f, 0.2f, 1f), Value = l => "피해 " + Mathf.RoundToInt((BaseCritDamage + CritDamagePerLevel * l) * 100f) + "%",
            },
        };
    }

    /// <summary>
    /// 플레이어 레벨: 경험치 보석으로 경험치를 모으고, 레벨이 오를 때마다 강화 1회(LevelUpUI 에서 선택).
    /// 필요 경험치  need(L) = 12 + 12·(L-1) + 0.8·(L-1)²   (Lv12 ≈ 1340, Lv22 ≈ 5700, Lv32 ≈ 14700 누적)
    /// </summary>
    public class PlayerLevel : MonoBehaviour
    {
        public static PlayerLevel I { get; private set; }

        public int Level { get; private set; } = 1;
        public int Xp { get; private set; }
        public int XpToNext => Need(Level);
        public float Xp01 => Mathf.Clamp01((float)Xp / XpToNext);
        /// <summary>아직 고르지 않은 강화 횟수</summary>
        public int PendingPicks { get; private set; }

        readonly int[] levels = new int[Upgrades.All.Length];

        PlayerHealth health;
        float healBank, healWindowStart, healedInWindow;

        public event System.Action<int> LeveledUp;

        public static int Need(int level)
        {
            int k = level - 1;
            return Mathf.RoundToInt(12f + 12f * k + 0.8f * k * k);
        }

        public void Init(PlayerHealth h)
        {
            I = this;
            health = h;
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        // ------------------------------------------------------------------ xp

        public void AddXp(int amount)
        {
            if (amount <= 0) return;
            Xp += amount;
            while (Xp >= XpToNext)
            {
                Xp -= XpToNext;
                Level++;
                if (!AllMaxed) PendingPicks++;
                LeveledUp?.Invoke(Level);
            }
        }

        // ------------------------------------------------------------------ upgrades

        public int LevelOf(UpgradeId id) => levels[(int)id];
        public bool IsMax(UpgradeId id) => levels[(int)id] >= Upgrades.All[(int)id].MaxLevel;

        public bool AllMaxed
        {
            get
            {
                for (int i = 0; i < levels.Length; i++) if (levels[i] < Upgrades.All[i].MaxLevel) return false;
                return true;
            }
        }

        /// <summary>강화 선택 (LevelUpUI). 성공하면 true</summary>
        public bool Pick(UpgradeId id)
        {
            if (PendingPicks <= 0 || IsMax(id)) return false;
            levels[(int)id]++;
            PendingPicks--;
            if (AllMaxed) PendingPicks = 0;
            return true;
        }

        // ------------------------------------------------------------------ stats (Combat 이 읽음)

        public float AttackMultiplier => 1f + Upgrades.AttackPerLevel * levels[(int)UpgradeId.Attack];
        public int ExtraPierce => levels[(int)UpgradeId.Pierce];
        public float Lifesteal => Upgrades.LifestealPerLevel * levels[(int)UpgradeId.Lifesteal];
        public float CritChance => Upgrades.BaseCritChance + Upgrades.CritChancePerLevel * levels[(int)UpgradeId.CritChance];
        public float CritMultiplier => Upgrades.BaseCritDamage + Upgrades.CritDamagePerLevel * levels[(int)UpgradeId.CritDamage];

        /// <summary>실제로 깎은 체력만큼 흡수 (초당 상한)</summary>
        public void OnDamageDealt(int dealt)
        {
            float ls = Lifesteal;
            if (ls <= 0f || dealt <= 0 || health == null || health.Dead) return;
            float now = Time.time;
            if (now - healWindowStart >= 1f) { healWindowStart = now; healedInWindow = 0f; }
            float cap = Upgrades.LifestealCapPerLevel * levels[(int)UpgradeId.Lifesteal];
            float add = Mathf.Min(dealt * ls, cap - healedInWindow);
            if (add <= 0f) return;
            healedInWindow += add;
            healBank += add;
            if (healBank >= 1f)
            {
                int hp = Mathf.FloorToInt(healBank);
                healBank -= hp;
                if (health.Current < health.Max) health.Heal(hp);
            }
        }
    }
}
