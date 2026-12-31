using UnityEngine;

namespace ClaudeScript
{
    // 걷는 동안 발소리 (2026-12-30, claude/FootstepSoundPlan.md A안).
    // Base Layer가 Movement State이고 땅에 있으면, 그 State의 재생 위치(한 바퀴 0~1)가 발이 닿는 지점을 지날 때 그 발 위치에서 소리를 낸다.
    // 모든 화면에서 돈다. Animator 값은 NetworkAnimator로 이미 맞춰지므로 네트워크를 쓰지 않는다.
    // 소리: 발밑 바닥에 FootstepSurface가 있으면 그 Cue, 없으면 defaultFootstep.
    // Player Prefab의 Y Bot (1) (Animator와 같은 오브젝트)에 둔다.
    [RequireComponent(typeof(Animator))]
    public class PlayerFootstepSound : MonoBehaviour
    {
        [SerializeField] private SoundCue defaultFootstep; // 바닥에 FootstepSurface가 없을 때 (SC_Footstep_Rock)
        [SerializeField] private string movementStateName = "Movement";

        [Header("Foot contact (한 바퀴 안의 위치 0~1, Kevin Walk01 클립에서 잰 값)")]
        [SerializeField] private float leftFootContact = 0.89f; // 앞·옆 걸음
        [SerializeField] private float rightFootContact = 0.35f;
        [SerializeField] private float backLeftFootContact = 0.57f; // 뒤 걸음 (MoveY가 backwardThreshold보다 작을 때)
        [SerializeField] private float backRightFootContact = 0.13f;
        [SerializeField] private float backwardThreshold = -0.5f;

        [Header("Surface")]
        [SerializeField] private LayerMask surfaceLayerMask = 136; // Ground + Wall (PlayerMovement.groundLayerMask와 같음)
        [SerializeField] private float surfaceProbeDistance = 0.6f; // 발 위 0.3 m에서 아래로

        private Animator animator;
        private Transform leftFoot;
        private Transform rightFoot;
        private int movementHash;
        private int speedHash;
        private int groundedHash;
        private int moveYHash;
        private bool hasPrevious;
        private float previousPhase;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            movementHash = Animator.StringToHash(movementStateName);
            speedHash = Animator.StringToHash("Speed");
            groundedHash = Animator.StringToHash("IsGrounded");
            moveYHash = Animator.StringToHash("MoveY");
            if (animator != null && animator.isHuman)
            {
                leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            }
        }

        private void Update()
        {
            if (animator == null || animator.runtimeAnimatorController == null || !IsWalking())
            {
                hasPrevious = false;
                return;
            }

            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            float phase = state.normalizedTime - Mathf.Floor(state.normalizedTime);
            if (!hasPrevious)
            {
                previousPhase = phase;
                hasPrevious = true;
                return;
            }

            bool backward = animator.GetFloat(moveYHash) < backwardThreshold;
            if (Crossed(previousPhase, phase, backward ? backLeftFootContact : leftFootContact))
            {
                PlayStep(leftFoot);
            }
            if (Crossed(previousPhase, phase, backward ? backRightFootContact : rightFootContact))
            {
                PlayStep(rightFoot);
            }
            previousPhase = phase;
        }

        private bool IsWalking()
        {
            if (animator.IsInTransition(0) || !animator.GetBool(groundedHash) || animator.GetFloat(speedHash) <= 0.01f)
            {
                return false;
            }
            return animator.GetCurrentAnimatorStateInfo(0).shortNameHash == movementHash;
        }

        // 지난 위치 → 지금 위치 사이에 point를 지났는지 (한 바퀴를 넘어간 경우 포함)
        private static bool Crossed(float from, float to, float point)
        {
            if (to >= from)
            {
                return point > from && point <= to;
            }
            return point > from || point <= to;
        }

        private void PlayStep(Transform foot)
        {
            Vector3 position = foot != null ? foot.position : transform.position;
            SoundCue cue = GetSurfaceCue(position);
            SoundManager sound = SoundManager.Instance;
            if (cue != null && sound != null)
            {
                sound.PlaySfxAt(cue, position);
            }
        }

        // 발밑 바닥의 FootstepSurface (Collider 또는 부모). 없으면 기본 발소리
        private SoundCue GetSurfaceCue(Vector3 footPosition)
        {
            Vector3 origin = new Vector3(footPosition.x, transform.position.y + 0.3f, footPosition.z);
            RaycastHit hit;
            if (Physics.Raycast(origin, Vector3.down, out hit, surfaceProbeDistance, surfaceLayerMask, QueryTriggerInteraction.Ignore))
            {
                FootstepSurface surface = hit.collider.GetComponentInParent<FootstepSurface>();
                if (surface != null && surface.Footstep != null)
                {
                    return surface.Footstep;
                }
            }
            return defaultFootstep;
        }
    }
}
