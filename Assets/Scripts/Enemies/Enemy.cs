using UnityEngine;
using UnityEngine.AI;

namespace ProfileTest
{
    /// <summary>
    /// 몬스터. 최적화 후에는 EnemyManager 가 Tick() 을 일괄 호출하고 경로 갱신을 프레임마다 나눠서 한다.
    /// 최적화 전(Unoptimized/Enemy.Legacy.cs)에는 각자 Update 에서 Find/GetComponent/전체 탐색을 한다.
    /// </summary>
    public partial class Enemy : MonoBehaviour
    {
        public static readonly int IdleHash = Animator.StringToHash("Idle");
        public static readonly int WalkHash = Animator.StringToHash("Walk");
        public static readonly int RunHash = Animator.StringToHash("Run");
        public static readonly int AttackHash = Animator.StringToHash("Attack");
        public static readonly int HitHash = Animator.StringToHash("Hit");
        public static readonly int DeathHash = Animator.StringToHash("Death");
        public static readonly int SpecialHash = Animator.StringToHash("Special");

        static float lastHurtSoundTime;

        public EnemyDef Def { get; private set; }
        public bool Alive { get; private set; }
        public bool Initialized { get; private set; }
        public int Hp { get; private set; }
        public int MaxHp { get; private set; }
        public float LastDamageTime { get; private set; } = -100f;
        /// <summary>이번 스폰의 공격력 (1분마다 증가하는 배율 적용)</summary>
        public int Damage { get; private set; }
        /// <summary>방어력: 받는 피해 × 100 / (100 + 방어력)  (Combat 에서 적용)</summary>
        public int Armor { get; private set; }
        /// <summary>보스 패턴 실행 중: 일반 추적/공격 AI 정지 (BossDirector 가 직접 움직임)</summary>
        public bool Controlled { get; private set; }
        public NavMeshAgent Agent => agent;
        public Animator Anim => anim;

        EnemyManager mgr;
        NavMeshAgent agent;
        Animator anim;
        CapsuleCollider capsule;
        Rigidbody body;
        Transform model;
        Renderer[] renderers;
        Material sharedMaterial;
        bool hasHitState;

        int currentAnim;
        float attackReadyAt, attackHitAt = -1f, animLockUntil, hitStunUntil, despawnAt = -1f;

        // ------------------------------------------------------------------ setup

        /// <summary>템플릿(비활성 상태) 생성: 루트 + NavMeshAgent + Capsule + Rigidbody + 모델</summary>
        public static GameObject BuildTemplate(EnemyDef def, Transform parent)
        {
            var root = new GameObject("Enemy_" + def.Name);
            root.SetActive(false);
            root.transform.SetParent(parent, false);

            var capsule = root.AddComponent<CapsuleCollider>();
            if (def.HitboxAlongZ)
            {
                // 몸이 앞뒤로 긴 보스(호랑이/외계생물): 캡슐을 Z 방향으로 눕힌다
                capsule.direction = 2;
                capsule.radius = def.Radius * def.Scale;
                capsule.height = def.HitboxLength * def.Scale;
                capsule.center = new Vector3(0f, def.HitboxCenterY, def.HitboxCenterZ) * def.Scale;
            }
            else
            {
                capsule.height = def.Height * def.Scale;
                capsule.radius = def.Radius * def.Scale;
                capsule.center = new Vector3(0f, capsule.height * 0.5f, 0f);
            }

            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            var agent = root.AddComponent<NavMeshAgent>();
            agent.enabled = false;
            agent.radius = def.Radius * def.Scale;
            agent.height = def.Height * def.Scale;
            agent.speed = MoveSpeedOf(def);
            agent.acceleration = 24f;
            agent.angularSpeed = 540f;
            agent.stoppingDistance = def.IsBoss ? Mathf.Max(def.AttackRange * 0.75f, def.Reach + 1f) : def.AttackRange * 0.75f; // 커진 보스가 플레이어를 몸으로 덮지 않게
            agent.autoBraking = false;
            if (def.IsBoss) agent.avoidancePriority = 10; // 보스는 잡몹을 밀고 지나감

            var prefab = Resources.Load<GameObject>("Monsters/" + def.Model);
            GameObject modelGo;
            if (prefab != null)
            {
                modelGo = Instantiate(prefab, root.transform, false);
            }
            else
            {
                // 모델이 없을 때를 위한 대체 캡슐
                modelGo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                DestroyImmediate(modelGo.GetComponent<Collider>());
                modelGo.transform.SetParent(root.transform, false);
                modelGo.transform.localPosition = Vector3.up;
                Debug.LogWarning("[ProfileTest] Monster model not found: Resources/Monsters/" + def.Model);
            }
            modelGo.name = "Model";
            modelGo.transform.localRotation = Quaternion.Euler(0f, def.ModelYaw, 0f);
            modelGo.transform.localScale = Vector3.one * def.Scale;

            var anim = modelGo.GetComponentInChildren<Animator>();
            if (anim == null && prefab != null) anim = modelGo.AddComponent<Animator>();
            if (anim != null)
            {
                anim.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>("Monsters/" + def.Model + "_AC");
                anim.applyRootMotion = false;
            }

            var mat = Mats.Get(def.Material, def.Tint);
            foreach (var r in modelGo.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
            }

            root.AddComponent<Enemy>();
            return root;
        }

