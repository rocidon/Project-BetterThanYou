using UnityEngine;

namespace ClaudeScript
{
    // 이펙트를 생성하는 곳 (2026-12-25). 화면마다(모든 인스턴스) 따로 동작하며 네트워크로 보내는 것은 없다.
    // 이펙트 Prefab은 무기 DataSet에 등록한다 (WeaponSystem.md의 "이펙트").
    // - 공격 중 이펙트 (AttackEntry.AttackEffect): 공격 클립의 판정 시작 ~ 끝 이벤트 동안 치는 부위에 붙인다. 모든 화면에서 애니메이션 이벤트로 온다.
    //   광선은 클립이 아니라 쏘는 시간(동기화된 광선 상태) 동안 장착 슬롯(머리)에 붙인다
    // - 타격 이펙트 (AttackEntry.HitEffect): 이 Player가 맞은 위치에 한 번. 서버의 판정 결과를 RPC로 받는다 (Player.HitEffectRequested)
    // - 흘리기 이펙트 (ParryData.ParryEffect): 이 Player가 공격을 흘린 위치에 한 번 (타격 이펙트 대신)
    // - 충격파 이펙트 (ShockwaveData.VisualPrefab): 이 Player가 일으킨 충격파 중심에 한 번. 서버 RPC (PlayerWeaponHolder.ShockwaveEffectRequested)
    // 공격 중 이펙트는 끝날 때 바로 지우지 않고 떼어 낸 뒤 꼬리가 사라지면 지운다 (EffectFade, 2026-12-25)
    // - 차지 이펙트 (AttackEntry.ChargeEffect, 2026-12-26): 공격 State에 들어간 순간(PlayerAnimator.AttackStateEntered) ~ 판정 시작 동안 치는 부위의 끝(무기 끝점)에 붙인다.
    //   광선은 차지 중(PlayerBeamCaster.ChargingWeaponId) 동안 장착 슬롯(머리)에 붙인다. 끝나면 꼬리 소멸
    // - 스텝 이펙트 (2026-12-27): 스텝 자세 유지(PlayerAnimator.IsStepping)가 켜져 있는 동안 지상 특수 칸의 AttackEffect를 몸(BodySlot)에 붙인다.
    //   판정이 없는 스텝(글러브)용. 꺼지면 꼬리 소멸 (claude/GloveStepAfterimageProposal.md, 제안 A)
    // - 아이템 효과 이펙트 (2026-12-27): 공격력 증가·보호막이 남아 있는 동안 그 아이템(ItemData.ActiveEffect)을 몸(BodySlot)에 붙인다.
    //   보호막이 피해를 막을 때마다 ItemData.BlockEffect를 몸에 한 번 낸다(PlayerItemEffects.ShieldBlocked RPC). 이펙트는 ItemData에 등록한다
    // - 아이템 적용 이펙트 (2026-12-28): 아이템 효과가 적용된 순간 ItemData.ApplyEffect를 몸에 한 번 낸다(회복 빛기둥, PlayerItemEffects.ItemApplied RPC)
    // - 소리 (2026-12-28): 이펙트와 같은 순간에 SoundManager.PlaySfxAt으로 한 번씩 낸다(공간음). 소리는 무기 DataSet 등에 등록한다
    //   공격음(AttackEntry.AttackSound): 근접 = 판정 시작, 투척 = 발사 순간(PlayerProjectileLauncher.ProjectileLaunched), 광선 = 쏘기 시작, 스텝 = 스텝 시작
    //   타격음(HitSound) / 흘리기(ParryData.ParrySound), 차지음(ChargeSound), 충격파(ShockwaveData.Sound), 벽 충돌(WallStunSound), 치는 공(ProjectileData.LaunchSound)
    // Player Prefab의 GamePlay 오브젝트에 둔다.
    public class PlayerEffectSpawner : MonoBehaviour
    {
        [SerializeField] private Player player;
        [SerializeField] private PlayerAnimator playerAnimator;
        [SerializeField] private PlayerWeaponHolder weaponHolder;
        [SerializeField] private PlayerBeamCaster beamCaster;
        [SerializeField] private PlayerItemEffects itemEffects;
        [SerializeField] private PlayerProjectileLauncher projectileLauncher; // 투척 발사 소리 (2026-12-28). 비면 Player 아래에서 찾는다
        [SerializeField] private float oneShotLifetime = 2f; // 타격·흘리기 이펙트를 지우기까지의 시간 (초)
        [SerializeField] private float chargeFadeTime = 0.2f; // 차지가 끝난 뒤 남은 입자를 기다리는 최대 시간 (초, 2026-12-26). 수명이 긴 층은 이 시간에 끊긴다

