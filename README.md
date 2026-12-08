# DEAD WAVE: Unity 최적화 실습용 1인칭 웨이브 서바이벌

Unity 6.6(URP)용 1인칭 웨이브 서바이벌 슈터입니다. 몰려오는 몬스터를 처치할 때마다 주무기가 강화됩니다(건게임 방식).

**최적화 실습을 위해 일부러 비효율적인 코드와 설정을 넣어 두었습니다.** 게임 중에 F키로 최적화 항목을 하나씩 켜고 끌 수 있어서, 같은 장면을 Before/After로 캡처해 비교할 수 있습니다. 대상 툴은 다음 5가지입니다.

| 툴 | 이 프로젝트에서 보는 것 |
|---|---|
| **Profiler** (CPU/GPU) | `Instantiate/Destroy`, 적마다 `Update()`에서 `Find*`/`GetComponent` 호출, O(n²) 탐색, 매 프레임 `SetDestination`, UI 문자열 GC |
| **Memory Profiler** | 머티리얼 인스턴스 누수, 무압축 + Read/Write 텍스처, PCM 오디오, 모델 임베디드 텍스처 중복 |
| **Frame Debugger** | 소품마다 머티리얼 인스턴스(배칭 깨짐), SRP Batcher OFF, 포인트 라이트 그림자 14개, 적마다 World Space Canvas |
| **Physics Debugger** | 모든 레이어 충돌, 동적 Rigidbody + 뼈 콜라이더 12개, 잠들지 않는 드럼통, Continuous 탄피, 100Hz 물리 |
| **Project Auditor** | 위 코드 패턴(Unoptimized 폴더), 에셋 임포트 설정, 물리 및 프로젝트 설정 |

---

## 1. 프로젝트 열기

1. Unity Hub에서 **Add → Add project from disk**를 누르고 이 폴더(`profile_test`)를 선택합니다. 에디터 버전은 **Unity 6.6**을 사용합니다.
   - `ProjectVersion.txt`가 설치된 6.6 버전과 다르면 Hub가 버전을 고르게 합니다. 설치된 6.6.x를 선택하세요.
2. 처음 열 때 패키지(URP, AI Navigation, Input System, uGUI)가 자동으로 설치됩니다.
   - "새 Input System을 활성화할까요?"라는 창이 뜨면 **Yes**를 누릅니다. 코드는 두 입력 방식을 모두 지원합니다.
3. 컴파일이 끝나면 **"처음 실행입니다... 생성할까요?"** 창이 뜹니다. **생성**을 누르세요.
   - 창이 안 뜨면 메뉴 **ProfileTest → 1. Setup Project (generate scene)**를 실행합니다.
   - 이 과정에서 레이어, URP 에셋, 머티리얼, 몬스터 애니메이터, 맵 씬(`Assets/Scenes/Main.unity`), NavMesh가 자동으로 만들어집니다.
4. `Assets/Scenes/Main.unity`를 열고 ▶ Play를 누릅니다.

> 화면이 분홍색으로 나오면 URP가 적용되지 않은 것입니다. *Project Settings → Graphics*에서 Default Render Pipeline이 `Assets/Settings/PT_URP.asset`인지 확인하세요.

### 프로파일링에 필요한 패키지 (Package Manager → + → Add package by name)
- `com.unity.memoryprofiler`: Memory Profiler
- `com.unity.project-auditor`: Project Auditor (Unity 6.x에서 별도 패키지)

---

## 2. 조작법

| 키 | 동작 |
|---|---|
| WASD / Shift | 이동 / 달리기 |
| **Space** | 점프 |
| 마우스 / 좌클릭 | 조준(화면 중앙 크로스헤어) / 사격 |
| **1 / 2 / 3** | 주무기 / 보조무기(매그넘) / 수류탄 |
| G | 수류탄 바로 던지기 |
| **Q** | **EX 스킬: 광자포** (적 100마리 처치마다 1회) |
| R | 재장전 (사망 후에는 재시작) |
| 마우스 휠 | 무기 전환 |
| Esc | 일시정지 |
| Tab | 성능 통계와 최적화 패널 표시/숨기기 |
| **F1** | 최적화 전체 ON/OFF |
| **F2 ~ F10** | 최적화 항목 하나씩 ON/OFF (아래 표 참고) |
| **F11** | 30초 자동 벤치마크 (같은 조건 재현용) |
| F12 | 적 50마리 추가 소환 (부하 테스트) |
| K | (테스트용) EX 게이지 즉시 충전 |

