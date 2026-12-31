using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// Scene이 시작되면 지정한 BGM을 재생한다 (2026-12-27, claude/SoundSystem.md). Title 등에 하나 둔다.
    /// Scene이 사라질 때 그 곡이 아직 BGM이면 멈춘다(SoundManager는 Scene이 바뀌어도 남으므로).
    /// </summary>
    public class SceneMusic : MonoBehaviour
    {
        [Tooltip("이 Scene의 BGM (Music 채널 SoundCue). 비어 있으면 아무것도 하지 않는다")]
        [SerializeField] private SoundCue music;
        [SerializeField] private float fadeIn = 0.5f;
        [Tooltip("Scene이 사라질 때 이 곡을 멈출지")]
        [SerializeField] private bool stopOnDestroy = true;
        [SerializeField] private float fadeOut = 0.5f;

        private void Start()
        {
            if (music == null) return;
            var manager = SoundManager.Instance;
            if (manager != null) manager.PlayMusic(music, fadeIn);
        }

        private void OnDestroy()
        {
            if (!stopOnDestroy || music == null) return;
            var manager = SoundManager.Existing; // 정리 중에 새로 만들지 않는다
            if (manager != null) manager.StopMusicIf(music, fadeOut);
        }
    }
}