        private GameObject attackEffectObject; // 지금 붙어 있는 공격 중 이펙트
        private bool attackEffectIsBeam;
        private int beamWeaponId = PlayerWeaponHolder.NoWeapon;
        private bool attackEffectIsStep; // 스텝 동안 붙인 이펙트 (IsStepping으로 끝낸다)
        private bool wasStepping;
        private GameObject chargeEffectObject; // 지금 붙어 있는 차지 이펙트
        private bool chargeIsBeam;
        private int chargingBeamWeaponId = PlayerWeaponHolder.NoWeapon;
        private ItemData attackBuffData; // 지금 붙어 있는 아이템 이펙트의 아이템
        private GameObject attackBuffObject;
        private ItemData shieldData;
        private GameObject shieldObject;

        private void Awake()
        {
            if (player == null) player = GetComponentInParent<Player>();
            Transform root = player != null ? player.transform : transform.root;
            if (playerAnimator == null) playerAnimator = root.GetComponentInChildren<PlayerAnimator>(true);
            if (weaponHolder == null) weaponHolder = root.GetComponentInChildren<PlayerWeaponHolder>(true);
            if (beamCaster == null) beamCaster = root.GetComponentInChildren<PlayerBeamCaster>(true);
            if (itemEffects == null) itemEffects = root.GetComponentInChildren<PlayerItemEffects>(true);
            if (projectileLauncher == null) projectileLauncher = root.GetComponentInChildren<PlayerProjectileLauncher>(true);
        }

        private void OnEnable()
        {
            if (playerAnimator != null)
            {
                playerAnimator.AttackActiveStarted += OnAttackActiveStarted;
                playerAnimator.AttackActiveEnded += OnAttackActiveEnded;
                playerAnimator.AttackStateEntered += OnAttackStateEntered;
            }

            if (player != null)
            {
                player.HitEffectRequested += OnHitEffectRequested;
            }

            if (weaponHolder != null)
            {
                weaponHolder.ShockwaveEffectRequested += OnShockwaveEffectRequested;
                weaponHolder.WallStunEffectRequested += OnWallStunEffectRequested;
                weaponHolder.WallHitEffectRequested += OnWallHitEffectRequested;
            }

            if (itemEffects != null)
            {
                itemEffects.ShieldBlocked += OnShieldBlocked;
                itemEffects.ItemApplied += OnItemApplied;
            }

            if (projectileLauncher != null)
            {
                projectileLauncher.ProjectileLaunched += OnProjectileLaunched;
                projectileLauncher.ProjectileHitWall += OnProjectileHitWall;
            }
        }

        private void OnDisable()
        {
            if (playerAnimator != null)
            {
                playerAnimator.AttackActiveStarted -= OnAttackActiveStarted;
                playerAnimator.AttackActiveEnded -= OnAttackActiveEnded;
                playerAnimator.AttackStateEntered -= OnAttackStateEntered;
            }

            if (player != null)
            {
                player.HitEffectRequested -= OnHitEffectRequested;
            }

            if (weaponHolder != null)
            {
                weaponHolder.ShockwaveEffectRequested -= OnShockwaveEffectRequested;
                weaponHolder.WallStunEffectRequested -= OnWallStunEffectRequested;
                weaponHolder.WallHitEffectRequested -= OnWallHitEffectRequested;
            }

            if (itemEffects != null)
            {
                itemEffects.ShieldBlocked -= OnShieldBlocked;
                itemEffects.ItemApplied -= OnItemApplied;
            }

            if (projectileLauncher != null)
            {
                projectileLauncher.ProjectileLaunched -= OnProjectileLaunched;
                projectileLauncher.ProjectileHitWall -= OnProjectileHitWall;
            }

            ReplaceItemEffect(ref attackBuffData, ref attackBuffObject, null, false);
            ReplaceItemEffect(ref shieldData, ref shieldObject, null, false);
            StopAttackEffect(false); // 비활성화 중에는 부모를 바꿀 수 없어 바로 지운다
            StopChargeEffect(false);
        }

