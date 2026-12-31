using UnityEngine;

namespace ClaudeScript
{
    // 충격파 값 (충격파 DataSet). 무기 DataSet의 공격 항목(AttackEntry.shockwave)이 참조한다. 비어 있으면 충격파가 없다.
    // 지금은 점프 공격이 착지하는 순간 발밑을 중심으로 일어난다 (양손 망치의 내려찍기, 2026-12-25).
    // - 반경 안에 부위가 있는 상대에게 데미지와 넉백(중심 반대 방향)을 준다. 벽(Wall) 너머는 막힌다
    // - 같은 공격의 본타에 맞은 상대는 충격파를 맞지 않는다 (사용자 결정: 한 번만)
    // 값이 여러 개 묶이고 일부 공격만 쓰는 효과는 이렇게 별도 DataSet으로 둔다 (투척 DataSet과 같은 방식, 사용자 결정)
    [CreateAssetMenu(fileName = "ShockwaveData", menuName = "ClaudeScript/Shockwave Data")]
    public class ShockwaveData : ScriptableObject
    {
        [SerializeField] private float radius = 3f; // 반경 (m)
        [SerializeField] private float damage = 20f;
        [SerializeField] private float knockbackSpeed = 8f; // 넉백 시작 속도 (m/s). 밀리는 거리 = 속도² ÷ (2 × 감속 20)
        [SerializeField] private GameObject visualPrefab; // 충격파 이펙트 (2026-12-25). 모든 화면에서 중심(발밑, 바닥 높이)에 회전 없이 만들고 2초 뒤 지운다. 비면 없음
        [SerializeField] private SoundCue sound; // 충격파 소리 (2026-12-28). 이펙트와 같은 순간·중심에서 한 번. 비면 없음

        public float Radius { get { return Mathf.Max(0f, radius); } }
        public float Damage { get { return damage; } }
        public float KnockbackSpeed { get { return knockbackSpeed; } }
        public GameObject VisualPrefab { get { return visualPrefab; } }
        public SoundCue Sound { get { return sound; } }
    }
}
