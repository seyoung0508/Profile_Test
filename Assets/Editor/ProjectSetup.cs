using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ProfileTest.EditorTools
{
    /// <summary>
    /// 프로젝트 자동 구성: 레이어, URP, 머티리얼, 몬스터 애니메이터, 맵 씬 생성 + NavMesh 굽기.
    /// 메뉴: ProfileTest > 1. Setup Project
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        public const string ScenePath = "Assets/Scenes/Main.unity";
        const string MatDir = "Assets/Resources/Materials";
        const string MonsterDir = "Assets/Resources/Monsters";
        static readonly string[] MonsterModels =
        {
            "Skeleton", "Scorpion",                 // Stage 1 황야 (+ Boss_Cactus 축소판: Cactling / MiniCactus)
            "Zombie", "Wolf", "Boar", "Ghost",      // Stage 2 버려진 숲
            "Crawler",                              // Stage 3 외계 행성 (+ Boss_Alien 축소판: Spiderling / AlienBrute / Brood)
            "Boss_Cactus", "Boss_Tiger", "Boss_Alien",
        };

        static ProjectSetup()
        {
            EditorApplication.delayCall += AutoSetupOnFirstOpen;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        // ------------------------------------------------------------------ 맵 버전 확인
        // 맵 씬은 Git 에 없고 Setup 으로 생성된다. 코드에서 맵 생성 규칙(StageBuilder.MapVersion)이 바뀌었는데
        // 씬이 예전 것이면 자동으로 다시 만든다. (pull 후 Setup 을 잊어도 새 맵으로 플레이되게)

        static bool MapIsStale()
        {
            if (!File.Exists(ScenePath)) return false;
            string v = File.Exists(StageBuilder.MapVersionFile) ? File.ReadAllText(StageBuilder.MapVersionFile).Trim() : "";
            return v != StageBuilder.MapVersion.ToString();
        }

        static void RebuildMap()
        {
            try
            {
                EditorUtility.DisplayProgressBar("ProfileTest", "맵이 바뀌어 다시 생성하는 중 (Scene + NavMesh)", 0.5f);
                StageBuilder.BuildAll(ScenePath);
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
                AssetDatabase.SaveAssets();
                Debug.Log("[ProfileTest] 맵 버전 " + StageBuilder.MapVersion + " 으로 씬을 다시 생성했습니다.");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.ExitingEditMode || !MapIsStale()) return;
            // 플레이를 잠깐 멈추고 맵을 새로 만든 뒤 다시 플레이
            EditorApplication.isPlaying = false;
            EditorApplication.delayCall += () =>
            {
                RebuildMap();
                EditorApplication.isPlaying = true;
            };
        }

        static void AutoSetupOnFirstOpen()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                if (!EditorApplication.isPlaying) EditorApplication.delayCall += AutoSetupOnFirstOpen;
                return;
            }
            if (MapIsStale())
            {
                RebuildMap();
                return;
            }
            if (File.Exists(ScenePath) || SessionState.GetBool("PT_SetupAsked", false)) return;
            SessionState.SetBool("PT_SetupAsked", true);
            if (EditorUtility.DisplayDialog("ProfileTest",
                    "처음 실행입니다. URP 설정, 머티리얼, 몬스터/보스 애니메이터, 3개 스테이지 맵 씬(Main.unity)을 자동으로 생성할까요?\n\n(나중에 메뉴 ProfileTest > 1. Setup Project 로도 실행할 수 있습니다)",
                    "생성", "나중에"))
                RunSetup();
        }

        [MenuItem("ProfileTest/1. Setup Project (generate scene)", priority = 1)]
        public static void RunSetup()
        {
            try
            {
                EditorUtility.DisplayProgressBar("ProfileTest", "Layers", 0.05f);
                EnsureLayers();
                EditorUtility.DisplayProgressBar("ProfileTest", "URP", 0.15f);
                EnsureUrp();
                EditorUtility.DisplayProgressBar("ProfileTest", "Import settings", 0.25f);
                if (!File.Exists(PTImportPostprocessor.StateFile)) File.WriteAllText(PTImportPostprocessor.StateFile, "unoptimized");
                ReimportManagedAssets();
                EditorUtility.DisplayProgressBar("ProfileTest", "Materials", 0.45f);
                CreateMaterials();
                EditorUtility.DisplayProgressBar("ProfileTest", "Animator controllers", 0.6f);
                CreateAnimatorControllers();
                EditorUtility.DisplayProgressBar("ProfileTest", "Scene + NavMesh", 0.75f);
                StageBuilder.BuildAll(ScenePath);
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
                AssetDatabase.SaveAssets();
                Debug.Log("[ProfileTest] Setup complete. Open Assets/Scenes/Main.unity and press Play.");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        [MenuItem("ProfileTest/Open Main Scene", priority = 20)]
        static void OpenMain()
        {
            if (File.Exists(ScenePath)) EditorSceneManager.OpenScene(ScenePath);
        }

        // ------------------------------------------------------------------ layers

        static void EnsureLayers()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            var layers = so.FindProperty("layers");
            if (layers == null) return;
            void Set(int i, string name)
            {
                var p = layers.GetArrayElementAtIndex(i);
                if (string.IsNullOrEmpty(p.stringValue) || p.stringValue == name) p.stringValue = name;
                else Debug.LogWarning($"[ProfileTest] Layer {i} already named '{p.stringValue}', expected '{name}'.");
            }
            Set(Layers.Environment, "Environment");
            Set(Layers.Player, "Player");
            Set(Layers.Enemy, "Enemy");
            Set(Layers.Debris, "Debris");
            Set(Layers.Projectile, "Projectile");
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------ URP

        static void EnsureUrp()
        {
            if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset existing)
            {
                ConfigureUrp(existing);
                return;
            }
            Directory.CreateDirectory("Assets/Settings");
            var rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(rendererData, "Assets/Settings/PT_URP_Renderer.asset");
            var asset = UniversalRenderPipelineAsset.Create(rendererData);
            AssetDatabase.CreateAsset(asset, "Assets/Settings/PT_URP.asset");
            ConfigureUrp(asset);
            GraphicsSettings.defaultRenderPipeline = asset;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = asset;
            }
            QualitySettings.SetQualityLevel(current, false);
            AssetDatabase.SaveAssets();
            Debug.Log("[ProfileTest] Created URP asset at Assets/Settings/PT_URP.asset");
        }

        static void ConfigureUrp(UniversalRenderPipelineAsset asset)
        {
            // 포인트 라이트 그림자(최적화 전 상태에서 사용)를 허용
            var so = new SerializedObject(asset);
            SetBool(so, "m_MainLightShadowsSupported", true);
            SetBool(so, "m_AdditionalLightShadowsSupported", true);
            SetBool(so, "m_SoftShadowsSupported", true);
            SetInt(so, "m_AdditionalLightsRenderingMode", 1); // Per Pixel
            SetInt(so, "m_AdditionalLightsPerObjectLimit", 8);
            SetBool(so, "m_UseSRPBatcher", true);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
        }

        static void SetBool(SerializedObject so, string name, bool v)
        {
            var p = so.FindProperty(name);
            if (p != null && p.propertyType == SerializedPropertyType.Boolean) p.boolValue = v;
        }

        static void SetInt(SerializedObject so, string name, int v)
        {
            var p = so.FindProperty(name);
            if (p == null) return;
            if (p.propertyType == SerializedPropertyType.Integer) p.intValue = v;
            else if (p.propertyType == SerializedPropertyType.Enum) p.enumValueIndex = v;
        }

        // ------------------------------------------------------------------ import

        public static void ReimportManagedAssets()
        {
            var paths = new List<string>();
            foreach (var dir in new[] { "Assets/Art/Textures", "Assets/Art/Nature", "Assets/Art/Nature/Textures", "Assets/Art/Props",
                                        "Assets/Resources/Audio", "Assets/Resources/Weapons", "Assets/Resources/Items", "Assets/Resources/Cinematic", MonsterDir })
            {
                if (!Directory.Exists(dir)) continue;
                foreach (var f in Directory.GetFiles(dir))
                {
                    if (f.EndsWith(".meta")) continue;
                    var ext = Path.GetExtension(f).ToLowerInvariant();
                    if (ext == ".png" || ext == ".wav" || ext == ".fbx") paths.Add(f.Replace('\\', '/'));
                }
            }
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var p in paths) AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }

        // ------------------------------------------------------------------ materials

        static Shader LitShader()
        {
            var s = Shader.Find("Universal Render Pipeline/Lit");
            return s != null ? s : Shader.Find("Standard");
        }

        static Material Mat(string name, Color color, string texture = null, Vector2? tiling = null, float smoothness = 0.15f,
                            Color? emission = null, string emissionTex = null, Shader shader = null)
        {
            Directory.CreateDirectory(MatDir);
            string path = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = shader != null ? shader : LitShader();
            if (m == null)
            {
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, path);
            }
            else m.shader = sh;

            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (texture != null)
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texture.StartsWith("Assets/") ? texture : "Assets/Art/Textures/" + texture);
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            }
            if (tiling.HasValue)
            {
                if (m.HasProperty("_BaseMap")) m.SetTextureScale("_BaseMap", tiling.Value);
                if (m.HasProperty("_MainTex")) m.SetTextureScale("_MainTex", tiling.Value);
            }
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
            if (emission.HasValue && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                m.SetColor("_EmissionColor", emission.Value);
                if (emissionTex != null && m.HasProperty("_EmissionMap"))
                    m.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/" + emissionTex));
            }
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static void CreateMaterials()
        {
            Mat("M_Ground", new Color(0.75f, 0.75f, 0.75f), "T_Ground_Concrete_2048.png", new Vector2(12, 12));
            Mat("M_Wall", new Color(0.85f, 0.8f, 0.78f), "T_Wall_Brick_2048.png", new Vector2(14, 1.2f));
            Mat("M_Building", new Color(0.62f, 0.58f, 0.58f), "T_Wall_Brick_2048.png", new Vector2(3, 2));
            Mat("M_Concrete", new Color(0.95f, 0.95f, 0.92f), "T_Ground_Concrete_2048.png", new Vector2(1, 1));
            Mat("M_Crate", Color.white, "T_Crate_Wood_1024.png");
            Mat("M_Barrel", Color.white, "T_Metal_Rust_1024.png", null, 0.3f);
            Mat("M_LampPole", new Color(0.12f, 0.12f, 0.13f), null, null, 0.5f);
            Mat("M_LampGlow", new Color(1f, 0.85f, 0.6f), null, null, 0.5f, new Color(3f, 2.3f, 1.3f));
            Mat("M_Monster", Color.white, "T_MonsterPalette.png", null, 0.1f, Color.white, "T_MonsterPalette_Emissive.png");
            Mat("M_Zombie", Color.white, "T_ZombiePalette.png", null, 0.1f, Color.white, "T_ZombiePalette_Emissive.png");
            Mat("M_GunMetal", new Color(0.16f, 0.17f, 0.19f), null, null, 0.55f);
            Mat("M_GunWood", new Color(0.42f, 0.25f, 0.12f), null, null, 0.3f);
            Mat("M_GunAccent", new Color(0.27f, 0.33f, 0.22f), null, null, 0.25f);
            Mat("M_Brass", new Color(0.85f, 0.65f, 0.25f), null, null, 0.7f);
            Mat("M_FX", Color.white, null, null, 0f, null, null, Shader.Find("Sprites/Default"));

            // ---- 스테이지 / 보스 / 소품 (Tools~/blender, Tools~/gen_stage_assets.py)
            Mat("M_Props", Color.white, "T_PropPalette.png", null, 0.2f, new Color(1.6f, 1.6f, 1.6f), "T_PropPalette_Emissive.png");
            Mat("M_Ground_Desert", Color.white, "T_Ground_Desert_2048.png", Vector2.one, 0.05f);
            Mat("M_Ground_Forest", new Color(0.85f, 0.85f, 0.85f), "T_Ground_Forest_2048.png", Vector2.one, 0.1f);
            Mat("M_Ground_Alien", Color.white, "T_Ground_Alien_2048.png", Vector2.one, 0.35f, new Color(0.9f, 0.9f, 0.9f), "T_Ground_Alien_Emissive_1024.png");
            const string nat = "Assets/Art/Nature/Textures/";
            Mat("M_Rock_Desert", Color.white, nat + "T_Nat_Rocks_Desert.png", null, 0.1f);
            Mat("M_Rock_RedDesert", Color.white, nat + "T_Nat_Rocks_Red_Desert.png", null, 0.1f);
            Mat("M_Rock_Forest", new Color(0.8f, 0.85f, 0.8f), nat + "T_Nat_Rocks_Dark_Green.png", null, 0.15f);
            Mat("M_Rock_Alien", Color.white, nat + "T_Nat_Rocks_Lilac.png", null, 0.3f);
            Mat("M_Rock_AlienViolet", Color.white, nat + "T_Nat_Rocks_Violet.png", null, 0.3f);
            Mat("M_Nat_PineBark", Color.white, nat + "T_Nat_PineTree_Bark.png", null, 0.1f);
            Mat("M_Nat_Bark", new Color(0.85f, 0.8f, 0.75f), nat + "T_Nat_NormalTree_Bark.png", null, 0.1f);
            Cutout(Mat("M_Nat_PineLeaves", new Color(0.8f, 0.9f, 0.8f), nat + "T_Nat_PineTree_Leaves.png", null, 0.1f));
            Cutout(Mat("M_Nat_BushLeaves", new Color(0.75f, 0.85f, 0.7f), nat + "T_Nat_Bush_Leaves.png", null, 0.1f));
            Mat("M_Nat_Grass", new Color(0.8f, 0.9f, 0.75f), nat + "T_Nat_Grass.png", null, 0.05f);
            Mat("M_WoodPole", new Color(0.32f, 0.21f, 0.12f), null, null, 0.1f);
            Mat("M_FireGlow", new Color(1f, 0.6f, 0.2f), null, null, 0.2f, new Color(5f, 2.2f, 0.5f));
            Mat("M_CrystalGlow", new Color(0.4f, 1f, 1f), null, null, 0.8f, new Color(0.8f, 3.5f, 3.5f));
            Mat("M_MetalCrate", new Color(0.55f, 0.62f, 0.72f), "T_Metal_Rust_1024.png", null, 0.45f);

            Sky("Sky_Wasteland", new Color(0.95f, 0.62f, 0.38f), new Color(0.62f, 0.48f, 0.34f), 1.6f, 1.25f, 0.05f);
            Sky("Sky_Forest", new Color(0.42f, 0.5f, 0.48f), new Color(0.12f, 0.14f, 0.12f), 0.7f, 0.65f, 0.03f);
            Sky("Sky_Alien", new Color(0.62f, 0.22f, 0.85f), new Color(0.12f, 0.05f, 0.18f), 2.2f, 1.0f, 0.12f);
            AssetDatabase.SaveAssets();
        }

        /// <summary>URP Lit 알파 테스트 + 양면 (나뭇잎)</summary>
        static void Cutout(Material m)
        {
            if (m.HasProperty("_AlphaClip")) m.SetFloat("_AlphaClip", 1f);
            if (m.HasProperty("_Cutoff")) m.SetFloat("_Cutoff", 0.45f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)RenderQueue.AlphaTest;
            EditorUtility.SetDirty(m);
        }

        /// <summary>스테이지별 하늘 (Skybox/Procedural)</summary>
        static void Sky(string name, Color tint, Color ground, float atmosphere, float exposure, float sunSize)
        {
            Directory.CreateDirectory("Assets/Art/Materials");
            string path = "Assets/Art/Materials/" + name + ".mat";
            var sh = Shader.Find("Skybox/Procedural");
            if (sh == null) return;
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else m.shader = sh;
            m.SetColor("_SkyTint", tint);
            m.SetColor("_GroundColor", ground);
            m.SetFloat("_AtmosphereThickness", atmosphere);
            m.SetFloat("_Exposure", exposure);
            m.SetFloat("_SunSize", sunSize);
            EditorUtility.SetDirty(m);
        }

        // ------------------------------------------------------------------ animators

        static void CreateAnimatorControllers()
        {
            foreach (var model in MonsterModels)
            {
                string fbx = MonsterDir + "/" + model + ".fbx";
                var clips = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>()
                    .Where(c => !c.name.StartsWith("__preview__")).ToArray();
                if (clips.Length == 0)
                {
                    Debug.LogWarning("[ProfileTest] No animation clips in " + fbx);
                    continue;
                }
                AnimationClip Find(params string[] keys)
                {
                    foreach (var k in keys)
                    {
                        var c = clips.FirstOrDefault(x => x.name.ToLowerInvariant().EndsWith(k));
                        if (c != null) return c;
                    }
                    return null;
                }

                string path = MonsterDir + "/" + model + "_AC.controller";
                AssetDatabase.DeleteAsset(path);
                var ac = AnimatorController.CreateAnimatorControllerAtPath(path);
                var sm = ac.layers[0].stateMachine;

                void Add(string state, AnimationClip clip, Vector3 pos, bool isDefault = false)
                {
                    if (clip == null) return;
                    var s = sm.AddState(state, pos);
                    s.motion = clip;
                    s.writeDefaultValues = true;
                    if (isDefault) sm.defaultState = s;
                }

                Add("Idle", Find("idle"), new Vector3(300, 0, 0), true);
                Add("Walk", Find("walk"), new Vector3(300, 80, 0));
                Add("Run", Find("run", "walk"), new Vector3(300, 160, 0));
                Add("Attack", Find("attack_1", "punch", "attack_2", "attack"), new Vector3(550, 0, 0));
                Add("Hit", Find("hit"), new Vector3(550, 80, 0));
                Add("Death", Find("death"), new Vector3(550, 160, 0));
                Add("Special", Find("special"), new Vector3(800, 0, 0));   // 보스 패턴 동작 (포효 / 앞발 들기 / 팔 들기)
                EditorUtility.SetDirty(ac);
            }
            AssetDatabase.SaveAssets();
        }
    }
}
