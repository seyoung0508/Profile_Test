using UnityEngine;

namespace ProfileTest
{
    public class PlayerHealth : MonoBehaviour
    {
        public int Max { get; private set; } = 100;
        public int Current { get; private set; } = 100;
        public bool GodMode;
        public bool Dead => Current <= 0;

        /// <summary>실제로 체력이 깎였을 때 (콤보 초기화 등)</summary>
        public event System.Action<int> Damaged;

        /// <param name="dot">지속 피해(출혈 등): 화면 플래시/피격음 없이 깎고 콤보도 끊지 않는다</param>
        public void TakeDamage(int amount, bool dot = false)
        {
            if (Dead || amount <= 0) return;
            if (!dot)
            {
                Hud.I?.DamageFlash();
                PlayerController.I?.Shake(0.25f, 0.2f);
                AudioManager.I?.Play("SFX_PlayerHurt", transform.position, 0.8f, Random.Range(0.9f, 1.1f), false);
            }
            if (GodMode) return;
            Current = Mathf.Max(0, Current - amount);
            if (!dot) Damaged?.Invoke(amount);
            if (Current == 0) GameManager.I?.OnPlayerDied();
        }

        public void Heal(int amount)
        {
            if (Dead) return;
            Current = Mathf.Min(Max, Current + amount);
        }

        public void HealFull()
        {
            if (Dead) return;
            Current = Max;
        }
    }
}
