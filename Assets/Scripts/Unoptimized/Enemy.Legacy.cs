#if PT_UNOPTIMIZED
// =====================================================================================
//  최적화 전(Before) 코드 - 일부러 비효율적으로 작성됨.
//  Assets/csc.rsp 의 -define:PT_UNOPTIMIZED 가 있을 때만 컴파일된다.
//  ProfileTest > 3. Apply ALL Optimizations (After) 메뉴를 실행하면 define 이 제거되어 이 파일 전체가 빠진다.
// =====================================================================================
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ProfileTest
{
    public partial class Enemy
    {
        List<Collider> legacyHitboxes;
        GameObject healthBar;
        Image healthFill;

        static readonly string[] HitboxBones =
        {
            "Hips", "Spine1", "Spine2", "Head", "LeftArm", "LeftForeArm", "RightArm", "RightForeArm",
            "LeftUpLeg", "LeftLeg", "RightUpLeg", "RightLeg",
        };

        /// <summary>
        /// [Before] 적마다 개별 Update:
        ///  - 매 프레임 FindFirstObjectByType 로 플레이어 검색 + GetComponent
        ///  - 매 프레임 모든 적을 FindObjectsByType 으로 가져와 O(n^2) 거리 계산 (배열 할당)
        ///  - 매 프레임 SetDestination (경로 재계산)
        ///  - 문자열 기반 애니메이션 상태 비교
        /// </summary>
        void LegacyUpdate()
        {
            var playerCtrl = FindFirstObjectByType<PlayerController>();
            if (playerCtrl == null) return;
            var playerTransform = playerCtrl.GetComponent<Transform>();
            var playerHealth = playerCtrl.GetComponent<PlayerHealth>();
            var myAgent = GetComponent<UnityEngine.AI.NavMeshAgent>();
            var myAnim = GetComponentInChildren<Animator>();

            // 주변 적 밀어내기 계산 (NavMesh 회피가 이미 있으므로 사실상 불필요한 연산)
            var all = FindObjectsByType<Enemy>(FindObjectsSortMode.None);
            Vector3 separation = Vector3.zero;
            foreach (var other in all)
            {
                if (other == this || !other.Alive) continue;
                float d = Vector3.Distance(transform.position, other.transform.position);
                if (d < 1.2f && d > 0.001f) separation += (transform.position - other.transform.position) / d;
            }

            float now = Time.time;
            Vector3 to = playerTransform.position - transform.position;
            to.y = 0f;
            float dist = to.magnitude;

            if (Def.SelfDestruct && dist <= Def.AttackRange)
            {
                Explode(playerTransform.position, playerHealth);
                return;
            }

            if (attackHitAt > 0f && now >= attackHitAt)
            {
                attackHitAt = -1f;
                if (dist <= Def.AttackRange + 0.7f) playerHealth.TakeDamage(Damage);
            }
            if (now < hitStunUntil) return;

            if (dist <= Def.AttackRange)
            {
                myAgent.isStopped = true;
                if (dist > 0.1f) transform.rotation = Quaternion.LookRotation(to);
                if (now >= attackReadyAt) StartAttack(now);
                else if (now >= animLockUntil) LegacyPlay(myAnim, "Idle");
            }
            else
            {
                myAgent.isStopped = false;
                myAgent.SetDestination(playerTransform.position + separation * 0.5f);
                if (now >= animLockUntil) LegacyPlay(myAnim, Def.Runs ? "Run" : "Walk");
            }
        }

        void LegacyPlay(Animator a, string state)
        {
            if (a == null) return;
            // 문자열 비교 + 매 프레임 상태 조회
            if (!a.GetCurrentAnimatorStateInfo(0).IsName(state) && !a.IsInTransition(0))
            {
                a.CrossFade(state, 0.15f);
                currentAnim = Animator.StringToHash(state);
            }
        }

        /// <summary>
        /// [Before] 물리: Default 레이어(모든 것과 충돌), 동적 Rigidbody + Continuous,
        /// 뼈마다 BoxCollider 12개(애니메이션으로 매 프레임 움직이는 복합 콜라이더).
        /// </summary>
        void LegacyPhysicsSetup()
        {
            Layers.SetLayerRecursive(gameObject, Layers.Default);
            body.isKinematic = false;
            body.useGravity = false;
            body.constraints = RigidbodyConstraints.FreezeAll;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.interpolation = RigidbodyInterpolation.None;

            if (legacyHitboxes == null)
            {
                legacyHitboxes = new List<Collider>();
                foreach (var t in GetComponentsInChildren<Transform>(true))
                {
                    foreach (var bone in HitboxBones)
                    {
                        if (!t.name.EndsWith(bone)) continue;
                        var box = t.gameObject.AddComponent<BoxCollider>();
                        float s = Mathf.Max(0.0001f, t.lossyScale.x);
                        box.size = Vector3.one * (0.22f * Def.Scale / s);
                        legacyHitboxes.Add(box);
                        mgr.Register(box, this);
                        break;
                    }
                }
            }
            SetHitboxesEnabled(Alive);
        }

        partial void SetHitboxesEnabled(bool on)
        {
            if (legacyHitboxes == null) return;
            foreach (var c in legacyHitboxes) if (c != null) c.enabled = on;
        }

        /// <summary>[Before] renderer.material 접근으로 적마다 머티리얼 인스턴스 생성 (배칭 깨짐 + 파괴되지 않아 누수)</summary>
        void LegacyUniqueMaterial()
        {
            Color tint = Def.Tint * Random.Range(0.8f, 1.1f);
            tint.a = 1f;
            foreach (var r in renderers)
            {
                var m = r.material;   // 인스턴스 생성!
                Mats.SetColor(m, tint);
            }
        }

        /// <summary>[Before] 적마다 World Space Canvas 체력바 (모양은 최적화 후와 같은 타원형 검정 바탕 + 빨간 체력)</summary>
        void LegacySetHealthBar(bool on)
        {
            if (!on || Def.IsBoss)
            {
                if (healthBar != null) healthBar.SetActive(false);
                return;
            }
            if (healthBar == null)
            {
                healthBar = new GameObject("HealthBar", typeof(RectTransform));
                healthBar.transform.SetParent(transform, false);
                var canvas = healthBar.AddComponent<Canvas>();   // 몬스터마다 Canvas 1개 (배칭 안 됨)
                canvas.renderMode = RenderMode.WorldSpace;
                var rt = healthBar.GetComponent<RectTransform>();
                rt.sizeDelta = EnemyHealthBars.BarSize;
                rt.localPosition = new Vector3(0f, Def.Height * Def.Scale + 0.35f, 0f);
                rt.localScale = Vector3.one * 0.012f;
                healthFill = EnemyHealthBars.BuildBar(healthBar.transform, out var barRt);
                barRt.anchorMin = Vector2.zero; barRt.anchorMax = Vector2.one; barRt.sizeDelta = Vector2.zero;
            }
            healthBar.SetActive(true);
        }

        void LegacyUpdateHealthBar()
        {
            if (healthBar == null || !healthBar.activeSelf) return;
            if (!Alive) { healthBar.SetActive(false); return; }
            var cam = Camera.main;   // 매 프레임 Camera.main
            if (cam != null) healthBar.transform.rotation = Quaternion.LookRotation(healthBar.transform.position - cam.transform.position);
            healthFill.fillAmount = (float)Hp / MaxHp;   // 매 프레임 대입 -> 메시 재생성
        }
    }
}
#endif
