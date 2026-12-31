using UnityEngine;

namespace ClaudeScript
{
    // 공격 판정 모양: 판정 점(이 Transform의 로컬 좌표), 두께, 기준점.
    // 몸 부위 슬롯(RWeaponSlot = 오른손, LWeaponSlot = 왼손, RFootSlot, LFootSlot)과 무기 Prefab 루트에 붙인다.
    // 첫 점이 시작(Base), 마지막 점이 끝(Tip)이다. 무기 Prefab에서는 무기 scale을 따라 커진다(두께는 월드 값이라 따라가지 않는다).
    // AttackTracker가 공격마다 이 모양 하나를 따라가며 판정한다. (리팩토링 2단계, 이전 BodyAttackPoint)
    public class AttackTrackPoint : MonoBehaviour
    {
        [SerializeField] private Vector3[] trackPoints = new Vector3[] { new Vector3(0f, 0.1f, 0f), Vector3.zero };
        [SerializeField] private float depth = 0.1f; // 판정 두께(월드 값)
        [SerializeField] private Vector3 center = Vector3.zero; // 판정 기준점(로컬). 넉백 방향 계산에 쓰인다

        public Vector3[] TrackPoints { get { return trackPoints; } }
        public float Depth { get { return depth; } }
        public Vector3 Center { get { return center; } }
        public bool IsValid { get { return trackPoints != null && trackPoints.Length > 0; } }

        // 원점에서 가장 먼 점 (무기 끝, 로컬). 차지 이펙트 위치와 충격파 중심이 쓴다 (2026-12-26). 점이 없으면 원점
        public Vector3 Tip
        {
            get
            {
                Vector3 tip = Vector3.zero;
                if (trackPoints == null)
                {
                    return tip;
                }

                for (int i = 0; i < trackPoints.Length; i++)
                {
                    if (trackPoints[i].sqrMagnitude > tip.sqrMagnitude)
                    {
                        tip = trackPoints[i];
                    }
                }

                return tip;
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (trackPoints == null)
            {
                return;
            }

            Gizmos.color = Color.cyan;
            for (int i = 0; i < trackPoints.Length; i++)
            {
                Vector3 p = transform.TransformPoint(trackPoints[i]);
                Gizmos.DrawWireSphere(p, Mathf.Max(0.02f, depth * 0.5f));
                if (i > 0)
                {
                    Gizmos.DrawLine(transform.TransformPoint(trackPoints[i - 1]), p);
                }
            }
        }
    }
}
