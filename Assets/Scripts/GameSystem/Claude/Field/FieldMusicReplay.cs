using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// 필드 BGM을 라운드(매치) 카운트다운이 시작될 때마다 다시 튼다 (2026-12-30, claude/FieldBGMRequest.md).
    /// 결과 화면의 승리·패배 곡이 같은 Music 채널을 쓰므로, Restart나 다음 라운드에서 필드 곡으로 되돌리기 위함이다.
    /// Scene 시작 재생은 SceneMusic이 맡는다. 같은 곡이 이미 나오고 있으면 PlayMusic이 아무것도 하지 않으므로 처음부터 다시 시작되지 않는다.
    /// 필드 Scene의 SceneMusic 오브젝트에 함께 붙이고, music에는 SceneMusic과 같은 Cue를 넣는다.
    /// </summary>
    public class FieldMusicReplay : MonoBehaviour
    {
        [Tooltip("필드 BGM (SceneMusic.music과 같은 Cue)")]
        [SerializeField] private SoundCue music;
        [SerializeField] private float fadeIn = 0.5f;

        private GameClient subscribed;

        private void Start()
        {
            subscribed = GameClient.Instance;
            if (subscribed == null)
            {
                Debug.LogWarning("[FieldMusicReplay] GameClient not found. Field BGM will not replay on countdown.");
                return;
            }
            subscribed.CountdownStarted += OnCountdownStarted;
        }

        private void OnDestroy()
        {
            if (subscribed != null) subscribed.CountdownStarted -= OnCountdownStarted;
            subscribed = null;
        }

        private void OnCountdownStarted(float seconds)
        {
            if (music == null) return;
            var manager = SoundManager.Instance;
            if (manager != null) manager.PlayMusic(music, fadeIn);
        }
    }
}
