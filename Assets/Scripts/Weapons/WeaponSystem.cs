using Unity.Profiling;
using UnityEngine;

namespace ProfileTest
{
    /// <summary>
    /// 무기 슬롯(1 주무기 / 2 보조무기 / 3 수류탄), 사격(히트스캔), 재장전, 킬 기반 무기 강화.
    /// </summary>
    public partial class WeaponSystem : MonoBehaviour
    {
        public static WeaponSystem I { get; private set; }

        public sealed class Slot
        {
            public WeaponDef Def;
            public int Mag;
            public int Reserve;
            public Slot(WeaponDef def) { Def = def; Mag = def.MagSize; Reserve = def.ReserveMax; }
            public void Refill() { Mag = Def.MagSize; Reserve = Def.ReserveMax; }
        }

        static readonly ProfilerMarker FireMarker = new ProfilerMarker("PT.Weapon.Fire");
        static readonly ProfilerMarker RayMarker = new ProfilerMarker("PT.Weapon.Raycast");

        public const int SlotPrimary = 0, SlotSecondary = 1, SlotGrenade = 2;
        const float SwitchTime = 0.35f;

        // ---- 상태 (HUD 가 읽음)
        public Slot Primary { get; private set; }
        public Slot Secondary { get; private set; }
        public int Grenades { get; private set; } = WeaponDefs.GrenadeStart;
        public int Tier { get; private set; }
        public int KillsTowardNext { get; private set; }
        public int TotalKills { get; private set; }
        public int CurrentSlot { get; private set; } = SlotPrimary;
        public bool Reloading => reloadEnd > 0f;
        public float ReloadProgress => Reloading ? 1f - Mathf.Clamp01((reloadEnd - Time.time) / CurrentGun.Def.ReloadTime) : 0f;
        public float SpreadDegrees { get; private set; }
        public bool InfiniteAmmo;
        public bool AutoFire;   // 벤치마크용 자동 사격
        public bool Suppressed { get; private set; } // EX 스킬 사용 중 총 사용 불가

        public Slot CurrentGun => CurrentSlot == SlotSecondary ? Secondary : Primary;
        public bool IsMaxTier => Tier >= WeaponDefs.PrimaryTiers.Length - 1;
        public int KillsNeeded => IsMaxTier ? 0 : WeaponDefs.KillsToUpgrade[Tier];
        public string NextWeaponName => IsMaxTier ? "-" : WeaponDefs.PrimaryTiers[Tier + 1].Name;

        // ---- 내부
        PlayerController player;
        Transform holder;
        GameObject gunModel;
        Transform muzzle;
        int lastGunSlot = SlotPrimary;
        float nextFireTime, reloadEnd = -1f, switchEnd, bloom;
        float kick, swayX, swayY, bobT;
        static readonly Vector3 HolderBase = new Vector3(0.19f, -0.2f, 0.32f);

        readonly RaycastHit[] hitBuffer = new RaycastHit[32];

