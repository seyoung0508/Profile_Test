using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProfileTest.EditorTools
{
    /// <summary>
    /// 3개 스테이지 맵을 한 씬(Main.unity)에 생성한다. 각 스테이지는 Stage{n} 루트 + MapProps + NavMeshSurface 로 독립적이고,
    /// 게임 중에는 현재 스테이지 루트만 활성화된다.
    ///   Stage 1 황야      : 갈라진 사막, 선인장(사와로/통선인장/부채선인장), 바위, 고목, 폐차, 소 해골, 무너진 벽돌 벽, 횃불
    ///   Stage 2 버려진 숲 : 소나무 숲, 고목, 덤불/풀, 그루터기/통나무, 무너진 통나무집, 부서진 울타리, 랜턴
    ///   Stage 3 외계 행성 : 보라색 대지 + 빛나는 균열, 수정 군락, 외계 버섯, 첨탑 바위, 보급 상자, 수정 조명
    /// 외부 에셋: Quaternius Ultimate Stylized Nature (CC0) - 바위/나무/덤불/풀
    /// 직접 제작: Tools~/blender/build_static.py - 선인장/수정/버섯/첨탑/폐차/해골/통나무집/울타리 (팔레트 텍스처 1장)
    /// </summary>
    public static class StageBuilder
    {
        const string MatDir = "Assets/Resources/Materials";
        const string NatDir = "Assets/Art/Nature/";
        const string PropDir = "Assets/Art/Props/";
        const string GenDir = "Assets/Art/Generated";
        public const float ArenaRadius = GameManager.ArenaRadius; // 보이지 않는 벽 (플레이어/몬스터 이동 한계) = 300m
        /// <summary>맵 생성 규칙이 바뀌면 올린다. 씬이 예전 버전이면 에디터가 자동으로 다시 만든다 (ProjectSetup)</summary>
        public const int MapVersion = 4;
        public const string MapVersionFile = "Assets/Scenes/Main_MapVersion.txt";
        const float SpawnRadius = ArenaRadius * 0.86f;
        // 예전 맵(반경 58m) 기준으로 적어 둔 배치 반경/개수를 넓어진 맵에 맞게 늘린다.
        //  - 바깥 반경은 맵 끝까지 (ArenaRadius - 3m)로 늘려서 장애물이 맵 전체에 고르게 퍼지게
        //  - 개수는 4배 (넓이는 약 27배라 밀도는 예전의 약 15%) -> 장애물 사이가 넓어져 시야가 트임
        //  - 충돌이 있는 장애물은 서로 최소 Gap 만큼 더 떨어뜨림
        const float OldArenaRadius = 58f;
        const float RadiusScale = ArenaRadius / OldArenaRadius;
        const float CountScale = 4f;
        const float Gap = 3f;

        static Material M(string name) => AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/" + name + ".mat");

        // ================================================================== context

        sealed class Ctx
        {
            public int Number;
            public GameObject Root;
            public Transform Static, Dynamic, Lamps, Spawns, Decor;
            public MapProps Props;
            public System.Random Rng;
            public readonly List<Renderer> Renderers = new List<Renderer>();
            public readonly List<Bounds> Occupied = new List<Bounds>();
            public readonly List<Light> LampLights = new List<Light>();
            public readonly List<Rigidbody> Barrels = new List<Rigidbody>();
            public Material RockMat;
            public Dictionary<string, Material> NatMap;

            public float R(float a, float b) => a + (float)Rng.NextDouble() * (b - a);
            public bool Chance(double p) => Rng.NextDouble() < p;

            public bool Free(Vector3 c, float r)
            {
                var b = new Bounds(new Vector3(c.x, 0f, c.z), new Vector3(r * 2f, 20f, r * 2f));
                foreach (var o in Occupied) if (o.Intersects(b)) return false;
                return true;
            }

            public void Occupy(Vector3 c, float r) => Occupied.Add(new Bounds(new Vector3(c.x, 0f, c.z), new Vector3(r * 2f, 20f, r * 2f)));

            /// <summary>원형 링 안의 랜덤 위치 (빈 자리를 찾지 못하면 false)</summary>
            public bool RandomSpot(float minR, float maxR, float clearance, out Vector3 p, int tries = 60)
            {
                for (int i = 0; i < tries; i++)
                {
                    float a = R(0f, Mathf.PI * 2f);
                    float d = Mathf.Sqrt(R(minR * minR, maxR * maxR));
                    p = new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                    if (Free(p, clearance)) return true;
                }
                p = Vector3.zero;
                return false;
            }
        }

        enum Col { None, Box, Capsule, Mesh }

        // ================================================================== entry

        public static void BuildAll(string scenePath)
        {
            Directory.CreateDirectory("Assets/Scenes");
            Directory.CreateDirectory(GenDir);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var stages = new[]
            {
                BuildStage(1, "Stage1_Wasteland", DecorateWasteland),
                BuildStage(2, "Stage2_AbandonedForest", DecorateForest),
                BuildStage(3, "Stage3_AlienPlanet", DecorateAlien),
            };

            // ---- NavMesh: 스테이지마다 자기 루트만 켜고 굽기
            foreach (var st in stages)
            {
                foreach (var other in stages) other.Root.SetActive(other == st);
                var surface = st.Root.GetComponent<NavMeshSurface>();
                surface.BuildNavMesh();
                if (surface.navMeshData != null)
                {
                    string navPath = "Assets/Scenes/Main_NavMesh_Stage" + st.Number + ".asset";
                    AssetDatabase.DeleteAsset(navPath);
                    AssetDatabase.CreateAsset(surface.navMeshData, navPath);
                }
            }
            for (int i = 0; i < stages.Length; i++) stages[i].Root.SetActive(i == 0);
            stages[0].Props.Activate(); // 에디터에서 열었을 때 스테이지 1 환경으로 보이게

            new GameObject("GameManager").AddComponent<GameManager>();
            File.WriteAllText(MapVersionFile, MapVersion.ToString());

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
            AssetDatabase.SaveAssets();
        }

        static Ctx BuildStage(int number, string name, System.Action<Ctx> decorate)
        {
            var c = new Ctx { Number = number, Rng = new System.Random(20261208 + number * 77) };
            c.Root = new GameObject(name);
            c.Props = c.Root.AddComponent<MapProps>();
            c.Props.stageNumber = number;
            c.Static = Child(c.Root.transform, "Static");
            c.Decor = Child(c.Static, "Decor");                // 충돌 없는 장식 (풀, 덤불 등) - Static 아래라 같이 배칭됨
            c.Dynamic = Child(c.Root.transform, "Barrels");
            c.Lamps = Child(c.Root.transform, "Lamps");
            c.Spawns = Child(c.Root.transform, "SpawnPoints");
            c.NatMap = new Dictionary<string, Material>
            {
                { "PineTree_Bark", M("M_Nat_PineBark") }, { "PineTree_Leaves", M("M_Nat_PineLeaves") },
                { "NormalTree_Bark", M("M_Nat_Bark") }, { "MapleTree_Bark", M("M_Nat_Bark") }, { "MapleTree_Leaves", M("M_Nat_PineLeaves") },
                { "Bush_Leaves", M("M_Nat_BushLeaves") }, { "Flowers", M("M_Nat_BushLeaves") }, { "Grass", M("M_Nat_Grass") },
            };

            // 비워둘 자리: 맵 한가운데 플레이어 시작점 주변 (보스는 플레이어 앞에 등장)
            c.Occupy(Vector3.zero, SpawnClear);
            // 몬스터 포탈 자리도 비워 둔다 (스테이지마다 1/2/3개)
            var portalSpots = PortalLayout.For(number);
            foreach (var ps in portalSpots) c.Occupy(ps, PortalLayout.ClearRadius);

            var playerSpawn = Child(c.Root.transform, "PlayerSpawn");
            playerSpawn.localPosition = new Vector3(0, 0.05f, 0);
            var bossSpawn = Child(c.Root.transform, "BossSpawn");
            bossSpawn.localPosition = new Vector3(0, 0.1f, 40);
            bossSpawn.localRotation = Quaternion.Euler(0, 180, 0);

            var spawns = new List<Transform>();
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI * 2f / 16f;
                var p = new Vector3(Mathf.Cos(a) * SpawnRadius, 0.1f, Mathf.Sin(a) * SpawnRadius);
                var t = Child(c.Spawns, "Spawn_" + i);
                t.localPosition = p;
                spawns.Add(t);
                c.Occupy(p, 3.5f);
            }

            decorate(c);
            ClearAround(c, Vector3.zero, SpawnClear);   // 모델이 점유 반경보다 커도 시작 지점은 반드시 비어 있게
            foreach (var ps in portalSpots) ClearAround(c, ps, PortalLayout.ClearRadius);
            BuildArenaWalls(c);
            c.Props.arenaRadius = ArenaRadius;

            c.Props.playerSpawn = playerSpawn;
            c.Props.bossSpawn = bossSpawn;
            c.Props.spawnPoints = spawns.ToArray();
            c.Props.staticRoot = c.Static;
            c.Props.props = c.Renderers.Where(r => r != null).ToArray();
            c.Props.lamps = c.LampLights.ToArray();
            c.Props.barrels = c.Barrels.ToArray();

            var surface = c.Root.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            c.Props.navMeshSurface = surface;
            return c;
        }

        const float SpawnClear = 14f;

        /// <summary>center 에서 radius 안에 걸치는 소품을 모두 지운다 (지형 제외)</summary>
        static void ClearAround(Ctx c, Vector3 center, float radius)
        {
            var roots = new[] { c.Static, c.Decor, c.Dynamic };
            var doomed = new List<GameObject>();
            foreach (var root in roots)
                foreach (Transform t in root)
                {
                    if (t == c.Decor || t.name == "Terrain") continue;
                    var rs = t.GetComponentsInChildren<Renderer>(true);
                    if (rs.Length == 0) continue;
                    var b = Bounds(rs);
                    Vector3 closest = b.ClosestPoint(new Vector3(center.x, b.center.y, center.z));
                    if (new Vector2(closest.x - center.x, closest.z - center.z).sqrMagnitude < radius * radius) doomed.Add(t.gameObject);
                }
            foreach (var go in doomed)
            {
                foreach (var r in go.GetComponentsInChildren<Renderer>(true)) c.Renderers.Remove(r);
                foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) c.Barrels.Remove(rb);
                Object.DestroyImmediate(go);
            }
        }

        static Transform Child(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        // ================================================================== environment helpers

        static void Environment(Ctx c, string skyMat, Color fog, float fogStart, float fogEnd, Color sky, Color eq, Color ground,
                                Color sunColor, float sunIntensity, Vector3 sunEuler)
        {
            var p = c.Props;
            p.skybox = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/" + skyMat + ".mat");
            p.fogColor = fog; p.fogStart = fogStart; p.fogEnd = fogEnd;
            p.ambientSky = sky; p.ambientEquator = eq; p.ambientGround = ground;
            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(c.Root.transform, false);
            sunGo.transform.rotation = Quaternion.Euler(sunEuler);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = sunColor;
            sun.intensity = sunIntensity;
            sun.shadows = LightShadows.Soft;
            p.sun = sun;
        }

        /// <summary>지형 메시: 이동 가능한 반경(ArenaRadius)까지는 평지, 보이지 않는 벽 바로 뒤부터 언덕이 솟아 자연스러운 경계.
        /// (예전에는 벽이 58m 인데 언덕은 82m 부터라 평지가 더 있어 보이는데 못 나가는 것처럼 보였다)</summary>
        static void BuildTerrain(Ctx c, string material, float hillHeight, float roughness, float seed)
        {
            const int N = 250;   // (N+1)^2 = 63001 정점 (16비트 인덱스 한도 안)
            const float Size = (ArenaRadius + 110f) * 2f;
            var verts = new Vector3[(N + 1) * (N + 1)];
            var uvs = new Vector2[verts.Length];
            for (int z = 0; z <= N; z++)
                for (int x = 0; x <= N; x++)
                {
                    float wx = -Size / 2 + Size * x / N, wz = -Size / 2 + Size * z / N;
                    float r = Mathf.Sqrt(wx * wx + wz * wz);
                    float n = Mathf.PerlinNoise(wx * 0.045f + seed, wz * 0.045f + seed * 2f);
                    float n2 = Mathf.PerlinNoise(wx * 0.16f + seed * 3f, wz * 0.16f + seed);
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ArenaRadius - 2f, ArenaRadius + 26f, r));
                    float h = (n2 - 0.5f) * 0.25f * roughness                        // 평지의 미세한 굴곡
                              + k * (hillHeight * (0.55f + n * 0.9f) + (n2 - 0.5f) * 3f);
                    verts[z * (N + 1) + x] = new Vector3(wx, h, wz);
                    uvs[z * (N + 1) + x] = new Vector2(wx / 8f, wz / 8f);
                }
            var tris = new int[N * N * 6];
            int ti = 0;
            for (int z = 0; z < N; z++)
                for (int x = 0; x < N; x++)
                {
                    int i = z * (N + 1) + x;
                    tris[ti++] = i; tris[ti++] = i + N + 1; tris[ti++] = i + 1;
                    tris[ti++] = i + 1; tris[ti++] = i + N + 1; tris[ti++] = i + N + 2;
                }
            var mesh = new Mesh { name = "Terrain_Stage" + c.Number };
            mesh.vertices = verts; mesh.uv = uvs; mesh.triangles = tris;
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            string path = GenDir + "/Terrain_Stage" + c.Number + ".asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);

            var go = new GameObject("Terrain");
            go.layer = Layers.Environment;
            go.transform.SetParent(c.Static, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = M(material);
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        /// <summary>보이지 않는 원형 벽 (24각형). 플레이어가 언덕을 넘어가지 못하게 + NavMesh 경계</summary>
        static void BuildArenaWalls(Ctx c)
        {
            var root = Child(c.Root.transform, "ArenaWalls");
            const int Sides = 24;
            float side = 2f * ArenaRadius * Mathf.Tan(Mathf.PI / Sides) + 1f;
            for (int i = 0; i < Sides; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / Sides;
                var go = new GameObject("Wall_" + i);
                go.layer = Layers.Environment;
                go.transform.SetParent(root, false);
                go.transform.localPosition = new Vector3(Mathf.Cos(a) * (ArenaRadius + 0.5f), 10f, Mathf.Sin(a) * (ArenaRadius + 0.5f));
                go.transform.localRotation = Quaternion.Euler(0f, 90f - a * Mathf.Rad2Deg, 0f);
                var box = go.AddComponent<BoxCollider>();
                box.size = new Vector3(side, 24f, 1f);
            }
        }

        // ================================================================== placement

        /// <summary>
        /// 모델 배치: 높이 맞춤(targetHeight &gt; 0) / 바닥에 붙이기 / 머티리얼 지정 / 충돌체.
        /// mat == null 이면 Quaternius 머티리얼 이름으로 매핑 (NatMap), "Rock" 은 스테이지 바위 머티리얼.
        /// </summary>
        static GameObject Place(Ctx c, string assetPath, Transform parent, Vector3 pos, float yaw, float targetHeight, Material mat, Col col,
                                bool trackRenderer = true, float sink = 0.05f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null)
            {
                Debug.LogWarning("[ProfileTest] Missing model " + assetPath);
                return null;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (targetHeight > 0f)
            {
                var b0 = Bounds(renderers);
                if (b0.size.y > 0.001f) go.transform.localScale *= targetHeight / b0.size.y;
            }
            var b = Bounds(renderers);
            go.transform.position += Vector3.up * (pos.y - b.min.y - sink);

            foreach (var r in renderers)
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mat != null) { mats[i] = mat; continue; }
                    string n = mats[i] != null ? mats[i].name.Replace(" (Instance)", "") : "";
                    if (n == "Rock" && c.RockMat != null) mats[i] = c.RockMat;
                    else if (c.NatMap.TryGetValue(n, out var m) && m != null) mats[i] = m;
                }
                r.sharedMaterials = mats;
                if (trackRenderer && mats.Length == 1) c.Renderers.Add(r);
            }
            SetLayer(go, Layers.Environment);

            var lb = LocalBounds(go);
            switch (col)
            {
                case Col.Box:
                {
                    var box = go.AddComponent<BoxCollider>();
                    box.center = lb.center;
                    box.size = lb.size;
                    break;
                }
                case Col.Capsule:
                {
                    // 나무/선인장: 줄기만 막는 얇은 캡슐
                    var cap = go.AddComponent<CapsuleCollider>();
                    float sx = Mathf.Max(0.0001f, go.transform.lossyScale.x);
                    cap.radius = Mathf.Clamp(Mathf.Min(lb.size.x, lb.size.z) * sx * 0.16f, 0.25f, 1.2f) / sx;
                    cap.height = lb.size.y;
                    cap.center = new Vector3(0f, lb.center.y, 0f);
                    break;
                }
                case Col.Mesh:
                    foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                        mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                    break;
            }
            return go;
        }

        static Bounds Bounds(Renderer[] rs)
        {
            var b = new Bounds(rs.Length > 0 ? rs[0].bounds.center : Vector3.zero, Vector3.zero);
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>루트 로컬 공간 기준 메시 바운즈 (회전된 오브젝트도 정확한 박스 콜라이더)</summary>
        static Bounds LocalBounds(GameObject go)
        {
            var inv = go.transform.worldToLocalMatrix;
            bool any = false;
            var b = new Bounds();
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                var m = inv * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = m.MultiplyPoint3x4(corner);
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                    else b.Encapsulate(p);
                }
            }
            return b;
        }

        static void SetLayer(GameObject go, int layer)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        static GameObject Prim(Ctx c, PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, string mat, float yaw = 0f, bool track = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.layer = Layers.Environment;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = M(mat);
            if (track) c.Renderers.Add(r);
            return go;
        }

        /// <summary>count 개를 링 안에 흩뿌린다. make(위치, 인덱스) 가 배치하고 점유 반경을 돌려준다.</summary>
        static void Scatter(Ctx c, int count, float minR, float maxR, float clearance, System.Func<Vector3, int, float> make, float gap = Gap)
        {
            count = Mathf.RoundToInt(count * CountScale);
            maxR = Mathf.Min(maxR * RadiusScale, ArenaRadius - 3f);
            minR = Mathf.Min(minR, maxR - 1f);
            clearance += gap;
            int placed = 0;
            for (int tries = 0; placed < count && tries < count * 40; tries++)
            {
                if (!c.RandomSpot(minR, maxR, clearance, out var p, 1)) continue;
                float occ = make(p, placed);
                if (occ > 0f) c.Occupy(p, occ);
                placed++;
            }
        }

        static string Pick(Ctx c, params string[] options) => options[c.Rng.Next(options.Length)];

        // ---- 공통 소품: 상자 / 드럼통(Rigidbody) / 조명

        static void Crates(Ctx c, int count, string mat, float minR = 8f, float maxR = 54f)
        {
            Scatter(c, count, minR, maxR, 1.0f, (p, i) =>
            {
                float s = c.R(0.9f, 1.4f), yaw = c.R(0, 90);
                Prim(c, PrimitiveType.Cube, "Crate_" + i, c.Static, p + Vector3.up * s * 0.5f, Vector3.one * s, mat, yaw);
                if (c.Chance(0.25))
                    Prim(c, PrimitiveType.Cube, "Crate_" + i + "_Top", c.Static, p + Vector3.up * (s + s * 0.4f), Vector3.one * s * 0.8f, mat, yaw + c.R(-20, 20));
                return s * 0.75f;
            });
        }

        static void Barrels(Ctx c, int count, string mat)
        {
            Scatter(c, count, 6f, 54f, 0.7f, (p, i) =>
            {
                var go = Prim(c, PrimitiveType.Cylinder, "Barrel_" + i, c.Dynamic, p + Vector3.up * 0.56f, new Vector3(0.7f, 0.55f, 0.7f), mat);
                var rb = go.AddComponent<Rigidbody>();
                rb.mass = 30f;
                c.Barrels.Add(rb);
                return 0.6f;
            });
        }

        /// <summary>조명 기둥 14개 (포인트 라이트 = 최적화 토글 F9 의 그림자 대상)</summary>
        static void Lamps(Ctx c, string poleMat, string glowMat, Color lightColor, float height, float poleRadius, System.Func<int, Color> colorFor = null)
        {
            for (int i = 0; i < 14; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / 14f;
                float r = i % 2 == 0 ? ArenaRadius * 0.3f : ArenaRadius * 0.62f;
                var p = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                var pole = Prim(c, PrimitiveType.Cylinder, "LampPole_" + i, c.Static, p + Vector3.up * height * 0.5f, new Vector3(poleRadius, height * 0.5f, poleRadius), poleMat);
                var glow = Prim(c, PrimitiveType.Sphere, "LampGlow_" + i, c.Lamps, p + Vector3.up * (height + 0.15f), Vector3.one * 0.5f, glowMat, 0f, false);
                Object.DestroyImmediate(glow.GetComponent<Collider>());
                glow.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                var lightGo = new GameObject("LampLight_" + i);
                lightGo.transform.SetParent(c.Lamps, false);
                lightGo.transform.localPosition = p + Vector3.up * (height - 0.3f);
                var l = lightGo.AddComponent<Light>();
                l.type = LightType.Point;
                l.range = 18f;
                l.intensity = 3f;
                l.color = colorFor != null ? colorFor(i) : lightColor;
                l.shadows = LightShadows.Soft;
                c.LampLights.Add(l);
                c.Occupy(p, 1.2f);
            }
        }

        // ================================================================== Stage 1: Wasteland

        static void DecorateWasteland(Ctx c)
        {
            Environment(c, "Sky_Wasteland", new Color(0.86f, 0.7f, 0.5f), 45f, 230f,
                new Color(0.75f, 0.62f, 0.5f), new Color(0.55f, 0.45f, 0.34f), new Color(0.3f, 0.22f, 0.15f),
                new Color(1f, 0.88f, 0.7f), 1.35f, new Vector3(48f, -30f, 0f));
            c.RockMat = M("M_Rock_Desert");
            BuildTerrain(c, "M_Ground_Desert", 11f, 1f, 3.1f);

            // 거대 바위 지형 (Quaternius Rock, 6~12m)
            Scatter(c, 9, 18f, 47f, 5f, (p, i) =>
            {
                float h = c.R(5f, 11f);
                Place(c, NatDir + "Rock_" + (1 + i % 5) + ".fbx", c.Static, p, c.R(0, 360), h, c.Chance(0.4) ? M("M_Rock_RedDesert") : null, Col.Mesh);
                return h * 0.45f;
            });
            // 무너진 벽돌 벽 (ㄱ자 폐허)
            Scatter(c, 7, 14f, 44f, 5f, (p, i) =>
            {
                float yaw = c.R(0, 360);
                var ruin = Child(c.Static, "Ruin_" + i);
                ruin.localPosition = p; ruin.localRotation = Quaternion.Euler(0, yaw, 0);
                Prim(c, PrimitiveType.Cube, "WallA", ruin, new Vector3(0, c.R(1.2f, 2.4f) * 0.5f, 0), new Vector3(6f, 1f, 0.6f), "M_Building").transform.localScale = new Vector3(c.R(4f, 7f), c.R(1.4f, 3f), 0.6f);
                var b = Prim(c, PrimitiveType.Cube, "WallB", ruin, new Vector3(-2.6f, 0.8f, 2f), new Vector3(0.6f, 1.6f, 4f), "M_Building");
                b.transform.localScale = new Vector3(0.6f, c.R(0.8f, 2.2f), c.R(2.5f, 4.5f));
                b.transform.localPosition = new Vector3(-2.6f, b.transform.localScale.y * 0.5f, b.transform.localScale.z * 0.5f);
                var a = ruin.Find("WallA");
                a.localPosition = new Vector3(0, a.localScale.y * 0.5f, 0);
                return 4.5f;
            });
            // 폐차
            Scatter(c, 4, 15f, 48f, 3.5f, (p, i) =>
            {
                Place(c, PropDir + "CarWreck.fbx", c.Static, p, c.R(0, 360), 0f, M("M_Props"), Col.Box, sink: 0.25f);
                return 3f;
            });
            // 사와로 선인장 (3.5~7m)
            Scatter(c, 38, 9f, 54f, 1.6f, (p, i) =>
            {
                Place(c, PropDir + "Cactus_Saguaro" + (1 + i % 3) + ".fbx", c.Static, p, c.R(0, 360), c.R(3.5f, 7f), M("M_Props"), Col.Capsule);
                return 1.3f;
            });
            Scatter(c, 26, 6f, 54f, 1.2f, (p, i) =>
            {
                Place(c, PropDir + "Cactus_Barrel.fbx", c.Static, p, c.R(0, 360), c.R(0.8f, 1.4f), M("M_Props"), Col.Box);
                return 1.2f;
            });
            Scatter(c, 22, 6f, 54f, 1.2f, (p, i) =>
            {
                Place(c, PropDir + "Cactus_Pear.fbx", c.Decor, p, c.R(0, 360), c.R(1.0f, 1.8f), M("M_Props"), Col.None);
                return 0.8f;
            }, 0f);
            // 고목
            Scatter(c, 12, 10f, 52f, 2f, (p, i) =>
            {
                Place(c, NatDir + "DeadTree_" + (1 + i % 5) + ".fbx", c.Static, p, c.R(0, 360), c.R(4f, 7f), null, Col.Capsule, false);
                return 1.5f;
            });
            Scatter(c, 14, 6f, 54f, 1f, (p, i) =>
            {
                Place(c, PropDir + "CattleSkull.fbx", c.Decor, p, c.R(0, 360), 0f, M("M_Props"), Col.None, true, 0.02f);
                return 0.8f;
            }, 0f);
            Scatter(c, 50, 6f, 55f, 0.8f, (p, i) =>
            {
                Place(c, NatDir + "Rock_" + (1 + i % 5) + ".fbx", c.Static, p, c.R(0, 360), c.R(0.5f, 1.8f), null, Col.Mesh);
                return 0.7f;
            });

            Crates(c, 60, "M_Crate");
            Barrels(c, 40, "M_Barrel");
            Lamps(c, "M_WoodPole", "M_FireGlow", new Color(1f, 0.6f, 0.25f), 3.2f, 0.16f);
        }

        // ================================================================== Stage 2: Abandoned forest

        static void DecorateForest(Ctx c)
        {
            Environment(c, "Sky_Forest", new Color(0.3f, 0.36f, 0.33f), 14f, 120f,
                new Color(0.32f, 0.38f, 0.36f), new Color(0.2f, 0.24f, 0.21f), new Color(0.08f, 0.09f, 0.07f),
                new Color(0.75f, 0.82f, 0.8f), 0.65f, new Vector3(28f, 140f, 0f));
            c.RockMat = M("M_Rock_Forest");
            BuildTerrain(c, "M_Ground_Forest", 14f, 1.2f, 7.7f);

            // 무너진 통나무집 + 주변 상자/울타리
            var cabins = new List<Vector3>();
            Scatter(c, 5, 18f, 44f, 6f, (p, i) =>
            {
                Place(c, PropDir + "RuinedCabin.fbx", c.Static, p, c.R(0, 360), 0f, M("M_Props"), Col.Mesh, true, 0.1f);
                cabins.Add(p);
                return 5.5f;
            });
            Scatter(c, 14, 12f, 52f, 3.5f, (p, i) =>
            {
                Place(c, PropDir + "BrokenFence.fbx", c.Static, p, c.R(0, 360), 0f, M("M_Props"), Col.Box, true, 0.15f);
                return 3.2f;
            });
            // 소나무 숲 (7~14m) - 바깥쪽일수록 빽빽하게
            Scatter(c, 46, 14f, 56f, 2.2f, (p, i) =>
            {
                Place(c, NatDir + "PineTree_" + (1 + i % 5) + ".fbx", c.Static, p, c.R(0, 360), c.R(7f, 14f), null, Col.Capsule, false);
                return 1.8f;
            });
            Scatter(c, 26, 40f, 57f, 2.2f, (p, i) =>
            {
                Place(c, NatDir + "PineTree_" + (1 + i % 5) + ".fbx", c.Static, p, c.R(0, 360), c.R(10f, 16f), null, Col.Capsule, false);
                return 1.8f;
            });
            Scatter(c, 22, 10f, 54f, 2f, (p, i) =>
            {
                Place(c, NatDir + "DeadTree_" + Pick(c, "6", "7", "8", "10", "1", "3") + ".fbx", c.Static, p, c.R(0, 360), c.R(5f, 9f), null, Col.Capsule, false);
                return 1.6f;
            });
            Scatter(c, 18, 6f, 54f, 1.2f, (p, i) =>
            {
                Place(c, PropDir + (i % 3 == 0 ? "Log.fbx" : "Stump.fbx"), c.Static, p, c.R(0, 360), 0f, M("M_Props"), Col.Box, true, 0.08f);
                return 1.6f;
            });
            Scatter(c, 36, 6f, 55f, 0.8f, (p, i) =>
            {
                Place(c, NatDir + "Rock_" + (1 + i % 5) + ".fbx", c.Static, p, c.R(0, 360), c.R(0.6f, 2.4f), null, Col.Mesh);
                return 0.8f;
            });
            // 덤불 / 풀: 충돌 없음, 수가 많아 드로우콜 ↑ (Frame Debugger / Static Batching 확인용)
            Scatter(c, 60, 5f, 56f, 0.9f, (p, i) =>
            {
                Place(c, NatDir + Pick(c, "Bush", "Bush_Small", "Bush") + ".fbx", c.Decor, p, c.R(0, 360), c.R(0.8f, 1.6f), null, Col.None, false, 0.1f);
                return 0.6f;
            }, 0f);
            Scatter(c, 160, 4f, 56f, 0.4f, (p, i) =>
            {
                Place(c, NatDir + (i % 2 == 0 ? "Grass_Large" : "Grass_Small") + ".fbx", c.Decor, p, c.R(0, 360), c.R(0.4f, 0.8f), null, Col.None, false, 0.05f);
                return 0f;
            }, 0f);

            // 통나무집 근처에 상자/드럼통을 몰아서
            foreach (var cab in cabins)
                for (int k = 0; k < 6; k++)
                {
                    var p = cab + new Vector3(c.R(-6f, 6f), 0f, c.R(-6f, 6f));
                    if (!c.Free(p, 0.9f)) continue;
                    float s = c.R(0.8f, 1.2f);
                    Prim(c, PrimitiveType.Cube, "CabinCrate", c.Static, p + Vector3.up * s * 0.5f, Vector3.one * s, "M_Crate", c.R(0, 90));
                    c.Occupy(p, s * 0.7f);
                }
            Crates(c, 26, "M_Crate");
            Barrels(c, 30, "M_Barrel");
            Lamps(c, "M_LampPole", "M_LampGlow", new Color(1f, 0.82f, 0.5f), 3.6f, 0.14f);
        }

        // ================================================================== Stage 3: Alien planet

        static void DecorateAlien(Ctx c)
        {
            Environment(c, "Sky_Alien", new Color(0.3f, 0.17f, 0.38f), 28f, 200f,
                new Color(0.45f, 0.3f, 0.6f), new Color(0.25f, 0.2f, 0.35f), new Color(0.06f, 0.12f, 0.12f),
                new Color(0.6f, 1f, 0.9f), 1.0f, new Vector3(38f, 60f, 0f));
            c.RockMat = M("M_Rock_Alien");
            BuildTerrain(c, "M_Ground_Alien", 16f, 1.5f, 13.3f);

            Scatter(c, 11, 16f, 50f, 3.2f, (p, i) =>
            {
                Place(c, PropDir + "AlienSpire.fbx", c.Static, p, c.R(0, 360), c.R(8f, 16f), M("M_Props"), Col.Capsule);
                return 2.6f;
            });
            Scatter(c, 30, 8f, 54f, 2f, (p, i) =>
            {
                Place(c, PropDir + (i % 2 == 0 ? "Crystal_Cyan.fbx" : "Crystal_Magenta.fbx"), c.Static, p, c.R(0, 360), c.R(1.8f, 6f), M("M_Props"), Col.Box);
                return 1.6f;
            });
            Scatter(c, 22, 10f, 54f, 2.4f, (p, i) =>
            {
                Place(c, PropDir + "AlienMushroom.fbx", c.Static, p, c.R(0, 360), c.R(3f, 7f), M("M_Props"), Col.Capsule);
                return 2f;
            });
            Scatter(c, 8, 22f, 48f, 5f, (p, i) =>
            {
                float h = c.R(6f, 12f);
                Place(c, NatDir + "Rock_" + (1 + i % 5) + ".fbx", c.Static, p, c.R(0, 360), h, M("M_Rock_AlienViolet"), Col.Mesh);
                return h * 0.45f;
            });
            Scatter(c, 50, 6f, 55f, 0.8f, (p, i) =>
            {
                Place(c, NatDir + "Rock_" + (1 + i % 5) + ".fbx", c.Static, p, c.R(0, 360), c.R(0.5f, 2.2f), c.Chance(0.5) ? M("M_Rock_AlienViolet") : null, Col.Mesh);
                return 0.7f;
            });

            Crates(c, 50, "M_MetalCrate");
            Barrels(c, 40, "M_Barrel");
            Lamps(c, "M_LampPole", "M_CrystalGlow", Color.cyan, 3.0f, 0.12f,
                  i => i % 2 == 0 ? new Color(0.3f, 1f, 0.9f) : new Color(0.9f, 0.35f, 1f));
        }
    }
}