        public void Init(EnemyDef def, EnemyManager manager)
        {
            Def = def;
            mgr = manager;
            agent = GetComponent<NavMeshAgent>();
            capsule = GetComponent<CapsuleCollider>();
            body = GetComponent<Rigidbody>();
            model = transform.Find("Model");
            anim = GetComponentInChildren<Animator>();
            renderers = GetComponentsInChildren<Renderer>(true);
            sharedMaterial = Mats.Get(def.Material, def.Tint);
            hasHitState = anim != null && anim.runtimeAnimatorController != null && anim.HasState(0, HitHash);
            mgr.Register(capsule, this);
            Initialized = true;
        }

        void OnDestroy()
        {
            if (mgr != null) mgr.UnregisterAll(this);
        }

        /// <summary>일반 몬스터 이동속도 배율 (보스는 패턴 연출 때문에 그대로 둔다)</summary>
        public const float RegularSpeedScale = 0.7f;
        public static float MoveSpeedOf(EnemyDef def) => def.IsBoss ? def.Speed : def.Speed * RegularSpeedScale;

        public void Spawn(Vector3 position, float hpMultiplier, float damageMultiplier = 1f, int armorBonus = 0)
        {
            transform.position = position;
            Alive = true;
            Controlled = false;
            MaxHp = Hp = Mathf.Max(1, Mathf.RoundToInt(Def.Hp * hpMultiplier));
            Damage = Mathf.Max(1, Mathf.RoundToInt(Def.Damage * damageMultiplier));
            Armor = Def.Armor + (Def.IsBoss || Def.Summoned ? 0 : armorBonus);
            LastDamageTime = -100f;
            currentAnim = 0;
            attackReadyAt = Time.time + 0.6f;
            attackHitAt = -1f;
            animLockUntil = 0f;
            hitStunUntil = 0f;
            despawnAt = -1f;

            capsule.enabled = true;
            agent.enabled = true;
            agent.Warp(position);
            agent.speed = MoveSpeedOf(Def) * Random.Range(0.9f, 1.1f);
            agent.avoidancePriority = Def.IsBoss ? 10 : Random.Range(30, 70);
            agent.isStopped = false;
            if (anim != null) anim.enabled = true;

            ApplyOptimizationState();
            PlayAnim(IdleHash);

            // 스폰 즉시 플레이어를 향해 추적 시작 (경로 갱신을 기다리지 않음)
            var player = PlayerController.I;
            if (player != null && agent.isOnNavMesh)
            {
                agent.SetDestination(player.transform.position);
                PlayAnim(Def.Runs ? RunHash : WalkHash);
            }
        }

