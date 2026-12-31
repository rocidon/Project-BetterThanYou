using UnityEngine;
using Unity.Netcode;

namespace ClaudeScript
{
    public class PlayerAnimator : NetworkBehaviour
    {
        [Header("Component")]
        [SerializeField] private Animator playerAnimator;
        [SerializeField] private PlayerNetworkAnimator networkAnimator;        

        [Header("TempWeapon")]
        [SerializeField] private PlayerWeaponHolder weaponHolder;
        [SerializeField] private AttackTracker attackTracker; // attack judgment tracking (server, refactor stage 2)
        [SerializeField] private PlayerProjectileLauncher projectileLauncher; // throw attacks (server, OnThrowProjectile)
        private IReadOnlyRuntimeData playerRuntimeData;


        // >> : Parameters
        private static readonly int paramVelcotiy = Animator.StringToHash("Speed");
        private static readonly int paramRight = Animator.StringToHash("MoveX");
        private static readonly int paramForward = Animator.StringToHash("MoveY");
        private static readonly int triggerAttack = Animator.StringToHash("Attack"); // combo step 1
        private static readonly int triggerAttack2 = Animator.StringToHash("Attack2"); // combo step 2
        private static readonly int triggerAttack3 = Animator.StringToHash("Attack3"); // combo step 3
        private static readonly int triggerSpecialAttack = Animator.StringToHash("SpecialAttack"); // right click (ground, full body)
        private static readonly int triggerJumpAttack = Animator.StringToHash("JumpAttack"); // air left click (full body)
        private static readonly int triggerJumpSpecial = Animator.StringToHash("JumpSpecial"); // air right click (full body)
        private const int BaseLayer = 0;
        private bool hasJumpAttackParam; // parameters exist only after the Animator update. Checked once so missing ones are skipped silently
        private bool hasJumpSpecialParam;
        private static readonly int triggerParryRelease = Animator.StringToHash("ParryRelease"); // counter after a melee parry: leave Special now (2026-12-27, claude/ParryReleaseRequest.md)
        private bool hasParryReleaseParam;
        private static readonly int triggerJump = Animator.StringToHash("Jump");
        private static readonly int paramGrounded = Animator.StringToHash("IsGrounded");
        private static readonly int triggerHit = Animator.StringToHash("Hit");
        private static readonly int paramDead = Animator.StringToHash("IsDead");
        private static readonly int paramHitSpeed = Animator.StringToHash("HitSpeed"); // Hit state speed: motion ends with the stun (2026-12-26, HitStunMotionRequest)
        private static readonly int paramStepping = Animator.StringToHash("IsStepping"); // true while a step dash runs: Special holds its pose (2026-12-26, glove step)
        private static readonly int paramBeaming = Animator.StringToHash("IsBeaming"); // true while a beam charges or fires: Special/JumpSpecial hold their pose (2026-12-26, claude/LaserHelmetRequest.md)
        private bool isDeadApplied = false; // server only
        private int currentComboStep = 0; // server: combo step of the last attack (0 = none or special)
        private bool attackTrackingDone = false; // server: stop event of the current attack arrived (combo window opens)
        private float attackTrackingDoneTime = 0f; // server: when the stop event arrived

        [Header("Combo")]
        [SerializeField] private float comboInputTime = 0.2f; // seconds after the attack's stop event during which the next combo input is accepted (all weapons)

        private int upperActionLayer;
        private const string AttackTag = "Attack"; // Tag of attack states (UpperAction layer)
        // << : Parameters

        public void Init(IReadOnlyRuntimeData data)
        {
            playerRuntimeData = data;
            upperActionLayer = playerAnimator.GetLayerIndex("UpperAction");
            hasJumpAttackParam = HasParameter(triggerJumpAttack);
            hasJumpSpecialParam = HasParameter(triggerJumpSpecial);
            hasParryReleaseParam = HasParameter(triggerParryRelease);
            if (weaponHolder != null)
            {
                weaponHolder.WeaponChanged += OnWeaponChanged;
            }
        }

        // Weapon swap ends the combo (the next weapon starts from step 1)
        private void OnWeaponChanged()
        {
            attackTrackingDone = false;
        }

