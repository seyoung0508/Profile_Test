using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ProfileTest
{
    /// <summary>
    /// 보스 패턴 진행. 보스는 평소에는 일반 AI(추적 + 근접 공격)로 움직이다가 몇 초마다 패턴을 하나 고른다.
    /// 패턴 중에는 Enemy.SetControlled(true) 로 일반 AI 를 멈추고 여기서 직접 움직인다.
    ///
    ///  산군 (Stage 2)
    ///   - 돌진: 돌진 범위를 빨간 직사각형으로 표시 → 돌진. 맞으면 추가타 "물어뜯기" (체력 -50, 출혈 5초)
    ///   - 울부짖기: "곧 산군이 크게 울부짖습니다!! 대비하세요!!" → 범위 안이면 0.3초 스턴 + 화면 흔들림
    ///   - 앞발 치기: 앞쪽 피격 범위를 빨간색으로 표시 후 내려침
    ///  선인장 (Stage 1)
    ///   - 가시폭탄: 가시 10개가 순차적으로 플레이어를 향해 날아옴 (떨어질 바닥에 빨간 원, 1개당 10)
    ///   - 사막에 물을: "선인장이 매우 화가 났습니다!! 황야에서 해일이 덮칠수도..?" → 해일 (체력 -30, 젖음)
    ///   - 미니 선인장 소환: 5마리. 미니 선인장도 가시폭탄(3개, 1개당 5)을 쓰고 회복 아이템을 떨어뜨리지 않음
    ///  거미 여왕 (Stage 3)
    ///   - 거미줄에선 거미만 안전하지: 맵 전역에 거미줄 (이동속도 -50%)
    ///   - 거미 여왕: "거미 여왕님이 자신의 새끼들을 보냅니다!! 대비하세요!!" → 새끼 100마리 (체력 1, 자폭 20 + 독)
    ///   - 독 웅덩이: 앞발을 들었다 내려친 뒤 맵 전역에 보라색 표시 → 독 웅덩이
    /// </summary>
    public class BossDirector : MonoBehaviour
    {
        public static BossDirector I { get; private set; }

        public const float ArenaRadius = 50f; // 패턴(거미줄, 독 웅덩이)이 퍼지는 반경, 플레이어 중심

        // ---- 산군
        const float ChargeWarn = 1.1f, ChargeSpeed = 30f, ChargeWidth = 9f;   // 보스 크기 4배에 맞춘 값
        const int ChargeDamage = 10, BiteDamage = 50;
        const float RoarWarn = 2.6f, RoarRadius = 42f, RoarStun = 0.3f;
        const float PawWarn = 0.85f, PawReach = 7.5f, PawWidth = 9f;   // PawReach: 앞발 끝이 몸 앞으로 뻗는 거리
        const int PawDamage = 30;
        // ---- 선인장
        const int SpikeCount = 10, SpikeDamage = 10, MiniSpikeCount = 3, MiniSpikeDamage = 5;
        const int WaveDamage = 30, MiniCount = 5;
        // ---- 거미 여왕
        const int BroodCount = 100, WebCount = 14, PoolCount = 12;

        Enemy boss;
        int stage;
        Coroutine loop;
        readonly List<Enemy> minis = new List<Enemy>(8);
        readonly Dictionary<Enemy, float> miniNextSpike = new Dictionary<Enemy, float>();
        readonly List<Enemy> broods = new List<Enemy>(128);
        float roarReadyAt, waveReadyAt, summonReadyAt, webReadyAt, queenReadyAt;

        public bool Running => boss != null;

        void Awake() => I = this;

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        static PlayerController Player => PlayerController.I;
        static Hazards Hz => Hazards.I;

        bool BossAlive => boss != null && boss.Alive;

        // ------------------------------------------------------------------ lifecycle

        public void Begin(Enemy bossEnemy, int stageNumber)
        {
            End();
            boss = bossEnemy;
            stage = stageNumber;
            float now = Time.time;
            roarReadyAt = now + 12f;
            waveReadyAt = now + 10f;
            summonReadyAt = now + 18f;
            webReadyAt = now + 4f;
            queenReadyAt = now + 16f;
            loop = StartCoroutine(stage == 1 ? CactusLoop() : stage == 2 ? TigerLoop() : AlienLoop());
        }

        public void End()
        {
            if (loop != null) StopCoroutine(loop);
            StopAllCoroutines();
            loop = null;
            if (boss != null && boss.Alive) boss.SetControlled(false);
            boss = null;
            minis.Clear();
            miniNextSpike.Clear();
            broods.Clear();
        }

        void Update()
        {
            if (boss == null) return;
            if (!boss.Alive) { End(); return; }
            UpdateMinis();
        }

        static IEnumerator Wait(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }

        /// <summary>보스가 플레이어를 바라보며 서서 대기</summary>
        IEnumerator FaceFor(float seconds, float degPerSec)
        {
            float end = Time.time + seconds;
            while (Time.time < end && BossAlive)
            {
                if (Player != null) boss.Face(Player.transform.position, degPerSec);
                yield return null;
            }
        }

        Vector3 FlatDirToPlayer(Vector3 from)
        {
            Vector3 d = Player.transform.position - from;
            d.y = 0f;
            return d.sqrMagnitude > 0.01f ? d.normalized : boss.transform.forward;
        }

        /// <summary>보스 몸 중심에서 앞쪽 몸 끝까지 (크기 4배라 패턴 거리 계산에 필요)</summary>
        float Reach => boss != null ? boss.Def.Reach : 2f;

        float DistToPlayer => Player == null ? 999f : Vector3.Distance(Flat(boss.transform.position), Flat(Player.transform.position));
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>맵이 넓어져서 맵 중앙이 아니라 플레이어 주변 원 안의 랜덤 위치 (맵 경계 안으로)</summary>
        Vector3 RandomArenaPoint(float maxR)
        {
            Vector3 center = Player != null ? Player.transform.position : boss.transform.position;
            Vector2 c = Random.insideUnitCircle * maxR;
            Vector3 p = new Vector3(center.x + c.x, 0f, center.z + c.y);
            float lim = GameManager.ArenaRadius - 4f;
            if (p.sqrMagnitude > lim * lim) p = p.normalized * lim;
            return p;
        }

        // ================================================================== 산군 (Tiger)

        IEnumerator TigerLoop()
        {
            yield return Wait(3f);
            while (BossAlive)
            {
                yield return Wait(Random.Range(3.5f, 5.5f)); // 그동안은 일반 추적/근접 공격
                if (!BossAlive || Player == null) yield break;
                float now = Time.time;
                float dist = DistToPlayer;
                if (now >= roarReadyAt && Random.value < 0.35f) { roarReadyAt = now + 18f; yield return TigerRoar(); }
                else if (dist < Reach + 8f && Random.value < 0.55f) yield return TigerPaw();
                else yield return TigerCharge();
            }
        }

        IEnumerator TigerCharge()
        {
            boss.SetControlled(true);
            boss.PlayAction(Enemy.IdleHash);
            yield return FaceFor(0.35f, 360f);
            if (!BossAlive) yield break;

            Vector3 start = boss.transform.position;
            Vector3 dir = FlatDirToPlayer(start);
            boss.Face(start + dir, 0f);
            float length = Mathf.Clamp(DistToPlayer + 8f, Reach + 6f, 60f);
            Hz.Rect(start, dir, length, ChargeWidth, ChargeWarn, Hazards.Red);
            AudioManager.I?.Play("SFX_TigerRoar", start, 0.5f, 1.35f);
            yield return Wait(ChargeWarn);
            if (!BossAlive) yield break;

            // 돌진
            boss.PlayAction(Enemy.RunHash);
            AudioManager.I?.Play("SFX_PawSwipe", start, 0.9f, 0.6f);
            float travelled = 0f;
            bool hit = false;
            var agent = boss.Agent;
            while (travelled < length && BossAlive)
            {
                float step = ChargeSpeed * Time.deltaTime;
                travelled += step;
                Vector3 before = boss.transform.position;
                if (agent != null && agent.enabled && agent.isOnNavMesh) agent.Move(dir * step);
                else boss.transform.position += dir * step;
                if ((boss.transform.position - before).sqrMagnitude < step * step * 0.04f) break; // 벽에 막힘
                Vector3 front = boss.transform.position + dir * Reach;
                if (Player != null && Vector3.Distance(Flat(front), Flat(Player.transform.position)) < 3f)
                {
                    hit = true;
                    break;
                }
                yield return null;
            }

            if (hit && BossAlive && Player != null)
            {
                // 돌진 적중 → 추가타 물어뜯기
                Player.Health.TakeDamage(ChargeDamage);
                Player.Knockback(dir * 6f);
                Player.Shake(0.6f, 0.3f);
                boss.PlayAction(Enemy.AttackHash, 0.8f);
                yield return Wait(0.35f);
                if (BossAlive && Player != null && DistToPlayer < Reach + 5f)
                {
                    Player.Health.TakeDamage(BiteDamage);
                    Player.Status.ApplyBleed();
                    Player.Shake(0.8f, 0.4f);
                    Hud.I?.ShowMessage("<color=#ff3322>물어뜯기!</color>  <size=28>출혈 - 5초 동안 초당 체력 2 감소</size>", 2.5f);
                    AudioManager.I?.Play("SFX_Bite", Player.transform.position, 1f, 1f, false);
                }
                yield return Wait(0.6f);
            }
            else
            {
                boss.PlayAction(Enemy.IdleHash);
                yield return Wait(0.7f);
            }
            if (BossAlive) boss.SetControlled(false);
        }

        IEnumerator TigerRoar()
        {
            boss.SetControlled(true);
            boss.PlayAction(Enemy.IdleHash);
            Hud.I?.ShowWarning("곧 산군이 크게 울부짖습니다!! 대비하세요!!", RoarWarn + 0.4f);
            Hz.Circle(boss.transform.position, RoarRadius, RoarWarn, Hazards.Red);
            // Special(포효) 클립은 시작 후 약 0.6초에 입을 최대로 벌린다
            yield return FaceFor(RoarWarn - 0.6f, 240f);
            if (!BossAlive) yield break;
            boss.PlayAction(Enemy.SpecialHash, 1.8f);
            yield return Wait(0.6f);
            if (!BossAlive) yield break;

            AudioManager.I?.Play("SFX_TigerRoar", boss.transform.position, 1f, 0.95f, false);
            if (Player != null && Hazards.InCircle(Player.transform.position, boss.transform.position, RoarRadius))
            {
                Player.Status.ApplyStun(RoarStun);
                Player.Shake(1.2f, 0.9f);
                Hud.I?.StunFlash();
                AudioManager.I?.Play("SFX_Stun", Player.transform.position, 0.9f, 1f, false);
            }
            else Player?.Shake(0.3f, 0.6f);
            yield return Wait(1.2f);
            if (BossAlive) boss.SetControlled(false);
        }

        IEnumerator TigerPaw()
        {
            boss.SetControlled(true);
            boss.PlayAction(Enemy.IdleHash);
            yield return FaceFor(0.3f, 400f);
            if (!BossAlive) yield break;
            Vector3 fwd = boss.transform.forward; fwd.y = 0f; fwd.Normalize();
            Vector3 origin = boss.transform.position + fwd * (Reach * 0.6f);
            float pawLength = Reach * 0.4f + PawReach;
            Hz.Rect(origin, fwd, pawLength, PawWidth, PawWarn, Hazards.Red);
            yield return Wait(PawWarn - 0.35f);
            if (!BossAlive) yield break;
            boss.PlayAction(Enemy.AttackHash, 0.9f);    // Attack 클립의 타격 프레임이 약 0.35초
            AudioManager.I?.Play("SFX_PawSwipe", origin, 1f, 1f);
            yield return Wait(0.35f);
            if (!BossAlive) yield break;
            if (Player != null && Hazards.InRect(Player.transform.position, origin, fwd, pawLength, PawWidth))
            {
                Player.Health.TakeDamage(PawDamage);
                Player.Knockback(fwd * 8f + Vector3.up * 3f);
                Player.Shake(0.7f, 0.35f);
            }
            yield return Wait(0.6f);
            if (BossAlive) boss.SetControlled(false);
        }

        // ================================================================== 선인장 (Cactus)

        IEnumerator CactusLoop()
        {
            yield return Wait(3f);
            while (BossAlive)
            {
                yield return Wait(Random.Range(3.5f, 5f));
                if (!BossAlive || Player == null) yield break;
                float now = Time.time;
                CleanList(minis);
                if (now >= summonReadyAt && minis.Count <= 1 && Random.value < 0.4f) { summonReadyAt = now + 28f; yield return CactusSummon(); }
                else if (now >= waveReadyAt && Random.value < 0.4f) { waveReadyAt = now + 20f; yield return CactusWave(); }
                else yield return SpikeBomb(boss, SpikeCount, SpikeDamage, true);
            }
        }

        /// <summary>가시폭탄: count 개의 가시가 순차적으로 플레이어를 향해 날아감</summary>
        IEnumerator SpikeBomb(Enemy caster, int count, int damage, bool big)
        {
            if (caster == null || !caster.Alive) yield break;
            if (big)
            {
                caster.SetControlled(true);
                caster.PlayAction(Enemy.SpecialHash, 2f);
                yield return Wait(0.4f);
            }
            float height = caster.Def.Height * caster.Def.Scale;
            for (int i = 0; i < count && caster.Alive && Player != null; i++)
            {
                Vector3 from = caster.transform.position + Vector3.up * height * 0.85f + Random.insideUnitSphere * height * 0.12f;
                // 플레이어 위치 + 이동 방향으로 약간 앞 (가만히 서 있으면 맞음)
                Vector3 target = Player.transform.position + Player.Velocity * 0.35f;
                Vector2 jitter = Random.insideUnitCircle * (big ? 1.2f : 0.8f);
                target += new Vector3(jitter.x, 0f, jitter.y);
                Hz.LaunchSpike(from, target, big ? 1.0f : 0.9f, big ? 1.7f : 1.4f, damage);
                yield return Wait(big ? 0.28f : 0.35f);
            }
            if (big)
            {
                yield return Wait(0.5f);
                if (caster.Alive) caster.SetControlled(false);
            }
        }

        IEnumerator CactusWave()
        {
            boss.SetControlled(true);
            boss.PlayAction(Enemy.SpecialHash, 3f);
            Hud.I?.ShowWarning("선인장이 매우 화가 났습니다!! 황야에서 해일이 덮칠수도..?", 3.2f);
            Vector3 bossPos = boss.transform.position;
            Hz.PlayFountain(bossPos + Vector3.up * boss.Def.Height * boss.Def.Scale * 0.8f, 2.6f);
            yield return FaceFor(0.6f, 200f);
            if (!BossAlive) yield break;

            Vector3 dir = FlatDirToPlayer(bossPos);
            const float width = 24f, length = 80f;
            Vector3 origin = bossPos - dir * 2f;
            Hz.Rect(origin, dir, length, width, 2f, Hazards.Red);
            boss.PlayAction(Enemy.SpecialHash, 2f);
            yield return Wait(2f);
            if (!BossAlive) yield break;
            Hz.TidalWave(origin, dir, width, length, 17f, WaveDamage);
            Player?.Shake(0.25f, 1.0f);
            yield return Wait(1.2f);
            if (BossAlive) boss.SetControlled(false);
        }

        IEnumerator CactusSummon()
        {
            boss.SetControlled(true);
            boss.PlayAction(Enemy.SpecialHash, 1.8f);
            Hud.I?.ShowMessage("<color=#88ff66>미니 선인장 소환!</color>  <size=26>분신들도 가시폭탄을 던집니다</size>", 2.5f);
            AudioManager.I?.Play("SFX_BossRoar", boss.transform.position, 0.6f, 1.6f);
            yield return Wait(0.8f);
            var em = EnemyManager.I;
            for (int i = 0; i < MiniCount && BossAlive && em != null; i++)
            {
                float a = (i / (float)MiniCount) * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f);
                Vector3 p = boss.transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (Reach + Random.Range(2f, 4.5f));
                var mini = em.Spawn(EnemyDefs.MiniCactus, p, 1f, 1f);
                if (mini == null) continue;
                minis.Add(mini);
                miniNextSpike[mini] = Time.time + Random.Range(2.5f, 5f);
                Hz.SpiderBurst(p + Vector3.up * 0.5f);
                yield return Wait(0.12f);
            }
            yield return Wait(0.8f);
            if (BossAlive) boss.SetControlled(false);
        }

        /// <summary>미니 선인장: 각자 7~10초마다 가시폭탄(3개, 5 피해)</summary>
        void UpdateMinis()
        {
            if (minis.Count == 0 || Player == null) return;
            float now = Time.time;
            for (int i = minis.Count - 1; i >= 0; i--)
            {
                var m = minis[i];
                if (m == null || !m.Alive || m.Def != EnemyDefs.MiniCactus) { minis.RemoveAt(i); if (m != null) miniNextSpike.Remove(m); continue; }
                if (!miniNextSpike.TryGetValue(m, out float t) || now < t) continue;
                miniNextSpike[m] = now + Random.Range(7f, 10f);
                if (Vector3.Distance(m.transform.position, Player.transform.position) < 35f)
                    StartCoroutine(SpikeBomb(m, MiniSpikeCount, MiniSpikeDamage, false));
            }
        }

        static void CleanList(List<Enemy> list)
        {
            for (int i = list.Count - 1; i >= 0; i--)
                if (list[i] == null || !list[i].Alive) list.RemoveAt(i);
        }

        // ================================================================== 거미 여왕 (Alien)

        IEnumerator AlienLoop()
        {
            yield return Wait(2.5f);
            while (BossAlive)
            {
                float now = Time.time;
                CleanList(broods);
                if (now >= webReadyAt) { webReadyAt = now + 26f; yield return AlienWebs(); }
                else if (now >= queenReadyAt && broods.Count < 20 && Random.value < 0.5f) { queenReadyAt = now + 34f; yield return AlienQueen(); }
                else yield return AlienPools();
                yield return Wait(Random.Range(3.5f, 5.5f));
                if (Player == null) yield break;
            }
        }

        IEnumerator AlienWebs()
        {
            boss.SetControlled(true);
            boss.PlayAction(Enemy.AttackHash, 1.2f);
            Hud.I?.ShowMessage("<color=#e0e0ff>거미줄에선 거미만 안전하지</color>\n<size=24>거미줄 위에서는 이동속도 50% 감소</size>", 3f);
            AudioManager.I?.Play("SFX_WebCast", boss.transform.position, 1f, 0.8f);
            yield return Wait(0.45f);
            for (int i = 0; i < WebCount; i++)
            {
                Vector3 p = i < 2 && Player != null
                    ? Player.transform.position + (Random.insideUnitCircle * 6f).ToXZ()
                    : RandomArenaPoint(ArenaRadius - 4f);
                Hz.SpawnWeb(p, Random.Range(3.5f, 6.5f), Random.Range(24f, 32f));
                if (i % 3 == 0) AudioManager.I?.Play("SFX_WebCast", p, 0.6f, Random.Range(0.9f, 1.3f));
                yield return Wait(0.06f);
            }
            yield return Wait(0.6f);
            if (BossAlive) boss.SetControlled(false);
        }

        IEnumerator AlienQueen()
        {
            boss.SetControlled(true);
            boss.PlayAction(Enemy.SpecialHash, 2f);
            Hud.I?.ShowWarning("거미 여왕님이 자신의 새끼들을 보냅니다!! 대비하세요!!", 3f);
            AudioManager.I?.Play("SFX_BossRoar", boss.transform.position, 0.9f, 1.4f);
            yield return Wait(1.2f);
            var em = EnemyManager.I;
            // 100마리를 약 2초에 걸쳐 (프레임당 몇 마리씩)
            int spawned = 0;
            while (spawned < BroodCount && BossAlive && em != null)
            {
                int batch = Mathf.Min(5, BroodCount - spawned);
                for (int i = 0; i < batch; i++)
                {
                    Vector2 c = Random.insideUnitCircle.normalized * (Reach + Random.Range(1f, 5f));
                    var e = em.Spawn(EnemyDefs.Brood, boss.transform.position + new Vector3(c.x, 0f, c.y), 1f, 1f);
                    if (e != null) broods.Add(e);
                    spawned++;
                }
                yield return null;
            }
            yield return Wait(0.6f);
            if (BossAlive) boss.SetControlled(false);
        }

        IEnumerator AlienPools()
        {
            boss.SetControlled(true);
            // 앞발을 높이 들었다가 (약 1.25초) 내려친 뒤 맵 전역에 독 웅덩이
            boss.PlayAction(Enemy.SpecialHash, 1.9f);
            yield return Wait(1.25f);
            if (!BossAlive) yield break;
            Player?.Shake(0.45f, 0.4f);
            AudioManager.I?.Play("SFX_SpikeImpact", boss.transform.position, 1f, 0.5f);
            AudioManager.I?.Play("SFX_PoisonBubble", boss.transform.position, 0.8f, 0.8f);
            for (int i = 0; i < PoolCount; i++)
            {
                Vector3 p = i < 2 && Player != null
                    ? Player.transform.position + (Random.insideUnitCircle * 3f).ToXZ()
                    : RandomArenaPoint(ArenaRadius - 4f);
                Hz.SpawnPoisonPool(p, Random.Range(3f, 4.8f), 1.6f, 12f);
            }
            yield return Wait(0.8f);
            if (BossAlive) boss.SetControlled(false);
        }
    }

    static class VectorExt
    {
        public static Vector3 ToXZ(this Vector2 v) => new Vector3(v.x, 0f, v.y);
    }
}
