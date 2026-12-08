using UnityEngine;

namespace ProfileTest
{
    /// <summary>
    /// 1인칭 이동: WASD 이동, Shift 달리기, Space 점프, 마우스 시점.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController I { get; private set; }

        public float walkSpeed = 6f;
        public float sprintSpeed = 9f;
        public float jumpHeight = 1.25f;
        public float gravity = -22f;
        public float mouseSensitivity = 2f;

        public Camera Cam { get; private set; }
        public PlayerHealth Health { get; private set; }
        public WeaponSystem Weapons { get; private set; }
        public PhotonCannon Photon { get; private set; }
        public ComboSystem Combo { get; private set; }
        public PlayerLevel Level { get; private set; }
        public PlayerStatus Status { get; private set; }

        /// <summary>EX 스킬 사용 중 이동/시점 감속 배율</summary>
        public float MoveMultiplier = 1f;
        public float LookMultiplier = 1f;
        public float HorizontalSpeed { get; private set; }
        public Vector3 Velocity { get; private set; }
        public bool Grounded { get; private set; }
        public Vector2 LastLook { get; private set; }

        /// <summary>벤치마크 모드: 천천히 제자리 회전</summary>
        public bool AutoRotate;

        CharacterController cc;
        Transform pivot;
        float yaw, pitch, vy;
        float recoilPitch, recoilYaw;
        Vector3 planar;
        float shakeAmount, shakeUntil;

        public static PlayerController Create(Vector3 position, float yawDegrees)
        {
            var go = new GameObject("Player");
            go.layer = Layers.Player;
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yawDegrees, 0f));
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.45f;
            cc.slopeLimit = 50f;
            var pc = go.AddComponent<PlayerController>();
            pc.yaw = yawDegrees;
            return pc;
        }

        void Awake()
        {
            I = this;
            cc = GetComponent<CharacterController>();

            pivot = new GameObject("CameraPivot").transform;
            pivot.SetParent(transform, false);
            pivot.localPosition = new Vector3(0f, 1.62f, 0f);

            var camGo = new GameObject("PlayerCamera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(pivot, false);
            Cam = camGo.AddComponent<Camera>();
            Cam.fieldOfView = 72f;
            Cam.nearClipPlane = 0.03f;
            Cam.farClipPlane = 400f;
            camGo.AddComponent<AudioListener>();

            Health = gameObject.AddComponent<PlayerHealth>();
            Combo = gameObject.AddComponent<ComboSystem>();
            Combo.Init(Health);
            Level = gameObject.AddComponent<PlayerLevel>();
            Level.Init(Health);
            Status = gameObject.AddComponent<PlayerStatus>();
            Status.Init(Health);
            Weapons = gameObject.AddComponent<WeaponSystem>();
            Weapons.Init(this);
            Photon = gameObject.AddComponent<PhotonCannon>();
            Photon.Init(this);
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        /// <summary>보스 공격 등으로 밀려남 (수평 속도에 더해짐)</summary>
        public void Knockback(Vector3 velocity)
        {
            planar += new Vector3(velocity.x, 0f, velocity.z);
            if (velocity.y > 0f) vy = Mathf.Max(vy, velocity.y);
        }

        /// <summary>스테이지 이동: CharacterController 를 잠시 끄고 위치/방향 설정</summary>
        public void Teleport(Vector3 position, float yawDegrees)
        {
            cc.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yawDegrees, 0f));
            cc.enabled = true;
            yaw = yawDegrees;
            pitch = 0f;
            vy = 0f;
            planar = Vector3.zero;
        }

        public void AddRecoil(float degrees)
        {
            recoilPitch += degrees;
            recoilYaw += Random.Range(-degrees, degrees) * 0.35f;
        }

        public void Shake(float amount, float duration)
        {
            if (amount <= 0f) return;
            shakeAmount = Mathf.Max(shakeAmount, amount);
            shakeUntil = Time.time + duration;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            var gm = GameManager.I;
            bool input = gm != null && gm.InputEnabled && !Health.Dead;

            // ---- 시점
            Vector2 look = input ? GameInput.Look * (mouseSensitivity * LookMultiplier) : Vector2.zero;
            LastLook = look;
            yaw += look.x;
            pitch = Mathf.Clamp(pitch - look.y, -85f, 85f);
            if (AutoRotate)
            {
                yaw += 30f * dt;
                pitch = Mathf.MoveTowards(pitch, 4f, 20f * dt);
            }
            recoilPitch = Mathf.MoveTowards(recoilPitch, 0f, dt * (6f + recoilPitch * 6f));
            recoilYaw = Mathf.MoveTowards(recoilYaw, 0f, dt * 8f);

            Vector3 shake = Vector3.zero;
            if (Time.time < shakeUntil) shake = Random.insideUnitSphere * shakeAmount;
            else shakeAmount = 0f;

            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            pivot.localRotation = Quaternion.Euler(pitch - recoilPitch + shake.x * 3f, recoilYaw + shake.y * 3f, shake.z * 2f);

            // ---- 이동
            Vector2 mv = input ? GameInput.Move : Vector2.zero;
            float speed = input && GameInput.SprintHeld && mv.y > 0f ? sprintSpeed : walkSpeed;
            Vector3 wish = (transform.right * mv.x + transform.forward * mv.y);
            if (wish.sqrMagnitude > 1f) wish.Normalize();
            wish *= speed * MoveMultiplier * ComboSystem.Move * PlayerStatus.MoveFactor;   // 콤보 버프 / 젖음·거미줄 감속

            Grounded = cc.isGrounded;
            if (Grounded && vy < 0f) vy = -2f;
            if (input && Grounded && GameInput.JumpDown) vy = Mathf.Sqrt(jumpHeight * -2f * gravity);
            vy += gravity * dt;

            float accel = Grounded ? 60f : 14f;
            planar = Vector3.MoveTowards(planar, wish, accel * dt);
            Vector3 motion = planar + Vector3.up * vy;
            cc.Move(motion * dt);

            Velocity = motion;
            HorizontalSpeed = new Vector2(cc.velocity.x, cc.velocity.z).magnitude;

            // 맵 밖으로 떨어지면 복귀
            if (transform.position.y < -20f)
            {
                cc.enabled = false;
                transform.position = new Vector3(0f, 2f, 0f);
                cc.enabled = true;
                vy = 0f;
            }
        }
    }
}
