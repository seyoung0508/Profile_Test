using UnityEngine;

namespace ProfileTest
{
    /// <summary>
    /// 1인칭 무기 모델을 기본 도형(Cube/Cylinder)으로 조립한다. 외부 에셋 없이 무기마다 실루엣이 다르게 보이도록.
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
            var root = new GameObject("Gun_" + shape).transform;
            root.SetParent(parent, false);
            var m = new GameObject("Muzzle").transform;
            m.SetParent(root, false);

            switch (shape)
            {
                case GunShape.Pistol:
                    Part(root, PrimitiveType.Cube, new Vector3(0, 0.02f, 0.06f), new Vector3(0.035f, 0.04f, 0.2f), metal);
                    Part(root, PrimitiveType.Cube, new Vector3(0, -0.05f, 0f), new Vector3(0.03f, 0.1f, 0.045f), metal, new Vector3(-12, 0, 0));
                    m.localPosition = new Vector3(0, 0.025f, 0.17f);
                    break;
                case GunShape.Magnum:
                    Part(root, PrimitiveType.Cube, new Vector3(0, 0.02f, 0.03f), new Vector3(0.04f, 0.05f, 0.12f), metal);
                    Part(root, PrimitiveType.Cylinder, new Vector3(0, 0.015f, 0.02f), new Vector3(0.055f, 0.025f, 0.055f), metal, new Vector3(90, 0, 0));
                    Barrel(root, new Vector3(0, 0.03f, 0.08f), 0.16f, 0.025f, metal);
                    Part(root, PrimitiveType.Cube, new Vector3(0, -0.06f, -0.02f), new Vector3(0.035f, 0.11f, 0.05f), wood, new Vector3(-15, 0, 0));
                    m.localPosition = new Vector3(0, 0.03f, 0.25f);
                    break;
                case GunShape.Smg:
                    Part(root, PrimitiveType.Cube, new Vector3(0, 0.02f, 0.06f), new Vector3(0.05f, 0.07f, 0.3f), metal);
                    Barrel(root, new Vector3(0, 0.03f, 0.2f), 0.1f, 0.02f, metal);
                    Part(root, PrimitiveType.Cube, new Vector3(0, -0.08f, 0.1f), new Vector3(0.03f, 0.14f, 0.04f), metal);   // 탄창
                    Part(root, PrimitiveType.Cube, new Vector3(0, -0.06f, -0.03f), new Vector3(0.035f, 0.09f, 0.04f), metal, new Vector3(-12, 0, 0));
                    Part(root, PrimitiveType.Cube, new Vector3(0, 0.02f, -0.14f), new Vector3(0.02f, 0.04f, 0.12f), accent); // 개머리
                    m.localPosition = new Vector3(0, 0.03f, 0.31f);
                    break;
                case GunShape.Shotgun:
                    Barrel(root, new Vector3(0, 0.035f, 0.05f), 0.55f, 0.03f, metal);
                    Part(root, PrimitiveType.Cube, new Vector3(0, 0.0f, 0.22f), new Vector3(0.05f, 0.045f, 0.18f), wood);     // 펌프
                    Part(root, PrimitiveType.Cube, new Vector3(0, 0.02f, -0.02f), new Vector3(0.055f, 0.07f, 0.16f), metal);
                    Part(root, PrimitiveType.Cube, new Vector3(0, -0.02f, -0.22f), new Vector3(0.045f, 0.08f, 0.26f), wood, new Vector3(8, 0, 0));
                    m.localPosition = new Vector3(0, 0.035f, 0.61f);
                    break;
                case GunShape.Rifle:
                    Part(root, PrimitiveType.Cube, new Vector3(0, 0.02f, 0.04f), new Vector3(0.05f, 0.07f, 0.32f), metal);
                    Part(root, PrimitiveType.Cube, new Vector3(0, 0.01f, 0.27f), new Vector3(0.055f, 0.06f, 0.16f), wood);   // 핸드가드
                    Barrel(root, new Vector3(0, 0.035f, 0.33f), 0.24f, 0.018f, metal);
                    Part(root, PrimitiveType.Cube, new Vector3(0, -0.1f, 0.13f), new Vector3(0.035f, 0.16f, 0.06f), metal, new Vector3(18, 0, 0)); // 바나나 탄창
                    Part(root, PrimitiveType.Cube, new Vector3(0, -0.06f, -0.06f), new Vector3(0.035f, 0.09f, 0.045f), wood, new Vector3(-12, 0, 0));
                    Part(root, PrimitiveType.Cube, new Vector3(0, -0.01f, -0.25f), new Vector3(0.045f, 0.08f, 0.26f), wood, new Vector3(6, 0, 0));
                    m.localPosition = new Vector3(0, 0.035f, 0.58f);
                    break;
                case GunShape.Lmg:
                    Part(root, PrimitiveType.Cube, new Vector3(0, 0.03f, 0.05f), new Vector3(0.07f, 0.09f, 0.4f), metal);
                    Barrel(root, new Vector3(0, 0.04f, 0.25f), 0.42f, 0.028f, metal);
                    Part(root, PrimitiveType.Cube, new Vector3(-0.07f, -0.02f, 0.05f), new Vector3(0.09f, 0.1f, 0.12f), accent); // 탄통
                    Part(root, PrimitiveType.Cube, new Vector3(0, 0.1f, 0.05f), new Vector3(0.03f, 0.03f, 0.18f), metal);    // 손잡이
                    Part(root, PrimitiveType.Cube, new Vector3(0, -0.01f, -0.28f), new Vector3(0.05f, 0.09f, 0.26f), accent);
                    m.localPosition = new Vector3(0, 0.04f, 0.68f);
                    break;
                case GunShape.Sniper:
                    Part(root, PrimitiveType.Cube, new Vector3(0, 0.01f, 0.02f), new Vector3(0.05f, 0.07f, 0.36f), accent);
                    Barrel(root, new Vector3(0, 0.03f, 0.2f), 0.6f, 0.02f, metal);
                    Barrel(root, new Vector3(0, 0.1f, -0.06f), 0.26f, 0.035f, metal); // 스코프
                    Part(root, PrimitiveType.Cube, new Vector3(0, -0.02f, -0.3f), new Vector3(0.05f, 0.1f, 0.28f), accent, new Vector3(5, 0, 0));
                    m.localPosition = new Vector3(0, 0.03f, 0.81f);
                    break;
                case GunShape.Minigun:
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI / 3f;
                        Barrel(root, new Vector3(Mathf.Cos(a) * 0.035f, 0.03f + Mathf.Sin(a) * 0.035f, 0.1f), 0.5f, 0.016f, metal);
                    }
                    Part(root, PrimitiveType.Cylinder, new Vector3(0, 0.03f, 0.02f), new Vector3(0.12f, 0.08f, 0.12f), accent, new Vector3(90, 0, 0));
                    Part(root, PrimitiveType.Cube, new Vector3(0, 0.0f, -0.18f), new Vector3(0.1f, 0.12f, 0.25f), metal);
                    m.localPosition = new Vector3(0, 0.03f, 0.62f);
                    break;
            }
            muzzle = m;
            return root.gameObject;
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
