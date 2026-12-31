using Unity.Netcode;
using UnityEngine;

namespace ClaudeScript
{
    public class Player : NetworkBehaviour, IRuntimeData, IHurtTarget, IMatchPlayer
    {
        // >> : ReadData
        public float HealthPoint { get { return healthPoint.Value; } }

        // Max HP = DataSet value (same asset on every machine). For UI
        public float MaxHealthPoint { get { return playerDataSet != null ? playerDataSet.HealthPoint : 0f; } }

        public float MagicalPoint { get { return magicalPoint.Value; } }

        public float Speed { get { return currentSpeed; } }
        public float JumpForce { get { return playerDataSet != null ? playerDataSet.JumpForce : 0f; } } // DataSet value (jump up speed)
        public Vector3 Direction { get { return movementDirection; } }

        // << : ReadData

        [Header("Data")]
        [SerializeField] private PlayerDataSet playerDataSet;

        [Header("RunTimeData")] //필드 생성 시 생성되있게 설정하고 값에 대한 초기화는 생성 이후 하는 것으로
        [SerializeField] private NetworkVariable<float> healthPoint = new NetworkVariable<float>(
                0,
                NetworkVariableReadPermission.Everyone,
                NetworkVariableWritePermission.Server 
                );
        [SerializeField] private NetworkVariable<float> magicalPoint = new NetworkVariable<float>(
                0,
                NetworkVariableReadPermission.Everyone, 
                NetworkVariableWritePermission.Server 
                );
        [SerializeField] private float currentSpeed = 0;
        [SerializeField] private Vector3 movementDirection = Vector3.zero;

        private NetworkVariable<bool> isDataInitialized = new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
            );
         
        [Header("Components")]
        [SerializeField] private PlayerMovement playerMovement;
        [SerializeField] private PlayerAnimator playerBlendAnimator;
        [SerializeField] private PlayerCombat playerCombat;
        [SerializeField] private PlayerHurtBoxManager playerHurtBoxManager;
        [SerializeField] private PlayerCameraController playerCameraController;
        [SerializeField] private PlayerInteraction playerInteraction;
        [SerializeField] private PlayerProjectileLauncher projectileLauncher; // thrown projectiles vanish when this Player dies or the match restarts
        [SerializeField] private PlayerWeaponHolder weaponHolder; // stagger resistance of the current weapon / move (2026-12-26). Falls back to a child search

        [Header("Component NetWork Bridges")]
        [SerializeField] private PlayerMovementNetworkBridge playerMovementBridge;

        [Header("Hit Reaction")]
        // Stagger (2026-12-26, WeaponDesign.md "경직"): stagger power >= resistance -> stun. diff = power - resistance
        // stun = min(baseStunTime + stunPerDiff * diff, maxStunTime), invincible = stun + invincibleExtraTime
        [SerializeField] private float baseStunTime = 0.5f; // sec. Stun when power == resistance
        [SerializeField] private float stunPerDiff = 0.1f; // sec per 1 diff
        [SerializeField] private float maxStunTime = 1.5f; // sec
        [SerializeField] private float invincibleExtraTime = 0.1f; // invincibility lasts this much longer than the stun
        [SerializeField] private float knockbackSpeed = 4.0f; // m/s. Horizontal push away from the weapon (also when not staggered)
        private float hitStunEndTime = 0f; // server only
        private float hitInvincibleEndTime = 0f; // server only

        // Server: true during hit stun. All actions blocked (action gate)
        public bool IsHitStunned { get { return Time.time < hitStunEndTime; } }

        // Server: hit invincibility after a stagger (stun + 0.1 s). Every attack passes, beams included
        public bool IsHitInvincible { get { return Time.time < hitInvincibleEndTime; } }

        // Server: stun without invincibility (a dash hit a wall, 2026-12-25). All actions blocked, but this Player can still be hit
        private float stunEndTime = 0f;
        public bool IsStunned { get { return Time.time < stunEndTime; } }

        // Server: invincible (glove step start, 2026-12-25). Every attack passes, beams included (unlike hit-stun invincibility)
        private float invincibleEndTime = 0f;
        public bool IsInvincible { get { return Time.time < invincibleEndTime; } }

        public void ApplyInvincible(float duration)
        {
            if (!IsServer || duration <= 0f)
            {
                return;
            }

            invincibleEndTime = Mathf.Max(invincibleEndTime, Time.time + duration);
        }

