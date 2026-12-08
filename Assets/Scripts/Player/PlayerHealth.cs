using UnityEngine;

namespace ProfileTest
{
    public class PlayerHealth : MonoBehaviour
    {
        public int Max { get; private set; } = 100;
        public int Current { get; private set; } = 100;
        public bool GodMode;
        public bool Dead => Current <= 0;

        public void TakeDamage(int amount)
        {
            if (Dead || amount <= 0) return;
            Hud.I?.DamageFlash();
            PlayerController.I?.Shake(0.25f, 0.2f);
            AudioManager.I?.Play("SFX_PlayerHurt", transform.position, 0.8f, Random.Range(0.9f, 1.1f), false);
            if (GodMode) return;
            Current = Mathf.Max(0, Current - amount);
            if (Current == 0) GameManager.I?.OnPlayerDied();
        }

        public void Heal(int amount)
        {
            if (Dead) return;
            Current = Mathf.Min(Max, Current + amount);
        }
    }
}
