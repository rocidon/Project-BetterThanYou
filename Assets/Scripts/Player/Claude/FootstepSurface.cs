using UnityEngine;

namespace ClaudeScript
{
    // 바닥 재질 표시 (2026-12-30, 발소리). 바닥 Collider(또는 그 부모)에 붙이고 그 바닥에서 낼 발소리 Cue를 넣는다.
    // 없는 바닥은 PlayerFootstepSound.defaultFootstep을 쓴다. 판정·이동에는 영향이 없다.
    public class FootstepSurface : MonoBehaviour
    {
        [SerializeField] private SoundCue footstep; // SC_Footstep_Rock / SC_Footstep_Dirt / SC_Footstep_Metal

        public SoundCue Footstep { get { return footstep; } }
    }
}
