# DEAD WAVE: Unity 최적화 실습용 1인칭 서바이벌 슈터

Unity 6.6(URP)용 1인칭 서바이벌 슈터입니다. **3개 스테이지(황야 → 버려진 숲 → 외계 행성)**를 진행합니다.
각 스테이지에서는 몬스터가 **지수함수적으로** 늘어나고, **5분을 버티면 보스**가 나타납니다. 보스를 잡으면 스테이지 클리어입니다.
피격 없이 적을 연속으로 잡으면 **콤보 버프**가 쌓이고, 몬스터는 5% 확률로 **회복 하트**를 떨어뜨립니다.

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
   - 이 과정에서 레이어, URP 에셋, 머티리얼, 몬스터/보스 애니메이터, **3개 스테이지 맵**이 들어 있는 씬(`Assets/Scenes/Main.unity`), 스테이지별 NavMesh가 자동으로 만들어집니다.
   - 예전 버전에서 업데이트했다면 이 메뉴를 **한 번 더 실행**해야 새 맵, 보스, 머티리얼이 생성됩니다.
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
| **1 / 2 / 3** | 주무기(돌격소총) / 보조무기(매그넘) / 수류탄 |
| G | 수류탄 바로 던지기 |
| **Q** | **EX 스킬: 광자포** (적 50마리 처치마다 1회) |
| R | 재장전 (사망 후에는 재시작) |
| 마우스 휠 | 무기 전환 |
| Esc | 일시정지 |
| Tab | 성능 통계와 최적화 패널 표시/숨기기 |
| **F1** | 최적화 전체 ON/OFF |
| **F2 ~ F10** | 최적화 항목 하나씩 ON/OFF (아래 표 참고) |
| **F11** | 30초 자동 벤치마크 (같은 조건 재현용) |
| F12 | 적 50마리 추가 소환 (부하 테스트) |
| K | (테스트용) EX 게이지 즉시 충전 |
| B | (테스트용) 한 번 누르면 보스까지 시간 건너뛰기, 보스가 있을 때 누르면 보스 처치 |

### HUD
- 화면 중앙: 크로스헤어(사격하거나 움직이면 벌어짐)와 히트마커(헤드샷은 노란색, 치명타는 보라색, 킬은 빨간색)
- **좌측 하단**: 무기 이름과 **탄약 `50 / 무한`** (탄창 / 예비탄), 그 위에 **상태이상** `[출혈 3.2s] -2 HP/s  [젖음 4.0s] 이동 -30%`
- **그 오른쪽**: **체력 `89 / 100`**
- 하단 중앙: **EX 게이지** `EX PHOTON CANNON 37 / 50` (가득 차면 깜빡이며 `[Q]` 표시)
- 우측 하단: 슬롯 `[1] 주무기 [2] 보조무기 [3] 수류탄 xN`
- 상단 중앙: `STAGE 1 WASTELAND  ALIVE 537`, **`남은시간 04:59`** (5분 제한, 0이 되면 보스 등장), 보스 등장 후에는 **보스 이름과 체력바**, 보스 패턴 **경고문**(붉은 띠)
- 한글 표시는 `Assets/Resources/Fonts/NanumGothicBold_KR.ttf`(나눔고딕 서브셋, OFL)를 씁니다. 없으면 OS 한글 폰트로 대체합니다.
- **맨 위 가장자리**: 경험치 바, 그 아래 좌측 상단에 **`Lv 7  123 / 260 XP`**, 그 아래 킬 수와 최고 콤보
- 화면 곳곳: **데미지 숫자** (일반: 회색~검정, 치명타: 보라색 + `CRITICAL!`)
- 우측 중앙: **콤보 숫자**와 버프 단계 `BUFF Lv.2  ATK +30%  RATE +20%  MOVE +12%`
- 우측 상단: FPS, Main Thread ms, GC Alloc/frame, Batches/Draw Calls/SetPass, 메모리, 최적화 토글 상태

