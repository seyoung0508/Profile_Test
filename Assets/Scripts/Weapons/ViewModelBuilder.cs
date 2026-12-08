using UnityEngine;

namespace ProfileTest
{
    /// <summary>
    /// 1인칭 무기 모델. 주무기 돌격소총은 FBX 모델(Resources/Weapons/Rifle), 보조무기/수류탄은 기본 도형으로 조립.
    /// 반환값: 총 루트, muzzle = 총구 위치.
    /// </summary>
    public static class ViewModelBuilder
    {
        static Material metal, wood, accent, grenadeMat;

        static void EnsureMaterials()
        {
            if (metal != null) return;
            metal = Mats.Get("M_GunMetal", new Color(0.18f, 0.19f, 0.21f));
            wood = Mats.Get("M_GunWood", new Color(0.45f, 0.27f, 0.12f));
            accent = Mats.Get("M_GunAccent", new Color(0.3f, 0.36f, 0.25f));
            grenadeMat = accent;
        }

        static Transform Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>()); // 레이캐스트에 걸리지 않게 즉시 제거
            go.layer = Layers.IgnoreRaycast;
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localEulerAngles = euler;
            t.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return t;
        }

        static Transform Barrel(Transform parent, Vector3 pos, float length, float radius, Material mat)
        {
            // Cylinder 는 Y축 기준 높이 2 -> 눕혀서 Z 방향 총열로
            return Part(parent, PrimitiveType.Cylinder, pos + new Vector3(0, 0, length * 0.5f), new Vector3(radius, length * 0.5f, radius), mat, new Vector3(90, 0, 0));
        }

        public static GameObject Build(GunShape shape, Transform parent, out Transform muzzle)
        {
            EnsureMaterials();
            if (shape == GunShape.Rifle)
            {
                var model = BuildRifleModel(parent, out muzzle);
                if (model != null) return model;
            }

            var root = new GameObject("Gun_" + shape).transform;
            root.SetParent(parent, false);
            var m = new GameObject("Muzzle").transform;
            m.SetParent(root, false);
            switch (shape)
            {
                case GunShape.Magnum:
                    Part(root, PrimitiveType.Cube, new Vector3(0, 0.02f, 0.03f), new Vector3(0.04f, 0.05f, 0.12f), metal);
                    Part(root, PrimitiveType.Cylinder, new Vector3(0, 0.015f, 0.02f), new Vector3(0.055f, 0.025f, 0.055f), metal, new Vector3(90, 0, 0));
                    Barrel(root, new Vector3(0, 0.03f, 0.08f), 0.16f, 0.025f, metal);
                    Part(root, PrimitiveType.Cube, new Vector3(0, -0.06f, -0.02f), new Vector3(0.035f, 0.11f, 0.05f), wood, new Vector3(-15, 0, 0));
                    m.localPosition = new Vector3(0, 0.03f, 0.25f);
                    break;
                default: // 모델이 없을 때 대체 소총
                    Part(root, PrimitiveType.Cube, new Vector3(0, 0.02f, 0.05f), new Vector3(0.05f, 0.08f, 0.42f), metal);
                    Barrel(root, new Vector3(0, 0.035f, 0.26f), 0.36f, 0.02f, metal);
                    Part(root, PrimitiveType.Cube, new Vector3(0, -0.09f, 0.12f), new Vector3(0.035f, 0.16f, 0.06f), metal, new Vector3(12, 0, 0));
                    Part(root, PrimitiveType.Cube, new Vector3(0, 0.0f, -0.24f), new Vector3(0.045f, 0.1f, 0.22f), accent);
                    m.localPosition = new Vector3(0, 0.035f, 0.62f);
                    break;
            }
            muzzle = m;
            return root.gameObject;
        }

        /// <summary>Resources/Weapons/Rifle.fbx (Tools~/blender/build_static.py 로 제작) + 자식 "Muzzle" 위치</summary>
        static GameObject BuildRifleModel(Transform parent, out Transform muzzle)
        {
            muzzle = null;
            var prefab = Resources.Load<GameObject>("Weapons/Rifle");
            if (prefab == null) return null;
            var go = Object.Instantiate(prefab, parent, false);
            go.name = "Gun_Rifle";
            go.transform.localPosition = new Vector3(0f, -0.005f, 0.03f);
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one * 0.9f;
            var mat = Mats.Get("M_Props", Color.white);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.gameObject.layer = Layers.IgnoreRaycast;
            }
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                if (t.name == "Muzzle") { muzzle = t; break; }
            if (muzzle == null)
            {
                muzzle = new GameObject("Muzzle").transform;
                muzzle.SetParent(go.transform, false);
                muzzle.localPosition = new Vector3(0f, 0.035f, 0.76f);
            }
            return go;
        }

        public static GameObject BuildGrenade(Transform parent)
        {
            EnsureMaterials();
            var root = new GameObject("Gun_Grenade").transform;
            root.SetParent(parent, false);
            Part(root, PrimitiveType.Sphere, new Vector3(0, 0, 0.05f), new Vector3(0.08f, 0.1f, 0.08f), grenadeMat);
            Part(root, PrimitiveType.Cube, new Vector3(0, 0.055f, 0.05f), new Vector3(0.03f, 0.025f, 0.03f), metal);
            Part(root, PrimitiveType.Cube, new Vector3(0.025f, 0.03f, 0.05f), new Vector3(0.01f, 0.06f, 0.02f), metal, new Vector3(0, 0, -20));
            return root.gameObject;
        }
    }
}