        public void Init(PlayerController owner)
        {
            I = this;
            player = owner;
            holder = new GameObject("WeaponHolder").transform;
            holder.SetParent(owner.Cam.transform, false);
            holder.localPosition = HolderBase;

            Primary = new Slot(WeaponDefs.PrimaryTiers[0]);
            Secondary = new Slot(WeaponDefs.Secondary);
            Equip(SlotPrimary, true);
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        // ------------------------------------------------------------------ loop

        void Update()
        {
            if (player == null || Suppressed) return;
            var gm = GameManager.I;
            bool input = gm != null && gm.InputEnabled && !player.Health.Dead;

            if (reloadEnd > 0f && Time.time >= reloadEnd) FinishReload();

            if (input)
            {
                if (GameInput.Slot1Down) Equip(SlotPrimary);
                else if (GameInput.Slot2Down) Equip(SlotSecondary);
                else if (GameInput.Slot3Down) Equip(SlotGrenade);
                float scroll = GameInput.Scroll;
                if (scroll > 0.1f) Equip((CurrentSlot + 2) % 3);
                else if (scroll < -0.1f) Equip((CurrentSlot + 1) % 3);

                if (GameInput.QuickGrenadeDown && CurrentSlot != SlotGrenade) ThrowGrenade(true);
                if (GameInput.ReloadDown) StartReload();
            }

            bool wantFire;
            if (AutoFire) wantFire = true;
            else if (!input) wantFire = false;
            else if (CurrentSlot == SlotGrenade) wantFire = GameInput.FireDown;
            else wantFire = CurrentGun.Def.Mode == FireMode.Auto ? GameInput.FireHeld : GameInput.FireDown;

            if (wantFire && Time.time >= switchEnd)
            {
                if (CurrentSlot == SlotGrenade)
                {
                    if (!AutoFire) ThrowGrenade(false);
                }
                else if (!Reloading && Time.time >= nextFireTime)
                {
                    var gun = CurrentGun;
                    if (gun.Mag > 0) Fire(gun);
                    else
                    {
                        nextFireTime = Time.time + 0.25f;
                        AudioManager.I?.Play("SFX_Empty", player.transform.position, 0.6f, 1f, false);
                        StartReload();
                    }
                }
            }

            // 스프레드 (크로스헤어 크기)
            var def = CurrentSlot == SlotGrenade ? null : CurrentGun.Def;
            float move = Mathf.Clamp01(player.HorizontalSpeed / 6f) * 2f + (player.Grounded ? 0f : 3f);
            bloom = Mathf.MoveTowards(bloom, 0f, Time.deltaTime * 8f);
            SpreadDegrees = def == null ? 1f : def.Spread + bloom + move;

            AnimateViewModel();
        }

        // ------------------------------------------------------------------ weapons

        void Equip(int slot, bool force = false)
        {
            if (!force && slot == CurrentSlot) return;
            if (slot == SlotGrenade && Grenades <= 0)
            {
                Hud.I?.ShowMessage("NO GRENADES", 0.8f);
                return;
            }
            if (slot != SlotGrenade) lastGunSlot = slot;
            CurrentSlot = slot;
            reloadEnd = -1f;
            switchEnd = Time.time + SwitchTime;
            RebuildModel();
        }

        void RebuildModel()
        {
            if (gunModel != null) Destroy(gunModel);
            if (CurrentSlot == SlotGrenade)
            {
                gunModel = ViewModelBuilder.BuildGrenade(holder);
                muzzle = gunModel.transform;
            }
            else
            {
                gunModel = ViewModelBuilder.Build(CurrentGun.Def.Shape, holder, out muzzle);
            }
        }

        void StartReload()
        {
            if (CurrentSlot == SlotGrenade || Reloading) return;
            var gun = CurrentGun;
            if (gun.Mag >= gun.Def.MagSize) return;
            if (gun.Reserve == 0 && !InfiniteAmmo) return;
            reloadEnd = Time.time + gun.Def.ReloadTime;
            AudioManager.I?.Play("SFX_Reload", player.transform.position, 0.8f, 1.2f / gun.Def.ReloadTime + 0.4f, false);
        }

        void FinishReload()
        {
            reloadEnd = -1f;
            var gun = CurrentGun;
            int need = gun.Def.MagSize - gun.Mag;
            if (gun.Reserve < 0 || InfiniteAmmo) { gun.Mag = gun.Def.MagSize; return; }
            int take = Mathf.Min(need, gun.Reserve);
            gun.Mag += take;
            gun.Reserve -= take;
        }

        void Fire(Slot gun)
        {
            using (FireMarker.Auto())
            {
                var def = gun.Def;
                if (!InfiniteAmmo) gun.Mag--;
                nextFireTime = Time.time + 1f / def.RoundsPerSecond;

                var camT = player.Cam.transform;
                Vector3 origin = camT.position;
                for (int p = 0; p < def.Pellets; p++)
                {
                    Vector3 dir = SpreadDirection(camT, SpreadDegrees);
                    using (RayMarker.Auto())
                    {
#if PT_UNOPTIMIZED
                        if (!Opt.NonAllocQueries) { LegacyShootRay(origin, dir, def); continue; }
#endif
                        ShootRay(origin, dir, def);
                    }
                }

                bloom = Mathf.Min(bloom + def.Recoil * 0.8f, 6f);
                kick = 1f;
                player.AddRecoil(def.Recoil);
                var fx = FxManager.I;
                if (fx != null && muzzle != null)
                {
                    fx.MuzzleFlash(muzzle.position, muzzle.rotation);
                    fx.Casing(muzzle.position - camT.forward * 0.25f, camT.right, camT.up);
                }
                AudioManager.I?.Play(def.Sfx, origin, 0.55f, Random.Range(0.95f, 1.05f), false);
            }
        }

        static Vector3 SpreadDirection(Transform camT, float degrees)
        {
            Vector2 r = Random.insideUnitCircle * Mathf.Tan(degrees * Mathf.Deg2Rad);
            return (camT.forward + camT.right * r.x + camT.up * r.y).normalized;
        }

        /// <summary>최적화 후: RaycastNonAlloc + 레이어 마스크 + 할당 없는 정렬 + 콜라이더→적 캐시</summary>
        void ShootRay(Vector3 origin, Vector3 dir, WeaponDef def)
        {
            int n = Physics.RaycastNonAlloc(origin, dir, hitBuffer, def.Range, Layers.ShootMask, QueryTriggerInteraction.Ignore);
            // 삽입 정렬 (NonAlloc 결과는 거리순이 아님)
            for (int i = 1; i < n; i++)
            {
                var key = hitBuffer[i];
                int j = i - 1;
                while (j >= 0 && hitBuffer[j].distance > key.distance) { hitBuffer[j + 1] = hitBuffer[j]; j--; }
                hitBuffer[j + 1] = key;
            }
            Vector3 end = origin + dir * def.Range;
            int pierced = 0;
            Enemy lastEnemy = null;
            for (int i = 0; i < n; i++)
            {
                var h = hitBuffer[i];
                if (ProcessHit(h, dir, def, ref lastEnemy, ref pierced, ref end)) break;
            }
            if (FxManager.I != null && muzzle != null) FxManager.I.Tracer(muzzle.position, end, def.TracerColor);
        }

        /// <summary>true 를 반환하면 탄이 멈춘다.</summary>
        bool ProcessHit(RaycastHit h, Vector3 dir, WeaponDef def, ref Enemy lastEnemy, ref int pierced, ref Vector3 end)
        {
            var col = h.collider;
            if (col == null || col.gameObject.layer == Layers.Player || col.isTrigger) return false;
            if (col.TryGetComponent<CasingCounter>(out _)) return false; // 탄피는 무시

            var enemy = EnemyManager.I != null ? EnemyManager.I.Resolve(col) : null;
            if (enemy != null)
            {
                if (!enemy.Alive || enemy == lastEnemy) return false;
                lastEnemy = enemy;
                bool head = enemy.IsHeadshot(h.point);
                int dmg = head ? def.Damage * 2 : def.Damage;
                bool killed = enemy.TakeDamage(dmg, h.point, dir);
                FxManager.I?.Impact(h.point, -dir, true);
                Hud.I?.HitMarker(killed, head);
                end = h.point;
                if (def.Pierce && ++pierced < 4) return false;
                return true;
            }

            var rb = h.rigidbody;
            if (rb != null && !rb.isKinematic) rb.AddForceAtPosition(dir * def.Damage * 0.2f, h.point, ForceMode.Impulse);
            FxManager.I?.Impact(h.point, h.normal, false);
            end = h.point;
            return true;
        }

        void ThrowGrenade(bool quick)
        {
            if (Grenades <= 0 || Reloading || FxManager.I == null) return;
            if (!quick && Time.time < switchEnd) return;
            Grenades--;
            var camT = player.Cam.transform;
            Vector3 vel = camT.forward * 17f + Vector3.up * 3.5f + player.Velocity * 0.5f;
            FxManager.I.ThrowGrenade(camT.position + camT.forward * 0.6f - camT.up * 0.1f, vel);
            kick = 1f;
            if (CurrentSlot == SlotGrenade)
            {
                if (Grenades <= 0) Equip(lastGunSlot);
                else { switchEnd = Time.time + 0.5f; }
            }
            else
            {
                switchEnd = Time.time + 0.3f;
            }
        }

        /// <summary>EX 스킬(광자포) 사용 중에는 총을 내리고 입력을 막는다.</summary>
        public void SetSuppressed(bool value)
        {
            if (Suppressed == value) return;
            Suppressed = value;
            reloadEnd = -1f;
            holder.gameObject.SetActive(!value);
            if (!value)
            {
                if (CurrentSlot == SlotGrenade && Grenades <= 0) Equip(lastGunSlot, true);
                switchEnd = Time.time + SwitchTime;
            }
        }

        // ------------------------------------------------------------------ progression

        public void RegisterKill()
        {
            TotalKills++;
            if (IsMaxTier) return;
            KillsTowardNext++;
            if (KillsTowardNext >= KillsNeeded) Upgrade();
        }

        void Upgrade()
        {
            Tier++;
            KillsTowardNext = 0;
            Primary = new Slot(WeaponDefs.PrimaryTiers[Tier]);
            Hud.I?.ShowMessage("WEAPON UPGRADE  >>  " + Primary.Def.Name, 2f);
            AudioManager.I?.Play("SFX_Upgrade", player.transform.position, 0.8f, 1f, false);
            Equip(SlotPrimary, true);
        }

        /// <summary>벤치마크/디버그용: 특정 단계로 바로 설정</summary>
        public void SetTier(int tier)
        {
            Tier = Mathf.Clamp(tier, 0, WeaponDefs.PrimaryTiers.Length - 1);
            KillsTowardNext = 0;
            Primary = new Slot(WeaponDefs.PrimaryTiers[Tier]);
            Equip(SlotPrimary, true);
        }

        public void OnWaveCleared()
        {
            Primary.Reserve = Primary.Def.ReserveMax;
            Grenades = Mathf.Min(Grenades + 1, WeaponDefs.GrenadeMax);
        }

        // ------------------------------------------------------------------ view model

        void AnimateViewModel()
        {
            float dt = Time.deltaTime;
            bobT += dt * player.HorizontalSpeed * 1.7f;
            float bobAmount = player.Grounded ? 1f : 0.2f;
            Vector3 bob = new Vector3(Mathf.Sin(bobT) * 0.012f, Mathf.Abs(Mathf.Cos(bobT)) * 0.012f, 0f) * bobAmount;

            Vector2 look = player.LastLook;
            swayX = Mathf.Lerp(swayX, -look.x * 0.01f, dt * 8f);
            swayY = Mathf.Lerp(swayY, -look.y * 0.01f, dt * 8f);
            kick = Mathf.MoveTowards(kick, 0f, dt * 9f);

            float switchK = Mathf.Clamp01((switchEnd - Time.time) / SwitchTime);
            float reloadAngle = 0f;
            if (Reloading) reloadAngle = Mathf.Sin(ReloadProgress * Mathf.PI) * 40f;

            holder.localPosition = HolderBase + bob + new Vector3(swayX, swayY, -0.07f * kick) + Vector3.down * 0.25f * switchK;
            holder.localRotation = Quaternion.Euler(-kick * 7f + reloadAngle + switchK * 30f, swayX * 40f, reloadAngle * 0.4f);
        }
    }
}
