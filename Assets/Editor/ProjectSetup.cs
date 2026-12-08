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
        static readonly string[] MonsterModels = { "Zombie", "Skeleton", "Ghost", "Pumpkinhead" };

        static ProjectSetup()
        {
            EditorApplication.delayCall += AutoSetupOnFirstOpen;
        }

        static void AutoSetupOnFirstOpen()
        {
            if (File.Exists(ScenePath) || SessionState.GetBool("PT_SetupAsked", false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += AutoSetupOnFirstOpen;
                return;
            }
            SessionState.SetBool("PT_SetupAsked", true);
            if (EditorUtility.DisplayDialog("ProfileTest",
                    "처음 실행입니다. URP 설정, 머티리얼, 몬스터 애니메이터, 맵 씬(Main.unity)을 자동으로 생성할까요?\n\n(나중에 메뉴 ProfileTest > 1. Setup Project 로도 실행할 수 있습니다)",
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
                BuildScene();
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
            foreach (var dir in new[] { "Assets/Art/Textures", "Assets/Resources/Audio", MonsterDir })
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
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/" + texture);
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
            AssetDatabase.SaveAssets();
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
                Add("Attack", Find("attack_1", "punch", "attack_2"), new Vector3(550, 0, 0));
                Add("Hit", Find("hit"), new Vector3(550, 80, 0));
                Add("Death", Find("death"), new Vector3(550, 160, 0));
                EditorUtility.SetDirty(ac);
            }
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ scene

        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, string mat, float yaw = 0f, int layer = Layers.Environment)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/" + mat + ".mat");
            return go;
        }

        static void BuildScene()
        {
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var rng = new System.Random(20261208);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            // ---- 환경광 / 안개 / 하늘
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.36f, 0.4f, 0.5f);
            RenderSettings.ambientEquatorColor = new Color(0.25f, 0.25f, 0.28f);
            RenderSettings.ambientGroundColor = new Color(0.12f, 0.11f, 0.1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.33f, 0.36f, 0.42f);
            RenderSettings.fogStartDistance = 25f;
            RenderSettings.fogEndDistance = 130f;

            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.82f, 0.68f);
            sun.intensity = 1.1f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(32f, -35f, 0f);
            RenderSettings.sun = sun;

            // ---- 맵 루트
            var map = new GameObject("Map");
            var props = map.AddComponent<MapProps>();
            var staticRoot = new GameObject("Static").transform; staticRoot.SetParent(map.transform, false);
            var dynamicRoot = new GameObject("Barrels").transform; dynamicRoot.SetParent(map.transform, false);
            var lampRoot = new GameObject("Lamps").transform; lampRoot.SetParent(map.transform, false);
            var spawnRoot = new GameObject("SpawnPoints").transform; spawnRoot.SetParent(map.transform, false);

            var renderers = new List<Renderer>();
            var occupied = new List<Bounds>();
            bool Free(Vector3 c, float r)
            {
                var b = new Bounds(c, new Vector3(r * 2, 10, r * 2));
                foreach (var o in occupied) if (o.Intersects(b)) return false;
                return true;
            }

            // 바닥 + 외곽 벽
            Prim(PrimitiveType.Cube, "Ground", staticRoot, new Vector3(0, -0.5f, 0), new Vector3(100, 1, 100), "M_Ground");
            const float half = 50f;
            renderers.Add(Prim(PrimitiveType.Cube, "Wall_N", staticRoot, new Vector3(0, 3, half), new Vector3(100, 6, 1), "M_Wall").GetComponent<Renderer>());
            renderers.Add(Prim(PrimitiveType.Cube, "Wall_S", staticRoot, new Vector3(0, 3, -half), new Vector3(100, 6, 1), "M_Wall").GetComponent<Renderer>());
            renderers.Add(Prim(PrimitiveType.Cube, "Wall_E", staticRoot, new Vector3(half, 3, 0), new Vector3(100, 6, 1), "M_Wall", 90).GetComponent<Renderer>());
            renderers.Add(Prim(PrimitiveType.Cube, "Wall_W", staticRoot, new Vector3(-half, 3, 0), new Vector3(100, 6, 1), "M_Wall", 90).GetComponent<Renderer>());

            // 건물 (모서리 + 가장자리)
            var buildings = new (Vector3 pos, Vector3 size)[]
            {
                (new Vector3(-36, 0, -36), new Vector3(14, 9, 12)),
                (new Vector3(36, 0, -35), new Vector3(12, 11, 14)),
                (new Vector3(-35, 0, 35), new Vector3(16, 7, 12)),
                (new Vector3(35, 0, 36), new Vector3(12, 13, 12)),
                (new Vector3(-40, 0, 0), new Vector3(8, 6, 14)),
                (new Vector3(40, 0, 2), new Vector3(8, 8, 12)),
                (new Vector3(0, 0, 41), new Vector3(18, 6, 8)),
                (new Vector3(-18, 0, 22), new Vector3(7, 5, 7)),
                (new Vector3(20, 0, -20), new Vector3(8, 5, 6)),
            };
            int bi = 0;
            foreach (var (pos, size) in buildings)
            {
                var b = Prim(PrimitiveType.Cube, "Building_" + bi++, staticRoot, pos + Vector3.up * size.y * 0.5f, size, "M_Building");
                renderers.Add(b.GetComponent<Renderer>());
                occupied.Add(new Bounds(pos, size + new Vector3(2, 0, 2)));
                // 지붕 테두리
                renderers.Add(Prim(PrimitiveType.Cube, "Roof", b.transform.parent, pos + Vector3.up * (size.y + 0.2f), new Vector3(size.x + 0.6f, 0.4f, size.z + 0.6f), "M_Concrete").GetComponent<Renderer>());
            }

            // 중앙 광장: 분수 + 기둥
            renderers.Add(Prim(PrimitiveType.Cylinder, "Fountain_Base", staticRoot, new Vector3(0, 0.3f, 0), new Vector3(8, 0.3f, 8), "M_Concrete").GetComponent<Renderer>());
            renderers.Add(Prim(PrimitiveType.Cylinder, "Fountain_Pillar", staticRoot, new Vector3(0, 1.8f, 0), new Vector3(1.2f, 1.8f, 1.2f), "M_Concrete").GetComponent<Renderer>());
            occupied.Add(new Bounds(Vector3.zero, new Vector3(9, 10, 9)));
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI * 2f / 12f;
                var p = new Vector3(Mathf.Cos(a) * 14f, 2f, Mathf.Sin(a) * 14f);
                renderers.Add(Prim(PrimitiveType.Cylinder, "Pillar_" + i, staticRoot, p, new Vector3(1.1f, 2f, 1.1f), "M_Concrete").GetComponent<Renderer>());
                occupied.Add(new Bounds(new Vector3(p.x, 0, p.z), new Vector3(2, 10, 2)));
            }

            // 플레이어 시작 지점은 비워둔다
            occupied.Add(new Bounds(new Vector3(0, 0, -34), new Vector3(6, 10, 6)));

            // 콘크리트 방벽
            int placed = 0;
            for (int tries = 0; placed < 34 && tries < 2000; tries++)
            {
                var p = new Vector3(R(-44, 44), 0, R(-44, 44));
                if (!Free(p, 2f)) continue;
                float yaw = R(0, 180);
                renderers.Add(Prim(PrimitiveType.Cube, "Barrier_" + placed, staticRoot, p + Vector3.up * 0.55f, new Vector3(3f, 1.1f, 0.6f), "M_Concrete", yaw).GetComponent<Renderer>());
                occupied.Add(new Bounds(p, new Vector3(3.5f, 10, 3.5f)));
                placed++;
            }

            // 나무 상자 (일부는 2단 적재)
            placed = 0;
            for (int tries = 0; placed < 130 && tries < 4000; tries++)
            {
                var p = new Vector3(R(-46, 46), 0, R(-46, 46));
                float s = R(0.9f, 1.4f);
                if (!Free(p, s * 0.8f)) continue;
                float yaw = R(0, 90);
                renderers.Add(Prim(PrimitiveType.Cube, "Crate_" + placed, staticRoot, p + Vector3.up * s * 0.5f, Vector3.one * s, "M_Crate", yaw).GetComponent<Renderer>());
                if (rng.NextDouble() < 0.25)
                    renderers.Add(Prim(PrimitiveType.Cube, "Crate_" + placed + "_Top", staticRoot, p + Vector3.up * (s + s * 0.4f), Vector3.one * s * 0.8f, "M_Crate", yaw + R(-20, 20)).GetComponent<Renderer>());
                occupied.Add(new Bounds(p, new Vector3(s * 1.4f, 10, s * 1.4f)));
                placed++;
            }

            // 드럼통 (동적 Rigidbody - 수류탄/총알에 밀림)
            var barrels = new List<Rigidbody>();
            placed = 0;
            for (int tries = 0; placed < 60 && tries < 3000; tries++)
            {
                var p = new Vector3(R(-46, 46), 0, R(-46, 46));
                if (!Free(p, 0.6f)) continue;
                var go = Prim(PrimitiveType.Cylinder, "Barrel_" + placed, dynamicRoot, p + Vector3.up * 0.56f, new Vector3(0.7f, 0.55f, 0.7f), "M_Barrel");
                var rb = go.AddComponent<Rigidbody>();
                rb.mass = 30f;
                barrels.Add(rb);
                renderers.Add(go.GetComponent<Renderer>());
                occupied.Add(new Bounds(p, new Vector3(1.2f, 10, 1.2f)));
                placed++;
            }

            // 가로등 (포인트 라이트)
            var lamps = new List<Light>();
            for (int i = 0; i < 14; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / 14f;
                float r = i % 2 == 0 ? 22f : 33f;
                var p = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                var pole = Prim(PrimitiveType.Cylinder, "LampPole_" + i, staticRoot, p + Vector3.up * 2.5f, new Vector3(0.18f, 2.5f, 0.18f), "M_LampPole");
                renderers.Add(pole.GetComponent<Renderer>());
                var glow = Prim(PrimitiveType.Sphere, "LampGlow_" + i, lampRoot, p + Vector3.up * 5.1f, Vector3.one * 0.55f, "M_LampGlow");
                Object.DestroyImmediate(glow.GetComponent<Collider>());
                glow.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                var lightGo = new GameObject("LampLight_" + i);
                lightGo.transform.SetParent(lampRoot, false);
                lightGo.transform.localPosition = p + Vector3.up * 4.7f;
                var l = lightGo.AddComponent<Light>();
                l.type = LightType.Point;
                l.range = 15f;
                l.intensity = 3f;
                l.color = new Color(1f, 0.78f, 0.5f);
                l.shadows = LightShadows.Soft;
                lamps.Add(l);
            }

            // 적 스폰 지점 (외곽)
            var spawns = new List<Transform>();
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI * 2f / 16f;
                var p = new Vector3(Mathf.Cos(a) * 45f, 0.1f, Mathf.Sin(a) * 45f);
                var t = new GameObject("Spawn_" + i).transform;
                t.SetParent(spawnRoot, false);
                t.localPosition = p;
                spawns.Add(t);
            }

            var playerSpawn = new GameObject("PlayerSpawn").transform;
            playerSpawn.SetParent(map.transform, false);
            playerSpawn.localPosition = new Vector3(0, 0.05f, -34);
            playerSpawn.localRotation = Quaternion.identity;

            // ---- NavMesh
            var surface = map.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
            if (surface.navMeshData != null)
            {
                string navPath = "Assets/Scenes/Main_NavMesh.asset";
                AssetDatabase.DeleteAsset(navPath);
                AssetDatabase.CreateAsset(surface.navMeshData, navPath);
            }

            props.playerSpawn = playerSpawn;
            props.spawnPoints = spawns.ToArray();
            props.staticRoot = staticRoot;
            props.props = renderers.Where(r => r != null).ToArray();
            props.lamps = lamps.ToArray();
            props.barrels = barrels.ToArray();
            props.sun = sun;
            props.navMeshSurface = surface;

            // ---- 게임 매니저
            new GameObject("GameManager").AddComponent<GameManager>();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
        }
    }
}