        /// <summary>최적화 토글이 바뀌었을 때 / 스폰될 때 적용</summary>
        public void ApplyOptimizationState()
        {
            // ---- 물리
            bool phys = Opt.PhysicsSetup;
#if PT_UNOPTIMIZED
            if (!phys) LegacyPhysicsSetup();
            else
#endif
            {
                Layers.SetLayerRecursive(gameObject, Layers.Enemy);
                body.isKinematic = true;
                body.interpolation = RigidbodyInterpolation.None;
                body.collisionDetectionMode = CollisionDetectionMode.Discrete;
                body.constraints = RigidbodyConstraints.None;
                SetHitboxesEnabled(false);
            }
            agent.obstacleAvoidanceType = phys ? ObstacleAvoidanceType.LowQualityObstacleAvoidance : ObstacleAvoidanceType.HighQualityObstacleAvoidance;

            // ---- 렌더링 (머티리얼)
#if PT_UNOPTIMIZED
            if (!Opt.BatchedRendering) LegacyUniqueMaterial();
            else
#endif
            {
                for (int i = 0; i < renderers.Length; i++)
                    if (renderers[i].sharedMaterial != sharedMaterial) renderers[i].sharedMaterial = sharedMaterial;
            }

            // ---- 애니메이터 컬링
            if (anim != null)
                anim.cullingMode = Opt.AnimatorCulling ? AnimatorCullingMode.CullUpdateTransforms : AnimatorCullingMode.AlwaysAnimate;

            // ---- 머리 위 체력바 (World Space Canvas)
#if PT_UNOPTIMIZED
            LegacySetHealthBar(!Opt.LightsAndCanvases);
#endif
        }

        partial void SetHitboxesEnabled(bool on);

        // ------------------------------------------------------------------ update

        void Update()
        {
            if (despawnAt > 0f)
            {
                if (Time.time >= despawnAt) { despawnAt = -1f; mgr.Despawn(this); }
                return;
            }
#if PT_UNOPTIMIZED
            if (Alive && !Controlled && !Opt.CentralUpdate) LegacyUpdate();
            LegacyUpdateHealthBar();
#endif
        }

        /// <summary>최적화 후 AI: 매니저가 플레이어 위치를 한 번만 구해서 넘겨준다.</summary>
        public void Tick(Vector3 playerPos, PlayerHealth playerHealth, bool repath)
        {
            if (!Alive || Controlled) return;
            float now = Time.time;

            Vector3 to = playerPos - transform.position;
            to.y = 0f;
            float distSq = to.sqrMagnitude;
            float range = Def.AttackRange;

            if (Def.SelfDestruct && distSq <= range * range)
            {
                Explode(playerPos, playerHealth);
                return;
            }

            if (attackHitAt > 0f && now >= attackHitAt)
            {
                attackHitAt = -1f;
                float reach = range + 0.7f;
                if (distSq <= reach * reach && playerHealth != null) playerHealth.TakeDamage(Damage);
            }

            if (now < hitStunUntil) return;

            if (distSq <= range * range)
            {
                if (!agent.isStopped) agent.isStopped = true;
                if (distSq > 0.01f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 720f * Time.deltaTime);
                if (now >= attackReadyAt) StartAttack(now);
                else if (now >= animLockUntil) PlayAnim(IdleHash);
            }
            else
            {
                if (agent.isStopped) agent.isStopped = false;
                if (repath) agent.SetDestination(playerPos);
                if (now >= animLockUntil) PlayAnim(Def.Runs ? RunHash : WalkHash);
            }
        }

        void StartAttack(float now)
        {
            attackReadyAt = now + Def.AttackCooldown;
            attackHitAt = now + 0.35f;
            animLockUntil = now + 0.7f;
            currentAnim = 0;
            PlayAnim(AttackHash);
            AudioManager.I?.Play("SFX_EnemyAttack", transform.position, 0.6f, Random.Range(0.85f, 1.15f));
        }

        // ------------------------------------------------------------------ boss pattern control

        /// <summary>보스 패턴 시작/종료: 켜면 추적을 멈추고 BossDirector 가 위치/애니메이션을 직접 제어</summary>
        public void SetControlled(bool on)
        {
            if (!Alive) return;
            Controlled = on;
            attackHitAt = -1f;
            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = on;
                if (on) agent.velocity = Vector3.zero;
            }
            if (!on) { animLockUntil = 0f; currentAnim = 0; }
        }