### HUD
- 화면 중앙: 크로스헤어(사격하거나 움직이면 벌어짐)와 히트마커(헤드샷은 노란색, 킬은 빨간색)
- **좌측 하단**: 무기 이름과 **탄약 `탄창 / 예비탄`**
- **그 오른쪽**: **체력 `89 / 100`**
- 하단 중앙: **EX 게이지** `EX PHOTON CANNON 37 / 100` (가득 차면 깜빡이며 `[Q]` 표시)
- 우측 하단: 슬롯 `[1] 주무기 [2] 보조무기 [3] 수류탄 xN`
- 상단: 웨이브, 남은 적 / 좌측 상단: 킬 수, 다음 무기까지 남은 킬
- 우측 상단: FPS, Main Thread ms, GC Alloc/frame, Batches/Draw Calls/SetPass, 메모리, 최적화 토글 상태

### 무기 강화 (킬할 때마다 진행)
`PISTOL → SMG → SHOTGUN → AK-47 → LMG → SNIPER(관통) → MINIGUN`
(필요 킬 수: 4 → 5 → 6 → 7 → 8 → 10)
강화되면 주무기가 바뀌고 탄약이 가득 찹니다. 웨이브를 클리어하면 체력 +25, 수류탄 +1, 주무기 예비탄이 보충됩니다.

### EX 스킬: 광자포 (PHOTON CANNON)
적을 **100마리 처치할 때마다** 게이지가 가득 차고, **Q**로 발동합니다. 스킬 사용 중에 처치한 적은 게이지에 들어가지 않습니다.

1. **차지 (0.9초)**: 런처를 꺼내 들면 총구로 푸른 입자가 빨려 들어가고, 에너지 구체가 커지며, 상승음이 나고, 화면이 푸르게 물듭니다.
2. **발사 (3.2초)**: 화면 중앙으로 굵은 레이저 빔이 맵 끝까지 **벽과 지형을 모두 관통**해서 나갑니다.
   - 빔 경로(반경 1.7m)의 모든 적에게 0.08초마다 60 피해(초당 약 750)를 줘서 보스도 녹입니다.
   - 드럼통은 밀려납니다. 발사 중에는 이동과 시점 회전이 느려져서 빔을 천천히 휘두르는 느낌이 납니다.
3. **종료 (0.5초)**: 빔이 가늘어지며 사라지고 원래 무기로 돌아옵니다.

**이펙트 구성** (외부 에셋 없이 직접 제작했고 라이선스 걱정이 없습니다)
- 전용 가산 셰이더 `Assets/Resources/Shaders/BeamAdditive.shader`: HDR 색상 + 흐르는 에너지 노이즈
- 코어 빔(흰빛 청색), 외곽 글로우(노이즈가 흐름), **빔 축을 감고 회전하는 나선 2가닥**(LineRenderer)
- 차지 입자, 피격 지점 폭발 입자(`ParticleSystem.Emit`으로 위치 지정, 풀링 불필요), 벽 착탄 스파크
- 총구 라이트와 빔 경로를 따라 배치한 포인트 라이트 3개, 발광 링이 달린 런처 모델
- 화면 섬광, 청색 틴트, FOV 펀치, 카메라 흔들림
- 전역 **Bloom**(URP Volume, 임계값 1.0): HDR 빔과 가로등이 빛 번짐을 냅니다
- 효과음 4종(차지, 발사, 빔 루프, 준비 완료)은 `Tools~/gen_photon_sfx.py`로 생성했습니다
- 텍스처(빔 마스크, 노이즈, 원형 도트)는 런타임에 코드로 생성합니다(`BeamTextures`)
- 프로파일러 마커: `PT.PhotonCannon.DamageTick` (OverlapCapsuleNonAlloc)

### 몬스터
| 이름 | 특징 | 등장 |
|---|---|---|
| Zombie | 느리고 기본 체력 | 1웨이브부터 |
| Skeleton | 빠르게 달려옴, 체력 낮음 | 2웨이브부터 |
| Ghost | 떠다니고 중간 속도 | 3웨이브부터 |
| Pumpkinhead | 크고 체력 450, 강한 공격 | 4웨이브부터 (5의 배수 웨이브에서는 최대 3마리) |

---

## 3. 최적화 토글 (F2~F10)

게임은 **전부 OFF(최적화 전)** 상태로 시작합니다. 우측 상단 패널에서 현재 상태를 볼 수 있습니다.

