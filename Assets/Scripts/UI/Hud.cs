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
    ///  - 상단: 웨이브, 킬, 다음 무기 / 우측 상단: 성능 통계 + 최적화 토글 상태
    /// 최적화 후: 값이 바뀔 때만 Text 갱신 (최적화 전: Unoptimized/Hud.Legacy.cs 에서 매 프레임 문자열 생성)
    /// </summary>
    public partial class Hud : MonoBehaviour
    {
        public static Hud I { get; private set; }

        Font font;
        RectTransform root;
        Text weaponNameText, ammoText, hpLabelText, healthText, waveText, killsText, slotsText, msgText, perfText, optText, overlayText;
        Image vignette, overlayBg, skillTint, skillFlash, exBg, exFill;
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
        int cMag = int.MinValue, cRes = int.MinValue, cHp = -1, cHpMax = -1, cWave = -1, cRemain = -1, cKills = -1, cTier = -1,
            cToward = -1, cGren = -1, cSlot = -1, cSlotsTier = -1, cAmmoTier = -1;
        bool cReload;
        GameManager.State cState = (GameManager.State)(-1);

        static readonly Color Yellow = new Color(1f, 0.85f, 0.3f);

        void Awake()
        {
            I = this;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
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
            var canvas = canvasGo.AddComponent<Canvas>();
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

            // 상단
            waveText = MakeText("Wave", root, 34, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(900, 50));
            killsText = MakeText("Kills", root, 24, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(30, -24), new Vector2(600, 80));
            perfText = MakeText("Perf", root, 18, TextAnchor.UpperRight, new Vector2(1, 1), new Vector2(-20, -20), new Vector2(520, 200));
            optText = MakeText("Opt", root, 17, TextAnchor.UpperRight, new Vector2(1, 1), new Vector2(-20, -200), new Vector2(520, 260));

            msgText = MakeText("Message", root, 40, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 170), new Vector2(1400, 60));
            msgText.color = Yellow;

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

        public void HitMarker(bool kill, bool headshot)
        {
            hitUntil = Time.time + (kill ? 0.35f : 0.18f);
            hitColor = kill ? new Color(1f, 0.25f, 0.2f) : headshot ? Yellow : Color.white;
            AudioManager.I?.Play("SFX_HitMarker", Vector3.zero, kill ? 0.6f : 0.35f, kill ? 0.8f : 1.2f, false);
        }

        public void DamageFlash() => vignetteAlpha = 0.45f;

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
            if (slot != cSlot || mag != cMag || res != cRes || reload != cReload || ws.Tier != cAmmoTier)
            {
                cAmmoTier = ws.Tier;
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
                    if (res < 0 || ws.InfiniteAmmo) sb.Append("INF"); else sb.Append(res);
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

            int remain = gm.EnemiesRemaining;
            if (gm.Wave != cWave || remain != cRemain)
            {
                cWave = gm.Wave; cRemain = remain;
                sb.Clear();
                if (gm.Benchmark) sb.Append("BENCHMARK");
                else sb.Append("WAVE ").Append(cWave);
                sb.Append("    <size=26>ENEMIES ").Append(remain).Append("</size>");
                waveText.text = sb.ToString();
            }

            if (ws.TotalKills != cKills || ws.Tier != cTier || ws.KillsTowardNext != cToward)
            {
                cKills = ws.TotalKills; cTier = ws.Tier; cToward = ws.KillsTowardNext;
                sb.Clear();
                sb.Append("KILLS ").Append(cKills).Append('\n');
                if (ws.IsMaxTier) sb.Append("<color=#ffcc44>MAX WEAPON</color>");
                else sb.Append("NEXT  <color=#ffcc44>").Append(ws.NextWeaponName).Append("</color>  in ")
                       .Append(ws.KillsNeeded - ws.KillsTowardNext).Append(" kills");
                killsText.text = sb.ToString();
            }

            int slotNow = ws.CurrentSlot;
            if (slotNow != cSlot || ws.Grenades != cGren || ws.Tier != cSlotsTier)
            {
                cSlotsTier = ws.Tier;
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
                    overlayText.text = "<size=72><color=#ff5544>YOU DIED</color></size>\n\n<size=34>WAVE " + gm.Wave +
                                       "   KILLS " + (WeaponSystem.I != null ? WeaponSystem.I.TotalKills : 0) +
                                       "</size>\n\n<size=36>PRESS  R  OR  ENTER  TO RESTART</size>";
                    break;
            }
        }

        const string Controls =
            "<size=22>WASD move   SPACE jump   SHIFT sprint   MOUSE aim   LMB fire   R reload\n" +
            "1 primary   2 secondary   3 grenade   G quick grenade   ESC pause\n\n" +
            "Q  EX SKILL: PHOTON CANNON (every 100 kills)\n\n" +
            "TAB stats   F1 all optimizations   F2~F10 single toggles   F11 benchmark (30s)   F12 +50 enemies   K fill EX (test)</size>";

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