        /// <summary>패턴용 애니메이션 재생 (Special 이 없는 모델은 Attack 으로 대체)</summary>
        public void PlayAction(int hash, float lockSeconds = 0f)
        {
            if (anim == null) return;
            if (hash == SpecialHash && !anim.HasState(0, SpecialHash)) hash = AttackHash;
            currentAnim = 0;
            PlayAnim(hash);
            animLockUntil = Time.time + lockSeconds;
        }

        /// <summary>목표 방향으로 회전 (초당 최대 각도)</summary>
        public void Face(Vector3 target, float degreesPerSecond)
        {
            Vector3 to = target - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 0.0001f) return;
            var look = Quaternion.LookRotation(to);
            transform.rotation = degreesPerSecond <= 0f ? look : Quaternion.RotateTowards(transform.rotation, look, degreesPerSecond * Time.deltaTime);
        }

        /// <summary>자폭 (거미 여왕의 새끼): 처치 보상 없이 사라지고 반경 안의 플레이어에게 피해 + 독</summary>
        void Explode(Vector3 playerPos, PlayerHealth playerHealth)
        {
            Vector3 center = transform.position + Vector3.up * 0.4f;
            Hazards.I?.SpiderBurst(center);
            AudioManager.I?.Play("SFX_SpiderPop", center, 0.9f, Random.Range(0.9f, 1.15f));
            Vector3 d = playerPos - transform.position;
            d.y = 0f;
            if (playerHealth != null && d.sqrMagnitude <= Def.SelfDestructRadius * Def.SelfDestructRadius)
            {
                playerHealth.TakeDamage(Damage);
                PlayerStatus.I?.ApplyPoison(6f);
            }
            Die(false);
            despawnAt = Time.time + 0.05f; // 터져서 시체가 남지 않음
            if (model != null) model.gameObject.SetActive(false);
        }

        void PlayAnim(int hash)
        {
            if (anim == null || currentAnim == hash) return;
            currentAnim = hash;
            anim.CrossFadeInFixedTime(hash, 0.15f, 0, 0f);
        }

        // ------------------------------------------------------------------ damage

        public bool IsHeadshot(Vector3 point)
        {
            if (Def.IsBoss) return false;
            return point.y > transform.position.y + Def.Height * Def.Scale * 0.78f;
        }

        /// <returns>이번 피해로 죽었으면 true</returns>
        public bool TakeDamage(int amount, Vector3 point, Vector3 direction)
        {
            if (!Alive) return false;
            Hp -= amount;
            LastDamageTime = Time.time;
            if (Hp <= 0)
            {
                Die();
                return true;
            }
            if (Time.time - lastHurtSoundTime > 0.08f)
            {
                lastHurtSoundTime = Time.time;
                AudioManager.I?.Play("SFX_EnemyHurt", point, 0.5f, Random.Range(0.85f, 1.2f));
            }
            if (hasHitState && amount >= Def.HitReactDamage && Time.time >= animLockUntil)
            {
                currentAnim = 0;
                PlayAnim(HitHash);
                hitStunUntil = Time.time + 0.25f;
                animLockUntil = hitStunUntil;
            }
            return false;
        }

        /// <summary>스테이지 클리어 시 남은 몬스터 정리: 킬/콤보/드랍 이벤트 없이 죽는 모션만</summary>
        public void Dismiss()
        {
            if (!Alive) return;
            Die(false);
        }

        void Die(bool notify = true)
        {
            Alive = false;
            Hp = 0;
            if (agent.enabled) { agent.isStopped = true; agent.enabled = false; }
            capsule.enabled = false;
            SetHitboxesEnabled(false);
            currentAnim = 0;
            PlayAnim(DeathHash);
            AudioManager.I?.Play("SFX_EnemyDeath", transform.position, 0.7f, Random.Range(0.85f, 1.1f));
            despawnAt = Time.time + Def.CorpseSeconds;
            mgr.OnEnemyKilled(this, notify);
        }

        /// <summary>풀로 돌아가기 직전 정리</summary>
        public void ResetForPool()
        {
            Alive = false;
            Controlled = false;
            despawnAt = -1f;
            if (agent != null && agent.enabled) agent.enabled = false;
            if (model != null && !model.gameObject.activeSelf) model.gameObject.SetActive(true);
        }
    }
}
