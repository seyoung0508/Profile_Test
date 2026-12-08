using UnityEngine;
using UnityEngine.UI;

namespace ProfileTest
{
    /// <summary>
    /// 메인 메뉴의 "게임 시작" / "종료" 버튼. 타이틀 화면에서만 보인다.
    /// 타원형 버튼(어두운 바탕 + 금색 테두리), 마우스를 올리면 밝아지고 살짝 커진다.
    /// EventSystem 없이 마우스 위치를 직접 타원 안인지 검사한다 (LevelUpUI 와 같은 방식). Enter 키로도 시작.
    /// </summary>
    public class TitleMenu : MonoBehaviour
    {
        static readonly Vector2 ButtonSize = new Vector2(380f, 84f);
        static readonly Color FillNormal = new Color(0.06f, 0.05f, 0.04f, 0.82f);
        static readonly Color FillHover = new Color(0.55f, 0.38f, 0.08f, 0.95f);
        static readonly Color TextNormal = new Color(1f, 0.93f, 0.8f);
        static readonly Color TextHover = Color.white;

        sealed class Button
        {
            public RectTransform Rect;
            public Image Fill;
            public Text Label;
            public bool Hover;
        }

        Canvas canvas;
        GameObject root;
        Button startButton, quitButton;
        static Sprite fillSprite, ringSprite;

        void Awake()
        {
            var go = new GameObject("TitleMenu Canvas");
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 12;   // HUD(10) 의 어두운 배경 위
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            root = go;

            startButton = MakeButton("Start", "게임 시작", new Vector2(0f, 230f));
            quitButton = MakeButton("Quit", "종료", new Vector2(0f, 125f));
            root.SetActive(false);
        }

        Button MakeButton(string name, string text, Vector2 pos)
        {
            var bgo = new GameObject("Button_" + name, typeof(RectTransform));
            var rt = bgo.GetComponent<RectTransform>();
            rt.SetParent(root.transform, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = ButtonSize;

            var fill = bgo.AddComponent<Image>();
            fill.sprite = FillSprite();
            fill.color = FillNormal;
            fill.raycastTarget = false;

            var ringGo = new GameObject("Ring", typeof(RectTransform));
            var rrt = ringGo.GetComponent<RectTransform>();
            rrt.SetParent(rt, false);
            rrt.anchorMin = Vector2.zero; rrt.anchorMax = Vector2.one;
            rrt.offsetMin = Vector2.zero; rrt.offsetMax = Vector2.zero;
            var ring = ringGo.AddComponent<Image>();
            ring.sprite = RingSprite();
            ring.color = new Color(1f, 0.8f, 0.35f);
            ring.raycastTarget = false;

            var tgo = new GameObject("Label", typeof(RectTransform));
            var trt = tgo.GetComponent<RectTransform>();
            trt.SetParent(rt, false);
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
            var label = tgo.AddComponent<Text>();
            label.font = GameFont.Get();
            label.fontSize = 38;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.color = TextNormal;
            label.text = text;
            label.raycastTarget = false;
            var outline = tgo.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
            outline.effectDistance = new Vector2(2f, -2f);

            return new Button { Rect = rt, Fill = fill, Label = label };
        }

        void Update()
        {
            var gm = GameManager.I;
            bool show = gm != null && gm.CurrentState == GameManager.State.Title;
            if (root.activeSelf != show) root.SetActive(show);
            if (!show) return;

            Vector2 mouse = GameInput.MousePosition;
            UpdateHover(startButton, mouse);
            UpdateHover(quitButton, mouse);

            if (GameInput.EnterDown) { gm.StartGame(); return; }
            if (!GameInput.FireDown) return;
            if (startButton.Hover) gm.StartGame();
            else if (quitButton.Hover) QuitGame();
        }

        void UpdateHover(Button b, Vector2 mouse)
        {
            bool hover = InsideEllipse(b.Rect, mouse);
            if (hover == b.Hover) return;
            b.Hover = hover;
            b.Fill.color = hover ? FillHover : FillNormal;
            b.Label.color = hover ? TextHover : TextNormal;
            b.Rect.localScale = hover ? new Vector3(1.06f, 1.06f, 1f) : Vector3.one;
            if (hover) AudioManager.I?.Play("SFX_Gem", Vector3.zero, 0.25f, 1.3f, false);
        }

        static bool InsideEllipse(RectTransform rt, Vector2 screen)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screen, null, out var local)) return false;
            Vector2 half = rt.rect.size * 0.5f;
            if (half.x <= 0f || half.y <= 0f) return false;
            float x = local.x / half.x, y = local.y / half.y;
            return x * x + y * y <= 1f;
        }

        static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ------------------------------------------------------------------ 타원 텍스처 (흰색, Image 색으로 착색)

        static Sprite FillSprite() => fillSprite != null ? fillSprite : (fillSprite = MakeEllipse("UI_MenuButtonFill", -1f));
        static Sprite RingSprite() => ringSprite != null ? ringSprite : (ringSprite = MakeEllipse("UI_MenuButtonRing", 5f));

        /// <summary>ring &lt; 0 이면 채운 타원, 아니면 두께 ring(px) 의 테두리만</summary>
        static Sprite MakeEllipse(string name, float ring)
        {
            const int w = 384, h = 96;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            float rx = w * 0.5f - 1f, ry = h * 0.5f - 1f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = x + 0.5f - w * 0.5f, dy = y + 0.5f - h * 0.5f;
                    // 타원까지의 근사 거리 (px): (정규화 반지름 - 1) * 그 방향의 반지름
                    float nx = dx / rx, ny = dy / ry;
                    float n = Mathf.Sqrt(nx * nx + ny * ny);
                    float g = n > 0.0001f ? Mathf.Sqrt(dx * dx + dy * dy) / n : ry;
                    float dist = (n - 1f) * g;            // 음수 = 안쪽
                    float a;
                    if (ring < 0f) a = Mathf.Clamp01(0.5f - dist);
                    else a = Mathf.Clamp01(0.5f - dist) * Mathf.Clamp01(dist + ring + 0.5f);
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            s.name = name;
            return s;
        }
    }
}