        // Server: true while an attack is requested or playing. Read from the Animator every time (no flag to get stuck).
        // 1) Attack trigger not consumed yet  2) current state has the Attack tag  3) transitioning into an Attack-tag state
        public bool IsAttacking
        {
            get
            {
                if (HasPendingAttackTrigger())
                {
                    return true;
                }

                // Full-body attacks (ground special, jump attacks) are in the Base Layer
                if (IsAttackStateOn(BaseLayer))
                {
                    return true;
                }

                if (playerAnimator.GetCurrentAnimatorStateInfo(upperActionLayer).IsTag(AttackTag))
                {
                    return true;
                }

                return playerAnimator.IsInTransition(upperActionLayer)
                    && playerAnimator.GetNextAnimatorStateInfo(upperActionLayer).IsTag(AttackTag);
            }
        }

        // Server: combo step of the last attack (1~3). 0 after a special attack
        public int CurrentComboStep { get { return currentComboStep; } }

        // Server: combo window = from the current combo attack's stop event, for comboInputTime seconds.
        // Not tied to the clip length: the window can last after the attack returned to Empty (Empty -> Attack2/Attack3 exists)
        public bool IsInComboWindow
        {
            get
            {
                if (currentComboStep < 1 || !attackTrackingDone || HasPendingAttackTrigger())
                {
                    return false;
                }

                // the attack entry can override the shared time (bat combo 1 = 0.8s, 2026-12-30)
                float window = weaponHolder != null && weaponHolder.CurrentComboInputTime > 0f ? weaponHolder.CurrentComboInputTime : comboInputTime;
                return Time.time <= attackTrackingDoneTime + window;
            }
        }

        private bool HasPendingAttackTrigger()
        {
            return playerAnimator.GetBool(triggerAttack)
                || playerAnimator.GetBool(triggerAttack2)
                || playerAnimator.GetBool(triggerAttack3)
                || playerAnimator.GetBool(triggerSpecialAttack)
                || (hasJumpAttackParam && playerAnimator.GetBool(triggerJumpAttack))
                || (hasJumpSpecialParam && playerAnimator.GetBool(triggerJumpSpecial));
        }

        private bool IsAttackStateOn(int layer)
        {
            if (playerAnimator.GetCurrentAnimatorStateInfo(layer).IsTag(AttackTag))
            {
                return true;
            }

            return playerAnimator.IsInTransition(layer)
                && playerAnimator.GetNextAnimatorStateInfo(layer).IsTag(AttackTag);
        }

        private bool HasParameter(int hash)
        {
            foreach (var parameter in playerAnimator.parameters)
            {
                if (parameter.nameHash == hash)
                {
                    return true;
                }
            }

            return false;
        }

        // Server: not grounded (IsGrounded parameter, set by Movement on the server)
        public bool IsAirborne { get { return !playerAnimator.GetBool(paramGrounded); } }

        private void ResetJumpAttackTriggers()
        {
            if (hasJumpAttackParam)
            {
                networkAnimator.ResetTrigger(triggerJumpAttack);
            }

            if (hasJumpSpecialParam)
            {
                networkAnimator.ResetTrigger(triggerJumpSpecial);
            }
        }

        // Drop attack requests not consumed yet (hit, revive)
        private void ResetAttackTriggers()
        {
            networkAnimator.ResetTrigger(triggerAttack);
            networkAnimator.ResetTrigger(triggerAttack2);
            networkAnimator.ResetTrigger(triggerAttack3);
            networkAnimator.ResetTrigger(triggerSpecialAttack);
            if (hasParryReleaseParam)
            {
                networkAnimator.ResetTrigger(triggerParryRelease);
            }
            ResetJumpAttackTriggers();
        }

        private void Update()
        {
            UpdateHitStop(); // all instances (2026-12-29)
            DetectAttackStateEntered(); // all instances (charge effect)

            if (!IsServer || playerRuntimeData == null)
            {
                return;
            }

            UpdateMovementAnimation();
        }

        // All screens: hit stop (2026-12-29). Freezes this character's animation for duration seconds. Movement and knockback go on
        private float hitStopEndTime;

