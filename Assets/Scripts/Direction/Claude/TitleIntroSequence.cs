using UnityEngine;
using UnityEngine.Playables;

namespace ClaudeScript
{
    /// <summary>
    /// Title 인트로 하나(연출 묶음 하나)의 재생 정보.
    /// Timeline 재생, UI 등장 시점, 마지막 대기 구간 반복을 맡는다.
    /// 흐름 전체(뽑기, Skip, UI, BGM)는 TitleIntroDirector가 정한다.
    /// </summary>
    [RequireComponent(typeof(PlayableDirector))]
    public class TitleIntroSequence : MonoBehaviour
    {
        [Tooltip("이 시각(초)에 UI 등장(I'M 로고)과 BGM이 시작된다.")]
        [SerializeField] private double uiStartTime = 8.0;

        [Tooltip("Timeline 끝에 닿으면 이 시각으로 돌아가 마지막 대기 동작을 반복한다. UI 등장 시점보다 뒤이고 카메라가 고정된 구간이어야 한다.")]
        [SerializeField] private double loopStartTime = 11.5;

        private PlayableDirector director;

        public double UiStartTime => uiStartTime;
        public double Time => Director.time;

        private PlayableDirector Director
        {
            get
            {
                if (director == null) director = GetComponent<PlayableDirector>();
                return director;
            }
        }

        /// <summary>처음부터 재생한다.</summary>
        public void PlayFromStart()
        {
            Director.time = 0;
            Director.Play();
        }

        /// <summary>마지막 대기 구간으로 바로 보내고 그 자리에서 반복 재생한다 (Skip, 두 번째 입장).</summary>
        public void JumpToEnd()
        {
            if (Director.state != PlayState.Playing) Director.Play();
            Director.time = loopStartTime;
            Director.Evaluate();
        }

        private void LateUpdate()
        {
            if (Director.state != PlayState.Playing) return;
            double end = Director.duration;
            if (end <= loopStartTime) return;
            // Timeline 끝에 닿으면 대기 구간 처음으로 되돌린다.
            if (Director.time >= end - 0.02)
            {
                Director.time = loopStartTime;
                Director.Evaluate();
            }
        }
    }
}
