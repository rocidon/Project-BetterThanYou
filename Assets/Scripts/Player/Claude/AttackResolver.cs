using System.Collections.Generic;
using UnityEngine;

namespace ClaudeScript
{
    // 공격 궤적 하나(AttackSweepData)의 판정을 처리하는 공용 계산 (서버). 근접(AttackTracker)과 투사체(PlayerProjectileLauncher)가 같이 쓴다.
    // 1. 막는 오브젝트: 판정 점마다 궤적 방향으로 반지름 depth/2 구를 밀어 막는 레이어의 Collider를 찾는다 (가장 작은 t = 막힘 시점)
    // 2. Player: 피격 대상 목록(DetectSystem)의 각 대상에 판정만 질의한다 (가장 먼저 닿은 부위와 t). 자기 자신과 이미 맞은 대상은 뺀다
    // 3. 막힘 시점보다 먼저 닿은 Player만 t 순서로 적용한다 (t가 같으면 막힘이 먼저). 적용은 목록 순회가 끝난 뒤에 한다
    // 4. 막혔으면 그 오브젝트가 IDamageable이면 데미지를 준다. 막힌 뒤 어떻게 할지는 부르는 쪽이 정한다
    // (피격 판정 재설계 2026-12-24에 AttackTracker 안에 있던 처리를 투사체와 함께 쓰려고 옮겼다, 2026-12-25)
    public static class AttackResolver
    {
        private struct PendingHit
        {
            public IHurtTarget Target;
            public HurtContact Contact;
        }

        private static readonly List<PendingHit> pendingHits = new List<PendingHit>();
        private static readonly Collider[] overlapBuffer = new Collider[4];

        // maxHits: 이번 궤적에서 맞힐 수 있는 최대 대상 수 (0 = 제한 없음). 투사체는 1 (맞으면 그 자리에서 사라진다)
        // 반환: 적용한 대상 수. maxHits에 닿아 그보다 뒤에 있는 막는 오브젝트에 가지 못했으면 isBlocked는 false
        public static int Resolve(AttackSweepData sweepData, IHurtTarget owner, List<IHurtTarget> hitTargets, LayerMask blockLayerMask,
            DamageTax damageTax, int maxHits, out bool isBlocked, out Collider blockCollider, out Vector3 blockPoint)
        {
            damageTax.Attacker = owner as Player; // 공격한 Player (공격 흘리기의 반격에 쓴다)
            float blockT;
            isBlocked = FindBlock(sweepData, blockLayerMask, out blockT, out blockCollider, out blockPoint);

            pendingHits.Clear();
            if (DetectSystem.Instance != null)
            {
                foreach (IHurtTarget target in DetectSystem.Instance.HurtTargets)
                {
                    if (target == owner || hitTargets.Contains(target))
                    {
                        continue;
                    }

                    HurtContact contact;
                    if (!target.TryGetContact(sweepData, out contact))
                    {
                        continue;
                    }

                    if (isBlocked && contact.T >= blockT)
                    {
                        continue; // 벽 뒤 (같으면 막힘이 먼저)
                    }

                    PendingHit pending = new PendingHit();
                    pending.Target = target;
                    pending.Contact = contact;
                    pendingHits.Add(pending);
                }
            }

            pendingHits.Sort((x, y) =>
            {
                int byT = x.Contact.T.CompareTo(y.Contact.T);
                return byT != 0 ? byT : x.Contact.Closeness.CompareTo(y.Contact.Closeness);
            });

            int applied = 0;
            for (int i = 0; i < pendingHits.Count; i++)
            {
                if (maxHits > 0 && applied >= maxHits)
                {
                    break;
                }

                hitTargets.Add(pendingHits[i].Target);
                pendingHits[i].Target.ApplyHit(pendingHits[i].Contact, damageTax);
                applied++;
            }
            pendingHits.Clear();

            if (maxHits > 0 && applied >= maxHits)
            {
                isBlocked = false; // 막는 오브젝트에 닿기 전에 멈췄다
            }

            if (isBlocked)
            {
                IDamageable damageable = blockCollider.GetComponentInParent<IDamageable>();
                if (damageable != null)
                {
                    damageable.ApplyHit(damageTax, blockPoint);
                }
            }

            return applied;
        }