### 스테이지 진행
| 스테이지 | 맵 | 보스 |
|---|---|---|
| 1 | **황야 (Wasteland)**: 갈라진 사막, 사와로/통/부채 선인장, 거대 바위, 고목, 폐차, 소 해골, 무너진 벽돌 벽, 횃불 | **사구아로스, 가시의 왕**: 키 6.5m 선인장 괴물 |
| 2 | **버려진 숲 (Abandoned Forest)**: 짙은 안개, 소나무 숲, 고목, 덤불/풀, 그루터기, 무너진 통나무집, 부서진 울타리, 랜턴 | **산군 (山君), 산의 주인**: 이마에 王 무늬가 있는 거대 호랑이 |
| 3 | **외계 행성 (Alien Planet)**: 빛나는 균열이 있는 보라색 대지, 수정 군락, 외계 버섯, 첨탑 바위 | **제노매트리아크, 거미 여왕**: 다리 8개, 눈 9개의 외계 생물 |

- **스폰 곡선** (`Assets/Scripts/Stages/SpawnCurve.cs`)
  - **뱀파이어 서바이버식**: 처음엔 한산하다가 후반엔 화면을 뒤덮습니다.
  - 동시 최대 수: `M(t) = 30 · e^(k·t)` (약 60초마다 2배). 0:00 30마리 → 1:00 61 → 2:00 122 → 3:00 246 → 4:00 497 → **5:00 1000마리**.
  - 보충 속도: `r(t) = 2 · e^(k2·t)` 마리/초. 2마리/초에서 5분에 60마리/초가 됩니다.
  - **포위 웨이브**: 1:30 / 2:30 / 3:30 / 4:30에 `몬스터 무리가 사방에서 몰려옵니다!!` 경고와 함께 60 / 120 / 200 / 300마리가 플레이어를 원형으로 둘러싸고 나타납니다(전체 상한 1300마리).
  - 몬스터는 맵 가장자리가 아니라 **플레이어 주변 22~38m**, 주로 시야 밖에서 나타납니다. 한 프레임에 최대 20마리씩 소환해 Instantiate 스파이크를 줄입니다.
  - **1분마다 몬스터가 강해집니다**: 체력 `×(1 + 0.45·분)`, 공격력 `×(1 + 0.15·분)`. 매분 화면에 알림이 뜹니다. 스테이지 배율은 체력 ×1 / ×2 / ×3, 공격력 ×1 / ×1.2 / ×1.4, 방어력 +0 / +8 / +16입니다.
  - 모든 몬스터는 소환되자마자 NavMesh로 **플레이어를 추적**합니다(경로 갱신은 `EnemyManager`가 프레임마다 나눠서 처리).
- 남은시간이 **00:00**이 되면 경고와 함께 보스가 등장합니다. 보스전 중에도 잡몹은 최대 250마리까지 초당 12마리씩 계속 나옵니다.
- 보스를 처치하면 남은 몬스터가 모두 쓰러지고, 체력이 가득 찬 뒤 6초 후 다음 스테이지로 이동합니다(페이드 전환, 탄약과 수류탄 보충).
- 3스테이지 보스를 잡으면 `ALL STAGES CLEAR` 화면에 총 시간, 킬 수, 최고 콤보가 표시됩니다.

### 콤보 시스템 (`Assets/Scripts/Player/ComboSystem.cs`)
- 피해를 입지 않은 상태에서 적을 처치할 때마다 콤보가 +1씩 오릅니다.
- **30콤보마다 버프가 1단계씩 누적**되며, **최대 5단계(150콤보)**까지 오릅니다. 단계당 효과는 다음과 같습니다.
  - 공격력 +15% (총, 광자포에 적용) → 5단계 +75%
  - 공격속도(연사) +10% → 5단계 +50%
  - 이동속도 +6% → 5단계 +30%
- **단계별 오로라** (`Assets/Scripts/Player/ComboAura.cs`): 단계마다 플레이어 주위로 오로라가 피어오릅니다.
  | 단계 | 1 | 2 | 3 | 4 | 5 |
  |---|---|---|---|---|---|
  | 색 | 노랑 | 주황 | 빨강 | 흰색 (무지갯빛 불티) | 검정 (보랏빛 불티) |
  - 월드: 발밑 링에서 소용돌이치며 솟는 불꽃 줄기(세로 빌보드) + 불티 파티클. 조준을 가리지 않도록 정면 130°는 비워 둡니다.
  - 화면: 1인칭에서도 보이도록 좌우 가장자리에서 일렁이며 피어오르는 오로라(런타임 생성 텍스처 2겹 uv 스크롤) + 테두리 광.
  - 단계가 오르면 한 번에 터져 나오고, 콤보가 끊기면 서서히 꺼집니다. 광자포 컷신에서도 캐릭터 뒤로 같은 색 오로라가 타오릅니다.
  - Profiler 마커: `PT.ComboAura.Update`
