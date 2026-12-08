using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace ProfileTest
{
    /// <summary>
    /// 런타임에 uGUI 로 만드는 HUD.
    ///  - 화면 중앙 크로스헤어 + 히트마커
    ///  - 좌측 하단: 무기 이름 / 탄약 (탄창 / 예비)
    ///  - 그 오른쪽: 체력 "89 / 100"
    ///  - 우측 하단: 무기 슬롯 1 / 2 / 3
    ///  - 상단 중앙: 스테이지 / "남은시간 04:59" / 보스 체력바 / 보스 패턴 경고문,  좌측 상단: 킬 수
    ///  - 상태이상: 출혈(심장 맥동 테두리) / 젖음(물방울) / 독(보라 테두리) / 스턴(섬광) + 남은 시간
    ///  - 우측 중앙: 콤보 + 버프 단계,  우측 상단: 성능 통계 + 최적화 토글 상태
    /// 최적화 후: 값이 바뀔 때만 Text 갱신 (최적화 전: Unoptimized/Hud.Legacy.cs 에서 매 프레임 문자열 생성)
    /// </summary>
    public partial class Hud : MonoBehaviour
    {
        public static Hud I { get; private set; }

        Font font;
        RectTransform root;
        Text weaponNameText, ammoText, hpLabelText, healthText, waveText, killsText, slotsText, msgText, perfText, optText, overlayText;
        Text timerText, bossNameText, comboText, buffText, warnText, statusText;
        Canvas canvas;
        RawImage heartVignette, poisonVignette, wetOverlay;
        Image stunFlash, warnBg;
        float warnUntil, warnStart, wetSplash, stunAlpha;
        int cStatus = -1;
        Image vignette, overlayBg, skillTint, skillFlash, exBg, exFill, bossBg, bossFill, fade;
        float comboPunch;
        Text exLabel;
        float skillTintTarget, flashAlpha;
        int cCharge = -1;
        bool cExActive, cExReady;
        RectTransform[] crossBars = new RectTransform[4];
        Image[] hitBars = new Image[4];
        float hitUntil, msgUntil, msgFadeStart, vignetteAlpha;
        Color hitColor = Color.white;
        readonly StringBuilder sb = new StringBuilder(256);
        string lastPerf;
        bool showStats = true;

        // 변경 감지용 캐시
        int cMag = int.MinValue, cRes = int.MinValue, cHp = -1, cHpMax = -1, cStage = -1, cRemain = -1, cKills = -1, cBest = -1,
            cGren = -1, cSlot = -1, cSeconds = -1, cBossHp = -1, cCombo = -1;
        bool cReload, cBench, cBossShown;
        GameManager.State cState = (GameManager.State)(-1);

        static readonly Color Yellow = new Color(1f, 0.85f, 0.3f);

        void Awake()
        {
            I = this;
            font = GameFont.Get();   // 한글 지원 (나눔고딕 서브셋)
            Build();
            Opt.Changed += RefreshOptText;
            RefreshOptText();
        }

        void OnDestroy()
        {
            Opt.Changed -= RefreshOptText;
            if (I == this) I = null;
        }

        // ------------------------------------------------------------------ build

        void Build()
        {
            var canvasGo = new GameObject("HUD Canvas");
            canvasGo.transform.SetParent(transform, false);
            canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            root = canvasGo.GetComponent<RectTransform>();

            vignette = MakeImage("DamageVignette", root, new Color(0.8f, 0f, 0f, 0f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            skillTint = MakeImage("SkillTint", root, new Color(0.3f, 0.8f, 1f, 0f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            skillFlash = MakeImage("SkillFlash", root, new Color(0.85f, 0.97f, 1f, 0f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // 상태이상 화면 효과
            var vig = StatusTextures.Vignette();
            heartVignette = MakeRaw("BleedHeartbeat", vig, new Color(0.75f, 0f, 0.02f, 0f));
            poisonVignette = MakeRaw("PoisonVignette", vig, new Color(0.55f, 0.1f, 0.85f, 0f));
            wetOverlay = MakeRaw("WetDroplets", StatusTextures.Droplets(), new Color(0.75f, 0.88f, 1f, 0f));
            stunFlash = MakeImage("StunFlash", root, new Color(1f, 1f, 1f, 0f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // 크로스헤어
            var cross = new GameObject("Crosshair", typeof(RectTransform)).GetComponent<RectTransform>();
            cross.SetParent(root, false);
            cross.anchorMin = cross.anchorMax = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < 4; i++)
            {
                bool vertical = i < 2;
                var img = MakeImage("Bar" + i, cross, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                    vertical ? new Vector2(3, 12) : new Vector2(12, 3));
                img.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1, -1);
                crossBars[i] = img.rectTransform;
            }
            MakeImage("Dot", cross, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3, 3));

            var hit = new GameObject("HitMarker", typeof(RectTransform)).GetComponent<RectTransform>();
            hit.SetParent(root, false);
            hit.anchorMin = hit.anchorMax = new Vector2(0.5f, 0.5f);
            hit.localRotation = Quaternion.Euler(0, 0, 45f);
            for (int i = 0; i < 4; i++)
            {
                Vector2 dir = i == 0 ? Vector2.up : i == 1 ? Vector2.down : i == 2 ? Vector2.left : Vector2.right;
                var img = MakeImage("Hit" + i, hit, new Color(1, 1, 1, 0), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), dir * 14f,
                    i < 2 ? new Vector2(3, 10) : new Vector2(10, 3));
                hitBars[i] = img;
            }

            // 좌측 하단: 무기 / 탄약 / 체력
            weaponNameText = MakeText("WeaponName", root, 26, TextAnchor.LowerLeft, Vector2.zero, new Vector2(40, 112), new Vector2(420, 40));
            ammoText = MakeText("Ammo", root, 56, TextAnchor.LowerLeft, Vector2.zero, new Vector2(40, 36), new Vector2(360, 80));
            hpLabelText = MakeText("HpLabel", root, 26, TextAnchor.LowerLeft, Vector2.zero, new Vector2(420, 112), new Vector2(200, 40));
            hpLabelText.text = "HEALTH";
            healthText = MakeText("Health", root, 56, TextAnchor.LowerLeft, Vector2.zero, new Vector2(420, 36), new Vector2(360, 80));

            // 우측 하단: 슬롯
            slotsText = MakeText("Slots", root, 24, TextAnchor.LowerRight, new Vector2(1, 0), new Vector2(-40, 40), new Vector2(720, 40));

            // 하단 중앙: EX 스킬 게이지 (광자포)
            exLabel = MakeText("ExLabel", root, 22, TextAnchor.LowerCenter, new Vector2(0.5f, 0), new Vector2(0, 58), new Vector2(600, 34));
            exBg = MakeImage("ExBarBg", root, new Color(0f, 0f, 0f, 0.55f), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(380, 12));
            exBg.rectTransform.pivot = new Vector2(0.5f, 0f);
            exFill = MakeImage("ExBarFill", exBg.rectTransform, new Color(0.35f, 0.85f, 1f, 1f), Vector2.zero, new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            exFill.rectTransform.pivot = new Vector2(0f, 0.5f);

            // 상단: 스테이지 / 타이머 / 보스 체력바
            waveText = MakeText("Stage", root, 30, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(900, 44));
            timerText = MakeText("Timer", root, 52, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0, -58), new Vector2(600, 64));
            bossNameText = MakeText("BossName", root, 26, TextAnchor.LowerCenter, new Vector2(0.5f, 1), new Vector2(0, -92), new Vector2(900, 34));
            bossNameText.color = new Color(1f, 0.55f, 0.45f);
            bossBg = MakeImage("BossBarBg", root, new Color(0f, 0f, 0f, 0.6f), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -132), new Vector2(760, 20));
            bossFill = MakeImage("BossBarFill", bossBg.rectTransform, new Color(0.9f, 0.15f, 0.12f, 1f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            bossFill.rectTransform.pivot = new Vector2(0f, 0.5f);
            bossNameText.enabled = bossBg.enabled = bossFill.enabled = false;

            // 우측 중앙: 콤보
            comboText = MakeText("Combo", root, 30, TextAnchor.MiddleRight, new Vector2(1, 0.5f), new Vector2(-40, 120), new Vector2(500, 120));
            buffText = MakeText("Buff", root, 22, TextAnchor.UpperRight, new Vector2(1, 0.5f), new Vector2(-40, 50), new Vector2(560, 90));

            // 보스 패턴 경고문 (상단 중앙, 붉은 띠)
            warnBg = MakeImage("WarningBg", root, new Color(0.4f, 0f, 0f, 0f), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -215), new Vector2(1500, 84));
            warnText = MakeText("Warning", warnBg.rectTransform, 40, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500, 84));
            warnBg.enabled = warnText.enabled = false;

            // 상태이상 목록 (무기 이름 위)
            statusText = MakeText("Status", root, 24, TextAnchor.LowerLeft, Vector2.zero, new Vector2(40, 158), new Vector2(900, 40));

            killsText = MakeText("Kills", root, 24, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(30, -60), new Vector2(600, 80));   // 위에는 레벨/경험치 (LevelUpUI)
            perfText = MakeText("Perf", root, 18, TextAnchor.UpperRight, new Vector2(1, 1), new Vector2(-20, -20), new Vector2(520, 200));
            optText = MakeText("Opt", root, 17, TextAnchor.UpperRight, new Vector2(1, 1), new Vector2(-20, -200), new Vector2(520, 260));

            msgText = MakeText("Message", root, 40, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 170), new Vector2(1400, 60));
            msgText.color = Yellow;

            fade = MakeImage("Fade", root, new Color(0, 0, 0, 0f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            fade.enabled = false;
            overlayBg = MakeImage("OverlayBg", root, new Color(0, 0, 0, 0.65f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            overlayText = MakeText("Overlay", root, 30, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500, 800));
        }

        Text MakeText(string name, RectTransform parent, int size, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 sizeDelta)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;
            var t = go.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = align;
            t.color = Color.white;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            go.AddComponent<Shadow>().effectDistance = new Vector2(2, -2);
            return t;
        }

        RawImage MakeRaw(string name, Texture tex, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(root, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.sizeDelta = Vector2.zero;
            var img = go.AddComponent<RawImage>();
            img.texture = tex;
            img.color = color;
            img.raycastTarget = false;
            img.enabled = false;
            return img;
        }

        Image MakeImage(string name, RectTransform parent, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        // ------------------------------------------------------------------ API

        public void ShowMessage(string text, float seconds)
        {
            msgText.text = text;
            msgUntil = Time.time + seconds;
            msgFadeStart = msgUntil - 0.5f;
            var c = msgText.color; c.a = 1f; msgText.color = c;
        }

        public static readonly Color CritPurple = new Color(0.72f, 0.3f, 1f);

        public void HitMarker(bool kill, bool headshot, bool crit = false)
        {
            hitUntil = Time.time + (kill ? 0.35f : 0.18f);
            hitColor = kill ? new Color(1f, 0.25f, 0.2f) : crit ? CritPurple : headshot ? Yellow : Color.white;
            AudioManager.I?.Play("SFX_HitMarker", Vector3.zero, kill ? 0.6f : 0.35f, kill ? 0.8f : 1.2f, false);
        }

        public void DamageFlash() => vignetteAlpha = 0.45f;

        /// <summary>보스 패턴 경고 (붉은 띠 + 경고음)</summary>
        public void ShowWarning(string text, float seconds)
        {
            warnText.text = text;
            warnStart = Time.time;
            warnUntil = Time.time + seconds;
            warnBg.enabled = warnText.enabled = true;
            AudioManager.I?.Play("SFX_Warning", Vector3.zero, 0.7f, 1f, false);
        }

        /// <summary>해일에 맞았을 때: 화면이 물에 젖음</summary>
        public void WaterSplash() => wetSplash = 1f;

        /// <summary>울부짖기 스턴 순간 섬광</summary>
        public void StunFlash() => stunAlpha = 0.6f;

        /// <summary>광자포 컷신 동안 HUD 숨김</summary>
        public void SetVisible(bool visible)
        {
            if (canvas != null) canvas.enabled = visible;
        }

        /// <summary>스테이지 전환 페이드 (0 = 투명, 1 = 검정)</summary>
        public void SetFade(float alpha)
        {
            fade.enabled = alpha > 0.001f;
            fade.color = new Color(0f, 0f, 0f, Mathf.Clamp01(alpha));
        }

        /// <summary>광자포 사용 중 화면 청색 틴트 (매 프레임 목표값 설정)</summary>
        public void SkillTint(float alpha) => skillTintTarget = alpha;

        /// <summary>광자포 발사 순간 섬광</summary>
        public void SkillFlash(float alpha) => flashAlpha = alpha;

        public void ToggleStats()
        {
            showStats = !showStats;
            perfText.enabled = showStats;
            optText.enabled = showStats;
        }

        // ------------------------------------------------------------------ update

        void LateUpdate()
        {
#if PT_UNOPTIMIZED
            if (!Opt.CachedUI) LegacyRefresh();
            else
#endif
            RefreshChanged();

            UpdateCrosshair();
            UpdateEffects();
            UpdateStatusEffects();
            UpdateExGauge();

            if (showStats && PerfStats.I != null && !ReferenceEquals(lastPerf, PerfStats.I.Text))
            {
                lastPerf = PerfStats.I.Text;
                perfText.text = lastPerf;
            }
        }

        void RefreshChanged()
        {
            var gm = GameManager.I;
            var ws = WeaponSystem.I;
            var player = PlayerController.I;
            if (gm == null || ws == null || player == null) return;

            if (gm.CurrentState != cState) { cState = gm.CurrentState; RefreshOverlay(gm); }

            var photon = PhotonCannon.I;
            bool exActive = photon != null && photon.Active;
            if (exActive != cExActive)
            {
                cExActive = exActive;
                cMag = int.MinValue; // 스킬 종료 시 탄약 표시 갱신
                if (exActive)
                {
                    weaponNameText.text = "<color=#66ddff>PHOTON CANNON</color>";
                    ammoText.text = "<color=#66ddff>EX</color>";
                }
            }
            if (exActive) goto AfterAmmo;

            int slot = ws.CurrentSlot;
            bool grenadeSlot = slot == WeaponSystem.SlotGrenade;
            int mag = grenadeSlot ? ws.Grenades : ws.CurrentGun.Mag;
            int res = grenadeSlot ? -2 : ws.CurrentGun.Reserve;
            bool reload = ws.Reloading;
            if (slot != cSlot || mag != cMag || res != cRes || reload != cReload)
            {
                cMag = mag; cRes = res; cReload = reload;
                sb.Clear();
                if (grenadeSlot)
                {
                    weaponNameText.text = "GRENADE";
                    sb.Append(mag).Append("<size=30> LEFT</size>");
                }
                else
                {
                    weaponNameText.text = reload ? ws.CurrentGun.Def.Name + "  <color=#ffcc44>RELOADING...</color>" : ws.CurrentGun.Def.Name;
                    sb.Append(mag).Append("<size=32> / ");
                    if (res < 0 || ws.InfiniteAmmo) sb.Append("무한"); else sb.Append(res);
                    sb.Append("</size>");
                }
                ammoText.text = sb.ToString();
                ammoText.color = !grenadeSlot && mag == 0 ? new Color(1f, 0.35f, 0.3f) : Color.white;
            }

            AfterAmmo:
            var h = player.Health;
            if (h.Current != cHp || h.Max != cHpMax)
            {
                cHp = h.Current; cHpMax = h.Max;
                sb.Clear();
                sb.Append(cHp).Append("<size=32> / ").Append(cHpMax).Append("</size>");
                healthText.text = sb.ToString();
                healthText.color = cHp <= 30 ? new Color(1f, 0.35f, 0.3f) : cHp <= 60 ? Yellow : new Color(0.6f, 1f, 0.6f);
            }

            // ---- 스테이지 / 남은 시간 / 보스
            int remain = gm.AliveCount;
            if (gm.StageIndex != cStage || remain != cRemain || gm.Benchmark != cBench)
            {
                cStage = gm.StageIndex; cRemain = remain; cBench = gm.Benchmark;
                sb.Clear();
                if (gm.Benchmark) sb.Append("BENCHMARK");
                else sb.Append("STAGE ").Append(gm.Stage.Number).Append("  <color=#ffcc44>").Append(gm.Stage.Name).Append("</color>");
                sb.Append("    <size=24>ALIVE ").Append(remain).Append("</size>");
                waveText.text = sb.ToString();
            }

            int seconds = gm.BossActive || gm.StageCleared ? -2 : Mathf.CeilToInt(gm.TimeToBoss);
            if (seconds != cSeconds)
            {
                cSeconds = seconds;
                sb.Clear();
                if (seconds >= 0)
                {
                    sb.Append("<size=30>남은시간</size>  ");
                    AppendClock(seconds);
                    timerText.color = seconds <= 30 ? new Color(1f, 0.4f, 0.3f) : Color.white;
                }
                timerText.text = sb.ToString();
            }

            bool bossShown = gm.BossActive;
            int bossHp = bossShown ? gm.Boss.Hp : -1;
            if (bossShown != cBossShown || bossHp != cBossHp)
            {
                if (bossShown != cBossShown)
                {
                    cBossShown = bossShown;
                    bossNameText.enabled = bossBg.enabled = bossFill.enabled = bossShown;
                    if (bossShown) bossNameText.text = gm.Boss.Def.Title;
                }
                cBossHp = bossHp;
                if (bossShown)
                {
                    bossFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01((float)bossHp / Mathf.Max(1, gm.Boss.MaxHp)), 1f);
                    bossFill.rectTransform.sizeDelta = Vector2.zero;
                }
            }

            // ---- 킬 / 콤보
            var combo = ComboSystem.I;
            int comboNow = combo != null ? combo.Combo : 0;
            int best = combo != null ? combo.BestCombo : 0;
            if (ws.TotalKills != cKills || best != cBest)
            {
                cKills = ws.TotalKills; cBest = best;
                sb.Clear();
                sb.Append("KILLS ").Append(cKills).Append('\n').Append("<size=20>BEST COMBO ").Append(best).Append("</size>");
                killsText.text = sb.ToString();
            }
            if (comboNow != cCombo)
            {
                if (comboNow > cCombo) comboPunch = 1f;
                cCombo = comboNow;
                RefreshCombo(combo);
            }

            int slotNow = ws.CurrentSlot;
            if (slotNow != cSlot || ws.Grenades != cGren)
            {
                cSlot = slotNow; cGren = ws.Grenades;
                sb.Clear();
                AppendSlot(1, ws.Primary.Def.Name, slotNow == 0);
                sb.Append("     ");
                AppendSlot(2, ws.Secondary.Def.Name, slotNow == 1);
                sb.Append("     ");
                AppendSlot(3, "GRENADE x" + cGren, slotNow == 2);
                slotsText.text = sb.ToString();
            }
        }

        /// <summary>mm:ss (04:59)</summary>
        void AppendClock(int seconds)
        {
            int m = seconds / 60, sec = seconds % 60;
            if (m < 10) sb.Append('0');
            sb.Append(m).Append(':');
            if (sec < 10) sb.Append('0');
            sb.Append(sec);
        }

        void RefreshCombo(ComboSystem combo)
        {
            int c = combo != null ? combo.Combo : 0;
            sb.Clear();
            if (c > 0)
            {
                string color = combo.Level >= 3 ? "#ff6644" : combo.Level >= 1 ? "#ffcc44" : "#ffffff";
                sb.Append("<size=64><color=").Append(color).Append('>').Append(c).Append("</color></size> COMBO");
            }
            comboText.text = sb.ToString();

            sb.Clear();
            if (combo != null && combo.Level > 0)
            {
                int lv = combo.Level;
                sb.Append("<color=#ffcc44>BUFF Lv.").Append(lv).Append("</color>   ATK +").Append(Mathf.RoundToInt((combo.DamageMultiplier - 1f) * 100f))
                  .Append("%   RATE +").Append(Mathf.RoundToInt((combo.FireRateMultiplier - 1f) * 100f))
                  .Append("%   MOVE +").Append(Mathf.RoundToInt((combo.MoveMultiplier - 1f) * 100f)).Append('%');
                if (combo.IsMaxLevel) sb.Append("\n<size=18><color=#aaaaaa>MAX Lv   (taking damage resets)</color></size>");
                else sb.Append("\n<size=18><color=#aaaaaa>next Lv in ").Append(combo.ToNextLevel).Append("   (taking damage resets)</color></size>");
            }
            else if (c > 0)
            {
                sb.Append("<size=18><color=#aaaaaa>BUFF at ").Append(ComboSystem.ComboPerLevel).Append(" combo  (").Append(combo.ToNextLevel).Append(" left)</color></size>");
            }
            buffText.text = sb.ToString();
        }

        void AppendSlot(int key, string name, bool selected)
        {
            if (selected) sb.Append("<color=#ffcc44>[").Append(key).Append("] ").Append(name).Append("</color>");
            else sb.Append("<color=#aaaaaa>[").Append(key).Append("] ").Append(name).Append("</color>");
        }

        void RefreshOverlay(GameManager gm)
        {
            bool show = gm.CurrentState != GameManager.State.Playing;
            overlayBg.enabled = show;
            overlayText.enabled = show;
            if (!show) return;
            switch (gm.CurrentState)
            {
                case GameManager.State.Title:
                    overlayText.text =
                        "<size=72><color=#ffcc44>DEAD WAVE</color></size>\n<size=26>Unity Optimization Lab</size>\n\n" +
                        "<size=40>CLICK TO START</size>\n\n" + Controls;
                    break;
                case GameManager.State.Paused:
                    overlayText.text = "<size=60>PAUSED</size>\n\n<size=36>CLICK TO RESUME</size>\n\n" + Controls;
                    break;
                case GameManager.State.GameOver:
                    overlayText.text = "<size=72><color=#ff5544>YOU DIED</color></size>\n\n<size=34>STAGE " + gm.Stage.Number + "  " + gm.Stage.Name +
                                       "   " + Clock(gm.StageTime) + "\nKILLS " + (WeaponSystem.I != null ? WeaponSystem.I.TotalKills : 0) +
                                       "   BEST COMBO " + (ComboSystem.I != null ? ComboSystem.I.BestCombo : 0) +
                                       "</size>\n\n<size=36>PRESS  R  OR  ENTER  TO RESTART</size>";
                    break;
                case GameManager.State.Victory:
                    overlayText.text = "<size=80><color=#66ff88>ALL STAGES CLEAR</color></size>\n<size=30>Wasteland - Abandoned Forest - Alien Planet</size>\n\n<size=34>TIME " +
                                       Clock(gm.RunTime) + "   KILLS " + (WeaponSystem.I != null ? WeaponSystem.I.TotalKills : 0) +
                                       "   BEST COMBO " + (ComboSystem.I != null ? ComboSystem.I.BestCombo : 0) +
                                       "</size>\n\n<size=36>PRESS  R  OR  ENTER  TO PLAY AGAIN</size>";
                    break;
            }
        }

        static string Clock(float seconds)
        {
            int s = Mathf.FloorToInt(seconds);
            return (s / 60) + ":" + (s % 60).ToString("00");
        }

        const string Controls =
            "<size=22>SURVIVE 5 MINUTES - KILL THE BOSS - CLEAR 3 STAGES\n" +
            "Kill without getting hit: every 30 COMBO = ATK / FIRE RATE / MOVE SPEED UP, max Lv.5 (resets when hit)\n" +
            "Hearts drop from monsters (5%): +25 HP      Monsters get stronger every minute (HP +45% / ATK +15%)\n" +
            "XP GEMS level you up: pick 1 of 5 upgrades (ATK / PIERCE / LIFESTEAL / CRIT CHANCE / CRIT DAMAGE, max Lv.10 each)\n" +
            "Watch the red / purple ground markers: boss attacks land there\n\n" +
            "WASD move   SPACE jump   SHIFT sprint   MOUSE aim   LMB fire   R reload\n" +
            "1 rifle   2 magnum   3 grenade   G quick grenade   ESC pause\n" +
            "Q  EX SKILL: PHOTON CANNON (every 50 kills)\n\n" +
            "TAB stats   F1 all optimizations   F2~F10 single toggles   F11 benchmark (30s)   F12 +50 enemies\n" +
            "test keys:  K fill EX   B skip to boss / kill boss</size>";

        void RefreshOptText()
        {
            if (optText == null) return;
            sb.Clear();
            if (!Opt.LegacyCodeCompiled)
            {
                sb.Append("<color=#66ff88>FINAL BUILD: all optimizations compiled in</color>\n(unoptimized code removed)");
                optText.text = sb.ToString();
                return;
            }
            sb.Append("<b>OPTIMIZATION</b>   F1 = all ").Append(Opt.AllOn ? "<color=#66ff88>ON</color>" : "<color=#ff6655>OFF</color>").Append('\n');
            for (int i = 0; i < Opt.Count; i++)
            {
                bool on = Opt.Get((OptFlag)i);
                sb.Append("F").Append(i + 2).Append("  ").Append(Opt.Names[i]).Append("  ")
                  .Append(on ? "<color=#66ff88>ON</color>" : "<color=#ff6655>OFF</color>").Append('\n');
            }
            optText.text = sb.ToString();
        }

        void UpdateExGauge()
        {
            var photon = PhotonCannon.I;
            if (photon == null) return;
            int charge = photon.Charge;
            bool ready = photon.Ready;
            if (charge != cCharge || ready != cExReady || photon.Active)
            {
                cCharge = charge;
                cExReady = ready;
                exFill.rectTransform.anchorMax = new Vector2(photon.Active ? 0f : photon.Charge01, 1f);
                exFill.rectTransform.sizeDelta = Vector2.zero;
                sb.Clear();
                if (photon.Active) sb.Append("<color=#66ddff>PHOTON CANNON FIRING</color>");
                else if (ready) sb.Append("<b>EX READY</b>   PHOTON CANNON   <color=#ffcc44>[Q]</color>");
                else sb.Append("EX  PHOTON CANNON   ").Append(charge).Append(" / ").Append(PhotonCannon.KillsRequired);
                exLabel.text = sb.ToString();
            }
            if (ready && !photon.Active)
            {
                // 준비 완료: 게이지 깜빡임
                float p = 0.6f + 0.4f * Mathf.Sin(Time.time * 8f);
                exFill.color = new Color(0.35f * p + 0.3f, 0.85f, 1f, 1f);
                exLabel.color = new Color(0.6f + 0.4f * p, 0.95f, 1f, 1f);
            }
            else if (exLabel.color != Color.white)
            {
                exFill.color = new Color(0.35f, 0.85f, 1f, 1f);
                exLabel.color = Color.white;
            }
        }

        void UpdateStatusEffects()
        {
            var st = PlayerStatus.I;
            float now = Time.time;
            float dt = Time.deltaTime;

            // 출혈: 심장 박동(쿵-쿵)에 맞춰 붉은 테두리가 맥동
            float heartA = 0f;
            if (st != null && st.Bleeding)
            {
                float ph = Mathf.Repeat(now - st.BleedStart, 1f);
                float beat = Mathf.Exp(-ph * 14f) + 0.75f * Mathf.Exp(-Mathf.Max(0f, ph - 0.27f) * 14f) * (ph >= 0.27f ? 1f : 0f);
                heartA = 0.25f + 0.6f * Mathf.Clamp01(beat);
                float scale = 1f + 0.05f * Mathf.Clamp01(beat);
                heartVignette.rectTransform.localScale = new Vector3(scale, scale, 1f);
            }
            SetRaw(heartVignette, heartA, 0.75f, 0f, 0.02f);

            // 독: 느리게 숨쉬는 보라 테두리
            float poisonA = st != null && st.Poisoned ? (0.35f + 0.15f * Mathf.Sin(now * 2.6f)) * Mathf.Clamp01(st.PoisonLeft / 0.8f) : 0f;
            SetRaw(poisonVignette, poisonA, 0.55f, 0.1f, 0.85f);

            // 젖음: 물방울이 흘러내림 (맞은 순간 크게)
            wetSplash = Mathf.MoveTowards(wetSplash, 0f, dt * 0.6f);
            float wetA = st != null && st.Wet ? 0.45f * Mathf.Clamp01(st.WetLeft / 1.5f) : 0f;
            wetA = Mathf.Max(wetA, wetSplash * 0.95f);
            if (wetA > 0.001f)
            {
                var r = wetOverlay.uvRect;
                r.y = Mathf.Repeat(r.y + dt * 0.05f, 1f);
                wetOverlay.uvRect = r;
            }
            SetRaw(wetOverlay, wetA, 0.75f, 0.88f, 1f);

            if (stunAlpha > 0f || stunFlash.color.a > 0f)
            {
                stunAlpha = Mathf.MoveTowards(stunAlpha, 0f, dt * 1.5f);
                stunFlash.color = new Color(1f, 1f, 1f, stunAlpha);
            }

            // 경고문
            if (warnUntil > 0f)
            {
                if (now >= warnUntil) { warnUntil = 0f; warnBg.enabled = warnText.enabled = false; }
                else
                {
                    float t = now - warnStart;
                    float k = Mathf.Clamp01((warnUntil - now) / 0.4f) * Mathf.Clamp01(t / 0.15f);
                    float blink = 0.75f + 0.25f * Mathf.Sin(t * 14f);
                    warnBg.color = new Color(0.45f, 0f, 0f, 0.7f * k);
                    warnText.color = new Color(1f, 0.85f * blink + 0.15f, 0.3f * blink, k);
                    float punch = 1f + 0.25f * Mathf.Exp(-t * 10f);
                    warnBg.rectTransform.localScale = new Vector3(punch, punch, 1f);
                }
            }

            // 상태이상 목록 (0.1초 단위로 바뀔 때만 갱신)
            int key = 0;
            if (st != null)
            {
                key = (st.Bleeding ? Mathf.CeilToInt(st.BleedLeft * 10f) : 0) * 7 + (st.Wet ? Mathf.CeilToInt(st.WetLeft * 10f) : 0) * 131 +
                      (st.Poisoned ? Mathf.CeilToInt(st.PoisonLeft * 10f) : 0) * 3011 + (st.InWeb ? 1 : 0) + (st.IsStunned ? 2 : 0);
            }
            if (key != cStatus)
            {
                cStatus = key;
                sb.Clear();
                if (st != null)
                {
                    if (st.IsStunned) sb.Append("<color=#ffffff>[스턴]</color>  ");
                    if (st.Bleeding) AppendStatus("#ff4433", "출혈", st.BleedLeft, "-2 HP/s");
                    if (st.Wet) AppendStatus("#66ccff", "젖음", st.WetLeft, "이동 -30%");
                    if (st.Poisoned) AppendStatus("#bb66ff", "독", st.PoisonLeft, "공격력 -30%");
                    if (st.InWeb) sb.Append("<color=#e0e0ff>[거미줄] 이동 -50%</color>  ");
                }
                statusText.text = sb.ToString();
            }
        }

        void AppendStatus(string color, string name, float left, string effect)
        {
            sb.Append("<color=").Append(color).Append(">[").Append(name).Append(' ');
            int tenths = Mathf.CeilToInt(left * 10f);
            sb.Append(tenths / 10).Append('.').Append(tenths % 10).Append("s] ").Append(effect).Append("</color>  ");
        }

        static void SetRaw(RawImage img, float alpha, float r, float g, float b)
        {
            bool on = alpha > 0.002f;
            if (img.enabled != on) img.enabled = on;
            if (on) img.color = new Color(r, g, b, alpha);
        }

        void UpdateCrosshair()
        {
            var ws = WeaponSystem.I;
            float spread = ws != null ? ws.SpreadDegrees : 1f;
            float gap = 6f + spread * 7f;
            crossBars[0].anchoredPosition = new Vector2(0, gap + 6);
            crossBars[1].anchoredPosition = new Vector2(0, -gap - 6);
            crossBars[2].anchoredPosition = new Vector2(-gap - 6, 0);
            crossBars[3].anchoredPosition = new Vector2(gap + 6, 0);
        }

        void UpdateEffects()
        {
            float now = Time.time;
            float hitA = now < hitUntil ? Mathf.Clamp01((hitUntil - now) / 0.18f) : 0f;
            if (hitA > 0f || hitBars[0].color.a > 0f)
            {
                var c = hitColor; c.a = hitA;
                for (int i = 0; i < 4; i++) hitBars[i].color = c;
            }

            if (comboPunch > 0f)
            {
                comboPunch = Mathf.MoveTowards(comboPunch, 0f, Time.deltaTime * 6f);
                comboText.rectTransform.localScale = Vector3.one * (1f + comboPunch * 0.18f);
            }

            if (vignetteAlpha > 0f || vignette.color.a > 0f)
            {
                vignetteAlpha = Mathf.MoveTowards(vignetteAlpha, 0f, Time.deltaTime * 1.2f);
                vignette.color = new Color(0.8f, 0f, 0f, vignetteAlpha);
            }

            float tintA = Mathf.MoveTowards(skillTint.color.a, skillTintTarget, Time.deltaTime * 2f);
            if (tintA > 0f || skillTint.color.a > 0f) skillTint.color = new Color(0.3f, 0.8f, 1f, tintA);
            skillTintTarget = 0f; // 스킬이 매 프레임 다시 설정
            if (flashAlpha > 0f || skillFlash.color.a > 0f)
            {
                flashAlpha = Mathf.MoveTowards(flashAlpha, 0f, Time.deltaTime * 2.5f);
                skillFlash.color = new Color(0.85f, 0.97f, 1f, flashAlpha);
            }

            if (msgUntil > 0f)
            {
                if (now >= msgUntil) { msgUntil = 0f; msgText.text = ""; }
                else if (now >= msgFadeStart)
                {
                    var c = msgText.color; c.a = Mathf.Clamp01((msgUntil - now) / 0.5f); msgText.color = c;
                }
            }
        }
    }
}