        private void Update()
        {
            // 광선: 쏘는 중인 무기가 바뀌면 시작·끝
            int firing = beamCaster != null ? beamCaster.FiringWeaponId : PlayerWeaponHolder.NoWeapon;
            if (firing != beamWeaponId)
            {
                beamWeaponId = firing;
                if (attackEffectIsBeam)
                {
                    StopAttackEffect();
                }

                if (firing != PlayerWeaponHolder.NoWeapon && weaponHolder != null)
                {
                    AttackEntry entry = weaponHolder.GetAttackEntry(firing, beamCaster.FiringSlot);
                    StartAttackEffect(entry, weaponHolder.CurrentMountSlot, true);
                    PlaySound(entry != null ? entry.AttackSound : null, weaponHolder.CurrentMountSlot); // 광선 시작
                }
            }

            // 스텝: 자세 유지가 켜지는 순간 붙이고 꺼지는 순간 뗀다 (무기 교체·사망 때도 서버가 끈다)
            bool stepping = playerAnimator != null && playerAnimator.IsStepping;
            if (stepping != wasStepping)
            {
                wasStepping = stepping;
                if (attackEffectIsStep)
                {
                    StopAttackEffect();
                }

                if (stepping && weaponHolder != null)
                {
                    AttackEntry stepEntry = weaponHolder.GetAttackEntry(weaponHolder.EquippedWeaponId, AttackSlot.Special);
                    StartAttackEffect(stepEntry, weaponHolder.GetEffectAnchor(AttackPart.Body), false);
                    PlaySound(stepEntry != null ? stepEntry.AttackSound : null, weaponHolder.GetEffectAnchor(AttackPart.Body)); // 스텝 시작
                    attackEffectIsStep = attackEffectObject != null;
                }
            }

            // 광선 차지: 차지 중인 무기가 바뀌면 시작·끝
            int charging = beamCaster != null ? beamCaster.ChargingWeaponId : PlayerWeaponHolder.NoWeapon;
            if (charging != chargingBeamWeaponId)
            {
                chargingBeamWeaponId = charging;
                if (chargeIsBeam)
                {
                    StopChargeEffect(true);
                }

                if (charging != PlayerWeaponHolder.NoWeapon && weaponHolder != null)
                {
                    AttackEntry chargeEntry = weaponHolder.GetAttackEntry(charging, beamCaster.FiringSlot);
                    StartChargeEffect(chargeEntry, weaponHolder.CurrentMountSlot, true);
                    PlaySound(chargeEntry != null ? chargeEntry.ChargeSound : null, weaponHolder.CurrentMountSlot); // 광선 차지
                }
            }

            // 차지 중에 공격이 끊기면 지운다
            if (chargeEffectObject != null && !chargeIsBeam && (playerAnimator == null || !playerAnimator.IsAttacking))
            {
                StopChargeEffect(true);
            }

            // 아이템 효과: 걸린 아이템이 바뀌면(켜짐, 꺼짐, 다른 아이템) 바꿔 붙인다. 같은 아이템을 다시 먹으면 그대로 둔다
            if (itemEffects != null)
            {
                ItemData buff = itemEffects.ActiveAttackBuffData;
                if (buff != attackBuffData)
                {
                    ReplaceItemEffect(ref attackBuffData, ref attackBuffObject, buff, true);
                }

                ItemData shield = itemEffects.ActiveShieldData;
                if (shield != shieldData)
                {
                    ReplaceItemEffect(ref shieldData, ref shieldObject, shield, true);
                }
            }

            // 공격이 끝 이벤트 없이 끊기면(피격, 사망, 콤보 취소) 지운다
            if (attackEffectObject != null && !attackEffectIsBeam && !attackEffectIsStep && (playerAnimator == null || !playerAnimator.IsAttacking))
            {
                StopAttackEffect();
            }
        }