        // 범위 판정 (충격파, 2026-12-25). 중심에서 반경 안에 부위가 있는 Player에게 적용한다.
        // exclude(이미 맞은 대상)와 자기 자신은 뺀다. 중심에서 부위까지 사이가 막는 레이어에 가려 있으면 맞지 않는다 (벽 너머)
        // 반환: 적용한 대상 수. 적용한 대상은 hitTargets에 넣는다
        public static int ResolveArea(Vector3 center, float radius, IHurtTarget owner, List<IHurtTarget> exclude, List<IHurtTarget> hitTargets,
            LayerMask blockLayerMask, DamageTax damageTax)
        {
            damageTax.Attacker = owner as Player;
            pendingHits.Clear();
            if (DetectSystem.Instance == null || radius <= 0f)
            {
                return 0;
            }

            Vector3 eye = center + Vector3.up * 0.5f; // 바닥에 붙은 중심에서 바로 쏘면 바닥 Collider에 막히므로 조금 띄운다
            foreach (IHurtTarget target in DetectSystem.Instance.HurtTargets)
            {
                if (target == owner || (exclude != null && exclude.Contains(target)) || hitTargets.Contains(target))
                {
                    continue;
                }

                HurtContact contact;
                if (!target.TryGetAreaContact(center, radius, out contact))
                {
                    continue;
                }

                if (blockLayerMask.value != 0 && Physics.Linecast(eye, contact.Point, blockLayerMask, QueryTriggerInteraction.Ignore))
                {
                    continue; // 벽 너머
                }

                PendingHit pending = new PendingHit();
                pending.Target = target;
                pending.Contact = contact;
                pendingHits.Add(pending);
            }

            int applied = 0;
            for (int i = 0; i < pendingHits.Count; i++)
            {
                hitTargets.Add(pendingHits[i].Target);
                pendingHits[i].Target.ApplyHit(pendingHits[i].Contact, damageTax);
                applied++;
            }
            pendingHits.Clear();
            return applied;
        }

        // 판정 점마다 궤적 방향으로 판정 두께(depth/2) 구를 밀어 막는 Collider를 찾는다. 가장 작은 t.
        // 시작부터 겹친 Collider는 SphereCast가 찾지 못하므로 먼저 겹침 검사를 한다 (t = 0). Trigger는 무시한다.
        public static bool FindBlock(AttackSweepData sweepData, LayerMask blockLayerMask, out float blockT, out Collider blockCollider, out Vector3 blockPoint)
        {
            blockT = float.MaxValue;
            blockCollider = null;
            blockPoint = Vector3.zero;

            if (blockLayerMask.value == 0)
            {
                return false;
            }

            float castRadius = Mathf.Max(sweepData.Depth * 0.5f, 0.001f);
            int trackCount = sweepData.CurrentPose.TrackCount;

            for (int i = 0; i < trackCount; i++)
            {
                Vector3 p0 = sweepData.PreviousPose.TrackPoints[i];
                Vector3 p1 = sweepData.CurrentPose.TrackPoints[i];

                int overlapCount = Physics.OverlapSphereNonAlloc(p0, castRadius, overlapBuffer, blockLayerMask, QueryTriggerInteraction.Ignore);
                if (overlapCount > 0)
                {
                    blockT = 0f;
                    blockCollider = overlapBuffer[0];
                    blockPoint = p0;
                    return true;
                }

                Vector3 move = p1 - p0;
                float length = move.magnitude;
                if (length <= Mathf.Epsilon)
                {
                    continue;
                }

                RaycastHit hit;
                if (Physics.SphereCast(p0, castRadius, move / length, out hit, length, blockLayerMask, QueryTriggerInteraction.Ignore))
                {
                    float t = hit.distance / length;
                    if (t < blockT)
                    {
                        blockT = t;
                        blockCollider = hit.collider;
                        blockPoint = hit.point;
                    }
                }
            }

            return blockCollider != null;
        }
    }
}
