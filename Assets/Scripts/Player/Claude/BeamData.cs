using UnityEngine;

namespace ClaudeScript
{
    // 광선 공격의 값 (광선 DataSet, 레이저 헬멧 2026-12-25). 무기 DataSet의 공격 항목(AttackEntry.beam)이 참조한다.
    // 광선 규칙 (사용자 결정 2026-12-25)
    // - 쏘는 시간은 클립이 아니라 duration이 정한다. 쏘는 동안 카메라(조준점)를 따라 움직이고, 오너 카메라 회전은 lookSpeedMultiplier배로 느려진다
    // - tickInterval마다 tickDamage. 피격 경직(무적)과 관계없이 들어가고 피격 반응은 없다 (A안)
    // - 쏘는 동안 몸을 조준 반대 방향으로 pushSpeed로 민다. pushVertical이면 위아래 포함(점프 특수 반동), 아니면 수평만(지상 특수)
    // - 에너지는 쏘는 시간만큼 쓴다 (무기 DataSet의 energyCapacity 초 = 전체)
    // - chargeTime이 0보다 크면 먼저 차지한다 (2026-12-26): 차지 동안 피해·밀려남·에너지 소모 없음, 끝나면 발사. 경직·사망이면 쏘지 않고 끝난다
    [CreateAssetMenu(fileName = "BeamData", menuName = "ClaudeScript/Beam Data")]
    public class BeamData : ScriptableObject
    {
        [Header("Beam")]
        [SerializeField] private float chargeTime = 0f; // 쏘기 전 차지 시간 (초). 0 = 바로 쏜다
        [SerializeField] private float duration = 1.5f; // 쏘는 시간 (초)
        [SerializeField] private float range = 30f; // 사거리 (m)
        [SerializeField] private float thickness = 0.1f; // 광선 굵기 (m, 판정 두께)
        [SerializeField] private float tickInterval = 0.2f; // 피해 간격 (초). 쏘는 순간 첫 피해
        [SerializeField] private float tickDamage = 5f; // 간격마다 데미지
        [SerializeField] private float energyCost = -1f; // 끝까지 쏘았을 때 쓰는 에너지 (무기 에너지 총량과 같은 단위). 쏘는 동안 시간에 비례해 나눠 쓴다(일찍 끊기면 덜 씀). 음수 = 쏘는 시간만큼(1초당 1) (2026-12-27)

        [Header("Body")]
        [SerializeField] private float pushSpeed = 1f; // 조준 반대 방향으로 몸을 미는 속도 (m/s). 0 = 밀지 않음
        [SerializeField] private bool pushVertical = false; // 위아래도 민다 (반동). 끄면 수평으로만 뒤로

        [Header("Aim")]
        [SerializeField] private float lookSpeedMultiplier = 0.2f; // 쏘는 동안 오너 카메라 회전 속도 배율 (1 = 평소)

        [Header("Visual")]
        [SerializeField] private GameObject visualPrefab; // 화면용 선 (LineRenderer). 없으면 기본 선을 만든다
        [SerializeField] private float visualWidth = 0.08f; // 기본 선의 굵기

        public float ChargeTime { get { return Mathf.Max(0f, chargeTime); } }
        public float Duration { get { return Mathf.Max(0f, duration); } }
        public float Range { get { return Mathf.Max(0.1f, range); } }
        public float Thickness { get { return Mathf.Max(0.001f, thickness); } }
        public float TickInterval { get { return Mathf.Max(0.02f, tickInterval); } }
        public float TickDamage { get { return tickDamage; } }
        // 쏘는 동안 1초당 쓰는 에너지. energyCost가 음수면 1 (이전 방식)
        public float EnergyPerSecond { get { return energyCost < 0f ? 1f : (Duration > 0f ? energyCost / Duration : 0f); } }
        public float PushSpeed { get { return Mathf.Max(0f, pushSpeed); } }
        public bool PushVertical { get { return pushVertical; } }
        public float LookSpeedMultiplier { get { return Mathf.Max(0f, lookSpeedMultiplier); } }
        public GameObject VisualPrefab { get { return visualPrefab; } }
        public float VisualWidth { get { return Mathf.Max(0.001f, visualWidth); } }
    }
}
