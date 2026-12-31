using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// State에서 빠져나갈 때, 해당 State가 속한 Layer의 Weight를 지정한 값으로 설정한다.
    /// 평소에는 Weight 0으로 두고 동작 중에만 1로 쓰는 Layer(예: UpperAction)의 마무리 처리에 사용한다.
    /// 다음 State의 Tag가 keepWeightTag와 같으면(예: 콤보 다음 타) Weight를 되돌리지 않는다.
    /// Weight를 1로 올리는 시점은 이 스크립트의 책임이 아니다.
    /// </summary>
    public class LayerWeightOnExitBehaviour : StateMachineBehaviour
    {
        [SerializeField] private float exitWeight = 0f;
        [SerializeField] private string keepWeightTag = "Attack";

        public override void OnStateExit(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
        {
            // OnStateExit is called when the transition ends, so the current state is the next state.
            if (!string.IsNullOrEmpty(keepWeightTag) && animator.GetCurrentAnimatorStateInfo(layerIndex).IsTag(keepWeightTag))
            {
                return;
            }
            animator.SetLayerWeight(layerIndex, exitWeight);
        }
    }
}
