using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ProfileTest
{
    /// <summary>
    /// 새 Input System / 구 Input Manager 어느 쪽 설정이든 동작하도록 감싼 입력 래퍼.
    /// </summary>
    public static class GameInput
    {
#if ENABLE_INPUT_SYSTEM
        static readonly Key[] fKeys = { Key.F1, Key.F2, Key.F3, Key.F4, Key.F5, Key.F6, Key.F7, Key.F8, Key.F9, Key.F10, Key.F11, Key.F12 };

        static bool K(Key k) { var kb = Keyboard.current; return kb != null && kb[k].isPressed; }
        static bool KD(Key k) { var kb = Keyboard.current; return kb != null && kb[k].wasPressedThisFrame; }

        public static Vector2 Move
        {
            get
            {
                float x = (K(Key.D) ? 1f : 0f) - (K(Key.A) ? 1f : 0f);
                float y = (K(Key.W) ? 1f : 0f) - (K(Key.S) ? 1f : 0f);
                return new Vector2(x, y);
            }
        }

        /// <summary>구 Input Manager 의 "Mouse X/Y" 와 비슷한 크기로 맞춘 마우스 이동량</summary>
        public static Vector2 Look
        {
            get { var m = Mouse.current; return m == null ? Vector2.zero : m.delta.ReadValue() * 0.1f; }
        }

        public static float Scroll
        {
            get
            {
                var m = Mouse.current;
                if (m == null) return 0f;
                float y = m.scroll.ReadValue().y; // 버전/OS 마다 1 또는 120 단위 -> 부호만 사용
                return Mathf.Abs(y) < 0.01f ? 0f : Mathf.Sign(y);
            }
        }

        public static bool FireHeld { get { var m = Mouse.current; return m != null && m.leftButton.isPressed; } }
        public static bool FireDown { get { var m = Mouse.current; return m != null && m.leftButton.wasPressedThisFrame; } }
        public static bool AimHeld { get { var m = Mouse.current; return m != null && m.rightButton.isPressed; } }
        public static bool JumpDown => KD(Key.Space);
        public static bool SprintHeld => K(Key.LeftShift);
        public static bool ReloadDown => KD(Key.R);
        public static bool Slot1Down => KD(Key.Digit1);
        public static bool Slot2Down => KD(Key.Digit2);
        public static bool Slot3Down => KD(Key.Digit3);
        public static bool QuickGrenadeDown => KD(Key.G);
        public static bool SkillDown => KD(Key.Q);
        public static bool DebugFillDown => KD(Key.K);
        public static bool DebugBossDown => KD(Key.B);
        public static bool EscapeDown => KD(Key.Escape);
        public static bool TabDown => KD(Key.Tab);
        public static bool EnterDown => KD(Key.Enter);
        public static bool FKeyDown(int n) => n >= 1 && n <= 12 && KD(fKeys[n - 1]);

        static readonly Key[] choiceKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5 };
        static readonly Key[] choicePad = { Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5 };
        /// <summary>레벨업 강화 선택 키 (1 ~ 5)</summary>
        public static bool ChoiceDown(int n) => n >= 1 && n <= 5 && (KD(choiceKeys[n - 1]) || KD(choicePad[n - 1]));
        public static Vector2 MousePosition { get { var m = Mouse.current; return m == null ? Vector2.zero : m.position.ReadValue(); } }
#else
        static readonly KeyCode[] fKeys = { KeyCode.F1, KeyCode.F2, KeyCode.F3, KeyCode.F4, KeyCode.F5, KeyCode.F6, KeyCode.F7, KeyCode.F8, KeyCode.F9, KeyCode.F10, KeyCode.F11, KeyCode.F12 };

        public static Vector2 Move
        {
            get
            {
                float x = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
                float y = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
                return new Vector2(x, y);
            }
        }

        public static Vector2 Look => new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
        public static float Scroll => Input.mouseScrollDelta.y;
        public static bool FireHeld => Input.GetMouseButton(0);
        public static bool FireDown => Input.GetMouseButtonDown(0);
        public static bool AimHeld => Input.GetMouseButton(1);
        public static bool JumpDown => Input.GetKeyDown(KeyCode.Space);
        public static bool SprintHeld => Input.GetKey(KeyCode.LeftShift);
        public static bool ReloadDown => Input.GetKeyDown(KeyCode.R);
        public static bool Slot1Down => Input.GetKeyDown(KeyCode.Alpha1);
        public static bool Slot2Down => Input.GetKeyDown(KeyCode.Alpha2);
        public static bool Slot3Down => Input.GetKeyDown(KeyCode.Alpha3);
        public static bool QuickGrenadeDown => Input.GetKeyDown(KeyCode.G);
        public static bool SkillDown => Input.GetKeyDown(KeyCode.Q);
        public static bool DebugBossDown => Input.GetKeyDown(KeyCode.B);
        public static bool DebugFillDown => Input.GetKeyDown(KeyCode.K);
        public static bool EscapeDown => Input.GetKeyDown(KeyCode.Escape);
        public static bool TabDown => Input.GetKeyDown(KeyCode.Tab);
        public static bool EnterDown => Input.GetKeyDown(KeyCode.Return);
        public static bool FKeyDown(int n) => n >= 1 && n <= 12 && Input.GetKeyDown(fKeys[n - 1]);

        /// <summary>레벨업 강화 선택 키 (1 ~ 5)</summary>
        public static bool ChoiceDown(int n) => n >= 1 && n <= 5 && (Input.GetKeyDown(KeyCode.Alpha0 + n) || Input.GetKeyDown(KeyCode.Keypad0 + n));
        public static Vector2 MousePosition => Input.mousePosition;
#endif
    }
}
