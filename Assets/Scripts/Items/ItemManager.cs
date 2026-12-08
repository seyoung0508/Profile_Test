using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace ProfileTest
{
    /// <summary>필드에 떨어진 아이템 하나 (풀링됨). 동작은 ItemManager 가 일괄 처리한다.</summary>
    public class Pickup : MonoBehaviour
    {
        public ItemDef Def;
        public Vector3 BasePosition;
        public float SpawnTime;
        public float Phase;
        public Renderer[] Renderers;
        public Light Glow;
    }

    /// <summary>
    /// 아이템 드랍/풀링/애니메이션/획득. 몬스터 처치 이벤트(EnemyManager.Killed)를 받아 드랍 테이블을 굴린다.
    /// 획득 판정은 물리 트리거 대신 거리 제곱 비교 (아이템 수가 적고, 트리거 콜백 비용/할당이 없음).
    /// </summary>
    public class ItemManager : MonoBehaviour
    {
        public static ItemManager I { get; private set; }

        static readonly ProfilerMarker UpdateMarker = new ProfilerMarker("PT.Items.Update");

        readonly Dictionary<ItemDef, Pool> pools = new Dictionary<ItemDef, Pool>();
        readonly List<Pickup> active = new List<Pickup>(32);
        Transform templateRoot;
        bool subscribed;

        public int ActiveCount => active.Count;

        void Awake()
        {
            I = this;
            templateRoot = new GameObject("Item Templates").transform;
            templateRoot.SetParent(transform, false);
            foreach (var def in ItemDefs.All)
                pools[def] = new Pool("Item_" + def.Id, BuildTemplate(def, templateRoot), transform, 4);
        }

        void Start() => TrySubscribe();

        void TrySubscribe()
        {
            if (subscribed || EnemyManager.I == null) return;
            EnemyManager.I.Killed += OnEnemyKilled;
            subscribed = true;
        }

        void OnDestroy()
        {
            if (subscribed && EnemyManager.I != null) EnemyManager.I.Killed -= OnEnemyKilled;
            if (I == this) I = null;
        }

        static GameObject BuildTemplate(ItemDef def, Transform parent)
        {
            var root = new GameObject("Item_" + def.Id);
            root.SetActive(false);
            root.transform.SetParent(parent, false);

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            var prefab = Resources.Load<GameObject>("Items/" + def.Model);
            GameObject model;
            if (prefab != null) model = Instantiate(prefab, visual, false);
            else
            {
                model = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                DestroyImmediate(model.GetComponent<Collider>());
                model.transform.SetParent(visual, false);
                model.transform.localPosition = Vector3.up * 0.5f;
                Debug.LogWarning("[ProfileTest] Item model not found: Resources/Items/" + def.Model);
            }
            model.transform.localScale = Vector3.one * def.Scale;
            var mat = Mats.Get(def.Material, Color.white);
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            var lightGo = new GameObject("Glow");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = Vector3.up * 0.6f;
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = def.LightColor;
            light.intensity = def.LightIntensity;
            light.range = def.LightRange;
            light.shadows = LightShadows.None;
            if (def.Sparkle.a > 0f) GlowFx.AddSparkles(root.transform, Vector3.up * 0.4f, def.Sparkle, 0.45f);

            var p = root.AddComponent<Pickup>();
            p.Def = def;
            p.Renderers = model.GetComponentsInChildren<Renderer>(true);
            p.Glow = light;
            return root;
        }

        // ------------------------------------------------------------------ drop

        void OnEnemyKilled(Enemy e)
        {
            if (e == null || e.Def == null || e.Def.NoDrops) return; // 보스가 소환한 미니 선인장은 드랍 없음
            var gm = GameManager.I;
            if (gm != null && gm.Benchmark) return; // 벤치마크 조건을 일정하게
            bool boss = e.Def.IsBoss;
            foreach (var def in ItemDefs.All)
            {
                if (boss ? !def.DropFromBoss : Random.value >= def.DropChance) continue;
                Spawn(def, e.transform.position);
                break; // 한 마리당 최대 1개
            }
        }

        public Pickup Spawn(ItemDef def, Vector3 position)
        {
            if (!pools.TryGetValue(def, out var pool)) return null;
            var go = pool.Spawn(position, Quaternion.identity);
            var p = go.GetComponent<Pickup>();
            p.BasePosition = position;
            p.SpawnTime = Time.time;
            p.Phase = Random.value * 6.28f;
            for (int i = 0; i < p.Renderers.Length; i++) p.Renderers[i].enabled = true;
            active.Add(p);
            return p;
        }

        void Despawn(int index)
        {
            var p = active[index];
            active[index] = active[active.Count - 1];
            active.RemoveAt(active.Count - 1);
            pools[p.Def].Despawn(p.gameObject);
        }

        public void DespawnAll()
        {
            for (int i = active.Count - 1; i >= 0; i--) Despawn(i);
        }

        // ------------------------------------------------------------------ update

        void Update()
        {
            if (active.Count == 0) return;
            using (UpdateMarker.Auto())
            {
                var player = PlayerController.I;
                Vector3 pp = player != null ? player.transform.position : new Vector3(9999f, 0f, 0f);
                bool canTake = player != null && !player.Health.Dead && GameManager.I != null && GameManager.I.InputEnabled;
                float now = Time.time;

                for (int i = active.Count - 1; i >= 0; i--)
                {
                    var p = active[i];
                    var def = p.Def;
                    float age = now - p.SpawnTime;
                    if (age >= def.Lifetime) { Despawn(i); continue; }

                    // 회전 + 위아래 흔들림
                    var t = p.transform;
                    float y = def.HoverHeight + Mathf.Sin(now * 2.5f + p.Phase) * def.BobAmplitude;
                    t.SetPositionAndRotation(p.BasePosition + Vector3.up * y, Quaternion.Euler(0f, (now * def.SpinSpeed + p.Phase * 57f) % 360f, 0f));

                    // 사라지기 5초 전부터 깜빡임
                    if (def.Lifetime - age < 5f)
                    {
                        bool on = Mathf.Repeat(now * 6f, 1f) > 0.35f;
                        if (p.Renderers.Length > 0 && p.Renderers[0].enabled != on)
                            for (int r = 0; r < p.Renderers.Length; r++) p.Renderers[r].enabled = on;
                    }

                    // 노란 빛이 반짝반짝 (밝기가 맥박처럼 오르내림)
                    if (p.Glow != null) p.Glow.intensity = def.LightIntensity * (0.6f + 0.55f * Mathf.Abs(Mathf.Sin(now * 4.5f + p.Phase)));

                    if (!canTake) continue;
                    bool takeable = def.CanPickup == null || def.CanPickup(player);

                    Vector3 d = p.BasePosition - pp;
                    d.y *= 0.5f;
                    if (d.sqrMagnitude > def.PickupRadius * def.PickupRadius) continue;
                    if (!takeable) continue;

                    string msg = def.Apply != null ? def.Apply(player) : null;
                    if (!string.IsNullOrEmpty(msg)) Hud.I?.ShowMessage(msg, 1.2f);
                    AudioManager.I?.Play(def.PickupSfx, pp, 0.9f, 1f, false);
                    Despawn(i);
                }
            }
        }
    }
}
