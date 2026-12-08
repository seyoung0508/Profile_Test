using UnityEngine;

namespace ProfileTest
{
    /// <summary>
    /// 스테이지 맵 하나(에디터 메뉴 ProfileTest > Setup 이 Stage1~3 루트를 자동 생성).
    /// 현재 스테이지의 루트만 활성화되고, 환경(하늘/안개/환경광)을 적용한다.
    /// 렌더링/물리 최적화 토글을 맵 오브젝트에 적용한다.
    /// </summary>
    public partial class MapProps : MonoBehaviour
    {
        [Header("Stage")]
        public int stageNumber = 1;
        public Material skybox;
        public Color fogColor = new Color(0.33f, 0.36f, 0.42f);
        public float fogStart = 25f;
        public float fogEnd = 130f;
        public Color ambientSky = new Color(0.36f, 0.4f, 0.5f);
        public Color ambientEquator = new Color(0.25f, 0.25f, 0.28f);
        public Color ambientGround = new Color(0.12f, 0.11f, 0.1f);
        public Transform bossSpawn;
        public float arenaRadius;        // 생성될 때의 맵 반경 (0 이면 예전 버전 맵)

        [Header("Content")]
        public Transform playerSpawn;
        public Transform[] spawnPoints;
        public Transform staticRoot;     // 움직이지 않는 지오메트리 (Static Batching 대상)
        public Renderer[] props;         // 머티리얼 인스턴스화 대상(상자, 벽, 건물 등)
        public Light[] lamps;            // 가로등 포인트 라이트
        public Rigidbody[] barrels;      // 밀리는 드럼통
        public Light sun;
        public Behaviour navMeshSurface; // Unity.AI.Navigation.NavMeshSurface (패키지 의존을 줄이려고 Behaviour 로 보관)

        Material[] originalShared;
        bool staticBatched;

        void Awake() => CaptureOriginals();

        /// <summary>이 스테이지로 전환: 루트 활성화 + 하늘/안개/환경광/태양 적용</summary>
        public void Activate()
        {
            gameObject.SetActive(true);
            if (skybox != null) RenderSettings.skybox = skybox;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = ambientEquator;
            RenderSettings.ambientGroundColor = ambientGround;
            if (sun != null) RenderSettings.sun = sun;
            DynamicGI.UpdateEnvironment();
        }

        public void Deactivate() => gameObject.SetActive(false);

        void CaptureOriginals()
        {
            if (originalShared != null) return;
            if (props == null) props = new Renderer[0];
            originalShared = new Material[props.Length];
            for (int i = 0; i < props.Length; i++) originalShared[i] = props[i] != null ? props[i].sharedMaterial : null;
        }

        public void ApplyOptimization()
        {
            CaptureOriginals(); // GameManager.Awake 가 먼저 실행될 수도 있으므로
            // ---- Frame Debugger: 공유 머티리얼 + Static Batching
#if PT_UNOPTIMIZED
            if (!Opt.BatchedRendering) LegacyUniqueMaterials();
            else
#endif
            {
                for (int i = 0; i < props.Length; i++)
                    if (props[i] != null && originalShared[i] != null) props[i].sharedMaterial = originalShared[i];
                if (!staticBatched && staticRoot != null)
                {
                    StaticBatchingUtility.Combine(staticRoot.gameObject);
                    staticBatched = true;
                }
            }

            // ---- 가로등 그림자 (포인트 라이트 그림자 = 큐브맵 6면 렌더)
            bool lightsOpt = Opt.LightsAndCanvases;
            if (lamps != null)
                foreach (var l in lamps)
                    if (l != null) l.shadows = lightsOpt ? LightShadows.None : LightShadows.Soft;
            if (sun != null) sun.shadows = LightShadows.Soft;

            // ---- 드럼통 물리
            bool phys = Opt.PhysicsSetup;
            if (barrels != null)
                foreach (var rb in barrels)
                {
                    if (rb == null) continue;
                    rb.sleepThreshold = phys ? 0.005f : 0f;   // 0 이면 절대 잠들지 않음
                    rb.solverIterations = phys ? 6 : 30;
                    rb.collisionDetectionMode = phys ? CollisionDetectionMode.Discrete : CollisionDetectionMode.ContinuousDynamic;
                    rb.gameObject.layer = phys ? Layers.Environment : Layers.Default;
                    if (!phys) rb.WakeUp();
                }
        }
    }
}