- **피해를 한 번이라도 입으면 콤보와 버프가 모두 초기화**됩니다.

### 레벨업과 강화 (`Assets/Scripts/Player/PlayerLevel.cs`, `UI/LevelUpUI.cs`)
- 몬스터를 잡으면 **경험치 보석**이 튀어나옵니다. 가까이 가면(4m) 빨려 들어와 경험치가 됩니다(`Items/GemManager.cs`).
  - 보석 색: **파랑**(1~4) / **초록**(5~24) / **빨강**(25+). 경험치 = 몬스터별 값 × 스테이지 배율(1 / 1.5 / 2).
  - 보스는 빨간 보석 25개를 흩뿌리고, 보스를 잡으면 맵에 남은 보석이 전부 빨려 들어옵니다. 스테이지를 넘어갈 때 못 주운 보석도 지급됩니다.
- 필요 경험치: `need(L) = 12 + 12·(L-1) + 0.8·(L-1)²`. 대략 1스테이지 끝 Lv 12, 2스테이지 끝 Lv 22, 3스테이지 끝 Lv 32를 목표로 잡았습니다.
- **레벨이 오르면 게임이 멈추고 강화 5개가 모두 뜹니다.** 랜덤이 아니라 항상 5개 전부 중에서 원하는 것을 골라(클릭 또는 1~5 키) **자신만의 레벨업 트리**를 만듭니다. 한 번에 여러 레벨이 오르면 연속으로 고릅니다. 각 강화는 최대 10단계라 전부 올릴 수는 없습니다.

| 강화 | 단계당 | 10단계 |
|---|---|---|
| 공격력 | 피해 +12% | +120% |
| 관통 | 총알이 적 1마리 더 관통 | 10마리 |
| 생명력 흡수 | 입힌 피해의 0.8% 회복 (초당 상한 3 HP/단계) | 8%, 초당 30 |
| 치명타 확률 | 기본 5% + 6% | 65% |
| 치명타 피해 | 기본 150% + 20% | 350% |

- 카드에는 아이콘(코드로 그린 검 / 화살 / 핏방울 / 조준경 / 별), 현재 → 다음 수치, 단계 칸, 설명이 나오고, 아래에 지금까지의 빌드가 표시됩니다.
- 피해 계산은 `Weapons/Combat.cs` 한 곳에서 합니다: `기본 × 콤보 버프 × 독 × 공격력 강화 × 헤드샷 2배 × 치명타 × 100/(100+방어력)`.

### 데미지 숫자 (`Assets/Scripts/UI/DamageNumbers.cs`)
- **일반**: 회색 ~ 검정. 피해가 클수록 진해지고 조금 커집니다. 어두운 바닥에서도 보이도록 옅은 테두리를 둘렀습니다.
- **치명타**: **보라색** 큰 기울임 숫자 + 위에 **`CRITICAL!`** + 뒤에서 터지는 보라색 빛줄기(회전하며 퍼짐) + 처음 0.18초 좌우 떨림 + 맞은 자리의 보라색 불티 + 치명타 효과음 + 보라색 히트마커.
- 최적화 비교 포인트:
  - **F2**(Pooling): 끄면 숫자마다 `Instantiate`/`Destroy`
  - **F6**(GC-free UI): 켜면 숫자 문자열 캐시, 생성 때 한 번만 `text` 설정, 투명도는 `CanvasRenderer.SetAlpha`(메시 재생성 없음), 동시 160개 상한. 끄면 매 프레임 `ToString()`과 `color`를 대입하고 상한이 없습니다(`Unoptimized/DamageNumbers.Legacy.cs`).
  - Profiler 마커: `PT.DamageNumbers.Update`, `PT.DamageNumbers.Show`, `PT.Combat.Hit`, `PT.Gems.Update`

