using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProfileTest
{
    /// <summary>
    /// 게임 진입점. 씬의 "GameManager" 오브젝트에 붙어 있으며 시스템/플레이어/HUD 를 생성하고 스테이지를 진행한다.
    ///  - 스테이지 3개 (황야 → 버려진 숲 → 외계 행성), 각 스테이지 맵은 씬의 Stage{n} 루트(MapProps)
    ///  - 몬스터는 시간에 따라 지수함수로 늘어난다 (SpawnCurve)
    ///  - 5분 버티면 보스 등장, 보스를 잡으면 스테이지 클리어 → 다음 스테이지
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager I { get; private set; }

        /// <summary>맵 이동 가능 반경 (StageBuilder 의 보이지 않는 벽과 같은 값). 예전 58m 에서 지름 약 5배(넓이 약 27배)로 확장</summary>
        public const float ArenaRadius = 300f;

        public enum State { Title, Playing, Paused, GameOver, Victory }

        [Header("Benchmark (F11)")]
        public int benchmarkEnemies = 120;
        public float benchmarkSeconds = 30f;

        public State CurrentState { get; private set; } = State.Title;
        /// <summary>조작 가능 여부: 스테이지 전환 / 스턴 / 광자포 컷신 중에는 불가</summary>
        public bool Transitioning => transitioning;
        public bool InputEnabled => CurrentState == State.Playing && !transitioning && !PlayerStatus.Stunned && !PhotonCannon.InCinematic && !LevelUpUI.Choosing && !StageIntro.Playing;
        public bool Benchmark { get; private set; }

        // ---- 스테이지 상태 (HUD 가 읽음)
        public int StageIndex { get; private set; }
        public StageDef Stage => StageDefs.All[StageIndex];
        public float StageTime { get; private set; }
        public float TimeToBoss => Mathf.Max(0f, SpawnCurve.StageSeconds - StageTime);
        public Enemy Boss { get; private set; }
        public bool BossActive => Boss != null && Boss.Alive;
        public bool StageCleared { get; private set; }
        public int AliveCount => enemies != null ? enemies.AliveCount : 0;
        public float CurrentSpawnRate => bossSpawned ? SpawnCurve.BossPhaseRate : SpawnCurve.Rate(StageTime);
        /// <summary>몬스터 강화 단계 (1분마다 +1)</summary>
        public int PowerLevel => SpawnCurve.Minute(StageTime);
        public float RunTime { get; private set; }

        MapProps[] maps;
        MapProps map;
        EnemyManager enemies;
        ItemManager items;
        GemManager gems;
        RenderingTuner tuner;
        PlayerController player;
        BossDirector bossDirector;
        Hazards hazards;
        float spawnAccumulator;
        int pendingHorde, nextHorde, lastMinute;
        MonsterPortals portals;
        StageIntro intro;
        bool bossSpawned, transitioning;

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
            Time.timeScale = 1f;          // 일시정지 상태에서 씬을 다시 불러와도 정상 속도로
            AudioListener.pause = false;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            SavePhysicsSettings();

            maps = FindObjectsByType<MapProps>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            System.Array.Sort(maps, (x, y) => x.stageNumber.CompareTo(y.stageNumber));
            for (int i = 1; i < maps.Length; i++) maps[i].Deactivate();
            map = maps.Length > 0 ? maps[0] : null;
            if (map != null) map.Activate();
            foreach (var cam in FindObjectsByType<Camera>(FindObjectsSortMode.None)) cam.gameObject.SetActive(false);

            var systems = new GameObject("Systems");
            systems.transform.SetParent(transform, false);
            systems.AddComponent<AudioManager>();
            systems.AddComponent<FxManager>();
            systems.AddComponent<PerfStats>();
            tuner = systems.AddComponent<RenderingTuner>();
            EnsureNavMesh(map);
            enemies = systems.AddComponent<EnemyManager>();
            enemies.Killed += OnEnemyKilled;
            items = systems.AddComponent<ItemManager>();
            gems = systems.AddComponent<GemManager>();
            hazards = systems.AddComponent<Hazards>();
            bossDirector = systems.AddComponent<BossDirector>();
            portals = systems.AddComponent<MonsterPortals>();
            intro = systems.AddComponent<StageIntro>();

            Vector3 spawn = map != null && map.playerSpawn != null ? map.playerSpawn.position : new Vector3(0f, 0.1f, -20f);
            float yaw = map != null && map.playerSpawn != null ? map.playerSpawn.eulerAngles.y : 0f;
            player = PlayerController.Create(spawn, yaw);

            systems.AddComponent<Hud>();
            systems.AddComponent<DamageNumbers>();
            systems.AddComponent<EnemyHealthBars>();
            systems.AddComponent<BossNameplate>();
            systems.AddComponent<LevelUpUI>();
            systems.AddComponent<TitleMenu>();

            Opt.Changed += ApplyGlobalOptimization;
            ApplyGlobalOptimization();
            SetState(State.Title);

            // 씬이 예전 맵(좁은 맵)으로 남아 있으면 알려 준다 (맵은 Git 에 없고 Setup 으로 생성되기 때문)
            if (map != null && !Mathf.Approximately(map.arenaRadius, ArenaRadius))
            {
                const string msg = "맵이 예전 버전입니다. 메뉴 ProfileTest > 1. Setup Project 를 다시 실행하세요.";
                Debug.LogError("[ProfileTest] " + msg);
                Hud.I?.ShowWarning(msg, 12f);
            }
        }

        void OnDestroy()
        {
            Opt.Changed -= ApplyGlobalOptimization;
            RestorePhysicsSettings();
            if (I == this) I = null;
        }

        static void EnsureNavMesh(MapProps m)
        {
            if (m == null || m.navMeshSurface == null)
            {
                Debug.LogWarning("[ProfileTest] No NavMeshSurface in scene. Run menu ProfileTest > 1. Setup Project.");
                return;
            }
            // 에디터에서 구운 데이터가 없으면 런타임에 굽는다 (Unity.AI.Navigation 을 직접 참조하지 않기 위해 리플렉션)
            var type = m.navMeshSurface.GetType();
            var data = type.GetProperty("navMeshData")?.GetValue(m.navMeshSurface);
            if (data != null) return;
            var build = type.GetMethod("BuildNavMesh");
            if (build != null)
            {
                build.Invoke(m.navMeshSurface, null);
                Debug.Log("[ProfileTest] NavMesh built at runtime for stage " + m.stageNumber);
            }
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

        float pausedTimeScale = 1f;

        void SetState(State s)
        {
            // 일시정지: 게임 시간과 소리를 멈추고, 풀 때 원래 속도로 되돌린다
            if (s == State.Paused && CurrentState != State.Paused)
            {
                pausedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
                Time.timeScale = 0f;
                AudioListener.pause = true;
            }
            else if (s != State.Paused && CurrentState == State.Paused)
            {
                Time.timeScale = pausedTimeScale;
                AudioListener.pause = false;
            }
            CurrentState = s;
            bool locked = s == State.Playing;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        /// <summary>메인 메뉴의 "게임 시작" 버튼 / Enter</summary>
        public void StartGame()
        {
            if (CurrentState != State.Title) return;
            SetState(State.Playing);
            BeginStage(0);
            StartCoroutine(RunIntro(false));
        }

        /// <summary>스테이지 시작 연출: 하늘에서 맵 전체를 보여 준 뒤 플레이어 시점으로 내려옴 (모든 스테이지 동일)</summary>
        IEnumerator RunIntro(bool fromBlack)
        {
            if (!Benchmark && intro != null)
            {
                Vector3 center = map != null ? new Vector3(map.transform.position.x, 0f, map.transform.position.z) : Vector3.zero;
                yield return intro.Play(player, Stage, center, fromBlack);
            }
            ShowStageMessage();
        }

        void ShowStageMessage()
        {
            var st = Stage;
            Hud.I?.ShowMessage("STAGE " + st.Number + "  -  " + st.Name + "\n<size=26>" + st.Subtitle + "   |   5분 동안 생존하라!\n포탈 " + PortalLayout.For(st.Number).Length + "개에서 몬스터가 쏟아집니다</size>", 4f);
            AudioManager.I?.Play("SFX_WaveStart", player.transform.position, 0.8f, 1f, false);
        }

        public void OnPlayerDied()
        {
            if (CurrentState == State.GameOver) return;
            SetState(State.GameOver);
            if (bossDirector != null) bossDirector.End();
            if (Benchmark) EndBenchmark();
        }

        void Update()
        {
            HandleHotkeys();

            switch (CurrentState)
            {
                case State.Title:
                    // 시작/종료는 메인 메뉴 버튼(TitleMenu)이 처리
                    break;
                case State.Paused:
                    if (GameInput.FireDown) SetState(State.Playing);
                    break;
                case State.GameOver:
                case State.Victory:
                    if (GameInput.ReloadDown || GameInput.EnterDown)
                        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                    break;
                case State.Playing:
                    if (LevelUpUI.Choosing) break;   // 강화 선택 창: 게임 정지 + 커서 풀림 (일시정지로 넘기지 않음)
                    if (PhotonCannon.InCinematic) break; // 광자포 컷신 중에는 일시정지 안 함 (컷신이 시간을 따로 멈춰 둠)
                    if (StageIntro.Playing) break;       // 스테이지 시작 연출 중: 시간/스폰 정지
                    if (GameInput.EscapeDown) { SetState(State.Paused); break; }
                    // 에디터에서 Esc 등으로 커서 잠금이 풀린 경우
                    if (Cursor.lockState != CursorLockMode.Locked && Application.isFocused) SetState(State.Paused);
                    UpdateStage(Time.deltaTime);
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
            if (GameInput.FKeyDown(11) && !Benchmark && CurrentState != State.GameOver && !transitioning) StartBenchmark();
            if (GameInput.FKeyDown(12) && CurrentState == State.Playing) SpawnRing(50, 12f, 30f);
            if (GameInput.DebugBossDown && CurrentState == State.Playing && !Benchmark && !transitioning)
            {
                // 테스트용: 1번 = 보스까지 시간 건너뛰기, 2번 = 보스 처치
                if (!bossSpawned) StageTime = SpawnCurve.StageSeconds;
                else if (BossActive) Boss.TakeDamage(Boss.Hp, Boss.transform.position + Vector3.up * 2f, Vector3.forward);
            }
        }

        // ------------------------------------------------------------------ stages

        MapProps MapFor(int stageIndex)
        {
            if (maps == null || maps.Length == 0) return null;
            return maps[Mathf.Clamp(stageIndex, 0, maps.Length - 1)];
        }

        void BeginStage(int index)
        {
            StageIndex = index;
            StageTime = 0f;
            spawnAccumulator = 0f;
            pendingHorde = 0;
            nextHorde = 0;
            lastMinute = 0;
            bossSpawned = false;
            Boss = null;
            StageCleared = false;
            var st = Stage;
            portals?.Activate(st.Number);
        }

        void UpdateStage(float dt)
        {
            if (Benchmark || transitioning || StageCleared) return;
            RunTime += dt;
            StageTime += dt;

            if (!bossSpawned && StageTime >= SpawnCurve.StageSeconds) SpawnBoss();

            // 1분마다 몬스터 강화 알림
            int minute = SpawnCurve.Minute(StageTime);
            if (minute != lastMinute && !bossSpawned)
            {
                lastMinute = minute;
                Hud.I?.ShowMessage("<color=#ff6644>" + minute + "분 경과 - 몬스터가 강해집니다!</color>\n<size=26>체력 +" +
                                   Mathf.RoundToInt(SpawnCurve.HpPerMinute * minute * 100f) + "%   공격력 +" +
                                   Mathf.RoundToInt(SpawnCurve.DamagePerMinute * minute * 100f) + "%</size>", 3f);
                AudioManager.I?.Play("SFX_Warning", player.transform.position, 0.6f, 0.9f, false);
            }

            int budget = SpawnCurve.SpawnPerFrame;

            // 포위 웨이브: 정해진 시각에 플레이어를 원형으로 둘러싸는 무리
            if (!bossSpawned && nextHorde < SpawnCurve.HordeTimes.Length && StageTime >= SpawnCurve.HordeTimes[nextHorde])
            {
                pendingHorde += SpawnCurve.HordeSizes[nextHorde];
                hordeAngle = Random.Range(0f, 360f);
                nextHorde++;
                portals?.Surge();
                Hud.I?.ShowWarning("포탈에서 몬스터 웨이브가 쏟아집니다!!", 2.5f);
            }
            while (pendingHorde > 0 && budget > 0 && enemies.AliveCount < SpawnCurve.HardCap)
            {
                SpawnHordeMember();
                pendingHorde--;
                budget--;
            }

            // 지수 스폰: 누적기에 r(t)·dt 를 더하고 1 이 넘을 때마다 한 마리 (동시 최대 M(t) 까지)
            int maxAlive = bossSpawned ? SpawnCurve.BossPhaseMaxAlive : SpawnCurve.MaxAlive(StageTime);
            spawnAccumulator += CurrentSpawnRate * dt;
            while (spawnAccumulator >= 1f && enemies.AliveCount < maxAlive && budget-- > 0)
            {
                SpawnOne(SpawnCurve.Pick(StageTime, StageIndex), true);
                spawnAccumulator -= 1f;
            }
            if (enemies.AliveCount >= maxAlive) spawnAccumulator = Mathf.Min(spawnAccumulator, 1f);

            if (bossSpawned && Boss != null && !Boss.Alive) OnBossKilled();
        }

        void SpawnBoss()
        {
            var def = Stage.Boss;
            // 맵이 넓어졌으니 고정 위치가 아니라 플레이어 앞 약 45m 에 등장 (크기 4배라 한눈에 보이는 거리)
            Vector3 fwd = player.transform.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            Vector3 p = ClampToArena(player.transform.position + fwd.normalized * 45f);
            var e = enemies.Spawn(def, p, 1f);
            if (e == null) e = enemies.Spawn(def, PickSpawnPoint(true), 1f);
            if (e == null) return; // 다음 프레임에 다시 시도
            Boss = e;
            bossSpawned = true;
            pendingHorde = 0;
            bossDirector.Begin(e, Stage.Number);
            Hud.I?.ShowMessage("<color=#ff5544>WARNING</color>   보스 등장!\n<size=30>" + def.Title + "</size>", 4f);
            AudioManager.I?.Play("SFX_BossRoar", player.transform.position, 1f, 1f, false);
            player.Shake(0.35f, 1.2f);
        }

        void OnBossKilled()
        {
            StageCleared = true;
            bossDirector.End();
            hazards.ClearAll();
            player.Status.ClearAll();
            enemies.DismissAll();
            gems.VacuumAll();   // 맵에 남은 경험치 보석이 모두 빨려 들어옴
            player.Health.HealFull();
            bool last = StageIndex >= StageDefs.All.Length - 1;
            AudioManager.I?.Play("SFX_StageClear", player.transform.position, 0.9f, 1f, false);
            if (last)
            {
                Hud.I?.ShowMessage("STAGE " + Stage.Number + " CLEAR!", 4f);
                StartCoroutine(VictoryAfter(4f));
            }
            else
            {
                Hud.I?.ShowMessage("STAGE " + Stage.Number + " CLEAR!\n<size=28>HP restored  -  next: " + StageDefs.All[StageIndex + 1].Name + "</size>", 5f);
                StartCoroutine(StageTransition(StageIndex + 1, 6f));
            }
        }

        IEnumerator VictoryAfter(float delay)
        {
            yield return new WaitForSeconds(delay);
            SetState(State.Victory);
        }

        IEnumerator StageTransition(int next, float delay)
        {
            yield return new WaitForSeconds(delay);
            transitioning = true;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.8f) { Hud.I?.SetFade(t); yield return null; }
            Hud.I?.SetFade(1f);

            enemies.DespawnAll();
            items.DespawnAll();
            gems.CollectAll();   // 못 주운 경험치 보석은 모두 지급 (레벨업 창은 페이드가 끝난 뒤에 열림)
            hazards.ClearAll();
            player.Status.ClearAll();
            DamageNumbers.I?.ClearAll();
            var old = map;
            map = MapFor(next);
            if (old != map)
            {
                if (old != null) old.Deactivate();
                if (map != null) map.Activate();
                EnsureNavMesh(map);
            }
            ApplyGlobalOptimization();
            Vector3 spawn = map != null && map.playerSpawn != null ? map.playerSpawn.position : new Vector3(0f, 0.1f, -20f);
            float yaw = map != null && map.playerSpawn != null ? map.playerSpawn.eulerAngles.y : 0f;
            player.Teleport(spawn, yaw);
            player.Weapons.OnStageCleared();
            player.Health.HealFull();
            BeginStage(next);
            yield return new WaitForSeconds(0.3f);

            // 검은 화면은 시작 연출이 이어받아 밝힌다 (하늘에서 새 맵을 내려다보며 시작)
            Hud.I?.SetFade(0f);
            transitioning = false;
            if (Benchmark || intro == null)
            {
                for (float t = 1f; t > 0f; t -= Time.unscaledDeltaTime / 0.8f) { Hud.I?.SetFade(t); yield return null; }
                Hud.I?.SetFade(0f);
            }
            yield return RunIntro(true);
        }

        Enemy SpawnOne(EnemyDef def, bool farFromPlayer)
        {
            Vector3 p = PickSpawnPoint(farFromPlayer);
            return enemies.Spawn(def, p, SpawnCurve.HpMultiplier(StageTime, Stage.Number), SpawnCurve.DamageMultiplier(StageTime, Stage.Number), SpawnCurve.ArmorBonus(Stage.Number));
        }

        float hordeAngle, hordeIndex;

        /// <summary>
        /// 뱀파이어 서바이버식 스폰 위치: 플레이어 주변 22~38m, 되도록 카메라 시야 밖.
        /// 아레나(반경 54m) 밖이면 안쪽으로 당긴다. 보스 스폰 등 farFromPlayer=false 면 맵 스폰 지점 사용.
        /// </summary>
        Vector3 PickSpawnPoint(bool farFromPlayer)
        {
            Vector3 pp = player.transform.position;
            if (!farFromPlayer && map != null && map.spawnPoints != null && map.spawnPoints.Length > 0)
            {
                var sp = map.spawnPoints[Random.Range(0, map.spawnPoints.Length)];
                if (sp != null) return sp.position;
            }
            // 몬스터는 포탈에서만 나온다 (사방에서 나오지 않아 콤보를 이어 가기 쉬움)
            if (farFromPlayer && portals != null && portals.Count > 0) return portals.SpawnPoint(false);
            Vector3 fwd = player.transform.forward;
            Vector3 best = pp;
            for (int tries = 0; tries < 6; tries++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 p = ClampToArena(pp + dir * Random.Range(SpawnCurve.SpawnMinDistance, SpawnCurve.SpawnMaxDistance));
                best = p;
                Vector3 to = p - pp; to.y = 0f;
                // 70% 는 시야(전방 ±45°) 밖에서
                if (tries < 4 && Vector3.Dot(to.normalized, fwd) > 0.7f && Random.value < 0.7f) continue;
                if (to.sqrMagnitude > 14f * 14f) return p;
            }
            return best;
        }

        static Vector3 ClampToArena(Vector3 p)
        {
            Vector3 flat = new Vector3(p.x, 0f, p.z);
            const float r = ArenaRadius - 6f;
            if (flat.sqrMagnitude > r * r) flat = flat.normalized * r;
            return new Vector3(flat.x, p.y, flat.z);
        }

        /// <summary>웨이브 1마리: 포탈 앞에서 쏟아짐. 포탈이 없으면 플레이어 주변 원형 배치 (황금각)</summary>
        void SpawnHordeMember()
        {
            if (portals != null && portals.Count > 0)
            {
                enemies.Spawn(SpawnCurve.Pick(StageTime, StageIndex), portals.SpawnPoint(true),
                    SpawnCurve.HpMultiplier(StageTime, Stage.Number), SpawnCurve.DamageMultiplier(StageTime, Stage.Number), SpawnCurve.ArmorBonus(Stage.Number));
                return;
            }
            hordeIndex += 1f;
            float ang = (hordeAngle + hordeIndex * 137.5f) * Mathf.Deg2Rad;
            float dist = 26f + (hordeIndex % 3f) * 2.5f;
            Vector3 p = ClampToArena(player.transform.position + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * dist);
            enemies.Spawn(SpawnCurve.Pick(StageTime, StageIndex), p,
                SpawnCurve.HpMultiplier(StageTime, Stage.Number), SpawnCurve.DamageMultiplier(StageTime, Stage.Number), SpawnCurve.ArmorBonus(Stage.Number));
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
                var pool = EnemyDefs.StageRegular[Mathf.Clamp(StageIndex, 0, EnemyDefs.StageRegular.Length - 1)];
                var def = pool[Random.Range(0, pool.Length)];
                Vector2 d = Random.insideUnitCircle.normalized * Random.Range(minR, maxR);
                enemies.Spawn(def, c + new Vector3(d.x, 0f, d.y), 1f);
            }
        }

        // ------------------------------------------------------------------ benchmark

        /// <summary>
        /// 동일한 조건으로 Before/After 를 캡처하기 위한 자동 시나리오:
        /// 고정 시드, 무적, 돌격소총 무한 탄약 자동 사격, 제자리 회전, 적 120마리 유지, 30초.
        /// 벤치마크 동안 스테이지 타이머는 멈춘다.
        /// </summary>
        void StartBenchmark()
        {
            if (CurrentState != State.Playing) SetState(State.Playing);
            Random.InitState(12345);
            Benchmark = true;
            enemies.DespawnAll();
            items.DespawnAll();
            gems.DespawnAll();
            bossDirector.End();
            hazards.ClearAll();
            player.Status.ClearAll();
            pendingHorde = 0;
            if (bossSpawned) { bossSpawned = false; Boss = null; } // 벤치마크 후 보스 다시 등장
            player.Health.GodMode = true;
            player.AutoRotate = true;
            player.Weapons.InfiniteAmmo = true;
            player.Weapons.AutoFire = true;
            SpawnRing(benchmarkEnemies, 12f, 32f);
            benchEnd = Time.time + benchmarkSeconds;
            benchAccum = 0f; benchFrames = 0; benchWorst = 0f;
            Hud.I?.ShowMessage("BENCHMARK START (" + benchmarkSeconds + "s)", 2f);
            Debug.Log("[ProfileTest] Benchmark start. Stage " + Stage.Number + ". Optimizations: " + (Opt.AllOn ? "ALL ON" : "partial/OFF"));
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
            spawnAccumulator = 0f;
        }
    }
}
