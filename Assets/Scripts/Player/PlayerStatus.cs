using UnityEngine;

namespace ProfileTest
{
    /// <summary>
    /// 플레이어 상태이상.
    ///  - 출혈 (산군 물어뜯기): 1초마다 체력 -2, 5초 후 해제. 화면이 심장처럼 맥동 + 심장 박동 소리
    ///  - 젖음 (선인장 해일): 이동속도 -30%, 화면에 물방울
    ///  - 독   (자폭 거미 / 독 웅덩이): 공격력 -30%, 헉헉거리는 소리, 보라색 테두리
    ///  - 스턴 (산군 울부짖기): 0.3초 동안 조작 불가
    ///  - 거미줄: 거미줄 위에 있는 동안 이동속도 -50%
    /// 이동/공격 배율은 PlayerController / WeaponSystem / PhotonCannon 이 정적 프로퍼티로 읽는다.
    /// </summary>
    public class PlayerStatus : MonoBehaviour
    {
        public static PlayerStatus I { get; private set; }

        public const float BleedSeconds = 5f;
        public const int BleedDamagePerSecond = 2;
        public const float WetMoveFactor = 0.7f;
        public const float WebMoveFactor = 0.5f;
        public const float PoisonDamageFactor = 0.7f;

        PlayerHealth health;
        float bleedUntil, nextBleedTick, wetUntil, poisonUntil, stunUntil, webUntil;
        AudioSource heartbeat, panting;

        public bool Bleeding => Time.time < bleedUntil;
        public bool Wet => Time.time < wetUntil;
        public bool Poisoned => Time.time < poisonUntil;
        public bool InWeb => Time.time < webUntil;
        public bool IsStunned => Time.time < stunUntil;

        public float BleedLeft => Mathf.Max(0f, bleedUntil - Time.time);
        public float WetLeft => Mathf.Max(0f, wetUntil - Time.time);
        public float PoisonLeft => Mathf.Max(0f, poisonUntil - Time.time);

        /// <summary>출혈 시작 시각 (화면 맥동을 심장 소리와 맞추기 위함)</summary>
        public float BleedStart { get; private set; }

        public static float MoveFactor
        {
            get
            {
                if (I == null) return 1f;
                float f = 1f;
                if (I.Wet) f *= WetMoveFactor;
                if (I.InWeb) f *= WebMoveFactor;
                return f;
            }
        }

        public static float DamageFactor => I != null && I.Poisoned ? PoisonDamageFactor : 1f;
        public static bool Stunned => I != null && I.IsStunned;

        public void Init(PlayerHealth owner)
        {
            I = this;
            health = owner;
            heartbeat = NewLoop("SFX_Heartbeat", 0.95f);
            panting = NewLoop("SFX_Panting", 0.7f);
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        AudioSource NewLoop(string clip, float volume)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.clip = Resources.Load<AudioClip>("Audio/" + clip);
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = volume;
            return src;
        }

        // ------------------------------------------------------------------ apply

        public void ApplyBleed()
        {
            if (health.Dead) return;
            float now = Time.time;
            if (!Bleeding)
            {
                BleedStart = now;
                nextBleedTick = now + 1f;
                if (heartbeat.clip != null) { heartbeat.time = 0f; heartbeat.Play(); }
            }
            bleedUntil = now + BleedSeconds;
        }

        public void ApplyWet(float seconds)
        {
            if (health.Dead) return;
            wetUntil = Mathf.Max(wetUntil, Time.time + seconds);
        }

        public void ApplyPoison(float seconds)
        {
            if (health.Dead) return;
            if (!Poisoned && panting.clip != null) panting.Play();
            poisonUntil = Mathf.Max(poisonUntil, Time.time + seconds);
        }

        public void ApplyStun(float seconds)
        {
            if (health.Dead) return;
            stunUntil = Mathf.Max(stunUntil, Time.time + seconds);
        }

        /// <summary>거미줄 위에 있는 동안 매 프레임 호출 (짧게 연장)</summary>
        public void TouchWeb() => webUntil = Time.time + 0.15f;

        public void ClearAll()
        {
            bleedUntil = wetUntil = poisonUntil = stunUntil = webUntil = 0f;
            heartbeat.Stop();
            panting.Stop();
        }

        // ------------------------------------------------------------------ update

        void Update()
        {
            float now = Time.time;
            if (health.Dead) { if (heartbeat.isPlaying || panting.isPlaying) ClearAll(); return; }

            // 출혈: 1초마다 2 피해 (도트 피해는 콤보를 끊지 않음)
            if (bleedUntil > 0f)
            {
                while (nextBleedTick > 0f && now >= nextBleedTick && nextBleedTick <= bleedUntil + 0.01f)
                {
                    nextBleedTick += 1f;
                    health.TakeDamage(BleedDamagePerSecond, true);
                }
                if (now >= bleedUntil)
                {
                    bleedUntil = 0f;
                    nextBleedTick = 0f;
                    heartbeat.Stop();
                }
            }

            if (panting.isPlaying)
            {
                float left = PoisonLeft;
                if (left <= 0f) panting.Stop();
                else panting.volume = 0.7f * Mathf.Clamp01(left / 1f);
            }
        }
    }
}
