using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ProfileTest
{
    /// <summary>
    /// 광자포 발동 컷신 (치명타 클로즈업 연출).
    /// 게임을 일시정지(Time.timeScale = 0)한 채, 화면 밖 "스튜디오"에 놓인 플레이어 흉상으로 카메라를 옮겨
    ///  1) 총구 → 얼굴로 총신을 따라 훑으며 총이 흰빛으로 달아오르고
    ///  2) 눈 클로즈업: 눈이 하얗게 빛나며 렌즈 플레어, 집중선 + "광자포" 타이틀
    ///  3) 화면이 하얗게 번쩍 → 게임 재개, 발사 (PhotonCannon 이 큰 화면 흔들림 적용)
    /// 모든 시간은 unscaledDeltaTime 으로 진행한다.
    /// </summary>
    public class PhotonCinematic : MonoBehaviour
    {
        const float ShotA = 0.75f, ShotB = 0.8f, FlashTime = 0.22f;
        static readonly Vector3 StudioPos = new Vector3(0f, -2000f, 0f);
        static readonly Color Background = new Color(0.015f, 0.025f, 0.06f);

        GameObject studio;
        Transform bust, eyeL, eyeR, muzzle, socket;
        Material gunGlow, eyeMat, glareMat;
        Renderer[] eyeRenderers;
        Transform[] glares;
        Light eyeLight, keyLight, rimLight;
        ComboAura.Fx aura;   // 콤보 버프 단계 오로라 (캐릭터 뒤로 피어오름)

        Canvas canvas;
        Image topBar, bottomBar, flash;
        RawImage speedLines;
        Text title, subtitle;

        bool built;

        // ------------------------------------------------------------------ build

        void Build()
        {
            built = true;
            studio = new GameObject("PhotonCinematic_Studio");
            studio.transform.position = StudioPos;

            var bustPrefab = Resources.Load<GameObject>("Cinematic/PlayerBust");
            var props = Mats.Get("M_Props", new Color(0.3f, 0.32f, 0.28f));
            if (bustPrefab != null) bust = Instantiate(bustPrefab, studio.transform, false).transform;
            else bust = BuildFallbackBust(props);
            bust.name = "PlayerBust";
            bust.localPosition = Vector3.zero;
            bust.localRotation = Quaternion.identity;
            foreach (var r in bust.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = props;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            eyeL = FindDeep(bust, "EyeL") ?? MakeMarker("EyeL", new Vector3(0.034f, 1.662f, 0.095f));
            eyeR = FindDeep(bust, "EyeR") ?? MakeMarker("EyeR", new Vector3(-0.034f, 1.662f, 0.095f));
            socket = FindDeep(bust, "GunSocket") ?? MakeMarker("GunSocket", new Vector3(0.03f, 1.52f, 0.32f));

            // 소총 (흰빛으로 달아오르는 전용 머티리얼)
            gunGlow = new Material(props) { name = "M_RifleGlow" };
            if (gunGlow.HasProperty("_EmissionMap")) gunGlow.SetTexture("_EmissionMap", null);
            Mats.SetEmission(gunGlow, Color.black);
            var riflePrefab = Resources.Load<GameObject>("Weapons/Rifle");
            if (riflePrefab != null)
            {
                var rifle = Instantiate(riflePrefab, bust, false).transform;
                rifle.position = socket.position;
                rifle.rotation = bust.rotation;
                foreach (var r in rifle.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = gunGlow;
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                muzzle = FindDeep(rifle, "Muzzle");
            }
            if (muzzle == null) muzzle = MakeMarker("Muzzle", socket.localPosition + new Vector3(0f, 0.03f, 0.76f));

            // 빛나는 눈 + 렌즈 플레어
            eyeMat = new Material(Mats.Lit) { name = "M_EyeGlow" };
            Mats.SetColor(eyeMat, Color.white);
            Mats.SetEmission(eyeMat, Color.white * 4f);
            eyeRenderers = new Renderer[2];
            for (int i = 0; i < 2; i++)
            {
                var e = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(e.GetComponent<Collider>());
                e.name = i == 0 ? "EyeGlowL" : "EyeGlowR";
                e.transform.SetParent(i == 0 ? eyeL : eyeR, false);
                e.transform.localScale = Vector3.one * 0.02f / Mathf.Max(0.0001f, e.transform.parent.lossyScale.x);
                eyeRenderers[i] = e.GetComponent<Renderer>();
                eyeRenderers[i].sharedMaterial = eyeMat;
                eyeRenderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var shader = Shader.Find("ProfileTest/BeamAdditive");
            glareMat = new Material(shader != null ? shader : Mats.Fx) { name = "M_EyeGlare", mainTexture = BeamTextures.Dot() };
            if (glareMat.HasProperty("_NoiseTex")) glareMat.SetTexture("_NoiseTex", Texture2D.whiteTexture);
            if (glareMat.HasProperty("_NoiseStrength")) glareMat.SetFloat("_NoiseStrength", 0f);
            glareMat.color = new Color(1.5f, 1.6f, 1.8f);
            glares = new Transform[4]; // 눈마다 원형 글레어 + 가로 줄기
            for (int i = 0; i < glares.Length; i++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(q.GetComponent<Collider>());
                q.name = "Glare" + i;
                q.transform.SetParent(i % 2 == 0 ? eyeL : eyeR, false);
                var r = q.GetComponent<Renderer>();
                r.sharedMaterial = glareMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                glares[i] = q.transform;
            }

            eyeLight = NewLight("EyeLight", LightType.Point, Color.white, 0f, 0.7f, EyesMid + bust.forward * 0.06f);
            keyLight = NewLight("KeyLight", LightType.Point, new Color(0.75f, 0.85f, 1f), 1.6f, 3f, EyesMid + bust.forward * 0.7f + bust.right * 0.35f + Vector3.up * 0.25f);
            rimLight = NewLight("RimLight", LightType.Spot, new Color(0.35f, 0.85f, 1f), 9f, 4f, EyesMid - bust.forward * 0.9f - bust.right * 0.5f + Vector3.up * 0.6f);
            rimLight.spotAngle = 50f;
            rimLight.transform.LookAt(EyesMid);

            BuildOverlay();
            studio.SetActive(false);
        }

        Transform BuildFallbackBust(Material mat)
        {
            var root = new GameObject("PlayerBust").transform;
            root.SetParent(studio.transform, false);
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(head.GetComponent<Collider>());
            head.transform.SetParent(root, false);
            head.transform.localPosition = new Vector3(0f, 1.65f, 0f);
            head.transform.localScale = new Vector3(0.2f, 0.24f, 0.22f);
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(root, false);
            body.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            body.transform.localScale = new Vector3(0.45f, 0.4f, 0.25f);
            return root;
        }

        Transform MakeMarker(string name, Vector3 local)
        {
            var t = new GameObject(name).transform;
            t.SetParent(bust, false);
            t.localPosition = local;
            return t;
        }

        static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        Light NewLight(string name, LightType type, Color color, float intensity, float range, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(studio.transform, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = type;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        Vector3 EyesMid => (eyeL.position + eyeR.position) * 0.5f;

        void BuildOverlay()
        {
            var go = new GameObject("PhotonCinematic_Canvas");
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var root = go.GetComponent<RectTransform>();

            var linesGo = new GameObject("SpeedLines", typeof(RectTransform));
            var lrt = linesGo.GetComponent<RectTransform>();
            lrt.SetParent(root, false);
            lrt.anchorMin = lrt.anchorMax = new Vector2(0.5f, 0.5f);
            lrt.sizeDelta = new Vector2(2400, 2400);
            speedLines = linesGo.AddComponent<RawImage>();
            speedLines.texture = SpeedLineTexture();
            speedLines.raycastTarget = false;

            topBar = Bar("LetterboxTop", root, new Vector2(0, 1));
            bottomBar = Bar("LetterboxBottom", root, new Vector2(0, 0));

            var font = GameFont.Get();
            title = NewText("Title", root, font, 120, new Vector2(1f, 0.5f), new Vector2(-120, -40));
            subtitle = NewText("Subtitle", root, font, 34, new Vector2(1f, 0.5f), new Vector2(-126, 50));
            title.text = "광 자 포";
            subtitle.text = "<color=#66ddff>EX SKILL</color>  PHOTON CANNON";

            var fgo = new GameObject("Flash", typeof(RectTransform));
            var frt = fgo.GetComponent<RectTransform>();
            frt.SetParent(root, false);
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.sizeDelta = Vector2.zero;
            flash = fgo.AddComponent<Image>();
            flash.color = new Color(1f, 1f, 1f, 0f);
            flash.raycastTarget = false;
            canvas.enabled = false;
        }

        static Image Bar(string name, RectTransform parent, Vector2 anchor)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0f, anchor.y);
            rt.anchorMax = new Vector2(1f, anchor.y);
            rt.pivot = new Vector2(0.5f, anchor.y);
            rt.sizeDelta = new Vector2(0f, 0f);
            var img = go.AddComponent<Image>();
            img.color = Color.black;
            img.raycastTarget = false;
            return img;
        }

        static Text NewText(string name, RectTransform parent, Font font, int size, Vector2 anchor, Vector2 pos)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(1200, 160);
            var t = go.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = TextAnchor.MiddleRight;
            t.color = Color.white;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = true;
            var o = go.AddComponent<Outline>();
            o.effectColor = new Color(0.1f, 0.6f, 1f, 0.8f);
            o.effectDistance = new Vector2(3, -3);
            return t;
        }

        /// <summary>집중선: 가운데가 비어 있는 방사형 선</summary>
        static Texture2D SpeedLineTexture()
        {
            const int s = 512;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { name = "T_SpeedLines", wrapMode = TextureWrapMode.Clamp };
            var rng = new System.Random(9);
            const int n = 90;
            var angles = new float[n];
            var widths = new float[n];
            var starts = new float[n];
            for (int i = 0; i < n; i++)
            {
                angles[i] = (float)rng.NextDouble() * Mathf.PI * 2f;
                widths[i] = 0.004f + (float)rng.NextDouble() * 0.012f;
                starts[i] = 0.35f + (float)rng.NextDouble() * 0.3f;
            }
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = (x + 0.5f) / s * 2f - 1f, dy = (y + 0.5f) / s * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float a = 0f;
                    for (int i = 0; i < n; i++)
                    {
                        if (r < starts[i]) continue;
                        float d = Mathf.Abs(Mathf.DeltaAngle(ang * Mathf.Rad2Deg, angles[i] * Mathf.Rad2Deg)) * Mathf.Deg2Rad;
                        float w = widths[i] * (r - starts[i] + 0.2f);
                        if (d < w) a = Mathf.Max(a, (1f - d / w) * Mathf.Clamp01((r - starts[i]) * 4f));
                    }
                    a *= Mathf.Clamp01((1.05f - r) * 6f) + Mathf.Clamp01(r - 1f);
                    px[y * s + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        // ------------------------------------------------------------------ play

        static float Ease(float k) => k * k * (3f - 2f * k);

        public IEnumerator Play(PlayerController player)
        {
            if (!built) Build();
            var cam = player.Cam;
            var camT = cam.transform;
            var parent = camT.parent;
            Vector3 lp = camT.localPosition;
            Quaternion lr = camT.localRotation;
            float fov = cam.fieldOfView, near = cam.nearClipPlane;
            var clear = cam.clearFlags;
            var bg = cam.backgroundColor;
            float prevScale = Time.timeScale;

            Time.timeScale = 0f;  // 게임 일시정지
            studio.SetActive(true);
            canvas.enabled = true;
            ShowAura(ComboSystem.I != null ? ComboSystem.I.Level : 0);
            Hud.I?.SetVisible(false);
            camT.SetParent(null, true);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Background;
            cam.nearClipPlane = 0.01f;
            AudioManager.I?.Play("SFX_PhotonCharge", player.transform.position, 1f, 0.85f, false);

            Vector3 fwd = bust.forward, right = bust.right, up = bust.up;
            float t = 0f;
            bool hitPlayed = false;
            float total = ShotA + ShotB + FlashTime;
            while (t < total)
            {
                t += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                float bars = Ease(Mathf.Clamp01(t / 0.2f));
                topBar.rectTransform.sizeDelta = new Vector2(0f, 150f * bars);
                bottomBar.rectTransform.sizeDelta = new Vector2(0f, 150f * bars);
                Vector3 eyes = EyesMid;

                if (t < ShotA)
                {
                    // 샷 1: 총구 옆에서 총신을 따라 얼굴 쪽으로 훑음, 총이 흰빛으로 달아오름
                    float k = Ease(t / ShotA);
                    Vector3 from = muzzle.position + right * 0.38f + up * 0.06f + fwd * 0.12f;
                    Vector3 to = socket.position + right * 0.32f + up * 0.1f - fwd * 0.02f;
                    camT.position = Vector3.Lerp(from, to, k);
                    Vector3 look = Vector3.Lerp(muzzle.position, eyes, Ease(Mathf.Clamp01(t / ShotA * 1.3f)));
                    camT.rotation = Quaternion.LookRotation(look - camT.position, up) * Quaternion.Euler(0f, 0f, Mathf.Lerp(-8f, -3f, k));
                    cam.fieldOfView = Mathf.Lerp(40f, 34f, k);
                    Mats.SetEmission(gunGlow, Color.white * (0.2f + 6f * k * k));
                    SetEyes(0.3f + 0.5f * k, 0.25f * k);
                    speedLines.color = new Color(0.7f, 0.9f, 1f, 0f);
                    title.color = subtitle.color = new Color(1f, 1f, 1f, 0f);
                }
                else if (t < ShotA + ShotB)
                {
                    // 샷 2: 눈 클로즈업 - 눈이 하얗게 빛남 + 집중선 + 타이틀
                    float k = (t - ShotA) / ShotB;
                    if (!hitPlayed)
                    {
                        hitPlayed = true;
                        AudioManager.I?.Play("SFX_CinematicHit", player.transform.position, 1f, 1f, false);
                    }
                    float e = Ease(k);
                    camT.position = eyes + fwd * Mathf.Lerp(0.46f, 0.27f, e) + right * Mathf.Lerp(0.05f, 0.015f, e) + up * 0.008f;
                    camT.rotation = Quaternion.LookRotation(eyes - camT.position, up) * Quaternion.Euler(0f, 0f, Mathf.Lerp(5f, -2f, e));
                    cam.fieldOfView = Mathf.Lerp(30f, 24f, e);
                    Mats.SetEmission(gunGlow, Color.white * 7f);
                    float flicker = 0.9f + 0.2f * Mathf.Sin(t * 60f);
                    SetEyes((1.2f + 2.8f * e) * flicker, 0.6f + 0.6f * e);
                    speedLines.color = new Color(0.75f, 0.92f, 1f, 0.55f * Mathf.Clamp01(k * 5f));
                    speedLines.rectTransform.localRotation = Quaternion.Euler(0f, 0f, t * 40f);
                    float slam = Mathf.Clamp01(k / 0.18f);
                    title.rectTransform.localScale = Vector3.one * Mathf.Lerp(2.2f, 1f, Ease(slam));
                    title.color = new Color(1f, 1f, 1f, slam);
                    subtitle.color = new Color(1f, 1f, 1f, Mathf.Clamp01((k - 0.15f) * 5f));
                    flash.color = new Color(1f, 1f, 1f, k < 0.08f ? 0.7f * (1f - k / 0.08f) : 0f); // 컷 전환 섬광
                }
                else
                {
                    // 섬광
                    float k = (t - ShotA - ShotB) / FlashTime;
                    flash.color = new Color(1f, 1f, 1f, Ease(Mathf.Clamp01(k)));
                    SetEyes(5f, 1.4f);
                }
                foreach (var g in glares) g.rotation = camT.rotation;
                yield return null;
            }

            // 복구
            camT.SetParent(parent, false);
            camT.localPosition = lp;
            camT.localRotation = lr;
            cam.fieldOfView = fov;
            cam.nearClipPlane = near;
            cam.clearFlags = clear;
            cam.backgroundColor = bg;
            ShowAura(0);
            studio.SetActive(false);
            canvas.enabled = false;
            flash.color = new Color(1f, 1f, 1f, 0f);
            topBar.rectTransform.sizeDelta = bottomBar.rectTransform.sizeDelta = Vector2.zero;
            Hud.I?.SetVisible(true);
            Hud.I?.SkillFlash(1f);
            Time.timeScale = prevScale > 0f ? prevScale : 1f;
        }

        /// <summary>콤보 버프 단계 오로라를 캐릭터 주위에 미리 피워 둔다 (게임은 일시정지 중이라 unscaled)</summary>
        void ShowAura(int level)
        {
            if (aura.flames == null)
            {
                aura = ComboAura.Build(bust, "CineAura", 0.45f, 160f, true);
                aura.flames.transform.localPosition = aura.sparks.transform.localPosition = new Vector3(0f, 0.8f, 0f);
            }
            ComboAura.Apply(aura, level, 2.5f);
            if (level <= 0)
            {
                aura.flames.Clear(true);
                aura.sparks.Clear(true);
                return;
            }
            aura.flames.Simulate(1.5f, true, true);   // 컷이 시작되자마자 이미 타오르고 있도록
            aura.sparks.Simulate(1.5f, true, true);
            aura.flames.Play(true);
            aura.sparks.Play(true);
        }

        /// <summary>눈 발광 세기 + 플레어 크기</summary>
        void SetEyes(float intensity, float glare)
        {
            Mats.SetEmission(eyeMat, Color.white * (2f + intensity * 6f));
            eyeLight.intensity = intensity * 1.5f;
            for (int i = 0; i < glares.Length; i++)
            {
                bool streak = i >= 2;
                glares[i].localScale = streak ? new Vector3(0.9f * glare, 0.012f, 1f) / Mathf.Max(0.0001f, glares[i].parent.lossyScale.x)
                                              : Vector3.one * (0.06f * glare) / Mathf.Max(0.0001f, glares[i].parent.lossyScale.x);
            }
        }
    }
}
