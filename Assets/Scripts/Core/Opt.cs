using System;
using UnityEngine;

namespace ProfileTest
{
    /// <summary>
    /// 최적화 항목. 각 항목은 런타임에 F키로 켜고 끌 수 있어서 같은 장면에서 Before/After 비교 캡처가 가능하다.
    /// </summary>
    public enum OptFlag
    {
        Pooling = 0,          // F2  Object Pooling (Instantiate/Destroy -> Pool)       : Profiler, Memory Profiler
        CachedLookups = 1,    // F3  Find/GetComponent/Resources.Load 캐싱                : Profiler, Project Auditor
        CentralUpdate = 2,    // F4  Enemy 개별 Update -> EnemyManager 일괄 Tick + 경로 갱신 분산 : Profiler
        NonAllocQueries = 3,  // F5  RaycastAll/OverlapSphere/LINQ -> NonAlloc            : Profiler(GC.Alloc), Project Auditor
        CachedUI = 4,         // F6  매 프레임 string 생성 -> 값 변경시에만 UI 갱신          : Profiler, Memory Profiler
        BatchedRendering = 5, // F7  머티리얼 인스턴스/배칭 off -> 공유 머티리얼 + SRP Batcher + Static Batching : Frame Debugger
        PhysicsSetup = 6,     // F8  레이어 충돌 매트릭스, Kinematic, 단순 콜라이더, 고정 타임스텝 : Physics Debugger
        LightsAndCanvases = 7,// F9  그림자 드리우는 포인트라이트 + 적마다 World Canvas -> 정리 : Frame Debugger, Profiler
        AnimatorCulling = 8,  // F10 Animator AlwaysAnimate -> CullUpdateTransforms        : Profiler
    }

    public static class Opt
    {
        public const int Count = 9;

#if PT_UNOPTIMIZED
        /// <summary>최적화 전 코드가 컴파일되어 있는지 (Assets/csc.rsp 의 -define:PT_UNOPTIMIZED)</summary>
        public static readonly bool LegacyCodeCompiled = true;
#else
        public static readonly bool LegacyCodeCompiled = false;
#endif

        static readonly bool[] flags = new bool[Count];
        public static event Action Changed;

        public static readonly string[] Names =
        {
            "Object Pooling",
            "Cached Lookups",
            "Central Update / AI LOD",
            "NonAlloc Queries",
            "GC-free UI",
            "Batched Rendering",
            "Physics Setup",
            "Lights & Canvases",
            "Animator Culling",
        };

        static Opt()
        {
            // 최적화 전 코드가 들어있는 빌드는 "모두 OFF(최적화 전)" 상태로 시작한다.
            // 최적화 전 코드를 제거한 빌드(최종본)는 항상 모두 ON.
            for (int i = 0; i < Count; i++) flags[i] = !LegacyCodeCompiled;
        }

        public static bool Get(OptFlag f) => !LegacyCodeCompiled || flags[(int)f];

        public static void Set(OptFlag f, bool value)
        {
            if (!LegacyCodeCompiled) return;
            if (flags[(int)f] == value) return;
            flags[(int)f] = value;
            Changed?.Invoke();
        }

        public static void Toggle(OptFlag f) => Set(f, !Get(f));

        public static bool AllOn
        {
            get
            {
                for (int i = 0; i < Count; i++) if (!Get((OptFlag)i)) return false;
                return true;
            }
        }

        public static void SetAll(bool value)
        {
            if (!LegacyCodeCompiled) return;
            for (int i = 0; i < Count; i++) flags[i] = value;
            Changed?.Invoke();
        }

        public static bool Pooling => Get(OptFlag.Pooling);
        public static bool CachedLookups => Get(OptFlag.CachedLookups);
        public static bool CentralUpdate => Get(OptFlag.CentralUpdate);
        public static bool NonAllocQueries => Get(OptFlag.NonAllocQueries);
        public static bool CachedUI => Get(OptFlag.CachedUI);
        public static bool BatchedRendering => Get(OptFlag.BatchedRendering);
        public static bool PhysicsSetup => Get(OptFlag.PhysicsSetup);
        public static bool LightsAndCanvases => Get(OptFlag.LightsAndCanvases);
        public static bool AnimatorCulling => Get(OptFlag.AnimatorCulling);
    }
}