        // Server: parry (unarmed special, 2026-12-25). Frontal attacks during the window are parried: no damage, no reaction.
        // The parried attack counts as a hit on this Player, so the rest of that swing does not hit again (projectile vanishes).
        private ParryData activeParry;
        public bool IsParrying { get { return activeParry != null; } }

        // Server: a parry succeeded. Counter effects subscribe here later (only melee counters: ParryInfo.CanCounter)
        public event System.Action<ParryInfo> Parried;

        public void BeginParry(ParryData data)
        {
            if (!IsServer || data == null || healthPoint.Value <= 0f)
            {
                return;
            }

            activeParry = data;
        }

        public void EndParry()
        {
            activeParry = null;
        }

        // Server: the end event is skipped when the motion is cut (hit from behind, death). Close the window when the attack state is left
        private void Update()
        {
            if (activeParry != null && (playerBlendAnimator == null || !playerBlendAnimator.IsAttacking))
            {
                activeParry = null;
            }
        }

        // Server: true if this hit is parried (window open and the attack came from the front)
        private bool TryParry(HurtContact contact, DamageTax damageTax)
        {
            if (activeParry == null)
            {
                return false;
            }

            // Where the attack came from: projectiles by travel direction, others by source position (melee hit point base, beam origin, shockwave center)
            Vector3 toSource = damageTax.TravelDirection.sqrMagnitude > 0f ? -damageTax.TravelDirection : contact.SourcePosition - transform.position;
            toSource.y = 0f;
            Vector3 forward = transform.forward;
            forward.y = 0f;
            if (toSource.sqrMagnitude > 0.0001f && forward.sqrMagnitude > 0.0001f && Vector3.Angle(forward, toSource) > activeParry.FrontAngle * 0.5f)
            {
                return false; // side or back
            }

            ParryInfo info = new ParryInfo();
            info.Attacker = damageTax.Attacker;
            info.Kind = damageTax.Kind;
            info.SourcePosition = contact.SourcePosition;
            Debug.Log($"[Player] {OwnerClientId} parried {info.Kind} (counter {info.CanCounter})");
            if (Parried != null) Parried(info);
            SendHitEffect(contact, damageTax, true);
            return true;
        }

        // All screens: a hit landed on this Player (or was parried). Effect spawners subscribe (2026-12-25)
        public event System.Action<HitEffectInfo> HitEffectRequested;

        // Server: tell every screen where this hit landed
        private void SendHitEffect(HurtContact contact, DamageTax damageTax, bool parried)
        {
            Vector3 point = contact.Point != Vector3.zero ? contact.Point : (contact.HurtBox != null ? contact.HurtBox.transform.position : transform.position);
            ulong attackerId = damageTax.Attacker != null ? damageTax.Attacker.NetworkObjectId : ulong.MaxValue;
            HitEffectRpc(point, (int)damageTax.Kind, damageTax.WeaponId, (int)damageTax.Slot, parried, attackerId);
        }

