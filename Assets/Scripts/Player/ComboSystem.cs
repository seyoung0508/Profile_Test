using UnityEngine;

namespace ProfileTest
{
    /// <summary>
    /// 콤보: 피해를 입지 않고 처치할 때마다 +1. 30 콤보마다 버프 1단계(누적), 최대 5단계(150 콤보).
    ///   공격력 +15% / 단계, 공격속도 +10% / 단계, 이동속도 +6% / 단계  (5단계: +75% / +50% / +30%)
    ///   단계마다 플레이어 주변에 오로라가 피어오른다 (노랑 → 주황 → 빨강 → 흰색 → 검정, ComboAura).
    /// 플레이어가 피해를 입으면 콤보와 버프가 모두 초기화된다.
    /// </summary>
    public class ComboSystem : MonoBehaviour
    {
        public static ComboSystem I { get; private set; }

        public const int ComboPerLevel = 30;
        public const int MaxLevel = 5;
        public const float DamagePerLevel = 0.15f;
        public const float FireRatePerLevel = 0.10f;
        public const float MoveSpeedPerLevel = 0.06f;
        public const float MaxFireRateMul = 2.5f;
        public const float MaxMoveMul = 1.6f;

        public int Combo { get; private set; }
        public int BestCombo { get; private set; }
        public int Level => Mathf.Min(MaxLevel, Combo / ComboPerLevel);
        public bool IsMaxLevel => Level >= MaxLevel;
        /// <summary>다음 단계까지 남은 콤보 (최대 단계면 0)</summary>
        public int ToNextLevel => IsMaxLevel ? 0 : ComboPerLevel * (Level + 1) - Combo;

        public float DamageMultiplier => 1f + DamagePerLevel * Level;
        public float FireRateMultiplier => Mathf.Min(MaxFireRateMul, 1f + FireRatePerLevel * Level);
        public float MoveMultiplier => Mathf.Min(MaxMoveMul, 1f + MoveSpeedPerLevel * Level);

        /// <summary>어디서든 null 체크 없이 쓰기 위한 정적 접근자</summary>
        public static float Damage => I != null ? I.DamageMultiplier : 1f;
        public static float FireRate => I != null ? I.FireRateMultiplier : 1f;
        public static float Move => I != null ? I.MoveMultiplier : 1f;

        public event System.Action<int> LevelUp;      // 새 레벨
        public event System.Action<int> Broken;       // 끊긴 콤보 수

        PlayerHealth health;
        bool subscribed;

        public void Init(PlayerHealth h)
        {
            I = this;
            health = h;
            health.Damaged += OnDamaged;
            gameObject.AddComponent<ComboAura>().Init(this);
        }

        void Start() => TrySubscribe();

        void TrySubscribe()
        {
            if (subscribed || EnemyManager.I == null) return;
            EnemyManager.I.Killed += OnKilled;
            subscribed = true;
        }

        void OnDestroy()
        {
            if (health != null) health.Damaged -= OnDamaged;
            if (subscribed && EnemyManager.I != null) EnemyManager.I.Killed -= OnKilled;
            if (I == this) I = null;
        }

        void OnKilled(Enemy e)
        {
            int before = Level;
            Combo++;
            if (Combo > BestCombo) BestCombo = Combo;
            if (Level > before)
            {
                LevelUp?.Invoke(Level);
                Hud.I?.ShowMessage(IsMaxLevel ? "COMBO " + Combo + "!  MAX POWER  Lv." + Level
                                              : "COMBO " + Combo + "!  POWER UP  Lv." + Level, 2.2f);
                AudioManager.I?.Play("SFX_ComboUp", transform.position, 0.9f, 1f, false);
            }
        }

        void OnDamaged(int amount)
        {
            if (Combo == 0) return;
            int lost = Combo;
            bool hadBuff = Level > 0;
            Combo = 0;
            Broken?.Invoke(lost);
            if (hadBuff)
            {
                Hud.I?.ShowMessage("COMBO BROKEN  -  BUFF RESET", 1.6f);
                AudioManager.I?.Play("SFX_ComboBreak", transform.position, 0.8f, 1f, false);
            }
        }

        /// <summary>새 게임 / 디버그용</summary>
        public void ResetAll()
        {
            Combo = 0;
            BestCombo = 0;
        }
    }
}