### 주무기: 돌격소총 고정
- 처음부터 끝까지 돌격소총 하나를 씁니다. 무기 강화(건게임) 시스템은 제거했습니다.
- 성능: 데미지 34, 연사 10.5발/초, **탄창 50발, 예비탄 무한**(HUD `50 / 무한`, 재장전은 필요), 헤드샷 2배
- 모델은 `Assets/Resources/Weapons/Rifle.fbx`입니다. 레드닷 조준경, 탄색 핸드가드, 곡선 탄창, 수직 손잡이가 있고 총구 위치는 `Muzzle` 노드로 지정합니다.

### 아이템 (`Assets/Scripts/Items/`)
- **하트**: 몬스터 처치 시 **5% 확률**로 떨어집니다. 회전하며 붉게 빛나고, 가까이 가면 체력 +25를 줍니다(체력이 가득 차 있으면 줍지 않음). 25초 후 사라지며, 사라지기 5초 전부터 깜빡입니다.
- **새 아이템 추가 방법**: `ItemDefs.cs`에 `ItemDef`를 하나 추가하고 `All` 배열에 넣으면 됩니다. 드랍, 풀링, 회전, 획득 판정은 `ItemManager`가 공통으로 처리합니다.
  ```csharp
  public static readonly ItemDef SpeedBoot = new ItemDef {
      Id = "speed", DisplayName = "SPEED", Model = "SpeedBoot",   // Assets/Resources/Items/SpeedBoot.fbx
      DropChance = 0.02f, LightColor = Color.cyan,
      Apply = p => { /* 효과 */ return "SPEED UP"; } };
  public static readonly ItemDef[] All = { Heart, SpeedBoot };
  ```

### EX 스킬: 광자포 (PHOTON CANNON)
적을 **50마리 처치할 때마다** 게이지가 가득 차고, **Q**로 발동합니다. 스킬 사용 중에 처치한 적은 게이지에 들어가지 않습니다.

1. **클로즈업 컷신 (약 1.8초, 게임 일시정지)**: 치명타 연출처럼 `Time.timeScale = 0`으로 게임을 멈추고 카메라가 화면 밖 "스튜디오"의 플레이어 흉상(`Assets/Resources/Cinematic/PlayerBust.fbx`)으로 넘어갑니다.
   - 샷 1: 총구 옆에서 총신을 따라 얼굴 쪽으로 훑으며 **총이 흰빛으로 달아오릅니다**.
   - 샷 2: **눈 클로즈업**. 눈이 하얗게 빛나고 렌즈 플레어, 집중선, `광 자 포` 타이틀, 레터박스가 나옵니다.
   - 화면이 하얗게 번쩍인 뒤 게임이 재개됩니다(`PhotonCinematic.cs`, 모든 연출은 unscaled time).
2. **발사 (3.2초)**: 발사 순간 **화면이 크게 흔들리고**, 화면 중앙으로 굵은 레이저 빔이 맵 끝까지 **벽과 지형을 모두 관통**해서 나갑니다.
   - 빔 경로(반경 1.7m)의 모든 적에게 0.08초마다 60 피해(초당 약 750)를 줘서 보스도 녹입니다.
   - 드럼통은 밀려납니다. 발사 중에는 이동과 시점 회전이 느려져서 빔을 천천히 휘두르는 느낌이 납니다.
3. **종료 (0.5초)**: 빔이 가늘어지며 사라지고 원래 무기로 돌아옵니다.
- 벤치마크(F11) 중에는 컷신 없이 기존 0.9초 차지 연출로 발동합니다.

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

### 몬스터 (맵마다 컨셉 통일)
| 스테이지 | 이름 | 모델 | 특징 |
|---|---|---|---|
| 1 황야 | Skeleton (해골 무법자) | Vuena 스켈레톤, 모래빛 | 빠르게 달려옴 |
| 1 황야 | Scorpion (사막 전갈) | 직접 제작 | 빠름, 꼬리 찌르기 |
| 1 황야 | Cactling (걸어다니는 선인장) | 보스 선인장 축소 | 1분부터, 느리고 단단함 |
| 2 숲 | Zombie (숲의 시체) | Vuena 좀비 | 느리고 기본 체력 |
| 2 숲 | Wolf (붉은 눈 늑대) | 직접 제작 | 15초부터, 매우 빠름 |
| 2 숲 | Boar (멧돼지) | 직접 제작 | 1분부터, 체력 높고 강한 들이받기 |
| 2 숲 | Ghost (원혼) | Vuena 유령 | 1분 30초부터 |
| 3 외계 | Crawler (6족 외계 벌레) | 직접 제작 | 등에 빛나는 낭포 |
| 3 외계 | Spiderling (어린 거미) | 보스 외계 생물 축소 | 빠름, 체력 낮음 |
| 3 외계 | AlienBrute (성체) | 보스 외계 생물 축소 | 1분 30초부터, 체력 500, 방어력 40 |

