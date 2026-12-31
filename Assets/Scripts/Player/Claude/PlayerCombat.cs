using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ClaudeScript
{
    public class PlayerCombat : PlayerInputBase
    {
        private bool IsInit = false;
        [Header("NetWorkBridge")]
        [SerializeField] private PlayerCombatNetworkBridge combatBridge;        

        [Header("Actions")]
        [SerializeField] private InputActionReference attackInputAction;
        [SerializeField] private InputAction attackAction;
        [SerializeField] private InputActionReference specialAttackInputAction; // right click
        private InputAction specialAttackAction;
        [SerializeField] private InputActionReference reloadInputAction; // R: 투척 무기 재장전 (미리 채우기)
        private InputAction reloadAction;

        [Header("Equip Weapon")]
        [SerializeField] private PlayerWeaponHolder weaponHolder;

        [Header("Component")]
        [SerializeField] private PlayerAnimator playerBlendAnimator;

        // Server: an air attack was used in this airtime (2026-12-30). One air attack per jump (jump attack or jump special). Reset on landing
        private bool airAttackUsed;
        [SerializeField] private PlayerActionGate actionGate; // death / attack gate (server)

        public void Initialize()
        {
            SetInstanceAction(ref attackAction, attackInputAction);
            combatBridge.Initialize(this);

            attackAction.performed += OnAttack;
            if (specialAttackInputAction != null)
            {
                SetInstanceAction(ref specialAttackAction, specialAttackInputAction);
                if (specialAttackAction != null)
                {
                    specialAttackAction.performed += OnSpecialAttack;
                }
            }
            if (reloadInputAction != null)
            {
                SetInstanceAction(ref reloadAction, reloadInputAction);
                if (reloadAction != null)
                {
                    reloadAction.performed += OnReload;
                }
            }
            IsInit = true;

            weaponHolder.Initialize();
        }

        // Despawn: 입력 연결을 끊는다 (2026-12-28). PlayerInput의 액션이 Player보다 오래 남아, 끊지 않으면 Title로 나갔다 다시 들어올 때 파괴된 Player의 처리기가 불린다
        public override void OnNetworkDespawn()
        {
            if (attackAction != null)
            {
                attackAction.performed -= OnAttack;
            }

            if (specialAttackAction != null)
            {
                specialAttackAction.performed -= OnSpecialAttack;
            }

            if (reloadAction != null)
            {
                reloadAction.performed -= OnReload;
            }

            IsInit = false;
            base.OnNetworkDespawn();
        }

        private void OnAttack(InputAction.CallbackContext context)
        {
            if(!IsInit)
            {
                return;
            }

            if(!IsOwner)
            {
                return;
            }

            combatBridge.RequestAttack();
        }

        private void OnSpecialAttack(InputAction.CallbackContext context)
        {
            if (!IsInit || !IsOwner)
            {
                return;
            }

            combatBridge.RequestSpecialAttack();
        }

        private void OnReload(InputAction.CallbackContext context)
        {
            if (!IsInit || !IsOwner)
            {
                return;
            }

            combatBridge.RequestReload();
        }

        // Server: reload (R). Same conditions as starting an attack (not dead, hit stun, attacking or reloading)
        public void ReloadEvent()
        {
            if (!IsServer)
            {
                return;
            }

            if (actionGate != null && !actionGate.CanAttack)
            {
                return;
            }

            weaponHolder?.StartReload();
        }

        //Business Logic
        // Server: landing clears the air attack (2026-12-30)
        private void Update()
        {
            if (IsServer && airAttackUsed && playerBlendAnimator != null && !playerBlendAnimator.IsAirborne)
            {
                airAttackUsed = false;
            }
        }

        public void AttackEvent()
        {
            if(!IsServer)
            {
                return;
            }

            //1. 공격 가능 여부 검사
            if (GameMatchRuler.Instance != null &&
                GameMatchRuler.Instance.State != ClaudeScript.MatchState.InProgress)
            {
                // Match is not in progress (waiting or ended). Ignore attack.
                Debug.Log($"Attack ignored. Match state: {GameMatchRuler.Instance.State}");
                return;
            }


            // Airborne: jump attack only (once). Ground combo window is not used in the air (no ground <-> air link)
            if (playerBlendAnimator != null && playerBlendAnimator.IsAirborne)
            {
                if (!airAttackUsed && (actionGate == null || actionGate.CanAttack) && weaponHolder != null && weaponHolder.HasJumpAttack
                    && weaponHolder.CanUse(AttackSlot.JumpAttack))
                {
                    airAttackUsed = true;
                    weaponHolder.PrepareJumpAttack();
                    playerBlendAnimator.PlayJumpAttack();
                }

                return;
            }

            // Action gate: start a combo (step 1) when not attacking, or go to the next step inside the combo window.
            // Any other input (attacking, dead, hit stun, last step) is dropped. Not kept for later
            int step;
            int comboCount = weaponHolder != null ? weaponHolder.ComboCount : 1;
            // The combo window is checked first: it can last after the attack returned to Empty (CanAttack is true then)
            if (actionGate != null && actionGate.CanComboAttack && playerBlendAnimator != null
                && playerBlendAnimator.CurrentComboStep < comboCount)
            {
                step = playerBlendAnimator.CurrentComboStep + 1;
            }
            else if (actionGate == null || actionGate.CanAttack)
            {
                step = 1;
            }
            else
            {
                return;
            }

            // Throw attacks need ammo (and not reloading)
            if (weaponHolder != null && !weaponHolder.CanUse((AttackSlot)(step - 1)))
            {
                return;
            }

            //2. 애니메이션 재생
            weaponHolder?.PrepareComboAttack(step);
            playerBlendAnimator?.PlayAttack(step);
        }

        // Server: special attack (right click). Independent of the combo: only when not attacking.
        // A weapon without a special attack ignores it
        public void SpecialAttackEvent()
        {
            if (!IsServer)
            {
                return;
            }

            if (GameMatchRuler.Instance != null &&
                GameMatchRuler.Instance.State != ClaudeScript.MatchState.InProgress)
            {
                return;
            }

            // Airborne: jump special only (once)
            if (playerBlendAnimator != null && playerBlendAnimator.IsAirborne)
            {
                if (!airAttackUsed && (actionGate == null || actionGate.CanAttack) && weaponHolder != null && weaponHolder.HasJumpSpecialAttack
                    && weaponHolder.CanUse(AttackSlot.JumpSpecial))
                {
                    airAttackUsed = true;
                    weaponHolder.PrepareJumpSpecialAttack();
                    playerBlendAnimator.PlayJumpSpecial();
                }

                return;
            }

            // Ground special: alone (not attacking), or as the finisher of a combo (inside the combo window).
            // After a special nothing links (CanComboAttack is false after a special)
            // A special that cancels the combo (glove step) can also come out in the middle of a ground combo hit
            bool canCancel = actionGate != null && weaponHolder != null && weaponHolder.SpecialCancelsCombo && actionGate.CanCancelCombo;
            if (actionGate != null && !actionGate.CanAttack && !actionGate.CanComboAttack && !canCancel)
            {
                return;
            }

            if (weaponHolder == null || !weaponHolder.HasSpecialAttack || !weaponHolder.CanUse(AttackSlot.Special))
            {
                return;
            }

            weaponHolder.PrepareSpecialAttack();
            playerBlendAnimator?.PlaySpecialAttack();
        }
        

    }
}
