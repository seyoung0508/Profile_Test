using UnityEngine;

namespace ProfileTest
{
    /// <summary>
    /// 이펙트(탄도선, 총구 화염, 피격 파티클, 폭발, 탄피, 수류탄) 생성 담당.
    /// 모든 템플릿은 코드로 한 번 만들고 Pool 로 재사용한다(최적화 전에는 매번 Instantiate/Destroy).
    /// </summary>
    public class FxManager : MonoBehaviour
    {
        public static FxManager I { get; private set; }

        Pool tracerPool, flashPool, sparkPool, bloodPool, explosionPool, casingPool, grenadePool;
        Material fxMat, casingMat, grenadeMat;
        Transform templatesRoot;
        int activeCasings;

        public const int MaxCasingsOptimized = 40;

        void Awake()
        {
            I = this;
            fxMat = Mats.Get("M_FX", Color.white, true);
            casingMat = Mats.Get("M_Brass", new Color(0.85f, 0.65f, 0.2f));
            grenadeMat = Mats.Get("M_GunAccent", new Color(0.25f, 0.35f, 0.2f));

            templatesRoot = new GameObject("FX Templates").transform;
            templatesRoot.SetParent(transform, false);
            templatesRoot.gameObject.SetActive(false); // 템플릿 자체는 비활성 부모 아래 보관

            tracerPool = new Pool("FX_Tracer", BuildTracer(), transform, 32);
            flashPool = new Pool("FX_MuzzleFlash", BuildMuzzleFlash(), transform, 8);
            sparkPool = new Pool("FX_Spark", BuildBurst("FX_Spark", new Color(1f, 0.85f, 0.4f), 10, 0.25f, 5f, 0.05f, 1f), transform, 24);
            bloodPool = new Pool("FX_Blood", BuildBurst("FX_Blood", new Color(0.45f, 0.9f, 0.3f), 14, 0.4f, 3.5f, 0.08f, 1.5f), transform, 24);
            explosionPool = new Pool("FX_Explosion", BuildExplosion(), transform, 4);
            casingPool = new Pool("FX_Casing", BuildCasing(), transform, MaxCasingsOptimized);
            grenadePool = new Pool("Grenade", BuildGrenade(), transform, 4);
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        // ---------------------------------------------------------------- templates

        GameObject NewTemplate(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(templatesRoot, false);
            go.AddComponent<PooledObject>();
            return go;
        }

        GameObject BuildTracer()
        {
            var go = NewTemplate("FX_Tracer");
            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.useWorldSpace = true;
            lr.widthMultiplier = 0.025f;
            lr.sharedMaterial = fxMat;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            go.AddComponent<TimedFx>().Setup(0.06f);
            return go;
        }

        GameObject BuildMuzzleFlash()
        {
            var go = NewTemplate("FX_MuzzleFlash");
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 7f;
            light.intensity = 4f;
            light.color = new Color(1f, 0.75f, 0.35f);
            light.shadows = LightShadows.None;

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            DestroyImmediate(quad.GetComponent<Collider>());
            quad.name = "Flash";
            quad.transform.SetParent(go.transform, false);
            quad.transform.localScale = Vector3.one * 0.22f;
            var r = quad.GetComponent<MeshRenderer>();
            r.sharedMaterial = fxMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<TimedFx>().Setup(0.05f);
            Layers.SetLayerRecursive(go, Layers.IgnoreRaycast);
            return go;
        }

        GameObject BuildBurst(string name, Color color, int count, float life, float speed, float size, float gravity)
        {
            var go = NewTemplate(name);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.5f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.5f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
            main.startColor = color;
            main.gravityModifier = gravity;
            main.maxParticles = count * 2;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 35f;
            shape.radius = 0.02f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = fxMat;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<TimedFx>().Setup(life + 0.1f);
            return go;
        }

        GameObject BuildExplosion()
        {
            var go = BuildBurst("FX_Explosion", new Color(1f, 0.55f, 0.15f), 60, 0.9f, 12f, 0.6f, -0.2f);
            var ps = go.GetComponent<ParticleSystem>();
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.5f;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 14f;
            light.intensity = 8f;
            light.color = new Color(1f, 0.6f, 0.25f);
            go.GetComponent<TimedFx>().Setup(1.2f);
            return go;
        }

        GameObject BuildCasing()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "FX_Casing";
            go.transform.SetParent(templatesRoot, false);
            go.transform.localScale = new Vector3(0.012f, 0.022f, 0.012f);
            go.AddComponent<PooledObject>();
            DestroyImmediate(go.GetComponent<Collider>());
            var box = go.AddComponent<BoxCollider>();         // 최적화 후: 단순 BoxCollider
            var mesh = go.AddComponent<MeshCollider>();       // 최적화 전: Convex MeshCollider
            mesh.convex = true;
            mesh.enabled = false;
            box.enabled = true;
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.01f;
            go.GetComponent<MeshRenderer>().sharedMaterial = casingMat;
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        GameObject BuildGrenade()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Grenade";
            go.transform.SetParent(templatesRoot, false);
            go.transform.localScale = Vector3.one * 0.14f;
            go.GetComponent<MeshRenderer>().sharedMaterial = grenadeMat;
            go.AddComponent<PooledObject>();
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.4f;
            go.AddComponent<Grenade>();
            go.layer = Layers.Projectile;
            return go;
        }

