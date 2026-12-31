using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// 지금 들리는 소리의 저음 세기에 맞춰 대상의 크기를 키웠다 줄인다 (스피커 울림 연출).
    /// AudioListener의 출력을 읽기만 하며 사운드 시스템은 건드리지 않는다.
    /// 소리가 없으면 움직이지 않는다.
    /// </summary>
    public class MusicPulse : MonoBehaviour
    {
        [Tooltip("크기를 바꿀 대상. 비어 있으면 이 오브젝트.")]
        [SerializeField] private Transform[] targets;

        [Tooltip("가장 클 때 커지는 비율 (0.06 = 6%).")]
        [SerializeField] private float maxScale = 0.06f;

        [SerializeField] private float bandMinHz = 40f;
        [SerializeField] private float bandMaxHz = 150f;

        [Tooltip("커지는 데 걸리는 시간(초).")]
        [SerializeField] private float attack = 0.05f;

        [Tooltip("돌아오는 데 걸리는 시간(초).")]
        [SerializeField] private float release = 0.25f;

        [Tooltip("이보다 작은 세기(0~1)는 무시한다.")]
        [Range(0f, 1f)]
        [SerializeField] private float threshold = 0.15f;

        private const int SampleCount = 512;
        private readonly float[] spectrum = new float[SampleCount];
        private Vector3[] baseScales;
        private float level;
        private float peak = 0.0001f;

        private void OnEnable()
        {
            if (targets == null || targets.Length == 0) targets = new[] { transform };
            baseScales = new Vector3[targets.Length];
            for (int i = 0; i < targets.Length; i++)
                baseScales[i] = targets[i] != null ? targets[i].localScale : Vector3.one;
            level = 0f;
        }

        private void OnDisable()
        {
            if (baseScales == null) return;
            for (int i = 0; i < targets.Length; i++)
                if (targets[i] != null) targets[i].localScale = baseScales[i];
        }

        private void Update()
        {
            AudioListener.GetSpectrumData(spectrum, 0, FFTWindow.BlackmanHarris);
            float hzPerBin = AudioSettings.outputSampleRate * 0.5f / SampleCount;
            int from = Mathf.Clamp(Mathf.FloorToInt(bandMinHz / hzPerBin), 0, SampleCount - 1);
            int to = Mathf.Clamp(Mathf.CeilToInt(bandMaxHz / hzPerBin), from, SampleCount - 1);
            float energy = 0f;
            for (int i = from; i <= to; i++) energy += spectrum[i];

            // 최근 최대값을 천천히 따라가 곡·볼륨이 달라도 움직임 크기를 비슷하게 맞춘다.
            float dt = UnityEngine.Time.unscaledDeltaTime;
            peak = Mathf.Max(energy, Mathf.Lerp(peak, energy, dt * 0.5f), 0.0001f);
            float normalized = Mathf.Clamp01(energy / peak);
            float targetLevel = normalized < threshold ? 0f : (normalized - threshold) / (1f - threshold);

            float time = targetLevel > level ? attack : release;
            level = Mathf.MoveTowards(level, targetLevel, time <= 0f ? 1f : dt / time);

            float s = 1f + level * maxScale;
            for (int i = 0; i < targets.Length; i++)
                if (targets[i] != null) targets[i].localScale = baseScales[i] * s;
        }
    }
}
