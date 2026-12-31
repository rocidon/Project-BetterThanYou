using UnityEngine;
using UnityEngine.Serialization;

namespace ClaudeScript
{
    // 본을 따라가는 부위별 가상 피격 영역(캡슐). Collider 없이 계산으로 판정한다.
    // 캡슐 = 본 기준 두 점(A, B)을 잇는 선분 + 반지름. A와 B가 같으면 구다.
    // 판정: 판정 점이 이번 프레임에 움직인 선(p0 → p1)이 캡슐 겉면에 처음 닿는 지점의 비율 t (0~1).
    //       판정 두께(depth/2)는 캡슐 반지름에 더한다. 그러면 "점이 움직이는 선 vs 굵어진 캡슐" 문제가 된다.
    //       시작점이 이미 안에 있으면 t = 0. 판정 점이 여럿이면 가장 작은 t를 쓴다.
    // (피격 판정 재설계, 2026-12-24: 구 → 캡슐, 맞았는가(bool) → 처음 닿은 지점(t). 이전 위치 값 localOffset은 A로 옮겼다)
    public class PlayerHurtBox : MonoBehaviour
    {
        [SerializeField] private Transform targetBone;
        [FormerlySerializedAs("localOffset")]
        [SerializeField] private Vector3 localPointA; // 본 기준 캡슐 한쪽 끝
        [SerializeField] private Vector3 localPointB; // 본 기준 캡슐 다른 쪽 끝 (A와 같으면 구)
        [FormerlySerializedAs("raidus")]
        [SerializeField] private float radius;
        [SerializeField] private float coefficient = 1.0f; // 부위 계수

        public string HurtName;

        // t: 진입 비율 (가장 작은 값), closeness: 닿은 지점에서 중심선까지 거리 / 판정 반지름
        public bool TryGetEntry(AttackSweepData sweepData, out float t, out float closeness)
        {
            t = float.MaxValue;
            closeness = float.MaxValue;
            bool found = false;

            if (targetBone == null)
            {
                return false;
            }

            Vector3 a = targetBone.TransformPoint(localPointA);
            Vector3 b = targetBone.TransformPoint(localPointB);
            float r = sweepData.Depth * 0.5f + radius;
            int trackCount = sweepData.CurrentPose.TrackCount;

            for (int i = 0; i < trackCount; i++)
            {
                Vector3 p0 = sweepData.PreviousPose.TrackPoints[i];
                Vector3 p1 = sweepData.CurrentPose.TrackPoints[i];

                float entry;
                if (!SegmentCapsuleEntry(p0, p1, a, b, r, out entry))
                {
                    continue;
                }

                Vector3 entryPoint = Vector3.Lerp(p0, p1, entry);
                float c = Mathf.Sqrt(SqrDistancePointSegment(entryPoint, a, b)) / r;

                if (entry < t || (entry == t && c < closeness))
                {
                    t = entry;
                    closeness = c;
                }
                found = true;
            }

            return found;
        }

        // 범위 판정: 중심에서 반경(areaRadius) 안에 이 부위가 들어오는지. distance = 중심에서 부위 겉면까지 거리, point = 부위 위의 가장 가까운 점
        public bool TryGetAreaEntry(Vector3 center, float areaRadius, out float distance, out Vector3 point)
        {
            distance = float.MaxValue;
            point = center;
            if (targetBone == null)
            {
                return false;
            }

            Vector3 a = targetBone.TransformPoint(localPointA);
            Vector3 b = targetBone.TransformPoint(localPointB);
            Vector3 ab = b - a;
            float abab = Vector3.Dot(ab, ab);
            float k = abab > Mathf.Epsilon ? Mathf.Clamp01(Vector3.Dot(center - a, ab) / abab) : 0f;
            Vector3 onAxis = a + ab * k;
            Vector3 toCenter = center - onAxis;
            float axisDistance = toCenter.magnitude;

            distance = axisDistance - radius;
            point = axisDistance > Mathf.Epsilon ? onAxis + toCenter / axisDistance * Mathf.Min(radius, axisDistance) : onAxis;
            return distance <= areaRadius;
        }