새 일반 몬스터 4종(전갈, 늑대, 멧돼지, 크롤러)은 `Tools~/blender/build_monsters.py`로 만들었습니다(리깅, Idle/Walk/Run/Attack/Hit/Death).

### 보스 패턴 (`Assets/Scripts/Bosses/BossDirector.cs`, `Hazards.cs`)
보스는 평소에는 추적하며 근접 공격을 하고, 몇 초마다 패턴을 하나 씁니다. **빨간색 바닥 표시는 곧 공격이 떨어질 범위**, 보라색은 독 웅덩이가 생길 자리입니다. 표시 안쪽이 끝까지 차오르는 순간 발동합니다.

| 보스 | 패턴 | 내용 |
|---|---|---|
| **산군** | 돌진 | 돌진 경로를 빨간 직사각형으로 표시한 뒤 초속 30m로 돌진합니다. 맞으면 **추가타 물어뜯기**: 체력 -50, **출혈**(초당 -2, 5초)이 걸리고 화면이 **심장처럼 맥동**하며 **심장 박동 소리**가 납니다. |
| | 울부짖기 | `곧 산군이 크게 울부짖습니다!! 대비하세요!!` 경고 후 포효합니다. 반경 28m(빨간 원) 안에 있으면 **0.3초 스턴**과 **화면 흔들림**이 옵니다. |
| | 앞발 치기 | 앞쪽 피격 범위를 빨간색으로 표시한 뒤 내려칩니다(-30, 밀려남). |
| **선인장** | 가시폭탄 | 가시 10개가 순차적으로 플레이어를 향해 날아옵니다. 떨어질 바닥에 빨간 원이 먼저 표시되고, 가시 1개당 10 피해입니다. |
| | 사막에 물을 | `선인장이 매우 화가 났습니다!! 황야에서 해일이 덮칠수도..?` 경고 후 몸에서 물이 뿜어져 나오고 해일이 플레이어 쪽으로 덮칩니다. 맞으면 체력 -30, 화면 흔들림, **화면이 물에 젖음**, **젖음**(이동속도 -30%, 6초)이 걸립니다. |
| | 미니 선인장 소환 | 일반 몬스터 크기 분신 5마리를 소환합니다. 분신도 **가시폭탄(3개, 1개당 5)**을 쓰고 **회복 아이템을 떨어뜨리지 않습니다**. |
| **거미 여왕** | 거미줄에선 거미만 안전하지 | 맵 전역에 거미줄 14개를 깝니다. 위에 있으면 **이동속도 -50%**입니다. |
| | 거미 여왕 | `거미 여왕님이 자신의 새끼들을 보냅니다!! 대비하세요!!` 경고 후 **새끼 거미 100마리**(체력 1)를 보냅니다. 가까워지면 **자폭**하고(20 피해 + **독**), 쏴서 잡으면 5% 확률로 하트를 떨어뜨립니다. |
| | 독 웅덩이 | 앞발을 높이 들었다 내려친 뒤 맵 전역에 보라색 표시를 띄우고, 그 자리에 독 웅덩이가 12초간 생깁니다. 들어가면 **독**에 걸립니다. |

**상태이상** (`Assets/Scripts/Player/PlayerStatus.cs`)

| 상태 | 효과 | 화면/소리 |
|---|---|---|
| 출혈 | 1초마다 체력 -2, 5초 후 해제 (콤보는 끊지 않음) | 심장 박동에 맞춰 맥동하는 붉은 테두리 + 심장 소리 |
| 젖음 | 이동속도 -30% | 물방울이 흘러내리는 화면 |
| 독 | 공격력 -30% (총, 수류탄, 광자포) | 보라색 테두리 + 헉헉거리는 소리 |
| 스턴 | 0.3초 조작 불가 | 흰 섬광 + 이명 |
| 거미줄 | 위에 있는 동안 이동속도 -50% | |

