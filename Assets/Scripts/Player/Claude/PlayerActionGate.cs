using UnityEngine;

namespace ClaudeScript
{
    // 서버: Player가 지금 어떤 행동을 할 수 있는지 한곳에서 판단한다.
    // 행동하는 쪽(Combat, Movement, PlayerInteraction)은 Can... 만 묻는다. 조건이 늘어나면(피격 중 등) 이 클래스만 고친다.
    // 현재 조건
    // - 사망(HP 0): 모든 행동 불가 (사용자 결정)
    // - 피격 경직 중(Player.IsHitStunned, 경직 시간 = 무적 시간): 모든 행동 불가 (사용자 결정)
    // - 공격 중: 재공격, 점프, 회전, 상호작용 불가. 이동은 그 공격의 canMove(DataSet)에 따른다 (지상 특수 등 전신 공격은 이동 불가)
    //   예외: 콤보 입력 구간(현재 타의 판정이 끝난 뒤 comboInputTime초)에는 콤보 다음 타와 지상 특수(마무리)를 허용한다 (CanComboAttack)
    // - 재장전 중(투척 무기): 공격과 재장전 불가. 이동, 점프, 회전, 상호작용은 된다 (2026-12-25)
    // - 경직(Player.IsStunned, 돌진이 벽에 닿음): 모든 행동 불가. 피격 경직과 달리 무적은 아니다 (2026-12-25)
    // - 공격 중 이동 속도: 그 공격의 moveSpeedMultiplier (MoveSpeedMultiplier)
    // - 광선을 쏘는 동안(레이저 헬멧): 공격 중으로 친다. 회전만 허용한다(몸이 카메라를 따라 돈다) (2026-12-25)
    // - 매치 카운트다운 중(GameMatchRuler.IsActionLocked): 이동, 점프, 회전, 상호작용 불가. 카메라 둘러보기는 된다.
    //   공격은 PlayerCombat의 매치 상태 검사가 막는다 (claude/MatchActionLockRequest.md, 2026-12-26)
    public class PlayerActionGate : MonoBehaviour
    {
        [SerializeField] private Player player;
        [SerializeField] private PlayerAnimator blendAnimator;
        [SerializeField] private PlayerWeaponHolder weaponHolder; // 현재 공격의 canMove

        public bool IsDead { get { return player != null && player.HealthPoint <= 0f; } }
        public bool IsHitReacting { get { return player != null && (player.IsHitStunned || player.IsStunned); } }
        // 광선을 쏘는 동안도 공격 중이다 (시간은 클립이 아니라 BeamData가 정한다, 2026-12-25)
        // 스텝 이동이 끝난 뒤 Animator가 스텝 State를 빠져나오는 동안은 공격 중이 아니다 (2026-12-28, 스텝 후 딜레이 제거)
        private bool IsAttacking { get { return (blendAnimator != null && blendAnimator.IsAttacking && !IsStepRecovering) || IsBeamActive; } }
        private bool IsStepRecovering { get { return weaponHolder != null && weaponHolder.IsStepRecovering; } }
        private bool IsBeamActive { get { return weaponHolder != null && weaponHolder.IsBeamActive; } }
        private bool IsReloading { get { return weaponHolder != null && weaponHolder.IsReloading; } }
        private bool AttackAllowsMove { get { return weaponHolder == null || weaponHolder.CurrentAttackCanMove; } }

        // Dead or hit stun blocks everything
        private bool IsIncapacitated { get { return IsDead || IsHitReacting; } }

        // 매치 카운트다운 중. 언제 막는지는 Ruler가 정한다. Ruler가 없는 Scene(SampleScene)에서는 false (2026-12-26)
        private bool IsMatchLocked { get { return GameMatchRuler.Instance != null && GameMatchRuler.Instance.IsActionLocked; } }

        public bool CanAttack { get { return !IsIncapacitated && !IsAttacking && !IsReloading; } } // 새 공격 시작 (콤보 1타, 특수, 점프 공격)
        public bool CanComboAttack { get { return !IsIncapacitated && !IsReloading && blendAnimator != null && blendAnimator.IsInComboWindow; } } // 콤보 다음 타, 콤보 마무리 특수
        // 지상 콤보 도중(판정 중 포함)에 콤보 취소 공격(글러브 스텝)을 쓸 수 있는지 (2026-12-25)
        public bool CanCancelCombo { get { return !IsIncapacitated && !IsReloading && !IsBeamActive && blendAnimator != null && blendAnimator.CurrentComboStep > 0 && IsAttacking; } }
        public bool CanJump { get { return !IsIncapacitated && !IsMatchLocked && !IsAttacking; } }
        public bool CanInteract { get { return !IsIncapacitated && !IsMatchLocked && !IsAttacking; } }
        // 광선을 쏘는 동안은 몸이 카메라를 따라 돈다 (조준이 카메라를 따라가므로, 2026-12-25)
        // 공격 항목의 followCamera가 켜진 공격(글러브 콤보·스텝)도 몸이 카메라를 따라 돈다 (2026-12-25)
        public bool CanRotate { get { return !IsIncapacitated && !IsMatchLocked && (!IsAttacking || IsBeamActive || AttackFollowsCamera); } }
        private bool AttackFollowsCamera { get { return weaponHolder != null && weaponHolder.CurrentAttackFollowsCamera; } }
        public bool CanMove { get { return !IsIncapacitated && !IsMatchLocked && (!IsAttacking || AttackAllowsMove); } }
        // 이동 불가 공격(canMove 끔) 중: 이동 입력을 무시한다. 공중이면 점프 관성은 그대로 둔다 (PlayerMovement, 2026-12-25)
        public bool IsAttackInputLocked { get { return !IsIncapacitated && IsAttacking && !AttackAllowsMove; } }
        public float MoveSpeedMultiplier { get { return IsAttacking && weaponHolder != null ? weaponHolder.CurrentAttackMoveSpeedMultiplier : 1f; } }
    }
}