        // ---------------------------------------------------------------- API

        public void Tracer(Vector3 from, Vector3 to, Color color)
        {
            var go = tracerPool.Spawn(from, Quaternion.identity);
            var lr = go.GetComponent<LineRenderer>();
            lr.SetPosition(0, from);
            lr.SetPosition(1, to);
            lr.startColor = color;
            lr.endColor = new Color(color.r, color.g, color.b, 0.2f);
            go.GetComponent<TimedFx>().Restart();
        }

        public void MuzzleFlash(Vector3 position, Quaternion rotation)
        {
            var go = flashPool.Spawn(position, rotation);
            go.transform.Rotate(0f, 0f, Random.Range(0f, 90f));
            go.GetComponent<TimedFx>().Restart();
        }

        public void Impact(Vector3 point, Vector3 normal, bool flesh)
        {
            var pool = flesh ? bloodPool : sparkPool;
            var go = pool.Spawn(point, Quaternion.LookRotation(normal));
            go.GetComponent<TimedFx>().Restart();
        }

        public void Explosion(Vector3 point)
        {
            var go = explosionPool.Spawn(point, Quaternion.identity);
            go.GetComponent<TimedFx>().Restart();
        }

        public void Casing(Vector3 position, Vector3 right, Vector3 up)
        {
            bool optimized = Opt.PhysicsSetup;
            if (optimized && activeCasings >= MaxCasingsOptimized) return;

            var go = casingPool.Spawn(position, Random.rotation);
            var rb = go.GetComponent<Rigidbody>();
            var box = go.GetComponent<BoxCollider>();
            var mesh = go.GetComponent<MeshCollider>();
            if (optimized)
            {
                go.layer = Layers.Debris;
                box.enabled = true; mesh.enabled = false;
                rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
                rb.interpolation = RigidbodyInterpolation.None;
            }
            else
            {
                // 최적화 전: 모든 레이어와 충돌 + Continuous + Convex Mesh + 오래 남음
                go.layer = Layers.Default;
                box.enabled = false; mesh.enabled = true;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
            }
            var v = right * Random.Range(1.5f, 2.5f) + up * Random.Range(1.5f, 2.5f);
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = v;
#else
            rb.velocity = v;
#endif
            rb.angularVelocity = Random.insideUnitSphere * 20f;
            activeCasings++;
            go.GetComponent<PooledObject>().DespawnAfter(optimized ? 2.5f : 12f);
            CasingCounter.Attach(go, this);
        }

        internal void OnCasingGone() => activeCasings = Mathf.Max(0, activeCasings - 1);

        public Grenade ThrowGrenade(Vector3 position, Vector3 velocity)
        {
            var go = grenadePool.Spawn(position, Random.rotation);
            var g = go.GetComponent<Grenade>();
            g.Launch(velocity, Opt.PhysicsSetup);
            return g;
        }
    }

    /// <summary>탄피 개수 카운트용 (OnDisable 시 감소)</summary>
    public sealed class CasingCounter : MonoBehaviour
    {
        FxManager owner;
        public static void Attach(GameObject go, FxManager owner)
        {
            var c = go.GetComponent<CasingCounter>();
            if (c == null) c = go.AddComponent<CasingCounter>();
            c.owner = owner;
        }
        void OnDisable() { if (owner != null) owner.OnCasingGone(); owner = null; }
    }

    /// <summary>짧게 사는 이펙트: 라인/라이트를 페이드 아웃하고 수명 끝나면 반환</summary>
    public sealed class TimedFx : MonoBehaviour
    {
        [SerializeField] float life = 0.1f;
        float t;
        LineRenderer line;
        Light fxLight;
        ParticleSystem ps;
        float lightIntensity;

        public void Setup(float lifeSeconds) => life = lifeSeconds;

        void Awake()
        {
            line = GetComponent<LineRenderer>();
            fxLight = GetComponent<Light>();
            ps = GetComponent<ParticleSystem>();
            if (fxLight != null) lightIntensity = fxLight.intensity;
        }

        public void Restart()
        {
            t = 0f;
            if (fxLight != null) fxLight.intensity = lightIntensity;
            if (ps != null)
            {
                ps.Clear(true);
                ps.Play(true);
            }
        }

        void Update()
        {
            t += Time.deltaTime;
            float k = 1f - Mathf.Clamp01(t / life);
            if (line != null) line.widthMultiplier = 0.025f * k;
            if (fxLight != null) fxLight.intensity = lightIntensity * k;
            if (t >= life)
            {
                var po = GetComponent<PooledObject>();
                if (po != null) po.Despawn(); else Destroy(gameObject);
            }
        }
    }
}