        public void HitStop(float duration)
        {
            if (duration <= 0f || playerAnimator == null)
            {
                return;
            }

            hitStopEndTime = Mathf.Max(hitStopEndTime, Time.time + duration);
            playerAnimator.speed = 0f;
        }

        private void UpdateHitStop()
        {
            if (hitStopEndTime > 0f && Time.time >= hitStopEndTime)
            {
                hitStopEndTime = 0f;
                if (playerAnimator != null)
                {
                    playerAnimator.speed = 1f;
                }
            }
        }

        private void UpdateMovementAnimation()
        {
            playerAnimator.SetFloat(paramVelcotiy, playerRuntimeData.Speed);
            playerAnimator.SetFloat(paramRight, playerRuntimeData.Direction.x);
            playerAnimator.SetFloat(paramForward, playerRuntimeData.Direction.z);
        }
        // Server: combo attack. step 1 = Attack, 2 = Attack2, 3 = Attack3 (one trigger per step, so the step arrives with the trigger)
        public void PlayAttack(int step = 1)
        {
            if (!IsServer)
            {
                return;
            }

            int trigger = step == 3 ? triggerAttack3 : (step == 2 ? triggerAttack2 : triggerAttack);
            currentComboStep = Mathf.Clamp(step, 1, 3);
            attackTrackingDone = false;

            playerAnimator.SetLayerWeight(upperActionLayer, 1.0f);
            networkAnimator.SetTrigger(trigger); //Network로 안하면 다른 클라이언트에서 정상적으로 동기화되지 않을 수 있음.            
        }

        // Server: special attack (right click). Independent of the combo
        public void PlaySpecialAttack()
        {
            if (!IsServer)
            {
                return;
            }

            currentComboStep = 0;
            attackTrackingDone = false;

            // Special is a full-body state in the Base Layer: do not raise the upper weight (Special's Behaviour fades it out)
            if (hasParryReleaseParam)
            {
                networkAnimator.ResetTrigger(triggerParryRelease); // a release left from before must not cut this one
            }
            networkAnimator.SetTrigger(triggerSpecialAttack);
        }

        // Server: counter after a melee parry. Leaves the Special state now (Animator: ParryRelease trigger).
        // Returns false if the Animator has no ParryRelease yet (then the motion plays to the end as before)
        public bool PlayParryRelease()
        {
            if (!IsServer || !hasParryReleaseParam)
            {
                return false;
            }

            networkAnimator.SetTrigger(triggerParryRelease);
            return true;
        }

        // Server: jump attack (air left click, full body). The upper weight is not touched
        public void PlayJumpAttack()
        {
            if (!IsServer || !hasJumpAttackParam)
            {
                return;
            }

            currentComboStep = 0;
            attackTrackingDone = false;
            networkAnimator.SetTrigger(triggerJumpAttack);
        }

        // Server: jump special (air right click, full body)
        public void PlayJumpSpecial()
        {
            if (!IsServer || !hasJumpSpecialParam)
            {
                return;
            }

            currentComboStep = 0;
            attackTrackingDone = false;
            networkAnimator.SetTrigger(triggerJumpSpecial);
        }

        public void PlayJump()
        {
            if (!IsServer)
            {
                return;
            }

            networkAnimator.SetTrigger(triggerJump);
        }

        public void SetGrounded(bool isGrounded)
        {
            if (!IsServer)
            {
                return;
            }

            playerAnimator.SetBool(paramGrounded, isGrounded);

            // Landing: drop a jump attack trigger still waiting for JumpAir (requested during take-off), or it would fire on the next jump
            if (isGrounded)
            {
                ResetJumpAttackTriggers();
                if (weaponHolder != null) weaponHolder.OnLanded(); // landing shockwave (jump attacks with a shockwave)
            }
        }

