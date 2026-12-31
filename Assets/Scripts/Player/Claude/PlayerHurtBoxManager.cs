using System.Collections.Generic;
using UnityEngine;

namespace ClaudeScript
{
    // 부위별 HurtBox 판정을 모아 맞은 부위 하나를 고른다.
    // 기준: 이번 프레임 궤적을 따라 가장 먼저 닿은 부위 (t가 가장 작은 것). t가 같으면 더 깊이 들어간 부위 (closeness가 작은 것).
    // 부위 영역이 서로 겹치면 겉이 넓은 쪽이 먼저 닿으므로, 부위는 겹치지 않게 배치한다 (WeaponSystem.md).
    // (피격 판정 재설계, 2026-12-24: 목록 순서로 결정되던 문제를 고쳤다)
    public class PlayerHurtBoxManager : MonoBehaviour
    {
        [Header("HurtBox List")]
        [SerializeField] private List<PlayerHurtBox> pairHurtBoxPoint;

        public bool TryGetContact(AttackSweepData sweepData, out HurtContact contact)
        {
            contact = new HurtContact();
            bool found = false;

            foreach (var box in pairHurtBoxPoint)
            {
                if (box == null)
                {
                    continue;
                }

                float t;
                float closeness;
                if (!box.TryGetEntry(sweepData, out t, out closeness))
                {
                    continue;
                }

                if (!found || t < contact.T || (t == contact.T && closeness < contact.Closeness))
                {
                    contact.HurtBox = box;
                    contact.T = t;
                    contact.Closeness = closeness;
                    found = true;
                }
            }

            return found;
        }

        // 범위 판정 (충격파): 반경 안에 들어온 부위 중 중심에 가장 가까운 부위
        public bool TryGetAreaContact(Vector3 center, float radius, out HurtContact contact)
        {
            contact = new HurtContact();
            bool found = false;
            float best = float.MaxValue;

            foreach (var box in pairHurtBoxPoint)
            {
                if (box == null)
                {
                    continue;
                }

                float distance;
                Vector3 point;
                if (!box.TryGetAreaEntry(center, radius, out distance, out point) || distance >= best)
                {
                    continue;
                }

                best = distance;
                contact.HurtBox = box;
                contact.T = 0f;
                contact.Closeness = radius > Mathf.Epsilon ? Mathf.Max(0f, distance) / radius : 0f;
                contact.Point = point;
                found = true;
            }

            return found;
        }
    }
}
