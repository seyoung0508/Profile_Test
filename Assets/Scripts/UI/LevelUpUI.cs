using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace ProfileTest
{
    /// <summary>
    /// 경험치 바(화면 맨 위) + 레벨업 강화 선택 창.
    /// 레벨이 오르면 게임이 멈추고 5개 강화(공격력 / 관통 / 생명력 흡수 / 치명타 확률 / 치명타 피해)가 모두 뜬다.
    /// 랜덤이 아니라 항상 5개 전부 → 원하는 것을 골라 자신만의 레벨업 트리를 만든다. (클릭 또는 1~5 키)
    /// EventSystem 없이 직접 마우스 위치로 판정 (입력 시스템 설정과 무관하게 동작).
    /// </summary>
    public class LevelUpUI : MonoBehaviour
    {
        public static LevelUpUI I { get; private set; }
        /// <summary>강화 선택 중 (게임 일시정지, 플레이어 입력 막힘)</summary>
        public static bool Choosing { get; private set; }

        const float CardW = 300f, CardH = 440f, CardGap = 28f;

        sealed class Card
        {
            public UpgradeDef Def;
            public RectTransform Rect;
            public CanvasGroup Group;
            public Image Border, Bg, Header, Flash;
            public RawImage Icon;
            public Text Key, Name, Value, Desc, LevelText, Max;
            public Image[] Pips;
            public float Hover, FlashA;
        }

        Font font;
        Canvas canvas;
        RectTransform root;

        // 경험치 바
        RectTransform barFill;
        Image barFlash;
        Text levelText;
        int shownLevel = -1, shownXp = -1;
        float barFlashA;

        // 선택 창
        GameObject panel;
        Image dim;
        Text title, sub, build;
        readonly Card[] cards = new Card[5];
        float openTime, prevTimeScale = 1f, closeAt = -1f;
        bool open;
        readonly StringBuilder sb = new StringBuilder(128);

        void Awake()
        {
            I = this;
            font = GameFont.Get();
            var go = new GameObject("LevelUp Canvas");
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;   // HUD(10) 위
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            root = go.GetComponent<RectTransform>();
            BuildBar();
            BuildPanel();
        }

        void OnDestroy()
        {
            if (I == this) I = null;
            if (open) { Choosing = false; Time.timeScale = prevTimeScale > 0f ? prevTimeScale : 1f; }
        }

        // ------------------------------------------------------------------ build

        RectTransform Rt(string name, RectTransform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        Image Img(string name, RectTransform parent, Color c, Vector2 pos, Vector2 size, Sprite sprite = null)
        {
            var rt = Rt(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
            if (sprite != null) { img.sprite = sprite; img.type = Image.Type.Sliced; }
            return img;
        }

        Text Txt(string name, RectTransform parent, int size, Vector2 pos, Vector2 box, TextAnchor align = TextAnchor.MiddleCenter, bool outline = true)
        {
            var rt = Rt(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, box);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = align;
            t.color = Color.white;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            if (outline) rt.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2f, -2f);
            return t;
        }

        void BuildBar()
        {
            var bg = Rt("XpBarBg", root, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -6f), new Vector2(0f, 12f));
            var bgImg = bg.gameObject.AddComponent<Image>();
            bgImg.color = new Color(0f, 0f, 0f, 0.6f);
            bgImg.raycastTarget = false;
            barFill = Rt("XpBarFill", bg, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            barFill.pivot = new Vector2(0f, 0.5f);
            var fill = barFill.gameObject.AddComponent<Image>();
            fill.color = new Color(0.3f, 0.75f, 1f, 0.95f);
            fill.raycastTarget = false;
            var fl = Rt("XpBarFlash", bg, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            barFlash = fl.gameObject.AddComponent<Image>();
            barFlash.color = new Color(1f, 1f, 1f, 0f);
            barFlash.raycastTarget = false;

            var lt = Rt("Level", root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -16f), new Vector2(500f, 40f));
            lt.pivot = new Vector2(0f, 1f);
            levelText = lt.gameObject.AddComponent<Text>();
            levelText.font = font;
            levelText.fontSize = 30;
            levelText.alignment = TextAnchor.UpperLeft;
            levelText.color = new Color(1f, 0.85f, 0.35f);
            levelText.supportRichText = true;
            levelText.raycastTarget = false;
            levelText.horizontalOverflow = HorizontalWrapMode.Overflow;
            lt.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2f, -2f);
        }

        void BuildPanel()
        {
            var p = Rt("LevelUpPanel", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            panel = p.gameObject;
            dim = p.gameObject.AddComponent<Image>();
            dim.color = new Color(0.02f, 0.01f, 0.05f, 0.72f);
            dim.raycastTarget = false;

            title = Txt("Title", p, 74, new Vector2(0f, 400f), new Vector2(1400f, 100f));
            title.color = new Color(1f, 0.86f, 0.3f);
            var o = title.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0.45f, 0.2f, 0f, 1f);
            o.effectDistance = new Vector2(3f, -3f);
            sub = Txt("Sub", p, 26, new Vector2(0f, 320f), new Vector2(1600f, 44f));
            sub.color = new Color(0.9f, 0.9f, 0.95f);
            build = Txt("Build", p, 22, new Vector2(0f, -320f), new Vector2(1700f, 40f));
            build.color = new Color(0.75f, 0.75f, 0.8f);

            float total = 5 * CardW + 4 * CardGap;
            for (int i = 0; i < 5; i++)
            {
                var def = Upgrades.All[i];
                var c = new Card { Def = def };
                float x = -total * 0.5f + CardW * 0.5f + i * (CardW + CardGap);
                c.Rect = Rt("Card_" + def.Id, p, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, 10f), new Vector2(CardW, CardH));
                c.Group = c.Rect.gameObject.AddComponent<CanvasGroup>();
                c.Group.blocksRaycasts = false;
                c.Group.interactable = false;

                c.Border = Img("Border", c.Rect, def.Color, Vector2.zero, new Vector2(CardW + 8f, CardH + 8f), UiTextures.Rounded());
                c.Bg = Img("Bg", c.Rect, new Color(0.07f, 0.065f, 0.09f, 0.97f), Vector2.zero, new Vector2(CardW, CardH), UiTextures.Rounded());
                c.Header = Img("Header", c.Rect, new Color(def.Color.r, def.Color.g, def.Color.b, 0.2f), new Vector2(0f, 140f), new Vector2(CardW - 20f, 140f), UiTextures.Rounded());

                var icon = Rt("Icon", c.Rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 140f), new Vector2(112f, 112f));
                c.Icon = icon.gameObject.AddComponent<RawImage>();
                c.Icon.texture = UiTextures.Icon(def.Id);
                c.Icon.color = def.Color;
                c.Icon.raycastTarget = false;

                c.Key = Txt("Key", c.Rect, 22, new Vector2(-112f, 192f), new Vector2(60f, 30f), TextAnchor.MiddleLeft, false);
                c.Key.text = "[" + (i + 1) + "]";
                c.Key.color = new Color(0.8f, 0.8f, 0.85f, 0.8f);

                c.Name = Txt("Name", c.Rect, 34, new Vector2(0f, 42f), new Vector2(CardW - 20f, 48f));
                c.Name.text = def.Name;

                c.Pips = new Image[def.MaxLevel];
                float pipW = 20f, pipGap = 4f, pipsTotal = def.MaxLevel * pipW + (def.MaxLevel - 1) * pipGap;
                for (int k = 0; k < def.MaxLevel; k++)
                    c.Pips[k] = Img("Pip" + k, c.Rect, Color.gray, new Vector2(-pipsTotal * 0.5f + pipW * 0.5f + k * (pipW + pipGap), 2f), new Vector2(pipW, 10f));

                c.Value = Txt("Value", c.Rect, 23, new Vector2(0f, -42f), new Vector2(CardW - 16f, 64f));
                c.Desc = Txt("Desc", c.Rect, 17, new Vector2(0f, -122f), new Vector2(CardW - 34f, 80f), TextAnchor.UpperCenter, false);
                c.Desc.color = new Color(0.72f, 0.72f, 0.78f);
                c.Desc.text = def.Desc;
                c.LevelText = Txt("Lv", c.Rect, 20, new Vector2(0f, -192f), new Vector2(CardW - 20f, 30f));

                c.Max = Txt("Max", c.Rect, 64, new Vector2(0f, 60f), new Vector2(CardW, 90f));
                c.Max.text = "MAX";
                c.Max.color = new Color(1f, 0.86f, 0.3f);
                c.Max.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);

                c.Flash = Img("Flash", c.Rect, new Color(1f, 1f, 1f, 0f), Vector2.zero, new Vector2(CardW + 8f, CardH + 8f), UiTextures.Rounded());
                cards[i] = c;
            }
            panel.SetActive(false);
        }

        // ------------------------------------------------------------------ open / close

        bool CanOpen()
        {
            var gm = GameManager.I;
            var player = PlayerController.I;
            return gm != null && player != null && gm.CurrentState == GameManager.State.Playing && !gm.Benchmark && !gm.Transitioning &&
                   !PhotonCannon.InCinematic && !StageIntro.Playing && !player.Health.Dead;
        }

        void Open()
        {
            open = true;
            Choosing = true;
            closeAt = -1f;
            prevTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            panel.SetActive(true);
            openTime = Time.unscaledTime;
            RefreshPanel();
            AudioManager.I?.Play("SFX_LevelUp", Vector3.zero, 0.8f, 1f, false);
        }

        void Close()
        {
            open = false;
            Choosing = false;
            panel.SetActive(false);
            Time.timeScale = prevTimeScale;
            var gm = GameManager.I;
            if (gm != null && gm.CurrentState == GameManager.State.Playing)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        void Choose(int index)
        {
            var lv = PlayerLevel.I;
            if (lv == null || closeAt > 0f) return;
            var c = cards[index];
            if (!lv.Pick(c.Def.Id)) return;
            c.FlashA = 1f;
            AudioManager.I?.Play("SFX_UpgradeSelect", Vector3.zero, 0.8f, 1f, false);
            if (lv.PendingPicks > 0)
            {
                // 한 번에 여러 레벨이 올랐으면 바로 다음 선택
                openTime = Time.unscaledTime - 0.12f;
                RefreshPanel();
            }
            else
            {
                RefreshPanel();
                closeAt = Time.unscaledTime + 0.28f;   // 선택한 카드가 번쩍이는 것을 보여주고 닫음
            }
        }

        // ------------------------------------------------------------------ refresh

        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        void RefreshPanel()
        {
            var lv = PlayerLevel.I;
            if (lv == null) return;
            title.text = "LEVEL UP!   <size=50>Lv " + lv.Level + "</size>";
            sub.text = "강화할 능력을 하나 고르세요   <color=#aaaaaa>(클릭 또는 1~5 키)</color>" +
                       (lv.PendingPicks > 1 ? "     <color=#ffd34d>남은 강화 " + lv.PendingPicks + "회</color>" : "");
            sb.Clear();
            sb.Append("나의 빌드   ");
            for (int i = 0; i < Upgrades.All.Length; i++)
            {
                var d = Upgrades.All[i];
                if (i > 0) sb.Append("   ·   ");
                sb.Append("<color=#").Append(Hex(d.Color)).Append('>').Append(d.Name).Append(' ').Append(lv.LevelOf(d.Id)).Append("</color>");
            }
            build.text = sb.ToString();

            for (int i = 0; i < cards.Length; i++)
            {
                var c = cards[i];
                int l = lv.LevelOf(c.Def.Id);
                bool max = l >= c.Def.MaxLevel;
                string hex = Hex(c.Def.Color);
                c.Value.text = max
                    ? "<color=#" + hex + ">" + c.Def.Value(l) + "</color>"
                    : "<color=#8a8a95>" + c.Def.Value(l) + "</color>\n→  <color=#" + hex + ">" + c.Def.Value(l + 1) + "</color>";
                c.LevelText.text = max ? "<color=#ffd34d>최대 단계</color>" : "Lv " + l + "  →  <color=#" + hex + ">Lv " + (l + 1) + "</color>";
                c.Max.enabled = max;
                c.Icon.enabled = !max;
                for (int k = 0; k < c.Pips.Length; k++)
                    c.Pips[k].color = k < l ? c.Def.Color : new Color(0.25f, 0.25f, 0.3f, 1f);
            }
        }

        // ------------------------------------------------------------------ update

        void Update()
        {
            var lv = PlayerLevel.I;
            UpdateBar(lv);
            if (lv == null) return;

            if (!open)
            {
                if (lv.PendingPicks > 0 && CanOpen()) Open();
                return;
            }

            float now = Time.unscaledTime;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (closeAt > 0f && now >= closeAt) { Close(); return; }

            // 입력: 숫자 키 또는 마우스
            Vector2 mouse = GameInput.MousePosition;
            int hovered = -1;
            for (int i = 0; i < cards.Length; i++)
                if (RectTransformUtility.RectangleContainsScreenPoint(cards[i].Rect, mouse, null)) { hovered = i; break; }
            if (closeAt < 0f)
            {
                for (int i = 0; i < cards.Length; i++)
                    if (GameInput.ChoiceDown(i + 1)) { Choose(i); break; }
                if (hovered >= 0 && GameInput.FireDown && now - openTime > 0.25f) Choose(hovered);   // 열리자마자 사격 클릭으로 잘못 고르지 않게
            }

            // 애니메이션 (게임이 멈춰 있으므로 unscaled)
            float t = now - openTime;
            title.rectTransform.localScale = Vector3.one * (1f + 0.35f * Mathf.Exp(-t * 9f));
            dim.color = new Color(0.02f, 0.01f, 0.05f, 0.72f * Mathf.Clamp01(t / 0.15f));
            for (int i = 0; i < cards.Length; i++)
            {
                var c = cards[i];
                bool max = lv.IsMax(c.Def.Id);
                float k = Mathf.Clamp01((t - i * 0.05f) / 0.25f);
                float e = 1f - (1f - k) * (1f - k);
                c.Hover = Mathf.MoveTowards(c.Hover, i == hovered && !max ? 1f : 0f, dt * 8f);
                c.FlashA = Mathf.MoveTowards(c.FlashA, 0f, dt * 3.5f);
                c.Group.alpha = e * (max ? 0.45f : 1f);
                c.Rect.anchoredPosition = new Vector2(c.Rect.anchoredPosition.x, 10f - 70f * (1f - e) + 14f * c.Hover);
                float pulse = c.FlashA > 0f ? 1f + 0.08f * c.FlashA : 1f;
                c.Rect.localScale = Vector3.one * ((1f + 0.06f * c.Hover) * pulse);
                var col = c.Def.Color;
                c.Border.color = Color.Lerp(new Color(col.r * 0.6f, col.g * 0.6f, col.b * 0.6f, 1f), Color.Lerp(col, Color.white, 0.35f), c.Hover);
                c.Flash.color = new Color(1f, 1f, 1f, c.FlashA * 0.75f);
                c.Icon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(now * 3f + i) * 6f * c.Hover);
                // 다음 단계 칸 깜빡임
                int l = lv.LevelOf(c.Def.Id);
                if (l < c.Pips.Length)
                {
                    float blink = 0.5f + 0.5f * Mathf.Sin(now * 8f);
                    c.Pips[l].color = Color.Lerp(new Color(0.25f, 0.25f, 0.3f, 1f), col, blink * 0.8f);
                }
            }
        }

        void UpdateBar(PlayerLevel lv)
        {
            if (lv == null) return;
            bool visible = !PhotonCannon.InCinematic;
            if (canvas.enabled != visible) canvas.enabled = visible;
            if (lv.Level != shownLevel)
            {
                if (shownLevel > 0) barFlashA = 1f;
                shownLevel = lv.Level;
                shownXp = -1;
            }
            if (lv.Xp != shownXp)
            {
                // 값이 바뀔 때만 문자열 생성
                shownXp = lv.Xp;
                barFill.anchorMax = new Vector2(lv.Xp01, 1f);
                levelText.text = "Lv " + lv.Level + "   <size=18><color=#9fd4ff>" + lv.Xp + " / " + lv.XpToNext + " XP</color></size>";
            }
            if (barFlashA > 0f)
            {
                barFlashA = Mathf.MoveTowards(barFlashA, 0f, Time.unscaledDeltaTime * 2f);
                barFlash.color = new Color(1f, 1f, 1f, barFlashA * 0.8f);
            }
        }
    }
}