| 키 | 항목 | OFF (Before) | ON (After) | 주로 보는 툴 |
|---|---|---|---|---|
| F2 | Object Pooling | 총알 이펙트, 탄피, 적, 사운드를 매번 `Instantiate`/`Destroy` | `Pool` 재사용 | Profiler, Memory |
| F3 | Cached Lookups | `GetComponentInParent`, `Resources.Load`를 매번 호출 | Dictionary 캐시 | Profiler |
| F4 | Central Update / AI LOD | 적마다 `Update()` + `FindFirstObjectByType` + `FindObjectsByType` O(n²) + 매 프레임 `SetDestination` | `EnemyManager`가 일괄 Tick하고 경로 갱신을 1/6씩 분산 | Profiler |
| F5 | NonAlloc Queries | `RaycastAll` + LINQ `OrderBy`, `OverlapSphere` | `RaycastNonAlloc` + 레이어 마스크, `OverlapSphereNonAlloc` | Profiler (GC.Alloc) |
| F6 | GC-free UI | 모든 HUD Text를 매 프레임 문자열 연결로 갱신 | 값이 바뀔 때만 `StringBuilder`로 갱신 | Profiler, Memory |
| F7 | Batched Rendering | `renderer.material`로 인스턴스 생성, SRP Batcher OFF, Static Batching 없음 | 공유 머티리얼, SRP Batcher, `StaticBatchingUtility.Combine` | Frame Debugger |
| F8 | Physics Setup | 모든 레이어 충돌, 적이 동적 RB + 뼈 BoxCollider 12개, 드럼통이 잠들지 않음, Continuous 탄피, 100Hz, autoSyncTransforms | 레이어 매트릭스, Kinematic + 캡슐, 50Hz, 탄피 최대 40개 | Physics Debugger |
| F9 | Lights & Canvases | 가로등 14개 그림자 + 그림자 거리 150/캐스케이드 4 + 깊이/컬러 텍스처 + 적마다 World Canvas | 그림자 정리, 45/2, 불필요한 텍스처 끔, 체력바 없음 | Frame Debugger, Profiler |
| F10 | Animator Culling | `AlwaysAnimate` | `CullUpdateTransforms` | Profiler |

### 프로젝트 전체 Before/After (Project Auditor, Memory Profiler용)
에셋 임포트 설정과 코드 자체는 런타임에 바꿀 수 없어서 메뉴로 전환합니다.

- **ProfileTest → 2. Switch to BEFORE (unoptimized)**: 텍스처 무압축 + Read/Write, 오디오 PCM, 모델 Read/Write와 머티리얼 임포트, `PT_UNOPTIMIZED` 코드 포함, 물리 설정 비효율
- **ProfileTest → 3. Apply ALL Optimizations (AFTER)**: 텍스처 압축 + 밉맵 + 크기 축소, 오디오 Vorbis Streaming과 ADPCM Mono, 모델 압축, **`Assets/Scripts/Unoptimized/` 코드 컴파일 제외**, 레이어 매트릭스, Incremental GC
- **ProfileTest → Show Current State**: 현재 상태 확인

> AFTER 상태에서는 비효율 코드가 빠지므로 F키 토글이 동작하지 않고, 항상 최적화된 상태로 실행됩니다.

---

## 4. 툴별 캡처 가이드 (보고서용)

**공통 권장 절차:** Game 뷰를 1920x1080으로 고정 → Play → F11 벤치마크(30초, 시드 고정, 무적, AK-47 자동 사격, 제자리 회전, 적 120마리 유지) → 캡처
→ F1로 전부 ON → 다시 F11 → 캡처. 벤치마크가 끝나면 화면과 Console에 `avg ms / fps / worst ms`가 표시됩니다.

### 4-1. Profiler (Window → Analysis → Profiler)
1. Play 모드에서 Record를 켜고 F11 벤치마크를 실행합니다.
2. CPU Usage → **Hierarchy**에서 `PT.EnemyManager.Tick`, `PT.Weapon.Fire`, `PT.Weapon.Raycast`, `PT.Grenade.Explode` 커스텀 마커와 `Enemy.Update`, `GC.Alloc`, `Canvas.SendWillRenderCanvases`, `Physics.Simulate`를 확인합니다.
3. **Timeline** 뷰, Show **GC Alloc** 열 정렬, Call Stacks(GC.Alloc) 스크린샷을 찍습니다.
4. 상단 **Save** 버튼으로 `.data` 파일을 저장합니다. **300MB 이하**로 맞추려면 300~600프레임만 녹화하세요(Preferences → Analysis → Profiler → Frame count). 저장 전에 필요 없는 모듈(Video, Global Illumination 등)을 꺼도 됩니다.
5. 같은 방법으로 F1 ON 상태도 저장하고, 두 파일을 **Profile Analyzer**로 비교해도 좋습니다.