        private void OnAttackActiveStarted(AttackSlot slot)
        {
            if (weaponHolder == null)
            {
                return;
            }

            if (!chargeIsBeam)
            {
                StopChargeEffect(true); // 판정이 시작되면 차지는 끝
            }

            AttackEntry entry = weaponHolder.GetAttackEntry(weaponHolder.EquippedWeaponId, slot);
            StartAttackEffect(entry, entry != null ? weaponHolder.GetEffectAnchor(entry.Part) : null, false);

            // 근접 공격음. 투척(치는 공 제외)은 발사 순간에 낸다 (OnProjectileLaunched)
            if (entry != null && (entry.Projectile == null || entry.Projectile.IsStrikeBall))
            {
                PlaySound(entry.AttackSound, weaponHolder.GetEffectAnchor(entry.Part));
            }
        }

        // 공격 State에 들어간 순간 (모든 화면). 광선 공격은 차지 시간으로 따로 다룬다
        private void OnAttackStateEntered(AttackSlot slot)
        {
            if (weaponHolder == null)
            {
                return;
            }

            if (!chargeIsBeam)
            {
                StopChargeEffect(true);
            }

            AttackEntry entry = weaponHolder.GetAttackEntry(weaponHolder.EquippedWeaponId, slot);
            if (entry == null || entry.Beam != null)
            {
                return;
            }

            StartChargeEffect(entry, weaponHolder.GetEffectAnchor(entry.Part), false);
            PlaySound(entry.ChargeSound, weaponHolder.GetEffectAnchor(entry.Part)); // 차지 시작
        }

        // 차지 이펙트 생성. 붙는 곳에 판정 점(AttackTrackPoint)이 있으면 가장 먼 점(무기 끝)에 놓는다
        private void StartChargeEffect(AttackEntry entry, Transform anchor, bool isBeam)
        {
            StopChargeEffect(true);
            if (entry == null || entry.ChargeEffect == null || anchor == null)
            {
                return;
            }

            AttackTrackPoint trackPoint = anchor.GetComponent<AttackTrackPoint>();
            chargeEffectObject = Instantiate(entry.ChargeEffect, anchor, false);
            chargeEffectObject.transform.localPosition = trackPoint != null ? trackPoint.Tip : Vector3.zero;
            chargeEffectObject.transform.localRotation = Quaternion.identity;
            chargeIsBeam = isBeam;
        }

        private void StopChargeEffect(bool fade)
        {
            if (chargeEffectObject != null)
            {
                if (fade)
                {
                    EffectFade.Release(chargeEffectObject, chargeFadeTime);
                }
                else
                {
                    Destroy(chargeEffectObject);
                }
            }

            chargeEffectObject = null;
            chargeIsBeam = false;
        }

        private void OnAttackActiveEnded(AttackSlot slot)
        {
            if (!attackEffectIsBeam)
            {
                StopAttackEffect();
            }
        }

        private void StartAttackEffect(AttackEntry entry, Transform anchor, bool isBeam)
        {
            StopAttackEffect(true);
            if (entry == null || entry.AttackEffect == null || anchor == null)
            {
                return;
            }

            attackEffectObject = Instantiate(entry.AttackEffect, anchor, false);
            attackEffectIsBeam = isBeam;
        }

        // fade: 떼어 내고 꼬리가 사라진 뒤 지운다 (EffectFade). false면 바로 지운다
        private void StopAttackEffect(bool fade = true)
        {
            if (attackEffectObject != null)
            {
                if (fade)
                {
                    EffectFade.Release(attackEffectObject);
                }
                else
                {
                    Destroy(attackEffectObject);
                }
            }

            attackEffectObject = null;
            attackEffectIsBeam = false;
            attackEffectIsStep = false;
        }

