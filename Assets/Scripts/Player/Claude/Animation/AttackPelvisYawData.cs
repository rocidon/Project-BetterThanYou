using System.Collections.Generic;
using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// 공격 클립별 골반 Yaw 곡선을 담는 데이터.
    /// <para>
    /// 상체 전용(UpperAction) 레이어는 클립이 원래 갖고 있던 골반 회전을 잃어버리므로,
    /// 클립 단독 재생 시의 골반 Yaw 를 에디터에서 미리 구워 두고 런타임에 목표 각도로 사용한다.
    /// </para>
    /// <para>
    /// 곡선의 x 는 정규화 시간(0~1), y 는 캐릭터 정면 기준 골반 Yaw(도)이며 ±180 점프가 없도록 펼쳐져 있다.
    /// 에디터 도구(Tools/Claude/Attack Pelvis Yaw Baker)로 생성/갱신한다.
    /// </para>
    /// </summary>
    [CreateAssetMenu(menuName = "Claude/Animation/Attack Pelvis Yaw Data", fileName = "AttackPelvisYawData")]
    public class AttackPelvisYawData : ScriptableObject
    {
        [System.Serializable]
        public class Entry
        {
            [Tooltip("골반 Yaw 를 구운 공격 클립.")]
            public AnimationClip clip;

            [Tooltip("x = 정규화 시간(0~1), y = 캐릭터 정면 기준 골반 Yaw(도).")]
            public AnimationCurve pelvisYaw;

            [Tooltip("굽기에 사용한 기준 모델 경로 (참고용).")]
            public string bakedFrom;
        }

        [SerializeField] private List<Entry> entries = new List<Entry>();

        private Dictionary<AnimationClip, AnimationCurve> cache;
        private int cachedCount = -1;

        /// <summary>에디터 도구에서 항목을 편집하기 위한 접근자.</summary>
        public List<Entry> Entries => entries;

        /// <summary>
        /// 클립의 정규화 시간에 해당하는 골반 Yaw 를 구한다.
        /// </summary>
        /// <returns>클립이 null 이거나 데이터가 없으면 false.</returns>
        public bool TryEvaluate(AnimationClip clip, float normalizedTime, out float yaw)
        {
            yaw = 0f;
            if (clip == null)
            {
                return false;
            }

            if (cache == null || cachedCount != entries.Count)
            {
                RebuildCache();
            }

            AnimationCurve curve;
            if (!cache.TryGetValue(clip, out curve) || curve == null || curve.length == 0)
            {
                return false;
            }

            float t = clip.isLooping ? Mathf.Repeat(normalizedTime, 1f) : Mathf.Clamp01(normalizedTime);
            yaw = curve.Evaluate(t);
            return true;
        }

        /// <summary>항목이 변경되었을 때 캐시를 다시 만들도록 무효화한다.</summary>
        public void InvalidateCache()
        {
            cache = null;
        }

        private void RebuildCache()
        {
            cache = new Dictionary<AnimationClip, AnimationCurve>();
            for (int i = 0; i < entries.Count; i++)
            {
                Entry e = entries[i];
                if (e == null || e.clip == null)
                {
                    continue;
                }

                cache[e.clip] = e.pelvisYaw;
            }

            cachedCount = entries.Count;
        }

        private void OnEnable()
        {
            InvalidateCache();
        }

        private void OnValidate()
        {
            InvalidateCache();
        }
    }
}