보스와 상태이상 효과음 15종(심장 박동, 헐떡임, 해일, 물 튀김, 가시, 물어뜯기, 포효, 이명, 자폭, 거미줄, 독 기포, 경고음, 컷신 임팩트 등)은 `Tools~/gen_boss_sfx.py`로 생성했습니다. 프로파일러 마커는 `PT.Hazards.Update`입니다.

| 보스 | 체력 | 방어력 (피해 감소) | 경험치 |
|---|---|---|---|
| 선인장 | 30,000 | 30 (23%) | 200 |
| 산군 | 60,000 | 60 (37.5%) | 300 |
| 거미 여왕 | 100,000 | 100 (50%) | 400 |

레벨업 강화와 치명타가 생겨서 체력과 방어력을 다시 잡았습니다. 기준은 그 스테이지 끝 무렵의 예상 빌드로 보스전이 약 1분 / 1분 20초 / 1분 40초 걸리는 정도입니다.

**일반 몬스터 밸런스**
- 체력 / 방어력 / 경험치: 해골 45/0/1, 전갈 60/10/1, 작은 선인장 180/25/4, 좀비 80/5/1, 늑대 55/0/1, 멧돼지 200/30/4, 원혼 65/0/2, 크롤러 90/15/2, 어린 거미 40/0/1, 외계 성체 500/40/6. 보스 소환 미니 선인장은 900/20(보석 없음).
- 스테이지 배율: 체력 ×1 / ×2 / ×3, 방어력 +0 / +8 / +16, 공격력 ×1 / ×1.2 / ×1.4.
- 1분마다 체력 +45%, 공격력 +15%.
- 방어력이 높은 몬스터(멧돼지, 외계 성체, 작은 선인장)는 공격력 강화가 있어야 수월하고, 몰려오는 무리는 관통, 보스는 치명타가 강합니다.

---

## 3. 최적화 토글 (F2~F10)

게임은 **전부 OFF(최적화 전)** 상태로 시작합니다. 우측 상단 패널에서 현재 상태를 볼 수 있습니다.

| 키 | 항목 | OFF (Before) | ON (After) | 주로 보는 툴 |
|---|---|---|---|---|
| F2 | Object Pooling | 총알 이펙트, 탄피, 적, 사운드, 데미지 숫자, 경험치 보석을 매번 `Instantiate`/`Destroy` | `Pool` 재사용 | Profiler, Memory |
| F3 | Cached Lookups | `GetComponentInParent`, `Resources.Load`를 매번 호출 | Dictionary 캐시 | Profiler |
| F4 | Central Update / AI LOD | 적마다 `Update()` + `FindFirstObjectByType` + `FindObjectsByType` O(n²) + 매 프레임 `SetDestination` | `EnemyManager`가 일괄 Tick하고 경로 갱신을 적마다 0.25초 주기로 분산 | Profiler |
| F5 | NonAlloc Queries | `RaycastAll` + LINQ `OrderBy`, `OverlapSphere` | `RaycastNonAlloc` + 레이어 마스크, `OverlapSphereNonAlloc` | Profiler (GC.Alloc) |
| F6 | GC-free UI | 모든 HUD Text를 매 프레임 문자열 연결로 갱신, 데미지 숫자도 매 프레임 `ToString()`/`color` 대입 + 개수 무제한 | 값이 바뀔 때만 `StringBuilder`로 갱신, 숫자 문자열 캐시 + `CanvasRenderer.SetAlpha` + 160개 상한 | Profiler, Memory |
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

**스테이지 선택:** 벤치마크는 현재 스테이지 맵에서 돌아갑니다. 숲(2스테이지)은 나무, 덤불, 풀이 많아 드로우콜이 가장 많아서 Frame Debugger와 배칭 비교에 좋습니다. **B 키**로 보스를 바로 불러내고 잡으면 다음 스테이지로 빨리 넘어갈 수 있습니다.

**공통 권장 절차:** Game 뷰를 1920x1080으로 고정 → Play → F11 벤치마크(30초, 시드 고정, 무적, 돌격소총 자동 사격, 제자리 회전, 적 120마리 유지, 스테이지 타이머 정지) → 캡처
→ F1로 전부 ON → 다시 F11 → 캡처. 벤치마크가 끝나면 화면과 Console에 `avg ms / fps / worst ms`가 표시됩니다.

