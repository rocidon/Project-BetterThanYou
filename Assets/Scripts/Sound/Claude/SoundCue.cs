using UnityEngine;

namespace ClaudeScript
{
    /// <summary>BGM인지 효과음인지. 설정 창의 MUSIC / EFFECTS 볼륨 중 어느 것을 따를지 정한다.</summary>
    public enum SoundChannel
    {
        Effects,
        Music
    }

    /// <summary>
    /// 소리 하나의 등록 데이터 (2026-12-27, claude/SoundSystem.md).
    /// 사운드 에셋 담당이 만들고, 쓰는 쪽(무기 DataSet, UI, SceneMusic)이 칸에 넣어 SoundManager에 넘긴다.
    /// </summary>
    [CreateAssetMenu(menuName = "Claude/Sound Cue", fileName = "SC_NewSound")]
    public class SoundCue : ScriptableObject
    {
        [Tooltip("재생할 클립. 여러 개면 재생할 때마다 하나를 랜덤으로 고른다")]
        [SerializeField] private AudioClip[] clips;

        [Tooltip("Effects = 효과음(EFFECTS 볼륨), Music = BGM(MUSIC 볼륨, 한 번에 하나만)")]
        [SerializeField] private SoundChannel channel = SoundChannel.Effects;

        [Range(0f, 1f)]
        [SerializeField] private float volume = 1f;

        [Tooltip("재생할 때마다 이 범위에서 피치를 고른다. 같은 소리가 반복될 때 덜 기계적으로 들린다")]
        [SerializeField] private float pitchMin = 1f;
        [SerializeField] private float pitchMax = 1f;

        [Tooltip("반복 재생. BGM은 보통 켜고, 한 번 나오는 곡(승리·패배)과 효과음은 끈다")]
        [SerializeField] private bool loop;

        [Header("공간음 (효과음 전용)")]
        [Tooltip("켜면 위치를 넘긴 재생(PlaySfxAt)에서 그 위치에서 들린다. 끄면 화면 전체음")]
        [SerializeField] private bool spatial = true;
        [Tooltip("이 거리까지는 소리가 줄지 않는다 (m)")]
        [SerializeField] private float minDistance = 2f;
        [Tooltip("이 거리에서 가장 작아진다 (m)")]
        [SerializeField] private float maxDistance = 30f;

        [Header("겹침 제한 (효과음 전용)")]
        [Tooltip("같은 소리를 다시 재생하기까지 최소 간격(초). 0 = 제한 없음. 광선처럼 0.2초마다 맞는 소리에 쓴다")]
        [SerializeField] private float cooldown;
        [Tooltip("같은 소리가 동시에 울릴 수 있는 수. 0 = 제한 없음")]
        [SerializeField] private int maxInstances;

        public SoundChannel Channel { get { return channel; } }
        public float Volume { get { return volume; } }
        public bool Loop { get { return loop; } }
        public bool Spatial { get { return spatial; } }
        public float MinDistance { get { return Mathf.Max(0.01f, minDistance); } }
        public float MaxDistance { get { return Mathf.Max(MinDistance, maxDistance); } }
        public float Cooldown { get { return Mathf.Max(0f, cooldown); } }
        public int MaxInstances { get { return Mathf.Max(0, maxInstances); } }
        public bool HasClips
        {
            get
            {
                if (clips == null) return false;
                foreach (var c in clips) if (c != null) return true;
                return false;
            }
        }

        /// <summary>재생할 클립 하나(랜덤). 없으면 null.</summary>
        public AudioClip PickClip()
        {
            if (clips == null || clips.Length == 0) return null;
            int start = Random.Range(0, clips.Length);
            for (int i = 0; i < clips.Length; i++)
            {
                var c = clips[(start + i) % clips.Length];
                if (c != null) return c;
            }
            return null;
        }

        public float PickPitch()
        {
            float min = Mathf.Min(pitchMin, pitchMax);
            float max = Mathf.Max(pitchMin, pitchMax);
            return Mathf.Max(0.01f, Random.Range(min, max));
        }
    }
}