        [Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Unreliable)]
        private void HitEffectRpc(Vector3 point, int kind, int weaponId, int slot, bool parried, ulong attackerId)
        {
            HitEffectInfo info = new HitEffectInfo();
            info.Point = point;
            info.Kind = (AttackKind)kind;
            info.WeaponId = weaponId;
            info.Slot = (AttackSlot)slot;
            info.Parried = parried;
            info.AttackerObjectId = attackerId;
            if (HitEffectRequested != null) HitEffectRequested(info);
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            // 서버에서 피격 대상 목록에 등록한다. (무기 판정은 서버에서만 수행)
            if (IsServer)
            {
                if (DetectSystem.Instance != null)
                {
                    DetectSystem.Instance.RegisterHurtTarget(this);
                }
                else
                {
                    Debug.LogWarning("DetectSystem이 씬에 없어 피격 대상으로 등록하지 못했습니다.");
                }
            }

            // Server: HP changes drive the Animator IsDead
            if (IsServer)
            {
                healthPoint.OnValueChanged += OnHealthChangedServer;
            }

            InitializeComponents();
            if (!IsOwner) return;
            Debug.Log($"Client ID : {OwnerClientId} 가 접속하여 초기화를 실시합니다.");
            Initialize();
            Debug.Log($"Client ID : {OwnerClientId} 가 접속하여 초기화를 완료하였습니다.");
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer && DetectSystem.Instance != null)
            {
                DetectSystem.Instance.UnregisterHurtTarget(this);
            }

            if (IsServer)
            {
                healthPoint.OnValueChanged -= OnHealthChangedServer;
            }

            base.OnNetworkDespawn();
        }

        private void Initialize()
        {
            isDataInitialized.OnValueChanged += AfterSetDataInitialize;

            if(isDataInitialized.Value)
            {
                DataInit();
            }
            else
            {
                RequestInitialDataRpc();
            }

            currentSpeed = 0;
        }

        [Rpc(
            SendTo.Server,
            InvokePermission = RpcInvokePermission.Owner,
            Delivery = RpcDelivery.Reliable
            )]
        private void RequestInitialDataRpc()
        {
            if(!IsServer)
            {
                return;
            }
            InitNetVariable(ref healthPoint, playerDataSet.HealthPoint);
            InitNetVariable(ref magicalPoint, playerDataSet.MagicalPoint);

            isDataInitialized.Value = true;

            if (GameMatchRuler.Instance != null)
            {
                GameMatchRuler.Instance.RegisterReadyPlayer(this);
            }
            else
            {
                Debug.LogWarning("GameMatchRuler not found in scene. Skip match registration.");
            }
        }

        // Server only. Reset HP/MP to DataSet values. Called by GameMatchRuler on match restart.
        public void ResetRuntimeData()
        {
            if (!IsServer)
            {
                return;
            }
            InitNetVariable(ref healthPoint, playerDataSet.HealthPoint);
            InitNetVariable(ref magicalPoint, playerDataSet.MagicalPoint);
            hitStunEndTime = 0f;
            hitInvincibleEndTime = 0f;
            stunEndTime = 0f;
            if (projectileLauncher != null) projectileLauncher.ClearAll();
        }

        private void InitializeComponents()
        {
            playerMovementBridge.Init(this);
            playerMovement.Initialize(playerMovementBridge, this, this);
            playerBlendAnimator?.Init(this);    
            playerCombat.Initialize();
            playerCameraController?.Initialize();
            playerInteraction?.Initialize();
        }

        private void AfterSetDataInitialize(bool previous, bool current)
        {
            if(current)
            {
                DataInit();
            }
        }

        private void DataInit()
        {
            if (GameClient.Instance == null)
            {
                Debug.LogWarning("GameClient not found in scene. Skip client initialize.");
                return;
            }
            GameClient.Instance.RegisterLocalPlayer(this);
        }

        private void InitNetVariable<T>(ref NetworkVariable<T> NetValue, T value)
        {
            NetValue.Value = value;
        }

        public void SetHealth(float value)
        {
            healthPoint.Value = Mathf.Max(0, healthPoint.Value + value);

            //PlayReactionRpc();
            //ReactionHealthPoint?.Invoke();
            //0됬을 때 처리 
        }

        public void SetMagical(float value)
        {
            
        }

        public void SetSpeed(float speed)
        {
            currentSpeed = speed;            
        }

        public void SetAccelerator(float accel)
        {
            currentSpeed += accel;
            //Debug.Log($"Before Cal Speed {currentSpeed}");
            float maxSpeed = GetMaxMoveSpeed(); // 기본 최대 속도 + 무기 보너스 (2026-12-28)
            currentSpeed = currentSpeed - ((int)(currentSpeed / maxSpeed) * (currentSpeed % maxSpeed));
            /*
             0.9 / 1.1f
             
            1.0 - 0.9 = 0.1

            0.9 - (0.9 / 5.0 * 0.9 % 5.0) = 0.9 - (0 * 0.9) = 0.9 - 0

            1.1 - (1.1 / 5.0 * 1.1 % 5.0) = 1.1 - ( 1 * 0.1 ) =  1.0

            7.4 - (7.4 / 5.0 * 7.4 % 5.0) = 7.4 - (1 * 2.4) = 5.0

            13.4 - (13.4 / 5.0 * 13.4 % 5.0) = 13.4 - (2 *3.4) = 13.4 - 6.4 = 7.0;

            7.11 - (7.11 / 5.0 * 7.11 % 5.0) = 7.11 - (1 * 2.11) = 5.0
             
             */



            //currentSpeed -= (currentSpeed % playerDataSet.MaxSpeed);
        }

        // Server. 판정만 한다 (데미지 없음). 궤적을 따라 가장 먼저 닿은 부위를 HurtBoxManager가 고른다.
        // Invincible during hit stun: no contact, so the attack passes through (treated as a miss).
        public bool TryGetContact(AttackSweepData sweepData, out HurtContact contact)
        {
            contact = new HurtContact();

            // 피격 무적 (광선 포함, 2026-12-26 광선 예외 제거)
            if (IsInvincible || IsHitInvincible)
            {
                return false;
            }

            if (!playerHurtBoxManager.TryGetContact(sweepData, out contact))
            {
                return false;
            }

            contact.SourcePosition = sweepData.CurrentPose.Center;
            return true;
        }

        // Server. 범위 판정 (충격파). 판정만 한다. 무적(경직) 중이면 접촉 없음
        public bool TryGetAreaContact(Vector3 center, float radius, out HurtContact contact)
        {
            contact = new HurtContact();

            if (IsHitInvincible || IsInvincible)
            {
                return false;
            }

            if (!playerHurtBoxManager.TryGetAreaContact(center, radius, out contact))
            {
                return false;
            }

            contact.SourcePosition = center;
            return true;
        }

        // Server. AttackTracker가 순서와 막힘을 정한 뒤 부른다.
        public void ApplyHit(HurtContact contact, DamageTax damageTax)
        {
            if (TryParry(contact, damageTax))
            {
                return; // 공격 흘리기 (2026-12-25)
            }

            Debug.Log($"{OwnerClientId} 가 {contact.HurtBox.HurtName}쪽에 피해를 입었습니다.!!!");
            TakeDamage(contact.HurtBox.GetDamage(damageTax));
            SendHitEffect(contact, damageTax, false);

            // Stagger check: the attack's stagger power against this Player's resistance at this moment (2026-12-26)
            float resistance = GetStaggerResistance();
            bool staggered = damageTax.StaggerPower >= resistance;
            Debug.Log($"[Player] {OwnerClientId} stagger power {damageTax.StaggerPower} vs resistance {resistance}: {(staggered ? "stun" : "no stun")}");
            OnHitApplied(contact.SourcePosition, damageTax.KnockbackSpeed, staggered ? GetStunTime(damageTax.StaggerPower - resistance) : 0f, !IsComboContinuation(damageTax));
        }

        // 지금 들고 있는 무기 (경직 저항, 콤보 수). 없으면 자식에서 찾는다
        public PlayerWeaponHolder WeaponHolder
        {
            get
            {
                if (weaponHolder == null)
                {
                    weaponHolder = GetComponentInChildren<PlayerWeaponHolder>();
                }
                return weaponHolder;
            }
        }

        // 콤보의 마지막 타가 아닌 근접 공격이면 true (2026-12-29). 이 피격은 무적을 주지 않아 같은 콤보의 다음 타가 들어간다. 마지막 타는 원래대로 무적
        private static bool IsComboContinuation(DamageTax damageTax)
        {
            if (damageTax.Kind != AttackKind.Melee || damageTax.Attacker == null)
            {
                return false;
            }

            if (damageTax.Slot != AttackSlot.Combo1 && damageTax.Slot != AttackSlot.Combo2)
            {
                return false;
            }

            PlayerWeaponHolder holder = damageTax.Attacker.WeaponHolder;
            return holder != null && (int)damageTax.Slot + 1 < holder.ComboCount;
        }

        // 고정 속도 이동 (2026-12-28): 최대 이동 속도로 바로 맞춘다
        public void SetSpeedToMax()
        {
            currentSpeed = GetMaxMoveSpeed();
        }

        // 최대 이동 속도 = Player 데이터 MaxSpeed + 장착 무기의 moveSpeedBonus (2026-12-28, 글러브 2.5)
        private float GetMaxMoveSpeed()
        {
            if (weaponHolder == null)
            {
                weaponHolder = GetComponentInChildren<PlayerWeaponHolder>();
            }

            float bonus = weaponHolder != null ? weaponHolder.CurrentMoveSpeedBonus : 0f;
            return Mathf.Max(0.1f, playerDataSet.MaxSpeed + bonus);
        }

        // Server: resistance of the current weapon (and move, while attacking)
        private float GetStaggerResistance()
        {
            if (weaponHolder == null)
            {
                weaponHolder = GetComponentInChildren<PlayerWeaponHolder>();
            }

            return weaponHolder != null ? weaponHolder.CurrentStaggerResistance : 0f;
        }

        // Stun time from diff (>= 0). 0 -> 0.5 s, +0.1 s per 1, max 1.5 s
        private float GetStunTime(float diff)
        {
            return Mathf.Min(baseStunTime + stunPerDiff * Mathf.Max(0f, diff), maxStunTime);
        }

        // Server. Stun without damage or invincibility (a dash hit a wall). Plays the Hit motion and cancels the attack
        public void ApplyStun(float duration)
        {
            if (!IsServer || duration <= 0f || healthPoint.Value <= 0f)
            {
                return;
            }

            stunEndTime = Mathf.Max(stunEndTime, Time.time + duration);
            playerBlendAnimator?.PlayHit(duration);
        }

        // Server. After damage. Staggered (stunTime > 0): hit stun, invincibility (stun + 0.1 s), Hit trigger (cancels the attack).
        // Not staggered (stunTime 0): damage only. The current action goes on, no invincibility, no knockback (user decision 2026-12-31, was: knockback in both cases 2026-12-26).
        // No reaction if this hit was the killing blow (IsDead is set from the HP change).
        // knockbackOverride: knockback start speed of this attack (m/s). 0 = default knockbackSpeed
        // grantInvincible: false면 경직만 주고 피격 무적은 주지 않는다 (콤보 중간 타, 2026-12-29)
        private void OnHitApplied(Vector3 sourcePosition, float knockbackOverride, float stunTime, bool grantInvincible = true)
        {
            if (healthPoint.Value <= 0f)
            {
                return;
            }

            if (stunTime > 0f)
            {
                hitStunEndTime = Time.time + stunTime;
                hitInvincibleEndTime = grantInvincible ? Time.time + stunTime + invincibleExtraTime : Time.time;
                activeParry = null; // hit from the side or back cuts the parry
                playerBlendAnimator?.PlayHit(stunTime);
            }

            // 경직이 걸린 피격만 넉백한다 (2026-12-31 사용자 결정: 경직 없으면 데미지만)
            if (stunTime <= 0f)
            {
                return;
            }

            Vector3 away = transform.position - sourcePosition;
            away.y = 0f;
            if (away.sqrMagnitude < 0.0001f)
            {
                away = -transform.forward;
            }
            playerMovement?.ApplyKnockback(away.normalized * (knockbackOverride > 0f ? knockbackOverride : knockbackSpeed));
        }

        // Server: HP 0 -> IsDead true, HP restored (match restart) -> false
        private void OnHealthChangedServer(float previous, float current)
        {
            if (current <= 0f)
            {
                hitStunEndTime = 0f;
                hitInvincibleEndTime = 0f;
                stunEndTime = 0f;
                if (projectileLauncher != null) projectileLauncher.ClearAll(); // thrower died: projectiles in flight vanish
            }
            playerBlendAnimator?.SetDead(current <= 0f);
        }

        // Test only (PlayerHitTest). Same as a weapon hit from the front, without the hurtbox check.
        public void TestHit(float damage)
        {
            if (!IsServer)
            {
                return;
            }

            if (IsHitInvincible)
            {
                Debug.Log("[HitTest] Ignored: invincible (hit stun)");
                return;
            }

            if (healthPoint.Value <= 0f)
            {
                return;
            }

            Debug.Log($"[HitTest] Client {OwnerClientId} test hit ({damage})");
            TakeDamage(damage);
            OnHitApplied(transform.position + transform.forward, 0f, 1f); // test: always a 1 s stun
        }

        // Server: the only place where damage lowers HP. Shield (item) absorbs first; stagger and knockback are not affected (2026-12-27)
        private PlayerItemEffects itemEffects;
        private void TakeDamage(float damage)
        {
            if (itemEffects == null)
            {
                itemEffects = GetComponentInChildren<PlayerItemEffects>();
            }

            if (itemEffects != null)
            {
                damage = itemEffects.AbsorbDamage(damage);
            }

            if (damage > 0f)
            {
                SetHealth(-damage);
            }
        }

        public void SetDirection(Vector3 direction)
        {
            movementDirection = direction;
        }

        public void AddDirection(Vector3 direction)
        {
            movementDirection += direction;
            movementDirection.Normalize();
        }

        public void RegisterHealthChanged(NetworkVariable<float>.OnValueChangedDelegate eventHandler)
        {
            healthPoint.OnValueChanged -= eventHandler;
            healthPoint.OnValueChanged += eventHandler;
        }
    }
}

