using UnityEngine;

namespace ClaudeScript
{
    // 공격 흘리기(맨손 특수)의 값 (2026-12-25). 공격 항목(AttackEntry)의 parry 칸이 가리킨다.
    // 방어 구간은 클립의 애니메이션 이벤트(OnStartParry, OnStopParry)가 정한다.
    // 반격 효과는 정해지면 이 에셋에 칸을 더하고 Player.Parried(서버)를 받아 처리한다. 반격은 근접 공격을 흘렸을 때만 (ParryInfo.CanCounter)
    [CreateAssetMenu(fileName = "ParryData", menuName = "ClaudeScript/Parry Data")]
    public class ParryData : ScriptableObject
    {
        [SerializeField] private float frontAngle = 120f; // 몸 정면 기준 흘리는 범위 (전체 각도). 120 = 좌우 60도씩
        [SerializeField] private GameObject parryEffect; // 흘리기 성공 이펙트. 흘린 공격이 닿은 위치에 한 번 생성한다 (상대의 타격 이펙트 대신). 비어 있으면 없음 (2026-12-25)
        [SerializeField] private float counterStunTime = 0.6f; // 근접 공격을 흘리면 공격한 쪽이 이 시간 경직된다 (초, 2026-12-29). 무적 없음. 0 = 없음
        [SerializeField] private SoundCue parrySound; // 흘리기 성공 소리 (2026-12-28). 상대 공격의 타격음 대신 흘린 위치에서 한 번

        public float FrontAngle { get { return Mathf.Clamp(frontAngle, 0f, 360f); } }
        public GameObject ParryEffect { get { return parryEffect; } }
        public SoundCue ParrySound { get { return parrySound; } }
        public float CounterStunTime { get { return Mathf.Max(0f, counterStunTime); } }
    }
}
