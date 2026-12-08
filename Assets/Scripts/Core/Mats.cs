using System.Collections.Generic;
using UnityEngine;

namespace ProfileTest
{
    /// <summary>
    /// 머티리얼 로더. ProfileTest > Setup 이 Assets/Resources/Materials 에 만든 머티리얼을 쓰고,
    /// 없으면 런타임에 만들어서 대체한다.
    /// </summary>
    public static class Mats
    {
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public static Shader Lit
        {
            get
            {
                var s = Shader.Find("Universal Render Pipeline/Lit");
                return s != null ? s : Shader.Find("Standard");
            }
        }

        public static Shader Fx
        {
            get
            {
                var s = Shader.Find("Sprites/Default");
                return s != null ? s : Shader.Find("Universal Render Pipeline/Unlit");
            }
        }

        public static Material Get(string name, Color fallback, bool fx = false)
        {
            if (cache.TryGetValue(name, out var m) && m != null) return m;
            m = Resources.Load<Material>("Materials/" + name);
            if (m == null)
            {
                m = new Material(fx ? Fx : Lit) { name = name + " (runtime)" };
                SetColor(m, fallback);
            }
            cache[name] = m;
            return m;
        }

        public static void SetColor(Material m, Color c)
        {
            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, c);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, c);
        }

        public static Color GetColor(Material m)
        {
            if (m.HasProperty(BaseColorId)) return m.GetColor(BaseColorId);
            if (m.HasProperty(ColorId)) return m.GetColor(ColorId);
            return Color.white;
        }

        public static void SetEmission(Material m, Color c)
        {
            if (!m.HasProperty(EmissionColorId)) return;
            m.EnableKeyword("_EMISSION");
            m.SetColor(EmissionColorId, c);
        }
    }
}