        // Server: hit reaction. The Hit trigger also takes UpperAction to Empty (attack canceled).
        // stunDuration: stun time. HitSpeed = 0.9 / (T - 0.1) so the Hit state (exit 0.9 + 0.1 transition) ends with the stun
        public void PlayHit(float stunDuration)
        {
            if (!IsServer)
            {
                return;
            }

            if (playerAnimator != null && HasParameter(paramHitSpeed))
            {
                playerAnimator.SetFloat(paramHitSpeed, 0.9f / (Mathf.Max(stunDuration, 0.2f) - 0.1f)); // set before the trigger
            }

            // The attack clip's stop event does not come after a cancel, so stop the weapon here
            if (attackTracker != null) attackTracker.StopTracking();
            attackTrackingDone = false; // hit ends the combo
            // Drop an attack request not consumed yet, or it would play right after the hit
            ResetAttackTriggers();
            networkAnimator.SetTrigger(triggerHit);
        }

        // Server: HP 0 -> IsDead true. On revive (match restart) clear triggers left over from the death.
        // Server: beam pose hold (IsBeaming). Bool parameters are synced by the NetworkAnimator. Skipped if the parameter is missing
        public void SetBeaming(bool isBeaming)
        {
            if (!IsServer || playerAnimator == null || !HasParameter(paramBeaming))
            {
                return;
            }

            if (playerAnimator.GetBool(paramBeaming) != isBeaming)
            {
                playerAnimator.SetBool(paramBeaming, isBeaming);
            }
        }

        // All instances: whether the step pose hold is on (Animator value synced by NetworkAnimator). Effects read this (glove step afterimage, 2026-12-27)
        public bool IsStepping
        {
            get { return playerAnimator != null && HasParameter(paramStepping) && playerAnimator.GetBool(paramStepping); }
        }

        // Server: step pose hold (IsStepping). Same rules as SetBeaming
        public void SetStepping(bool isStepping)
        {
            if (!IsServer || playerAnimator == null || !HasParameter(paramStepping))
            {
                return;
            }

            if (playerAnimator.GetBool(paramStepping) != isStepping)
            {
                playerAnimator.SetBool(paramStepping, isStepping);
            }
        }

        public void SetDead(bool isDead)
        {
            SetBeaming(false); // death and revive never keep a beam pose
            SetStepping(false);
            if (!IsServer || isDead == isDeadApplied)
            {
                return;
            }

            isDeadApplied = isDead;

            if (isDead)
            {
                if (attackTracker != null) attackTracker.StopTracking(); // attack canceled by death
                attackTrackingDone = false; // death ends the combo
            }
            else
            {
                networkAnimator.ResetTrigger(triggerHit);
                networkAnimator.ResetTrigger(triggerJump);
                ResetAttackTriggers();
            }

            playerAnimator.SetBool(paramDead, isDead);
        }

        // All instances: hit window of an attack clip started / ended (for attack effects, 2026-12-25). Raised by the animation events on every screen
        public event System.Action<AttackSlot> AttackActiveStarted;
        public event System.Action<AttackSlot> AttackActiveEnded;
        private int lastEffectEventFrame = -1; // the same event can come from two layers in one frame (synced layer); raise once
        private int lastEffectEventKey = -1;

        private static readonly int stateAttack = Animator.StringToHash("Attack");
        private static readonly int stateAttack2 = Animator.StringToHash("Attack2");
        private static readonly int stateAttack3 = Animator.StringToHash("Attack3");
        private static readonly int stateSpecial = Animator.StringToHash("Special");
        private static readonly int stateJumpAttack = Animator.StringToHash("JumpAttack");
        private static readonly int stateJumpSpecial = Animator.StringToHash("JumpSpecial");

        // All instances: an attack state was entered (2026-12-26, charge effect). The Animator plays the same states on every screen, so no RPC
        // Checked every frame on all layers: the next state while transitioning, else the current state
        public event System.Action<AttackSlot> AttackStateEntered;
        private int enteredAttackSlot = -1;

        private void DetectAttackStateEntered()
        {
            if (playerAnimator == null)
            {
                return;
            }

            int slot = -1;
            for (int layer = 0; layer < playerAnimator.layerCount && slot < 0; layer++)
            {
                if (playerAnimator.IsInTransition(layer))
                {
                    slot = SlotOfState(playerAnimator.GetNextAnimatorStateInfo(layer).shortNameHash);
                }

                if (slot < 0)
                {
                    slot = SlotOfState(playerAnimator.GetCurrentAnimatorStateInfo(layer).shortNameHash);
                }
            }

            if (slot == enteredAttackSlot)
            {
                return;
            }

            enteredAttackSlot = slot;
            if (slot >= 0 && AttackStateEntered != null)
            {
                AttackStateEntered((AttackSlot)slot);
            }
        }

