using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace ProfileTest
{
    /// <summary>
    /// 게임 진입점. 씬의 "GameManager" 오브젝트에 붙어 있으며 시스템/플레이어/HUD 를 생성하고 웨이브를 진행한다.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager I { get; private set; }

        public enum State { Title, Playing, Paused, GameOver }

        [Header("Waves")]
        public int baseEnemies = 6;
        public int enemiesPerWave = 4;
        public int maxAliveBase = 40;
        public float breakSeconds = 6f;

        [Header("Benchmark (F11)")]
        public int benchmarkEnemies = 120;
        public float benchmarkSeconds = 30f;

        public State CurrentState { get; private set; } = State.Title;
        public bool InputEnabled => CurrentState == State.Playing;
        public int Wave { get; private set; }
        public int EnemiesRemaining => toSpawn + (enemies != null ? enemies.AliveCount : 0);
        public bool Benchmark { get; private set; }

        MapProps map;
        EnemyManager enemies;
        RenderingTuner tuner;
        PlayerController player;
        int toSpawn;
        float nextSpawnTime, spawnInterval = 1f, breakUntil = -1f;
        int pumpkinsThisWave;

        // 벤치마크 측정
        float benchEnd, benchAccum, benchWorst;
        int benchFrames;

        // 원래 물리 설정 (종료 시 복원)
        bool[,] savedIgnore;
        bool savedAutoSync;
        float savedFixedDt;

        void Awake()
        {
            I = this;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            SavePhysicsSettings();

            map = FindFirstObjectByType<MapProps>();
            foreach (var cam in FindObjectsByType<Camera>(FindObjectsSortMode.None)) cam.gameObject.SetActive(false);

            var systems = new GameObject("Systems");
            systems.transform.SetParent(transform, false);
            systems.AddComponent<AudioManager>();
            systems.AddComponent<FxManager>();
            systems.AddComponent<PerfStats>();
            tuner = systems.AddComponent<RenderingTuner>();
            EnsureNavMesh();
            enemies = systems.AddComponent<EnemyManager>();
            enemies.Killed += OnEnemyKilled;

            Vector3 spawn = map != null && map.playerSpawn != null ? map.playerSpawn.position : new Vector3(0f, 0.1f, -20f);
            float yaw = map != null && map.playerSpawn != null ? map.playerSpawn.eulerAngles.y : 0f;
            player = PlayerController.Create(spawn, yaw);

            systems.AddComponent<Hud>();

            Opt.Changed += ApplyGlobalOptimization;
            ApplyGlobalOptimization();
            SetState(State.Title);
        }

        void OnDestroy()
        {
            Opt.Changed -= ApplyGlobalOptimization;
            RestorePhysicsSettings();
            if (I == this) I = null;
        }

        void EnsureNavMesh()
        {
            var tri = NavMesh.CalculateTriangulation();
            if (tri.vertices != null && tri.vertices.Length > 0) return;
            // 씬에 구운 NavMesh 가 없으면 런타임에 굽는다
            if (map != null && map.navMeshSurface != null)
            {
                var m = map.navMeshSurface.GetType().GetMethod("BuildNavMesh");
                if (m != null) m.Invoke(map.navMeshSurface, null);
                Debug.Log("[ProfileTest] NavMesh built at runtime.");
            }
            else Debug.LogWarning("[ProfileTest] No NavMesh in scene. Run menu ProfileTest > 1. Setup Project.");
        }

        // ------------------------------------------------------------------ optimization

        void ApplyGlobalOptimization()
        {
            bool phys = Opt.PhysicsSetup;
            Layers.ApplyCollisionMatrix(phys);
            Physics.autoSyncTransforms = !phys;           // 최적화 전: Transform 변경마다 물리 동기화
            Time.fixedDeltaTime = phys ? 0.02f : 0.01f;   // 최적화 전: 100Hz 물리
            Physics.reuseCollisionCallbacks = phys;
            if (map != null) map.ApplyOptimization();
            if (tuner != null && player != null) tuner.Apply(player.Cam);
        }

        void SavePhysicsSettings()
        {
            savedIgnore = new bool[32, 32];
            for (int a = 0; a < 32; a++)
                for (int b = 0; b < 32; b++)
                    savedIgnore[a, b] = Physics.GetIgnoreLayerCollision(a, b);
            savedAutoSync = Physics.autoSyncTransforms;
            savedFixedDt = Time.fixedDeltaTime;
        }

        void RestorePhysicsSettings()
        {
            if (savedIgnore == null) return;
            for (int a = 0; a < 32; a++)
                for (int b = a; b < 32; b++)
                    Physics.IgnoreLayerCollision(a, b, savedIgnore[a, b]);
            Physics.autoSyncTransforms = savedAutoSync;
            Time.fixedDeltaTime = savedFixedDt;
        }

        // ------------------------------------------------------------------ state

        void SetState(State s)
        {
            CurrentState = s;
            bool locked = s == State.Playing;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        public void OnPlayerDied()
        {
            if (CurrentState == State.GameOver) return;
            SetState(State.GameOver);
            if (Benchmark) EndBenchmark();
        }

        void Update()
        {
            HandleHotkeys();

            switch (CurrentState)
            {
                case State.Title:
                    if (GameInput.FireDown) { SetState(State.Playing); StartWave(1); }
                    break;
                case State.Paused:
                    if (GameInput.FireDown) SetState(State.Playing);
                    break;
                case State.GameOver:
                    if (GameInput.ReloadDown || GameInput.EnterDown)
                        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                    break;
                case State.Playing:
                    if (GameInput.EscapeDown) { SetState(State.Paused); break; }
                    // 에디터에서 Esc 등으로 커서 잠금이 풀린 경우
                    if (Cursor.lockState != CursorLockMode.Locked && Application.isFocused) SetState(State.Paused);
                    UpdateWaves();
                    break;
            }

            if (Benchmark) UpdateBenchmark();
        }

        void HandleHotkeys()
        {
            if (GameInput.TabDown) Hud.I?.ToggleStats();
            if (GameInput.FKeyDown(1)) Opt.SetAll(!Opt.AllOn);
            for (int i = 0; i < Opt.Count; i++)
                if (GameInput.FKeyDown(i + 2)) Opt.Toggle((OptFlag)i);
            if (GameInput.FKeyDown(11) && !Benchmark && CurrentState != State.GameOver) StartBenchmark();
            if (GameInput.FKeyDown(12) && CurrentState == State.Playing) SpawnRing(50, 12f, 30f);
        }

        // ------------------------------------------------------------------ waves

        void StartWave(int n)
        {
            Wave = n;
            toSpawn = baseEnemies + n * enemiesPerWave;
            spawnInterval = Mathf.Max(0.2f, 1.0f - n * 0.07f);
            nextSpawnTime = Time.time + 1.5f;
            pumpkinsThisWave = 0;
            breakUntil = -1f;
            Hud.I?.ShowMessage("WAVE " + n, 2.5f);
            AudioManager.I?.Play("SFX_WaveStart", player.transform.position, 0.8f, 1f, false);
        }

        void UpdateWaves()
        {
            if (Benchmark) return;
            if (breakUntil > 0f)
            {
                if (Time.time >= breakUntil) StartWave(Wave + 1);
                return;
            }
            int maxAlive = maxAliveBase + Wave * 2;
            if (toSpawn > 0 && Time.time >= nextSpawnTime && enemies.AliveCount < maxAlive)
            {
                if (SpawnOne(PickEnemy(), true) != null) toSpawn--;
                nextSpawnTime = Time.time + spawnInterval;
            }
            else if (toSpawn == 0 && enemies.AliveCount == 0)
            {
                breakUntil = Time.time + breakSeconds;
                player.Health.Heal(25);
                player.Weapons.OnWaveCleared();
                Hud.I?.ShowMessage("WAVE " + Wave + " CLEARED   +25 HP  +1 GRENADE", 3f);
            }
        }

        EnemyDef PickEnemy()
        {
            float r = Random.value;
            int maxPumpkins = Wave % 5 == 0 ? 3 : 1;
            if (Wave >= 4 && pumpkinsThisWave < maxPumpkins && r < 0.1f) { pumpkinsThisWave++; return EnemyDefs.Pumpkinhead; }
            if (Wave >= 3 && r < 0.35f) return EnemyDefs.Ghost;
            if (Wave >= 2 && r < 0.6f) return EnemyDefs.Skeleton;
            return EnemyDefs.Zombie;
        }

        Enemy SpawnOne(EnemyDef def, bool farFromPlayer)
        {
            Vector3 p = PickSpawnPoint(farFromPlayer);
            float hpMul = 1f + (Mathf.Max(1, Wave) - 1) * 0.12f;
            return enemies.Spawn(def, p, hpMul);
        }

        Vector3 PickSpawnPoint(bool farFromPlayer)
        {
            Vector3 pp = player.transform.position;
            if (map != null && map.spawnPoints != null && map.spawnPoints.Length > 0)
            {
                for (int tries = 0; tries < 8; tries++)
                {
                    var sp = map.spawnPoints[Random.Range(0, map.spawnPoints.Length)];
                    if (sp == null) continue;
                    Vector3 p = sp.position + new Vector3(Random.Range(-2f, 2f), 0f, Random.Range(-2f, 2f));
                    if (!farFromPlayer || (p - pp).sqrMagnitude > 15f * 15f) return p;
                }
            }
            Vector2 c = Random.insideUnitCircle.normalized * 30f;
            return new Vector3(c.x, 0f, c.y);
        }

        void OnEnemyKilled(Enemy e)
        {
            // 벤치마크 중에는 죽은 만큼 다시 소환해서 부하를 일정하게 유지
            if (Benchmark) SpawnRing(1, 14f, 30f);
        }

        void SpawnRing(int count, float minR, float maxR)
        {
            Vector3 c = player.transform.position;
            for (int i = 0; i < count; i++)
            {
                var def = EnemyDefs.All[Random.Range(0, 3)];
                if (Random.value < 0.05f) def = EnemyDefs.Pumpkinhead;
                Vector2 d = Random.insideUnitCircle.normalized * Random.Range(minR, maxR);
                enemies.Spawn(def, c + new Vector3(d.x, 0f, d.y), 1f);
            }
        }

        // ------------------------------------------------------------------ benchmark

        /// <summary>
        /// 동일한 조건으로 Before/After 를 캡처하기 위한 자동 시나리오:
        /// 고정 시드, 무적, AK-47 무한 탄약 자동 사격, 제자리 회전, 적 120마리 유지, 30초.
        /// </summary>
        void StartBenchmark()
        {
            if (CurrentState != State.Playing) SetState(State.Playing);
            Random.InitState(12345);
            Benchmark = true;
            enemies.DespawnAll();
            toSpawn = 0;
            breakUntil = -1f;
            player.Health.GodMode = true;
            player.AutoRotate = true;
            player.Weapons.SetTier(3);
            player.Weapons.InfiniteAmmo = true;
            player.Weapons.AutoFire = true;
            SpawnRing(benchmarkEnemies, 12f, 32f);
            benchEnd = Time.time + benchmarkSeconds;
            benchAccum = 0f; benchFrames = 0; benchWorst = 0f;
            Hud.I?.ShowMessage("BENCHMARK START (" + benchmarkSeconds + "s)", 2f);
            Debug.Log("[ProfileTest] Benchmark start. Optimizations: " + (Opt.AllOn ? "ALL ON" : "partial/OFF"));
        }

        void UpdateBenchmark()
        {
            float dt = Time.unscaledDeltaTime;
            benchAccum += dt;
            benchFrames++;
            if (dt > benchWorst) benchWorst = dt;
            if (Time.time >= benchEnd) EndBenchmark();
        }

        void EndBenchmark()
        {
            Benchmark = false;
            player.Health.GodMode = false;
            player.AutoRotate = false;
            player.Weapons.InfiniteAmmo = false;
            player.Weapons.AutoFire = false;
            float avgMs = 1000f * benchAccum / Mathf.Max(1, benchFrames);
            string result = "BENCHMARK  avg " + avgMs.ToString("0.00") + " ms (" + (1000f / Mathf.Max(0.01f, avgMs)).ToString("0") +
                            " fps)   worst " + (benchWorst * 1000f).ToString("0.0") + " ms";
            Debug.Log("[ProfileTest] " + result);
            Hud.I?.ShowMessage(result, 8f);
            enemies.DespawnAll();
            if (Wave < 1) Wave = 1;
            breakUntil = Time.time + 3f;
        }
    }
}