        private void OnHitEffectRequested(HitEffectInfo info)
        {
            if (weaponHolder == null)
            {
                return;
            }

            ApplyHitStop(info);

            GameObject prefab = null;
            SoundCue sound = null;
            if (info.Parried)
            {
                // 흘린 쪽(이 Player)의 지상 특수 흘리기 값
                AttackEntry special = weaponHolder.GetAttackEntry(weaponHolder.EquippedWeaponId, AttackSlot.Special);
                prefab = special != null && special.Parry != null ? special.Parry.ParryEffect : null;
                sound = special != null && special.Parry != null ? special.Parry.ParrySound : null;
            }
            else
            {
                AttackEntry entry = weaponHolder.GetAttackEntry(info.WeaponId, info.Slot);
                prefab = entry != null ? entry.HitEffect : null;
                sound = entry != null ? entry.HitSound : null;
            }

            PlaySoundAt(sound, info.Point);
            if (prefab == null)
            {
                return;
            }

            GameObject effect = Instantiate(prefab, info.Point, Quaternion.identity);
            Destroy(effect, oneShotLifetime);
        }

        // 모든 화면: 히트스톱과 카메라 흔들림 (2026-12-29). 공격 칸의 hitStop만큼 맞은 쪽(이 Player)과, 근접·충격파면 공격한 쪽도 애니메이션을 멈춘다.
        // 카메라는 내 캐릭터가 맞았거나 때렸을 때만 흔든다. 흘리기로 막았어도 같다
        private void ApplyHitStop(HitEffectInfo info)
        {
            AttackEntry entry = weaponHolder.GetAttackEntry(info.WeaponId, info.Slot);
            float duration = entry != null ? entry.HitStop : 0f;
            if (duration <= 0f)
            {
                return;
            }

            if (playerAnimator != null)
            {
                playerAnimator.HitStop(duration);
            }
            if (player != null && player.IsOwner)
            {
                ShakeCamera(player, duration);
            }

            if (info.Kind != AttackKind.Melee && info.Kind != AttackKind.Shockwave)
            {
                return; // 투사체·광선은 멀리서 쏜 쪽을 멈추지 않는다
            }

            Unity.Netcode.NetworkManager manager = Unity.Netcode.NetworkManager.Singleton;
            Unity.Netcode.NetworkObject attackerObject;
            if (manager == null || manager.SpawnManager == null || !manager.SpawnManager.SpawnedObjects.TryGetValue(info.AttackerObjectId, out attackerObject) || attackerObject == null)
            {
                return;
            }

            PlayerAnimator attackerAnimator = attackerObject.GetComponentInChildren<PlayerAnimator>();
            if (attackerAnimator != null)
            {
                attackerAnimator.HitStop(duration);
            }
            if (attackerObject.IsOwner)
            {
                ShakeCamera(attackerObject, duration);
            }
        }

        private static void ShakeCamera(Component target, float hitStop)
        {
            PlayerCameraController cameraController = target.GetComponentInChildren<PlayerCameraController>();
            if (cameraController != null)
            {
                cameraController.ShakeForHitStop(hitStop);
            }
        }

        // 아이템 효과 이펙트를 바꾼다. 이전 것은 떼어 내고 꼬리가 사라진 뒤 지운다(fade)
        private void ReplaceItemEffect(ref ItemData current, ref GameObject currentObject, ItemData next, bool fade)
        {
            if (currentObject != null)
            {
                if (fade)
                {
                    EffectFade.Release(currentObject);
                }
                else
                {
                    Destroy(currentObject);
                }
            }

            current = next;
            currentObject = null;
            Transform anchor = weaponHolder != null ? weaponHolder.GetEffectAnchor(AttackPart.Body) : null;
            if (next != null && next.ActiveEffect != null && anchor != null)
            {
                currentObject = Instantiate(next.ActiveEffect, anchor, false);
            }
        }

        // 보호막이 피해를 막음 (모든 화면, 서버 RPC). 몸에 붙여 한 번 낸다
        private void OnShieldBlocked(ItemData data)
        {
            Transform anchor = weaponHolder != null ? weaponHolder.GetEffectAnchor(AttackPart.Body) : null;
            if (data == null || data.BlockEffect == null || anchor == null)
            {
                return;
            }

            GameObject effect = Instantiate(data.BlockEffect, anchor, false);
            Destroy(effect, oneShotLifetime);
        }

