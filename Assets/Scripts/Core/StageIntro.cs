using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ProfileTest
{
    /// <summary>
    /// 스테이지 시작 연출 (1, 2, 3스테이지 모두 같음).
    /// 하늘 높이에서 맵 전체(포탈 포함)를 내려다보며 천천히 돌다가, 나선을 그리며 내려와
    /// 플레이어 뒤쪽에서 눈높이로 들어가 1인칭 시점이 된다.
    /// 연출 중에는 스테이지 시간/스폰이 멈추고 조작이 막힌다. 클릭/Enter/Space 로 건너뛸 수 있다.
    /// </summary>
    public class StageIntro : MonoBehaviour
    {
        public static bool Playing { get; private set; }

        const float Duration = 6f;          // 전체 길이
        const float HoldPart = 0.3f;        // 앞부분: 높은 곳에서 맵을 둘러보는 비율
        const float StartHeight = 230f;
        const float StartRadius = 170f;
        const float OrbitDegrees = 110f;

        Canvas canvas;
        Image black, barTop, barBottom;
        Text title, sub;
        bool skip;

        void Awake() => BuildOverlay();

        void OnDestroy()
        {
            Playing = false;
        }

        public IEnumerator Play(PlayerController player, StageDef stage, Vector3 mapCenter, bool fromBlack)
        {
            Playing = true;
            skip = false;
            var cam = player.Cam;
            var camT = cam.transform;
            var parent = camT.parent;
            Vector3 lp = camT.localPosition;
            Quaternion lr = camT.localRotation;
            float far = cam.farClipPlane;
            bool fog = RenderSettings.fog;
            float fogStart = RenderSettings.fogStartDistance, fogEnd = RenderSettings.fogEndDistance;

            Hud.I?.SetVisible(false);
            player.Weapons.SetSuppressed(true);   // 연출 중에는 총을 숨김 (끝나면 다시 꺼내 듦)
            canvas.enabled = true;
            title.text = "스테이지 " + stage.Number;
            sub.text = stage.Name + "\n<size=24>" + stage.Subtitle + "</size>";
            camT.SetParent(null, true);
            cam.farClipPlane = 1500f;

            // 끝 지점 = 플레이어 눈. 카메라는 플레이어 뒤쪽에서 들어오도록 궤도 각도를 맞춘다.
            Vector3 eye = parent.position;
            Vector3 fwd = player.transform.forward; fwd.y = 0f; fwd.Normalize();
            float endAngle = Mathf.Atan2(-fwd.z, -fwd.x) * Mathf.Rad2Deg;
            float startAngle = endAngle - OrbitDegrees;
            Quaternion endRot = Quaternion.LookRotation(fwd, Vector3.up);

            float t = 0f;
            while (t < Duration)
            {
                if (t > 0.4f && (GameInput.FireDown || GameInput.EnterDown || GameInput.JumpDown)) skip = true;
                t += skip ? Time.deltaTime * 6f : Time.deltaTime;
                float u = Mathf.Clamp01(t / Duration);
                float e = Smoother(Mathf.Clamp01((u - HoldPart) / (1f - HoldPart)));   // 내려오기 진행도

                float ang = (startAngle + OrbitDegrees * Smoother(u)) * Mathf.Deg2Rad;
                float r = Mathf.Lerp(StartRadius, 0f, e);
                float h = Mathf.Lerp(StartHeight, eye.y, Mathf.Pow(e, 0.8f));
                Vector3 c = Vector3.Lerp(mapCenter, eye, e);
                Vector3 pos = new Vector3(c.x + Mathf.Cos(ang) * r, h, c.z + Mathf.Sin(ang) * r);
                Vector3 target = Vector3.Lerp(mapCenter, eye + fwd * 40f, Smoother(e));
                Vector3 look = target - pos;
                Quaternion rot = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look, Vector3.up) : endRot;
                // 마지막 15%: 플레이어 시점 방향으로 정확히 맞춤
                rot = Quaternion.Slerp(rot, endRot, Mathf.Clamp01((e - 0.85f) / 0.15f));
                camT.SetPositionAndRotation(pos, rot);

                // 위에서는 안개를 걷어 맵 전체가 보이게, 내려올수록 원래 안개로
                RenderSettings.fogStartDistance = Mathf.Lerp(600f, fogStart, e);
                RenderSettings.fogEndDistance = Mathf.Lerp(1400f, fogEnd, e);

                // 화면 연출: 검은 화면에서 밝아짐, 위아래 영화 띠, 스테이지 이름
                if (fromBlack) black.color = new Color(0f, 0f, 0f, 1f - Mathf.Clamp01(t / 0.9f));
                float bars = Mathf.Clamp01(t / 0.6f) * (1f - Mathf.Clamp01((u - 0.85f) / 0.15f));
                barTop.rectTransform.anchoredPosition = new Vector2(0f, (1f - bars) * 110f);
                barBottom.rectTransform.anchoredPosition = new Vector2(0f, -(1f - bars) * 110f);
                float text = Mathf.Clamp01((t - 0.5f) / 0.6f) * (1f - Mathf.Clamp01((u - 0.6f) / 0.15f));
                title.color = new Color(1f, 0.92f, 0.75f, text);
                sub.color = new Color(1f, 1f, 1f, text * 0.9f);
                yield return null;
            }

            camT.SetParent(parent, false);
            camT.localPosition = lp;
            camT.localRotation = lr;
            cam.farClipPlane = far;
            RenderSettings.fog = fog;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
            black.color = Color.clear;
            canvas.enabled = false;
            Hud.I?.SetVisible(true);
            player.Weapons.SetSuppressed(false);
            Playing = false;
        }

        static float Smoother(float x) => x * x * x * (x * (x * 6f - 15f) + 10f);

        void BuildOverlay()
        {
            var go = new GameObject("StageIntro Canvas");
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var root = (RectTransform)go.transform;

            barTop = Bar(root, "BarTop", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            barBottom = Bar(root, "BarBottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f));
            title = Label(root, "Title", 96, new Vector2(0f, 60f), 160f);
            sub = Label(root, "Sub", 40, new Vector2(0f, -60f), 140f);
            black = Bar(root, "Black", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
            black.rectTransform.sizeDelta = Vector2.zero;
            black.color = Color.clear;
            canvas.enabled = false;
        }

        static Image Bar(RectTransform parent, string name, Vector2 min, Vector2 max, Vector2 pivot)
        {
            var go = new GameObject(name);
            var rt = go.AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = min; rt.anchorMax = max; rt.pivot = pivot;
            rt.sizeDelta = new Vector2(0f, 110f);
            rt.anchoredPosition = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.color = Color.black;
            img.raycastTarget = false;
            return img;
        }

        static Text Label(RectTransform parent, string name, int size, Vector2 pos, float height)
        {
            var go = new GameObject(name);
            var rt = go.AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(1600f, height);
            rt.anchoredPosition = pos;
            var t = go.AddComponent<Text>();
            t.font = GameFont.Get();
            t.fontSize = size;
            t.alignment = TextAnchor.MiddleCenter;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var o = go.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.8f);
            o.effectDistance = new Vector2(2f, -2f);
            return t;
        }
    }
}
