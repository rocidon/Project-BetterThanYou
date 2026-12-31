using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// State에 진입할 때, 지정한 Layer(기본값 UpperAction)의 Weight를 진입 Transition 진행도에 맞춰 targetWeight로 서서히 바꾼다.
    /// 상체 콤보 도중 전신 Base Layer State(지상 특수 공격)가 시작될 때, 진입 Transition 동안 UpperAction Weight를 0으로 내려
    /// 상체 동작이 전신 동작으로 자연스럽게 넘어가도록 하는 용도다.
    /// Animator 파라미터만으로 결정되므로 모든 피어에서 각자 로컬로 계산되며, 네트워크 동기화는 하지 않는다.
    /// Weight가 이미 targetWeight(0)라면 눈에 보이는 변화는 없다.
    /// </summary>
    public class LayerWeightFadeOnEnterBehaviour : StateMachineBehaviour
    {
        /// <summary>Weight를 바꿀 대상 Layer 이름.</summary>
        [SerializeField] private string targetLayerName = "UpperAction";

        /// <summary>진입 Transition이 끝났을 때의 최종 Weight.</summary>
        [SerializeField] private float targetWeight = 0f;

        private float startWeight;
        private int targetLayer = -1;

        /// <summary>
        /// 대상 Layer와 시작 Weight를 기록한다. Transition 없이 바로 진입한 경우에는 즉시 targetWeight로 설정한다.
        /// </summary>
        public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
        {
            targetLayer = animator.GetLayerIndex(targetLayerName);
            if (targetLayer < 0)
            {
                return;
            }

            startWeight = animator.GetLayerWeight(targetLayer);
            if (!animator.IsInTransition(layerIndex))
            {
                animator.SetLayerWeight(targetLayer, targetWeight);
            }
        }

        /// <summary>
        /// 이 State로 들어오는 Transition 중에는 진행도에 따라 Weight를 보간하고, 그 외에는 targetWeight를 유지한다.
        /// </summary>
        public override void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
        {
            if (targetLayer < 0)
            {
                return;
            }

            if (animator.IsInTransition(layerIndex) && animator.GetNextAnimatorStateInfo(layerIndex).fullPathHash == stateInfo.fullPathHash)
            {
                float t = animator.GetAnimatorTransitionInfo(layerIndex).normalizedTime;
                animator.SetLayerWeight(targetLayer, Mathf.Lerp(startWeight, targetWeight, Mathf.Clamp01(t)));
            }
            else
            {
                animator.SetLayerWeight(targetLayer, targetWeight);
            }
        }
    }
}