### 4-2. Memory Profiler (Window → Analysis → Memory Profiler)
1. BEFORE 상태에서 Play → 5웨이브 정도 진행하거나 F11 → **Capture New Snapshot**
2. 메뉴 3(AFTER)으로 전환 → 같은 절차로 Snapshot
3. 두 스냅샷의 **Compare**, Summary, Unity Objects(Texture2D, Material, AudioClip, Mesh) 화면을 캡처합니다.
   - 확인할 것: `T_Ground_Concrete_2048` 무압축 + Read/Write vs 압축, `Material (Instance)` 수백 개, 몬스터 FBX 임베디드 텍스처, `MUS_Ambient_Loop` PCM 크기, GC Heap

### 4-3. Frame Debugger (Window → Analysis → Frame Debugger)
1. Play → (Esc로 일시정지해도 됨) → **Enable**
2. F7과 F9를 OFF/ON으로 바꿔 가며 Draw Call 개수, **SRP Batch** 묶음, "Why this draw call can't be batched" 사유, Shadows(Additional Lights Shadow) 패스를 캡처합니다.
3. 우측 상단 통계의 Batches/SetPass 수치와 함께 비교합니다.

### 4-4. Physics Debugger (Window → Analysis → Physics Debugger)
1. Play → F8 OFF 상태에서 Collision Geometry와 Contacts를 표시하고, 적 뼈 콜라이더, 탄피, 드럼통을 캡처합니다.
2. Profiler의 Physics 모듈(Active Dynamic Bodies, Contacts, Broadphase)도 함께 캡처합니다.
3. F8 ON 후 같은 장면을 캡처합니다(Kinematic 캡슐 하나, Debris 레이어, 잠든 바디).
4. *Project Settings → Physics → Layer Collision Matrix* Before/After도 캡처합니다.

### 4-5. Project Auditor (Window → Analysis → Project Auditor)
1. 메뉴 2(BEFORE) → **Analyze** → Code, Assets(Textures, Audio, Meshes), Project Settings 이슈 목록을 캡처하고 Export(HTML/CSV)합니다.
2. 메뉴 3(AFTER) → 다시 Analyze → 이슈 수 감소를 비교합니다.

---

## 5. 폴더 구조

```
Assets/
  Scripts/Core         GameManager, Opt(토글), Pool, FxManager, AudioManager, PerfStats, GameInput
  Scripts/Player       PlayerController(이동/점프/시점), PlayerHealth
  Scripts/Weapons      WeaponDefs(무기 테이블), WeaponSystem(사격/강화), Grenade, ViewModelBuilder
  Scripts/Enemies      Enemy(AI), EnemyManager, EnemyDefs
  Scripts/World        MapProps, RenderingTuner(URP 설정)
  Scripts/UI           Hud
  Scripts/Unoptimized  ← 최적화 전 코드 (PT_UNOPTIMIZED 일 때만 컴파일)
  Editor               ProjectSetup(씬 자동 생성), OptimizationMenu, PTImportPostprocessor
  Resources/Monsters   몬스터 FBX 4종 (CC0)
  Resources/Audio      효과음과 배경음 (직접 생성)
  Art/Textures         바닥, 벽, 상자, 드럼통 텍스처 (직접 생성)
  csc.rsp              -define:PT_UNOPTIMIZED
Tools~/                에셋 생성 스크립트 (Unity가 무시하는 폴더)
```

## 6. 에셋 출처와 라이선스
- 몬스터 모델(Zombie, Skeleton, Ghost, Pumpkinhead): **Vuena: Free Mega Starter**, CC0 1.0 (public domain).
  https://github.com/Vuena/free-game-assets-mega-starter-cc0 (`Assets/Resources/Monsters/LICENSE_Vuena_CC0.txt`).
  원본 GLB를 Blender로 FBX 변환했습니다(`Tools~/glb_to_fbx_blender.py`).
- 텍스처와 사운드: `Tools~/gen_assets.py`로 절차적으로 생성한 자체 제작물입니다.
- 무기와 광자포 모델: 코드로 기본 도형을 조립했습니다(`ViewModelBuilder.cs`, `PhotonCannon.cs`).
- 광자포 이펙트: 자체 셰이더와 코드로 생성한 텍스처입니다. 효과음은 `Tools~/gen_photon_sfx.py`로 생성했습니다.