        private static int SlotOfState(int hash)
        {
            if (hash == stateAttack) return (int)AttackSlot.Combo1;
            if (hash == stateAttack2) return (int)AttackSlot.Combo2;
            if (hash == stateAttack3) return (int)AttackSlot.Combo3;
            if (hash == stateSpecial) return (int)AttackSlot.Special;
            if (hash == stateJumpAttack) return (int)AttackSlot.JumpAttack;
            if (hash == stateJumpSpecial) return (int)AttackSlot.JumpSpecial;
            return -1;
        }

        // Attack slot of the state that plays the clip of this event. false if it is not an attack state
        private static bool TryGetSlot(AnimationEvent animationEvent, out AttackSlot slot)
        {
            int hash = animationEvent != null ? animationEvent.animatorStateInfo.shortNameHash : 0;
            if (hash == stateAttack) { slot = AttackSlot.Combo1; return true; }
            if (hash == stateAttack2) { slot = AttackSlot.Combo2; return true; }
            if (hash == stateAttack3) { slot = AttackSlot.Combo3; return true; }
            if (hash == stateSpecial) { slot = AttackSlot.Special; return true; }
            if (hash == stateJumpAttack) { slot = AttackSlot.JumpAttack; return true; }
            if (hash == stateJumpSpecial) { slot = AttackSlot.JumpSpecial; return true; }
            slot = AttackSlot.Combo1;
            return false;
        }

        private void RaiseEffectEvent(AnimationEvent animationEvent, bool started)
        {
            AttackSlot slot;
            if (!TryGetSlot(animationEvent, out slot))
            {
                return;
            }

            int key = (int)slot * 2 + (started ? 1 : 0);
            if (lastEffectEventFrame == Time.frameCount && lastEffectEventKey == key)
            {
                return;
            }

            lastEffectEventFrame = Time.frameCount;
            lastEffectEventKey = key;
            System.Action<AttackSlot> handler = started ? AttackActiveStarted : AttackActiveEnded;
            if (handler != null) handler(slot);
        }

        private void OnStartAttackTracking(AnimationEvent animationEvent)
        {
            RaiseEffectEvent(animationEvent, true);
            if (!IsServer)
            {
                return;
            }
            if (attackTracker != null) attackTracker.StartTracking();
            if (weaponHolder != null) weaponHolder.OnAttackActiveStart(); // dash starts with the hit window
        }

        // Animation events of the parry clip (unarmed special, 2026-12-25): parry window start / end
        private void OnStartParry()
        {
            if (!IsServer)
            {
                return;
            }

            if (weaponHolder != null) weaponHolder.OnParryStart();
        }

        private void OnStopParry()
        {
            if (!IsServer)
            {
                return;
            }

            if (weaponHolder != null) weaponHolder.OnParryEnd();
        }

        // Animation event of throw clips: the moment the projectile leaves the hand
        private void OnThrowProjectile()
        {
            if (!IsServer)
            {
                return;
            }

            if (projectileLauncher != null) projectileLauncher.FirePending();
        }

        // Animation event (all instances): hold the weapon in the left hand until the attack ends (bat special finish, 2026-12-26)
        private void OnSwapWeaponToLeftHand()
        {
            if (weaponHolder != null) weaponHolder.SwapWeaponToLeftHand();
        }

        private void OnStopAttackTracking(AnimationEvent animationEvent)
        {
            RaiseEffectEvent(animationEvent, false);
            if (!IsServer)
            {
                return;
            }

            attackTrackingDone = true; // combo window opens
            attackTrackingDoneTime = Time.time;
            if (attackTracker != null) attackTracker.StopTracking();
            if (weaponHolder != null) weaponHolder.OnAttackActiveEnd(); // a landing shockwave that came before the slam fires now
        }

    }
}