        // 선분 p0 → p1이 캡슐(a-b, 반지름 r)에 처음 들어가는 비율 t.
        // 캡슐 = 원통 몸통 + 양 끝 구. 세 곳 중 가장 먼저 들어간 지점을 쓴다.
        private static bool SegmentCapsuleEntry(Vector3 p0, Vector3 p1, Vector3 a, Vector3 b, float r, out float t)
        {
            t = 0f;

            // 시작부터 안에 있음
            if (SqrDistancePointSegment(p0, a, b) <= r * r)
            {
                return true;
            }

            Vector3 d = p1 - p0;
            float dd = Vector3.Dot(d, d);
            if (dd <= Mathf.Epsilon)
            {
                return false;
            }

            float best = float.MaxValue;

            // 원통 몸통: 축(a-b)까지 거리가 r인 지점 중, 축 방향으로 a와 b 사이에 있는 것
            Vector3 ba = b - a;
            float baba = Vector3.Dot(ba, ba);
            if (baba > Mathf.Epsilon)
            {
                Vector3 oa = p0 - a;
                float bard = Vector3.Dot(ba, d);
                float baoa = Vector3.Dot(ba, oa);
                float rdoa = Vector3.Dot(d, oa);
                float oaoa = Vector3.Dot(oa, oa);

                float qa = baba * dd - bard * bard;
                float qb = baba * rdoa - baoa * bard;
                float qc = baba * oaoa - baoa * baoa - r * r * baba;

                if (qa > Mathf.Epsilon)
                {
                    float h = qb * qb - qa * qc;
                    if (h >= 0f)
                    {
                        float s = (-qb - Mathf.Sqrt(h)) / qa;
                        float y = baoa + s * bard;
                        if (s >= 0f && y > 0f && y < baba)
                        {
                            best = s;
                        }
                    }
                }
            }

            // 양 끝 구
            float sa;
            if (RaySphereEntry(p0, d, a, r, out sa) && sa < best)
            {
                best = sa;
            }

            float sb;
            if (RaySphereEntry(p0, d, b, r, out sb) && sb < best)
            {
                best = sb;
            }

            if (best <= 1f)
            {
                t = best;
                return true;
            }

            return false;
        }

        // 구 밖의 점 o에서 d 방향(정규화 안 함)으로 갈 때 구에 들어가는 비율 s
        private static bool RaySphereEntry(Vector3 o, Vector3 d, Vector3 c, float r, out float s)
        {
            s = 0f;
            Vector3 oc = o - c;
            float qa = Vector3.Dot(d, d);
            float qb = Vector3.Dot(oc, d);
            float qc = Vector3.Dot(oc, oc) - r * r;
            float h = qb * qb - qa * qc;
            if (h < 0f)
            {
                return false;
            }

            s = (-qb - Mathf.Sqrt(h)) / qa;
            return s >= 0f;
        }

        private static float SqrDistancePointSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float abab = Vector3.Dot(ab, ab);
            float k = abab > Mathf.Epsilon ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / abab) : 0f;
            return (p - (a + ab * k)).sqrMagnitude;
        }

        // 이 부위에 들어가는 최종 피해 (기본 데미지 × 부위 계수). HP는 Player가 깎는다(보호막 흡수 뒤, 2026-12-27 claude/MatchPlayerSync.md 질문 4)
        public float GetDamage(DamageTax tax)
        {
            return tax.StandardDamage * coefficient;
        }

        private void OnDrawGizmosSelected()
        {
            if (targetBone == null)
            {
                return;
            }

            Vector3 a = targetBone.TransformPoint(localPointA);
            Vector3 b = targetBone.TransformPoint(localPointB);

            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(a, radius);
            Gizmos.DrawWireSphere(b, radius);

            Vector3 axis = b - a;
            if (axis.sqrMagnitude > Mathf.Epsilon)
            {
                Vector3 side = Vector3.Cross(axis, Mathf.Abs(Vector3.Dot(axis.normalized, Vector3.up)) > 0.9f ? Vector3.right : Vector3.up).normalized * radius;
                Vector3 side2 = Vector3.Cross(axis.normalized, side);
                Gizmos.DrawLine(a + side, b + side);
                Gizmos.DrawLine(a - side, b - side);
                Gizmos.DrawLine(a + side2, b + side2);
                Gizmos.DrawLine(a - side2, b - side2);
            }
        }
    }
}