### 4-1. Profiler (Window → Analysis → Profiler)
1. Play 모드에서 Record를 켜고 F11 벤치마크를 실행합니다.
2. CPU Usage → **Hierarchy**에서 `PT.EnemyManager.Tick`, `PT.Weapon.Fire`, `PT.Weapon.Raycast`, `PT.Grenade.Explode`, `PT.Combat.Hit`, `PT.DamageNumbers.Update`, `PT.Gems.Update` 커스텀 마커와 `Enemy.Update`, `GC.Alloc`, `Canvas.SendWillRenderCanvases`, `Physics.Simulate`를 확인합니다.
3. **Timeline** 뷰, Show **GC Alloc** 열 정렬, Call Stacks(GC.Alloc) 스크린샷을 찍습니다.
4. 상단 **Save** 버튼으로 `.data` 파일을 저장합니다. **300MB 이하**로 맞추려면 300~600프레임만 녹화하세요(Preferences → Analysis → Profiler → Frame count). 저장 전에 필요 없는 모듈(Video, Global Illumination 등)을 꺼도 됩니다.
5. 같은 방법으로 F1 ON 상태도 저장하고, 두 파일을 **Profile Analyzer**로 비교해도 좋습니다.

### 4-2. Memory Profiler (Window → Analysis → Memory Profiler)
1. BEFORE 상태에서 Play → 2~3분 진행하거나 F11 → **Capture New Snapshot**
2. 메뉴 3(AFTER)으로 전환 → 같은 절차로 Snapshot
3. 두 스냅샷의 **Compare**, Summary, Unity Objects(Texture2D, Material, AudioClip, Mesh) 화면을 캡처합니다.
   - 확인할 것: 스테이지 바닥 `T_Ground_Desert/Forest/Alien_2048` 무압축 + Read/Write vs 압축, `Material (Instance)` 수백 개, 몬스터 FBX 임베디드 텍스처, `MUS_Ambient_Loop` PCM 크기, GC Heap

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
  Scripts/Core         GameManager(스테이지 진행), Opt(토글), Pool, FxManager, AudioManager, PerfStats, GameInput
  Scripts/Stages       SpawnCurve(지수 스폰 곡선), StageDefs(스테이지/보스 목록)
  Scripts/Player       PlayerController(이동/점프/시점), PlayerHealth, ComboSystem(콤보 버프), ComboAura(단계별 오로라), PlayerLevel(레벨/강화), PlayerStatus(출혈/젖음/독/스턴/거미줄)
  Scripts/Bosses       BossDirector(보스 3종 패턴), Hazards(바닥 경고 표시, 가시, 해일, 거미줄, 독 웅덩이)
  Scripts/Items        ItemDef, ItemDefs(드랍 테이블), ItemManager(드랍/풀링/획득), GemManager(경험치 보석)
  Scripts/Weapons      WeaponDefs(돌격소총/매그넘), WeaponSystem(사격), Combat(피해 계산/치명타/방어력), Grenade, ViewModelBuilder, PhotonCannon, PhotonCinematic(클로즈업 컷신)
  Scripts/Enemies      Enemy(AI), EnemyManager, EnemyDefs
  Scripts/World        MapProps, RenderingTuner(URP 설정)
  Scripts/UI           Hud, StatusTextures(상태이상 화면 효과 텍스처), DamageNumbers(데미지 숫자), LevelUpUI(경험치 바/강화 선택), UiTextures(카드/아이콘)
  Scripts/Unoptimized  ← 최적화 전 코드 (PT_UNOPTIMIZED 일 때만 컴파일)
  Editor               ProjectSetup(머티리얼/애니메이터), StageBuilder(3개 맵 + NavMesh 생성), OptimizationMenu, PTImportPostprocessor
  Resources/Monsters   Vuena 몬스터 3종 (CC0) + 전갈/늑대/멧돼지/크롤러 + 보스 3종 (직접 제작, 리깅/애니메이션)
  Resources/Cinematic  PlayerBust.fbx (광자포 컷신용 플레이어 흉상, 직접 제작)
  Resources/Fonts      NanumGothicBold_KR.ttf (한글 HUD, OFL)
  Resources/Weapons    Rifle.fbx (직접 제작)
  Resources/Items      HeartPickup.fbx (직접 제작)
  Resources/Audio      효과음과 배경음 (직접 생성)
  Art/Textures         바닥 3종(사막/숲/외계), 벽, 상자, 드럼통, 소품 팔레트 텍스처 (직접 생성)
  Art/Nature           Quaternius Ultimate Stylized Nature (CC0): 바위, 고목, 소나무, 덤불, 풀
  Art/Props            선인장, 수정, 외계 버섯/첨탑, 폐차, 해골, 통나무집, 울타리, 그루터기 (직접 제작)
  Art/Generated        스테이지 지형 메시 (Setup 시 생성)
  csc.rsp              -define:PT_UNOPTIMIZED
