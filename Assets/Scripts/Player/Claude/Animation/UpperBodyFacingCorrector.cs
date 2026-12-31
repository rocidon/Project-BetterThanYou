using System.Collections.Generic;
using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// 상체가 캐릭터 정면(+ 공격 클립 본래의 골반 회전)을 향하도록 척추 회전을 보정하는 컴포넌트.
    /// <para>
    /// 횡이동(Strafe) 걷기 클립은 골반을 이동 방향으로 약 90° 회전시키고, 머리만 반대로 돌려 정면을 바라본다.
    /// 골반 방향을 그대로 따라가는 상체 클립은 옆을 보게 되므로, 아래 두 경우에 척추를 회전시켜 골반 Yaw 를 목표 각도로 맞춘다.
    /// </para>
    /// <list type="number">
    /// <item><description>
    /// 상체 공격: UpperAction 레이어가 활성화된 동안. 목표 각도는 현재 재생 중인 공격 클립을 단독(전신)으로 재생했을 때의 골반 Yaw 이며,
    /// 에디터에서 미리 구운 <see cref="AttackPelvisYawData"/> 에서 정규화 시간으로 조회한다(데이터가 없으면 0°).
    /// </description></item>
    /// <item><description>
    /// 무기별 상체 대기·이동 클립: UpperBody 레이어의 Idle/Movement 에서 기본 상체 클립(이름이 <c>Upper</c> 로 시작) 대신
    /// 무기 클립(Override)이 재생되는 동안. 그 클립에는 걷기 클립의 척추 역회전이 없으므로 목표 0°(정면)로 맞춘다.
    /// 기본 상체 클립만 재생될 때는 보정하지 않으므로 다른 무기의 동작은 바뀌지 않는다.
    /// </description></item>
    /// </list>
    /// <para>
    /// Animator 평가가 끝난 뒤 포즈를 수정해야 하므로 LateUpdate 에서 실행한다.
    /// 모든 피어가 동일한 애니메이션 상태로부터 같은 포즈를 계산하므로 별도의 네트워크 동기화는 필요 없다.
    /// </para>
    /// <para>
    /// 보정 값은 의도적으로 스무딩하지 않고 레이어 Weight 와 클립 블렌드 Weight 를 그대로 따른다.
    /// Weight 가 0 으로 즉시 돌아가면 상체는 이미 머리가 정면을 향하는 걷기 포즈로 복귀하므로,
    /// 보정을 서서히 줄이면 오히려 상체가 과회전하게 된다.
    /// </para>
    /// </summary>
    /// <remarks>
    /// 공격 판정(AttackTracker)이 LateUpdate 에서 손 위치를 읽으므로, 보정이 먼저 끝나도록 실행 순서를 앞당긴다.
    /// </remarks>
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(Animator))]
    public class UpperBodyFacingCorrector : MonoBehaviour
    {
        [Tooltip("보정을 적용할 기준 Animator 레이어 이름. 이 레이어의 Weight 만큼 보정이 적용된다.")]
        [SerializeField] private string targetLayerName = "UpperAction";

        [Tooltip("공격 클립별 골반 Yaw 데이터 (선택). 지정하면 클립 본래의 골반 회전을 목표로 보정하고, 비우면 캐릭터 정면(0°)을 목표로 한다.")]
        [SerializeField] private AttackPelvisYawData pelvisYawData;

        [Tooltip("무기별 상체 대기·이동 클립을 재생하는 Sync 레이어 이름.")]
        [SerializeField] private string upperBodyLayerName = "UpperBody";

        [Tooltip("기본 상체 클립 이름의 접두사. 이 접두사로 시작하지 않는 클립이 Idle/Movement 에서 재생되면 무기 클립으로 보고 정면으로 보정한다.")]
        [SerializeField] private string defaultUpperClipPrefix = "Upper";

        [Tooltip("무기 상체 클립 보정을 적용할 State 이름들 (UpperBody 레이어 기준).")]
        [SerializeField] private string[] overrideCorrectionStates = { "Idle", "Movement" };

        [Tooltip("골반 Yaw 보정의 최대 각도(도). 상체 비틀림이 지나치게 보이면 낮춘다.")]
        [Range(0f, 180f)]
        [SerializeField] private float maxCorrectionAngle = 180f;

        [Tooltip("Spine 본이 담당할 보정 비율 (세 비율은 합이 1이 되도록 정규화된다).")]
        [Range(0f, 1f)]
        [SerializeField] private float spineShare = 0.3f;

        [Tooltip("Chest 본이 담당할 보정 비율 (세 비율은 합이 1이 되도록 정규화된다).")]
        [Range(0f, 1f)]
        [SerializeField] private float chestShare = 0.3f;

        [Tooltip("UpperChest 본이 담당할 보정 비율 (세 비율은 합이 1이 되도록 정규화된다).")]
        [Range(0f, 1f)]
        [SerializeField] private float upperChestShare = 0.4f;

        private Animator animator;
        private int layerIndex = -1;
        private int upperBodyLayerIndex = -1;
        private int[] overrideStateHashes;

        private Transform spine;
        private Transform chest;
        private Transform upperChest;
        private Transform leftUpperLeg;
        private Transform rightUpperLeg;

        private float spineWeight;
        private float chestWeight;
        private float upperChestWeight;

        // 매 프레임 할당을 피하기 위해 재사용하는 클립 정보 버퍼.
        private readonly List<AnimatorClipInfo> clipInfoBuffer = new List<AnimatorClipInfo>(4);

        /// <summary>
        /// Animator, 레이어 인덱스, 보정에 사용할 본을 캐싱한다.
        /// 필요한 레이어나 본이 없으면 경고를 출력하고 컴포넌트를 비활성화한다.
        /// UpperBody 레이어가 없으면 무기 상체 클립 보정만 끈다.
        /// </summary>
        private void Awake()
        {
            animator = GetComponent<Animator>();
            layerIndex = animator.GetLayerIndex(targetLayerName);
            upperBodyLayerIndex = animator.GetLayerIndex(upperBodyLayerName);

            if (layerIndex < 0 || animator.avatar == null || !animator.avatar.isHuman)
            {
                Debug.LogWarning("[UpperBodyFacingCorrector] '" + targetLayerName + "' 레이어가 없거나 Humanoid Avatar 가 아니어서 비활성화합니다.", this);
                enabled = false;
                return;
            }

            overrideStateHashes = new int[overrideCorrectionStates != null ? overrideCorrectionStates.Length : 0];
            for (int i = 0; i < overrideStateHashes.Length; i++)
            {
                overrideStateHashes[i] = Animator.StringToHash(overrideCorrectionStates[i]);
            }

            spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            upperChest = animator.GetBoneTransform(HumanBodyBones.UpperChest);
            leftUpperLeg = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            rightUpperLeg = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);

            spineWeight = spineShare;
            chestWeight = chestShare;
            upperChestWeight = upperChestShare;

            // 없는 본의 비율은 부모 본으로 넘긴다.
            if (upperChest == null)
            {
                chestWeight += upperChestWeight;
                upperChestWeight = 0f;
            }

            if (chest == null)
            {
                spineWeight += chestWeight;
                chestWeight = 0f;
            }

            if (spine == null || leftUpperLeg == null || rightUpperLeg == null)
            {
                Debug.LogWarning("[UpperBodyFacingCorrector] Spine 또는 UpperLeg 본을 찾을 수 없어 비활성화합니다.", this);
                enabled = false;
            }
        }

        /// <summary>
        /// Animator 평가 이후 척추를 회전시킨다.
        /// UpperAction(공격) 레이어가 덮는 비율 w 만큼은 공격 목표 각도로,
        /// 나머지(1 - w) 중 무기 상체 클립이 재생되는 비율만큼은 정면(0°)으로 맞춘다.
        /// </summary>
        private void LateUpdate()
        {
            float attackWeight = animator.GetLayerWeight(layerIndex);
            float overrideWeight = (1f - Mathf.Clamp01(attackWeight)) * EvaluateOverrideWeight();

            if (attackWeight <= 0.001f && overrideWeight <= 0.001f)
            {
                return;
            }

            Vector3 up = transform.up;
            Vector3 hipLine = Vector3.ProjectOnPlane(rightUpperLeg.position - leftUpperLeg.position, up);
            if (hipLine.sqrMagnitude < 1e-6f)
            {
                return;
            }

            float pelvisYaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(transform.right, up), hipLine, up);

            float correction = 0f;
            if (attackWeight > 0.001f)
            {
                float targetYaw = EvaluateTargetYaw();
                correction += Mathf.Clamp(Mathf.DeltaAngle(pelvisYaw, targetYaw), -maxCorrectionAngle, maxCorrectionAngle) * attackWeight;
            }

            if (overrideWeight > 0.001f)
            {
                correction += Mathf.Clamp(Mathf.DeltaAngle(pelvisYaw, 0f), -maxCorrectionAngle, maxCorrectionAngle) * overrideWeight;
            }

            float sum = spineWeight + chestWeight + upperChestWeight;
            if (sum <= 0f)
            {
                return;
            }

            // 부모 본부터 적용한다.
            ApplyRotation(spine, correction * (spineWeight / sum), up);
            ApplyRotation(chest, correction * (chestWeight / sum), up);
            ApplyRotation(upperChest, correction * (upperChestWeight / sum), up);
        }

        /// <summary>
        /// UpperBody 레이어의 Idle/Movement 에서 기본 상체 클립이 아닌 클립(무기 Override)이 차지하는 블렌드 비율(0~1)을 구한다.
        /// 전환 중이면 현재/다음 상태의 비율을 전환 진행도로 보간한다. 대상 State 가 아니면 그 쪽은 0 이다.
        /// </summary>
        private float EvaluateOverrideWeight()
        {
            if (upperBodyLayerIndex < 0 || string.IsNullOrEmpty(defaultUpperClipPrefix))
            {
                return 0f;
            }

            float layerWeight = upperBodyLayerIndex == 0 ? 1f : animator.GetLayerWeight(upperBodyLayerIndex);
            if (layerWeight <= 0.001f)
            {
                return 0f;
            }

            AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(upperBodyLayerIndex);
            float cur = 0f;
            if (IsOverrideState(current.shortNameHash))
            {
                animator.GetCurrentAnimatorClipInfo(upperBodyLayerIndex, clipInfoBuffer);
                cur = NonDefaultClipWeight(clipInfoBuffer);
            }

            if (!animator.IsInTransition(upperBodyLayerIndex))
            {
                return cur * layerWeight;
            }

            AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(upperBodyLayerIndex);
            float nxt = 0f;
            if (IsOverrideState(next.shortNameHash))
            {
                animator.GetNextAnimatorClipInfo(upperBodyLayerIndex, clipInfoBuffer);
                nxt = NonDefaultClipWeight(clipInfoBuffer);
            }

            float t = animator.GetAnimatorTransitionInfo(upperBodyLayerIndex).normalizedTime;
            return Mathf.Lerp(cur, nxt, t) * layerWeight;
        }

        private bool IsOverrideState(int shortNameHash)
        {
            for (int i = 0; i < overrideStateHashes.Length; i++)
            {
                if (overrideStateHashes[i] == shortNameHash)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 클립 정보 중 기본 상체 클립(접두사로 시작)이 아닌 클립들의 Weight 합을 구한다.
        /// </summary>
        private float NonDefaultClipWeight(List<AnimatorClipInfo> clips)
        {
            float total = 0f;
            float nonDefault = 0f;
            for (int i = 0; i < clips.Count; i++)
            {
                AnimationClip clip = clips[i].clip;
                float w = clips[i].weight;
                total += w;
                if (clip != null && !clip.name.StartsWith(defaultUpperClipPrefix, System.StringComparison.Ordinal))
                {
                    nonDefault += w;
                }
            }

            return total > 0f ? Mathf.Clamp01(nonDefault / total) : 0f;
        }

        /// <summary>
        /// 대상 레이어에서 재생 중인 클립의 본래 골반 Yaw 를 구한다.
        /// 전환 중이면 현재/다음 상태의 값을 전환 진행도로 보간하고, 한쪽만 값이 있으면 그 값을, 둘 다 없으면 0° 를 사용한다.
        /// </summary>
        private float EvaluateTargetYaw()
        {
            if (pelvisYawData == null)
            {
                return 0f;
            }

            AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(layerIndex);
            animator.GetCurrentAnimatorClipInfo(layerIndex, clipInfoBuffer);
            float curYaw;
            bool hasCur = TryEvaluate(clipInfoBuffer, current.normalizedTime, out curYaw);

            if (!animator.IsInTransition(layerIndex))
            {
                return hasCur ? curYaw : 0f;
            }

            AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(layerIndex);
            animator.GetNextAnimatorClipInfo(layerIndex, clipInfoBuffer);
            float nextYaw;
            bool hasNext = TryEvaluate(clipInfoBuffer, next.normalizedTime, out nextYaw);

            if (hasCur && hasNext)
            {
                float t = animator.GetAnimatorTransitionInfo(layerIndex).normalizedTime;
                return Mathf.LerpAngle(curYaw, nextYaw, t);
            }

            if (hasCur)
            {
                return curYaw;
            }

            return hasNext ? nextYaw : 0f;
        }

        /// <summary>
        /// 클립 정보 중 Weight 가 가장 큰 클립의 골반 Yaw 를 데이터에서 조회한다.
        /// </summary>
        private bool TryEvaluate(List<AnimatorClipInfo> clips, float normalizedTime, out float yaw)
        {
            yaw = 0f;
            if (clips.Count == 0)
            {
                return false;
            }

            int best = 0;
            for (int i = 1; i < clips.Count; i++)
            {
                if (clips[i].weight > clips[best].weight)
                {
                    best = i;
                }
            }

            return pelvisYawData.TryEvaluate(clips[best].clip, normalizedTime, out yaw);
        }

        private static void ApplyRotation(Transform bone, float angle, Vector3 axis)
        {
            if (bone == null)
            {
                return;
            }

            bone.rotation = Quaternion.AngleAxis(angle, axis) * bone.rotation;
        }
    }
}
