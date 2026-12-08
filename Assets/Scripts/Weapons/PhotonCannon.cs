using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace ProfileTest
{
    /// <summary>
    /// EX 스킬 "광자포 (PHOTON CANNON)".
    /// 적 100마리를 처치할 때마다 게이지가 차고 Q 로 발동한다.
    ///  0) 컷신: 게임 일시정지 + 플레이어의 눈과 총이 흰빛으로 빛나는 클로즈업 (PhotonCinematic)
    ///  1) (컷신이 없을 때만) 차지 0.9초: 런처를 꺼내 들고 총구에 에너지가 모임
    ///  2) 발사 3.2초: 큰 화면 흔들림과 함께 화면을 관통하는 굵은 레이저 빔. 벽까지 모두 관통하며 경로 위의 모든 적에게 지속 피해.
    ///     코어 빔 + 노이즈가 흐르는 외곽 글로우 + 회전하는 나선 2줄 + 경로상의 라이트 + 착탄 스파크 + 화면 흔들림/FOV
    ///  3) 종료 0.5초: 빔이 가늘어지며 사라지고 원래 무기로 복귀
    /// 이펙트는 외부 에셋 없이 전용 셰이더(Resources/Shaders/BeamAdditive)와 런타임 생성 텍스처로 만든다.
    /// </summary>
    public class PhotonCannon : MonoBehaviour
    {
        public static PhotonCannon I { get; private set; }

        public const int KillsRequired = 100;
        const float ChargeTime = 0.9f;
        const float FireTime = 3.2f;
        const float EndTime = 0.5f;
        const float Range = 160f;
        const float HitRadius = 1.7f;
        const float TickInterval = 0.08f;
        const int TickDamage = 60;
        const int SpiralPoints = 120;
        const float SpiralLength = 70f;

        static readonly ProfilerMarker TickMarker = new ProfilerMarker("PT.PhotonCannon.DamageTick");
        static readonly Color Cyan = new Color(0.35f, 0.85f, 1f);

        enum Phase { Idle, Cutscene, Charging, Firing, Ending }

        /// <summary>컷신 진행 중 (게임 일시정지, 조작 불가)</summary>
        public static bool InCinematic { get; private set; }
        public bool UseCinematic = true;
        PhotonCinematic cinematic;

        public int Charge { get; private set; }
        public bool Ready => Charge >= KillsRequired;
        public bool Active => phase != Phase.Idle;
        public float Charge01 => Mathf.Clamp01((float)Charge / KillsRequired);

        PlayerController player;
        Phase phase = Phase.Idle;
        float phaseStart, nextTick, baseFov;

        // 이펙트 구성 요소
        Transform cannon, muzzle, orb;
        Material coreMat, glowMat, spiralMat, dotMat, ringMat;
        LineRenderer core, glow, spiralA, spiralB;
        ParticleSystem chargeFx, burstFx, sparkFx;
        Light muzzleLight;
        readonly Light[] beamLights = new Light[3];
        AudioSource loopSource;
        readonly Vector3[] spiralBuf = new Vector3[SpiralPoints];

        static readonly Collider[] overlap = new Collider[256];
        readonly HashSet<Enemy> hitThisTick = new HashSet<Enemy>();
        readonly HashSet<Rigidbody> pushedThisTick = new HashSet<Rigidbody>();

        static readonly Vector3 CannonBase = new Vector3(0.24f, -0.27f, 0.42f);

        // ------------------------------------------------------------------ setup

        public void Init(PlayerController owner)
        {
            I = this;
            player = owner;
            baseFov = owner.Cam.fieldOfView;
            BuildMaterials();
            BuildCannonModel();
            BuildBeam();
            BuildParticles();

            loopSource = gameObject.AddComponent<AudioSource>();
            loopSource.clip = Resources.Load<AudioClip>("Audio/SFX_PhotonLoop");
            loopSource.loop = true;
            loopSource.playOnAwake = false;
            loopSource.spatialBlend = 0f;
            loopSource.volume = 0f;
        }

        void Start()
        {
            if (EnemyManager.I != null) EnemyManager.I.Killed += OnEnemyKilled;
        }

        void OnDestroy()
        {
            if (EnemyManager.I != null) EnemyManager.I.Killed -= OnEnemyKilled;
            if (I == this) I = null;
        }

        void OnEnemyKilled(Enemy e)
        {
            if (Active || Ready) return; // 발사 중 킬은 게이지에 넣지 않음
            Charge = Mathf.Min(KillsRequired, Charge + 1);
            if (Ready)
            {
                Hud.I?.ShowMessage("EX SKILL READY   PHOTON CANNON  [Q]", 3f);
                AudioManager.I?.Play("SFX_ExReady", player.transform.position, 0.9f, 1f, false);
            }
        }

        /// <summary>테스트/캡처용 (K 키): 게이지 즉시 충전</summary>
        public void DebugFill()
        {
            if (Active) return;
            Charge = KillsRequired;
            Hud.I?.ShowMessage("EX SKILL READY   PHOTON CANNON  [Q]", 2f);
        }

        Material NewBeamMaterial(string name, Texture mask, Texture noise, Color color, float noiseStrength, Vector2 scroll)
        {
            var shader = Shader.Find("ProfileTest/BeamAdditive");
            if (shader == null) shader = Mats.Fx;
            var m = new Material(shader) { name = name };
            m.mainTexture = mask;
            if (m.HasProperty("_NoiseTex")) m.SetTexture("_NoiseTex", noise);
            if (m.HasProperty("_NoiseStrength")) m.SetFloat("_NoiseStrength", noiseStrength);
            if (m.HasProperty("_Scroll")) m.SetVector("_Scroll", new Vector4(scroll.x, scroll.y, 0, 0));
            m.color = color;
            return m;
        }

        void BuildMaterials()
        {
            var sharp = BeamTextures.Mask(3.0f);
            var soft = BeamTextures.Mask(1.3f);
            var noise = BeamTextures.Noise();
            var dot = BeamTextures.Dot();
            coreMat = NewBeamMaterial("M_PhotonCore", sharp, noise, new Color(1.6f, 3.2f, 4.5f), 0.25f, new Vector2(-6f, 0f));
            glowMat = NewBeamMaterial("M_PhotonGlow", soft, noise, new Color(0.15f, 0.55f, 1.6f), 0.85f, new Vector2(-3.5f, 0.15f));
            spiralMat = NewBeamMaterial("M_PhotonSpiral", soft, noise, new Color(0.5f, 1.6f, 3f), 0.6f, new Vector2(-8f, 0f));
            dotMat = NewBeamMaterial("M_PhotonDot", dot, Texture2D.whiteTexture, new Color(1.2f, 2.4f, 3.5f), 0f, Vector2.zero);

            ringMat = new Material(Mats.Lit) { name = "M_PhotonRing" };
            Mats.SetColor(ringMat, Cyan);
            Mats.SetEmission(ringMat, Cyan * 0.5f);
        }

        void BuildCannonModel()
        {
            cannon = new GameObject("PhotonCannon_ViewModel").transform;
            cannon.SetParent(player.Cam.transform, false);
            cannon.localPosition = CannonBase;
            var metal = Mats.Get("M_GunMetal", new Color(0.16f, 0.17f, 0.19f));
            var accent = Mats.Get("M_GunAccent", new Color(0.27f, 0.33f, 0.22f));

            Part(PrimitiveType.Cylinder, new Vector3(0, 0, 0.1f), new Vector3(0.14f, 0.38f, 0.14f), metal, new Vector3(90, 0, 0));   // 본체 튜브
            Part(PrimitiveType.Cylinder, new Vector3(0, 0, 0.5f), new Vector3(0.18f, 0.03f, 0.18f), metal, new Vector3(90, 0, 0));   // 총구 플랜지
            for (int i = 0; i < 3; i++)                                                                                          // 발광 링
                Part(PrimitiveType.Cylinder, new Vector3(0, 0, -0.1f + i * 0.17f), new Vector3(0.155f, 0.015f, 0.155f), ringMat, new Vector3(90, 0, 0));
            Part(PrimitiveType.Cube, new Vector3(0, -0.01f, -0.36f), new Vector3(0.16f, 0.16f, 0.2f), accent);                      // 후방 코어
            Part(PrimitiveType.Cube, new Vector3(0, -0.12f, -0.05f), new Vector3(0.04f, 0.12f, 0.05f), metal, new Vector3(-15, 0, 0)); // 손잡이
            Part(PrimitiveType.Cube, new Vector3(0, 0.1f, 0.05f), new Vector3(0.03f, 0.04f, 0.3f), accent);                         // 상단 레일

            muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(cannon, false);
            muzzle.localPosition = new Vector3(0, 0, 0.56f);

            var orbGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            DestroyImmediate(orbGo.GetComponent<Collider>());
            orbGo.name = "ChargeOrb";
            orbGo.layer = Layers.IgnoreRaycast;
            orb = orbGo.transform;
            orb.SetParent(muzzle, false);
            orb.localScale = Vector3.zero;
            var r = orbGo.GetComponent<MeshRenderer>();
            r.sharedMaterial = dotMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var lightGo = new GameObject("MuzzleLight");
            lightGo.transform.SetParent(muzzle, false);
            muzzleLight = lightGo.AddComponent<Light>();
            muzzleLight.type = LightType.Point;
            muzzleLight.color = Cyan;
            muzzleLight.range = 9f;
            muzzleLight.intensity = 0f;
            muzzleLight.shadows = LightShadows.None;

            cannon.gameObject.SetActive(false);
        }

        void Part(PrimitiveType type, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(type);
            DestroyImmediate(go.GetComponent<Collider>());
            go.layer = Layers.IgnoreRaycast;
            go.transform.SetParent(cannon, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        LineRenderer NewLine(string name, Material mat, int points)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = points;
            lr.sharedMaterial = mat;
            lr.textureMode = LineTextureMode.Stretch;
            lr.alignment = LineAlignment.View;
            lr.numCapVertices = 4;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        void BuildBeam()
        {
            glow = NewLine("Beam_Glow", glowMat, 2);
            core = NewLine("Beam_Core", coreMat, 2);
            spiralA = NewLine("Beam_SpiralA", spiralMat, SpiralPoints);
            spiralB = NewLine("Beam_SpiralB", spiralMat, SpiralPoints);
            spiralA.numCapVertices = spiralB.numCapVertices = 0;
            // 총구 근처는 가늘게 시작해서 몇 m 안에 최대 굵기 (카메라 앞을 글로우가 뒤덮지 않도록)
            glow.widthCurve = new AnimationCurve(new Keyframe(0f, 0.08f), new Keyframe(0.035f, 1f), new Keyframe(1f, 1.1f));
            core.widthCurve = new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.02f, 1f), new Keyframe(1f, 1f));

            for (int i = 0; i < beamLights.Length; i++)
            {
                var go = new GameObject("BeamLight_" + i);
                go.transform.SetParent(transform, false);
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = Cyan;
                l.range = 14f;
                l.intensity = 0f;
                l.shadows = LightShadows.None;
                l.enabled = false;
                beamLights[i] = l;
            }
        }

        ParticleSystem NewParticles(string name, Transform parent, ParticleSystemSimulationSpace space, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = max;
            main.simulationSpace = space;
            var em = ps.emission;
            em.rateOverTime = 0f;
            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = dotMat;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        void BuildParticles()
        {
            // 차지: 주변에서 총구로 빨려드는 입자 (구 표면에서 음수 속도로 방출)
            chargeFx = NewParticles("FX_PhotonCharge", muzzle, ParticleSystemSimulationSpace.Local, 200);
            var main = chargeFx.main;
            main.startLifetime = 0.4f;
            main.startSpeed = -3.2f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.12f);
            main.startColor = new Color(0.6f, 0.9f, 1f);
            var shape = chargeFx.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 1.3f;
            var em = chargeFx.emission;
            em.rateOverTime = 160f;
            var sol = chargeFx.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

            // 적 피격 폭발 / 벽 착탄 스파크: 하나의 월드 공간 시스템에 Emit 으로 위치 지정 (풀링 불필요)
            burstFx = NewParticles("FX_PhotonBurst", transform, ParticleSystemSimulationSpace.World, 1500);
            main = burstFx.main;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.3f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.5f, 0.9f, 1f), new Color(1f, 1f, 1f));
            main.gravityModifier = 0.3f;
            shape = burstFx.shape;
            shape.enabled = false;
            var col = burstFx.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Cyan, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            sparkFx = NewParticles("FX_PhotonSpark", transform, ParticleSystemSimulationSpace.World, 400);
            main = sparkFx.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 12f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.15f);
            main.startColor = new Color(0.8f, 0.95f, 1f);
            main.gravityModifier = 1.2f;
            shape = sparkFx.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.3f;
            em = sparkFx.emission;
            em.rateOverTime = 220f;
        }

        // ------------------------------------------------------------------ control

        public bool TryActivate()
        {
            if (!Ready || Active || player.Health.Dead) return false;
            Charge = 0;
            player.Weapons.SetSuppressed(true);
            player.MoveMultiplier = 0.6f;
            if (UseCinematic && !(GameManager.I != null && GameManager.I.Benchmark))
            {
                phase = Phase.Cutscene;
                StartCoroutine(RunCutscene());
                return true;
            }
            phase = Phase.Charging;
            phaseStart = Time.time;
            cannon.gameObject.SetActive(true);
            chargeFx.Play(true);
            muzzleLight.intensity = 0f;
            AudioManager.I?.Play("SFX_PhotonCharge", player.transform.position, 0.9f, 1f, false);
            Hud.I?.ShowMessage("PHOTON CANNON", 1.6f);
            return true;
        }

        System.Collections.IEnumerator RunCutscene()
        {
            if (cinematic == null) cinematic = gameObject.AddComponent<PhotonCinematic>();
            InCinematic = true;
            yield return cinematic.Play(player);
            InCinematic = false;
            if (player.Health.Dead) { Finish(); yield break; }
            cannon.gameObject.SetActive(true);
            cannon.localPosition = CannonBase;
            cannon.localRotation = Quaternion.identity;
            orb.localScale = Vector3.one * 0.6f;
            BeginFire();
        }

        void BeginFire()
        {
            phase = Phase.Firing;
            phaseStart = Time.time;
            nextTick = 0f;
            chargeFx.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            core.enabled = glow.enabled = spiralA.enabled = spiralB.enabled = true;
            foreach (var l in beamLights) l.enabled = true;
            sparkFx.Play(true);
            player.MoveMultiplier = 0.35f;
            player.LookMultiplier = 0.45f;
            AudioManager.I?.Play("SFX_PhotonFire", player.transform.position, 1f, 1f, false);
            if (loopSource.clip != null) { loopSource.volume = 0.8f; loopSource.Play(); }
            // 발사 순간: 생동감을 위해 화면을 크게 흔듦
            player.Shake(1.6f, 0.55f);
            Hud.I?.SkillFlash(1f);
        }

        void BeginEnd()
        {
            phase = Phase.Ending;
            phaseStart = Time.time;
            sparkFx.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        void Finish()
        {
            phase = Phase.Idle;
            InCinematic = false;
            core.enabled = glow.enabled = spiralA.enabled = spiralB.enabled = false;
            foreach (var l in beamLights) l.enabled = false;
            loopSource.Stop();
            muzzleLight.intensity = 0f;
            orb.localScale = Vector3.zero;
            cannon.gameObject.SetActive(false);
            player.MoveMultiplier = 1f;
            player.LookMultiplier = 1f;
            player.Cam.fieldOfView = baseFov;
            player.Weapons.SetSuppressed(false);
        }

        void Update()
        {
            var gm = GameManager.I;
            if (phase == Phase.Idle)
            {
                if (gm != null && gm.InputEnabled && GameInput.SkillDown) TryActivate();
                if (GameInput.DebugFillDown) DebugFill();
                return;
            }

            if (phase == Phase.Cutscene) return; // 컷신 코루틴이 진행
            if (player.Health.Dead) { Finish(); return; }

            float t = Time.time - phaseStart;
            var cam = player.Cam.transform;

            switch (phase)
            {
                case Phase.Charging:
                {
                    float k = Mathf.Clamp01(t / ChargeTime);
                    // 아래에서 들어올림 + 떨림
                    float raise = 1f - Mathf.Clamp01(t / 0.3f);
                    cannon.localPosition = CannonBase + Vector3.down * 0.3f * raise + Random.insideUnitSphere * 0.004f * k;
                    cannon.localRotation = Quaternion.Euler(raise * 35f, 0f, 0f);
                    orb.localScale = Vector3.one * (0.05f + 0.55f * k * k);
                    muzzleLight.intensity = 6f * k;
                    Mats.SetEmission(ringMat, Cyan * (0.5f + 4f * k));
                    player.Cam.fieldOfView = Mathf.Lerp(baseFov, baseFov - 4f, k);
                    Hud.I?.SkillTint(0.18f * k);
                    if (t >= ChargeTime) BeginFire();
                    break;
                }
                case Phase.Firing:
                {
                    UpdateBeam(cam, 1f, t);
                    cannon.localPosition = CannonBase + new Vector3(0f, 0f, -0.05f) + Random.insideUnitSphere * 0.01f;
                    cannon.localRotation = Quaternion.identity;
                    player.Cam.fieldOfView = Mathf.Lerp(player.Cam.fieldOfView, baseFov + 7f, Time.deltaTime * 8f);
                    // 발사 초반 0.6초는 강하게, 이후에도 계속 진동
                    player.Shake(t < 0.6f ? 0.5f * (1f - t / 0.6f) + 0.16f : 0.16f, 0.05f);
                    Hud.I?.SkillTint(0.12f + 0.04f * Mathf.Sin(t * 30f));

                    if (Time.time >= nextTick)
                    {
                        nextTick = Time.time + TickInterval;
                        DamageTick(cam);
                    }
                    if (t >= FireTime) BeginEnd();
                    break;
                }
                case Phase.Ending:
                {
                    float k = 1f - Mathf.Clamp01(t / EndTime);
                    UpdateBeam(cam, k, FireTime + t);
                    loopSource.volume = 0.8f * k;
                    orb.localScale = Vector3.one * 0.6f * k;
                    muzzleLight.intensity = 6f * k;
                    Mats.SetEmission(ringMat, Cyan * (0.5f + 4f * k));
                    player.Cam.fieldOfView = Mathf.Lerp(baseFov, baseFov + 7f, k);
                    cannon.localPosition = CannonBase + Vector3.down * 0.3f * (1f - k);
                    Hud.I?.SkillTint(0.12f * k);
                    if (t >= EndTime) Finish();
                    break;
                }
            }

            orb.rotation = cam.rotation; // 빌보드
        }

        void UpdateBeam(Transform cam, float intensity, float t)
        {
            Vector3 dir = cam.forward;
            Vector3 start = muzzle.position;
            Vector3 end = cam.position + dir * Range;
            Vector3 beamDir = (end - start).normalized;

            float pulse = 1f + 0.12f * Mathf.Sin(t * 45f) + 0.06f * Mathf.Sin(t * 13f);
            core.SetPosition(0, start);
            core.SetPosition(1, end);
            core.widthMultiplier = 0.42f * pulse * intensity;
            glow.SetPosition(0, start);
            glow.SetPosition(1, end);
            glow.widthMultiplier = 2.4f * pulse * intensity;
            glowMat.SetTextureScale("_NoiseTex", new Vector2(Range / 10f, 1f));
            coreMat.SetTextureScale("_NoiseTex", new Vector2(Range / 6f, 1f));
            spiralMat.SetTextureScale("_NoiseTex", new Vector2(SpiralLength / 4f, 1f));

            // 나선: 빔 축을 따라 회전하는 두 가닥
            Vector3 right = Vector3.Cross(beamDir, Vector3.up);
            if (right.sqrMagnitude < 0.001f) right = cam.right;
            right.Normalize();
            Vector3 up = Vector3.Cross(right, beamDir);
            FillSpiral(spiralA, start, beamDir, right, up, t, 0f, intensity);
            FillSpiral(spiralB, start, beamDir, right, up, t, Mathf.PI, intensity);
            spiralA.widthMultiplier = spiralB.widthMultiplier = 0.16f * intensity;

            // 빔을 따라 배치한 라이트
            beamLights[0].transform.position = start + beamDir * 4f;
            beamLights[1].transform.position = start + beamDir * 16f;
            beamLights[2].transform.position = start + beamDir * 36f;
            float flicker = 0.85f + 0.3f * Random.value;
            for (int i = 0; i < beamLights.Length; i++) beamLights[i].intensity = 5f * flicker * intensity;
            muzzleLight.intensity = 8f * flicker * intensity;
            orb.localScale = Vector3.one * 0.75f * pulse * intensity;
            Mats.SetEmission(ringMat, Cyan * (2f + 3f * flicker) * intensity);

            // 첫 번째 벽/지형 착탄 지점에서 스파크 (빔 자체는 계속 관통)
            if (Physics.Raycast(cam.position, dir, out var hit, Range, Layers.EnvironmentMask, QueryTriggerInteraction.Ignore))
            {
                sparkFx.transform.SetPositionAndRotation(hit.point, Quaternion.LookRotation(hit.normal));
                if (!sparkFx.isEmitting && phase == Phase.Firing) sparkFx.Play(true);
            }
            else if (sparkFx.isEmitting) sparkFx.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        void FillSpiral(LineRenderer lr, Vector3 start, Vector3 dir, Vector3 right, Vector3 up, float t, float phaseOffset, float intensity)
        {
            for (int i = 0; i < SpiralPoints; i++)
            {
                float u = (float)i / (SpiralPoints - 1);
                float d = u * SpiralLength;
                float radius = 0.75f * Mathf.SmoothStep(0f, 1f, d / 3f) * (1f + 0.15f * Mathf.Sin(d * 0.8f - t * 20f)) * intensity;
                float a = d * 1.3f - t * 18f + phaseOffset;
                spiralBuf[i] = start + dir * d + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * radius;
            }
            lr.SetPositions(spiralBuf);
        }

        void DamageTick(Transform cam)
        {
            using (TickMarker.Auto())
            {
                Vector3 dir = cam.forward;
                Vector3 a = cam.position + dir * 1.2f;
                Vector3 b = cam.position + dir * Range;
                int mask = ~((1 << Layers.Player) | (1 << Layers.Debris) | (1 << Layers.IgnoreRaycast));
                int n = Physics.OverlapCapsuleNonAlloc(a, b, HitRadius, overlap, mask, QueryTriggerInteraction.Ignore);
                hitThisTick.Clear();
                pushedThisTick.Clear();
                var em = EnemyManager.I;
                for (int i = 0; i < n; i++)
                {
                    var col = overlap[i];
                    var enemy = em != null ? em.Resolve(col) : null;
                    if (enemy != null)
                    {
                        if (!enemy.Alive || !hitThisTick.Add(enemy)) continue;
                        Vector3 p = enemy.transform.position + Vector3.up * enemy.Def.Height * enemy.Def.Scale * 0.6f;
                        bool killed = enemy.TakeDamage(Mathf.RoundToInt(TickDamage * ComboSystem.Damage * PlayerStatus.DamageFactor), p, dir);
                        EmitBurst(p, killed ? 40 : 6);
                        Hud.I?.HitMarker(killed, false);
                        continue;
                    }
                    var body = col.attachedRigidbody;
                    if (body != null && !body.isKinematic && pushedThisTick.Add(body))
                        body.AddForce(dir * 18f + Vector3.up * 4f, ForceMode.Impulse);
                }
            }
        }

        void EmitBurst(Vector3 position, int count)
        {
            var ep = new ParticleSystem.EmitParams { position = position, applyShapeToPosition = false };
            for (int i = 0; i < count; i++)
            {
                ep.velocity = Random.insideUnitSphere * Random.Range(2f, 9f) + Vector3.up * 2f;
                burstFx.Emit(ep, 1);
            }
        }
    }

    /// <summary>광자포 이펙트용 텍스처를 런타임에 생성 (외부 에셋 없음)</summary>
    public static class BeamTextures
    {
        /// <summary>폭 방향(V) 그라디언트: 가운데 1, 가장자리 0. power 가 클수록 날카로움</summary>
        public static Texture2D Mask(float power)
        {
            const int w = 4, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "T_BeamMask_" + power, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = 1f - Mathf.Abs(y / (h - 1f) * 2f - 1f);
                byte b = (byte)(Mathf.Pow(v, power) * 255f);
                for (int x = 0; x < w; x++) px[y * w + x] = new Color32(b, b, b, b);
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>가로(U) 방향으로 반복되는 에너지 줄무늬 노이즈</summary>
        public static Texture2D Noise()
        {
            const int w = 256, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "T_BeamNoise", wrapMode = TextureWrapMode.Repeat };
            var px = new Color32[w * h];
            var rng = new System.Random(42);
            var phases = new float[8];
            for (int i = 0; i < phases.Length; i++) phases[i] = (float)rng.NextDouble() * 6.283f;
            for (int y = 0; y < h; y++)
            {
                float fy = y / (float)h;
                for (int x = 0; x < w; x++)
                {
                    float fx = x / (float)w * 6.2831853f;
                    float s = 0f;
                    for (int k = 0; k < phases.Length; k++)
                        s += Mathf.Sin(fx * (k + 1) + phases[k] + Mathf.Sin(fy * 6.2831853f * (k % 3 + 1)) * 1.5f) / (k + 1);
                    float v = Mathf.Clamp01(0.5f + s * 0.35f);
                    byte b = (byte)(v * 255f);
                    px[y * w + x] = new Color32(b, b, b, 255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>원형 소프트 도트 (파티클 / 충전 구체)</summary>
        public static Texture2D Dot()
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { name = "T_BeamDot", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = (x + 0.5f) / s * 2f - 1f, dy = (y + 0.5f) / s * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float v = Mathf.Clamp01(Mathf.Exp(-r * r * 6f) + 0.35f * Mathf.Exp(-Mathf.Pow((r - 0.55f) * 9f, 2f)));
                    if (r >= 1f) v = 0f;
                    byte b = (byte)(v * 255f);
                    px[y * s + x] = new Color32(b, b, b, b);
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