Tools~/                에셋 생성 스크립트 (Unity가 무시하는 폴더)
  blender/             build_static.py(소총/하트/소품), build_bosses.py(보스 3종), build_monsters.py(일반 몬스터 4종 + 흉상), ptlib.py
  gen_stage_assets.py  스테이지 바닥 텍스처, 효과음(하트 획득/콤보/보스 포효/스테이지 클리어)
  gen_boss_sfx.py      보스 패턴/상태이상/컷신 효과음
```

## 6. 에셋 출처와 라이선스
- 몬스터 모델(Zombie, Skeleton, Ghost): **Vuena: Free Mega Starter**, CC0 1.0 (public domain).
  https://github.com/Vuena/free-game-assets-mega-starter-cc0 (`Assets/Resources/Monsters/LICENSE_Vuena_CC0.txt`).
  원본 GLB를 Blender로 FBX 변환했습니다(`Tools~/glb_to_fbx_blender.py`).
- 자연물(바위, 고목, 소나무, 덤불, 풀): **Quaternius, Ultimate Stylized Nature Pack**, CC0 1.0.
  Godot 래퍼 저장소(MIT) https://github.com/walterpalladino/godot-quaternius-ultimate-stylized-nature 의 원본 FBX와 텍스처를 사용했습니다.
  텍스처는 1024/512로 줄였습니다(`Assets/Art/Nature/LICENSE_Quaternius_CC0.txt`).
- **보스 3종, 일반 몬스터 4종(전갈/늑대/멧돼지/크롤러), 플레이어 흉상, 돌격소총, 하트, 선인장, 수정, 외계 소품, 폐차 등**: 이 프로젝트를 위해 Blender Python 스크립트로 직접 모델링, 리깅, 애니메이션했습니다(`Tools~/blender/`).
  - 무료 에셋을 먼저 찾아봤지만 조건(CC0, 다운로드 가능, 텍스처 포함)을 만족하는 거대 선인장 괴물, 호랑이, 다리 많은 외계 생물, 소총, 하트 모델이 없었습니다.
  - 모든 소품은 색상 팔레트 텍스처 1장과 머티리얼 1개(`M_Props`)를 공유하므로 SRP Batcher와 Static Batching에 유리합니다.
- 텍스처와 사운드: `Tools~/gen_assets.py`, `Tools~/gen_stage_assets.py`로 절차적으로 생성한 자체 제작물입니다.
- 보조무기(매그넘)와 광자포 모델: 코드로 기본 도형을 조립했습니다(`ViewModelBuilder.cs`, `PhotonCannon.cs`).
- 광자포 이펙트: 자체 셰이더와 코드로 생성한 텍스처입니다. 효과음은 `Tools~/gen_photon_sfx.py`로 생성했습니다.
- 레벨업 / 경험치 보석 / 치명타 / 강화 선택 효과음은 `Tools~/gen_level_sfx.py`로 생성했습니다. 강화 아이콘과 카드, 치명타 빛줄기는 코드로 그립니다(`UiTextures.cs`).
- 한글 폰트: **나눔고딕 Bold** (Copyright NAVER Corp.), SIL Open Font License 1.1. 영문/KS X 1001 한글 2350자만 남기도록 fontTools로 서브셋했습니다(`Assets/Resources/Fonts/LICENSE_NanumGothic_OFL.txt`).
- 보스 패턴 이펙트(경고 표시, 해일, 거미줄, 독 웅덩이, 물방울 화면, 집중선)는 모두 런타임에 코드로 생성한 텍스처와 메시입니다.