        private void OnShockwaveEffectRequested(Vector3 center, int weaponId, AttackSlot slot)
        {
            AttackEntry entry = weaponHolder != null ? weaponHolder.GetAttackEntry(weaponId, slot) : null;
            GameObject prefab = entry != null && entry.Shockwave != null ? entry.Shockwave.VisualPrefab : null;
            PlaySoundAt(entry != null && entry.Shockwave != null ? entry.Shockwave.Sound : null, center);
            if (prefab == null)
            {
                return;
            }

            GameObject effect = Instantiate(prefab, center, Quaternion.identity);
            Destroy(effect, oneShotLifetime);
        }

        // 투사체 발사 (모든 화면, 2026-12-28). 투척은 공격음, 치는 공은 공 치는 소리(공격음은 휘두르기 판정 시작에 이미 났다)
        private void OnProjectileLaunched(int weaponId, AttackSlot slot, Vector3 origin)
        {
            AttackEntry entry = weaponHolder != null ? weaponHolder.GetAttackEntry(weaponId, slot) : null;
            if (entry == null || entry.Projectile == null)
            {
                return;
            }

            if (!entry.Projectile.IsStrikeBall)
            {
                PlaySoundAt(entry.AttackSound, origin);
            }

            PlaySoundAt(entry.Projectile.LaunchSound, origin);
        }

        // 벽 타격 (모든 화면, 서버 RPC, 2026-12-28). 근접은 Wall에 막힌 위치, 투사체는 벽·바닥에 닿은 위치
        private void OnWallHitEffectRequested(Vector3 point, int weaponId, AttackSlot slot)
        {
            PlayWallHit(weaponId, slot, point);
        }

        private void OnProjectileHitWall(int weaponId, AttackSlot slot, Vector3 point)
        {
            PlayWallHit(weaponId, slot, point);
        }

        private void PlayWallHit(int weaponId, AttackSlot slot, Vector3 point)
        {
            AttackEntry entry = weaponHolder != null ? weaponHolder.GetAttackEntry(weaponId, slot) : null;
            if (entry == null)
            {
                return;
            }

            PlaySoundAt(entry.WallHitSound, point);
            if (entry.WallHitEffect != null)
            {
                GameObject effect = Instantiate(entry.WallHitEffect, point, Quaternion.identity);
                Destroy(effect, oneShotLifetime);
            }
        }

        // 돌진이 벽에 막힘 (모든 화면, 서버 RPC, 2026-12-28)
        private void OnWallStunEffectRequested(Vector3 position, int weaponId, AttackSlot slot)
        {
            AttackEntry entry = weaponHolder != null ? weaponHolder.GetAttackEntry(weaponId, slot) : null;
            PlaySoundAt(entry != null ? entry.WallStunSound : null, position);
        }

        // 아이템 효과가 적용된 순간 (모든 화면, 서버 RPC, 2026-12-28). 몸에 붙여 한 번 낸다
        private void OnItemApplied(ItemData data)
        {
            Transform anchor = weaponHolder != null ? weaponHolder.GetEffectAnchor(AttackPart.Body) : null;
            if (data == null)
            {
                return;
            }

            // 획득음 (2026-12-30, claude/ItemPickupSoundRequest.md). 이펙트가 없는 아이템(공격력 증가, 보호막)도 소리는 난다
            PlaySound(data.ApplySound, anchor);

            if (data.ApplyEffect == null || anchor == null)
            {
                return;
            }

            GameObject effect = Instantiate(data.ApplyEffect, anchor, false);
            Destroy(effect, oneShotLifetime);
        }

        // 소리 한 번 (공간음). 비어 있으면 아무것도 하지 않는다
        private void PlaySound(SoundCue cue, Transform at)
        {
            PlaySoundAt(cue, at != null ? at.position : transform.position);
        }

        private static void PlaySoundAt(SoundCue cue, Vector3 position)
        {
            if (cue == null)
            {
                return;
            }

            SoundManager sound = SoundManager.Instance;
            if (sound != null)
            {
                sound.PlaySfxAt(cue, position);
            }
        }
    }
}
