using System.Collections.Generic;
using UnityEngine;

namespace ClaudeScript
{
    // 공격 판정 추적 (서버). 무기에서 분리한 Player 시스템이다 (리팩토링 2단계, 2026-12-24).
    // 1. 공격 직전 PlayerWeaponHolder가 이번 공격의 판정 모양(AttackTrackPoint)과 데미지를 넘긴다. (SetAttack)
    //    판정 모양은 보통 하나이고, 두 발(AttackPart.BothFeet)처럼 여럿일 수 있다 (2026-12-28).
    //    이때 판정 점 사이를 간격 depth 이하로 채워 둔다 (보간). 점 사이로 작은 부위가 빠지지 않게 한다.
    // 2. 공격 클립의 애니메이션 이벤트로 PlayerAnimator가 StartTracking / StopTracking을 부른다.
    // 3. 추적 중 LateUpdate에서 모양마다 이전 포즈와 현재 포즈로 궤적(스윕)을 만들고 AttackResolver로 판정한다 (투사체와 같은 계산).
    //    막는 오브젝트(blockLayerMask)보다 먼저 닿은 Player만 t 순서로 적용한다. 맞은 대상 목록은 모양끼리 같이 쓴다 (한 공격에 대상당 한 번).
    // 4. 어느 모양이든 막혔으면 이번 공격의 판정을 끝낸다 (B안: 벽 뒤는 못 때린다).
    // (피격 판정 재설계, 2026-12-24. WeaponSystem.md)
    // UpperBodyFacingCorrector([DefaultExecutionOrder(-100)])보다 늦게 LateUpdate가 돌아, 보정된 자세로 판정한다.
    public class AttackTracker : MonoBehaviour
    {
        [SerializeField] private LayerMask blockLayerMask; // 공격을 막는 오브젝트 레이어 (Wall). Ground는 넣지 않는다 (누운 상대를 내려칠 때 바닥에 막힘)
        [SerializeField] private bool drawDebug = false; // Scene 뷰에 판정 점의 이동선을 그린다 (에디터)

        // 판정 모양 하나의 추적 상태
        private class Track
        {
            public AttackTrackPoint Shape;
            public Vector3[] LocalPoints; // 보간된 판정 점 (판정 모양 기준 좌표)
            public AttackPose PrevPose;
        }

        private readonly List<Track> tracks = new List<Track>();
        private float damage;
        private bool isTracking;

        private IHurtTarget owner; // 자기 자신 제외 기준
        private readonly List<IHurtTarget> hitTargets = new List<IHurtTarget>(); // 이번 공격에서 실제로 맞은 대상
        private readonly List<IHurtTarget> lastAttackHits = new List<IHurtTarget>(); // 이번 공격의 판정이 끝난 뒤에도 남겨 둔 맞은 대상 (충격파 중복 제외)
        private float knockbackSpeed; // 이번 공격의 넉백 시작 속도 (0 = 기본값)
        private float staggerPower; // 이번 공격의 경직치 (2026-12-26)
        private int effectWeaponId = PlayerWeaponHolder.NoWeapon; // 이번 공격의 무기 ID와 칸 (타격 이펙트, 2026-12-25)
        private AttackSlot effectSlot;

        // 이번 공격에서 맞은 대상 (판정 중이면 지금까지, 끝났으면 끝날 때까지). 다음 공격 준비(SetAttack) 때 비운다
        public List<IHurtTarget> LastAttackHits { get { return lastAttackHits; } }

        public bool IsTracking { get { return isTracking; } }

        // 서버: 이번 공격이 막는 오브젝트(Wall)에 막혔다 (막힌 위치, 무기 ID, 공격 칸). Holder가 모든 화면에 알린다 (벽 타격 이펙트·소리, 2026-12-28)
        public event System.Action<Vector3, int, AttackSlot> Blocked;

        private void Awake()
        {
            owner = GetComponentInParent<IHurtTarget>();
        }

        // 서버: 다음 공격의 판정 모양(하나)과 데미지
        public void SetAttack(AttackTrackPoint attackShape, float attackDamage, float attackKnockbackSpeed = 0f, int weaponId = PlayerWeaponHolder.NoWeapon, AttackSlot slot = AttackSlot.Combo1, float attackStaggerPower = 0f)
        {
            SetAttack(new AttackTrackPoint[] { attackShape }, attackDamage, attackKnockbackSpeed, weaponId, slot, attackStaggerPower);
        }

        // 서버: 다음 공격의 판정 모양(여럿, 두 발 등)과 데미지 (2026-12-28). 비거나 점이 없는 모양은 뺀다
        public void SetAttack(AttackTrackPoint[] attackShapes, float attackDamage, float attackKnockbackSpeed = 0f, int weaponId = PlayerWeaponHolder.NoWeapon, AttackSlot slot = AttackSlot.Combo1, float attackStaggerPower = 0f)
        {
            effectWeaponId = weaponId;
            staggerPower = attackStaggerPower;
            effectSlot = slot;
            if (isTracking)
            {
                StopTracking();
            }

            lastAttackHits.Clear();
            damage = attackDamage;
            knockbackSpeed = attackKnockbackSpeed;

            tracks.Clear();
            if (attackShapes == null)
            {
                return;
            }

            for (int i = 0; i < attackShapes.Length; i++)
            {
                AttackTrackPoint shape = attackShapes[i];
                if (shape == null || !shape.IsValid)
                {
                    continue;
                }

                Track track = new Track();
                track.Shape = shape;
                track.LocalPoints = MakeTrackLocalPoints(shape);
                tracks.Add(track);
            }
        }

        // 서버: 판정 시작 (애니메이션 이벤트 OnStartAttackTracking)
        public void StartTracking()
        {
            if (tracks.Count == 0)
            {
                Debug.LogWarning("[AttackTracker] No attack shape is set. Tracking is skipped.");
                return;
            }

            hitTargets.Clear();
            for (int i = 0; i < tracks.Count; i++)
            {
                tracks[i].PrevPose = MakePose(tracks[i]);
            }
            isTracking = true;
        }

        // 서버: 판정 끝 (애니메이션 이벤트 OnStopAttackTracking, 막힘, 피격·사망·무기 교체로 취소될 때)
        public void StopTracking()
        {
            isTracking = false;
            for (int i = 0; i < hitTargets.Count; i++)
            {
                if (!lastAttackHits.Contains(hitTargets[i]))
                {
                    lastAttackHits.Add(hitTargets[i]);
                }
            }
            hitTargets.Clear();
        }

        private void LateUpdate()
        {
            if (!isTracking)
            {
                return;
            }

            for (int i = 0; i < tracks.Count; i++)
            {
                if (tracks[i].Shape == null)
                {
                    StopTracking(); // 모양이 사라짐 (무기 교체 등)
                    return;
                }
            }

            DamageTax damageTax = new DamageTax();
            damageTax.StandardDamage = damage;
            damageTax.KnockbackSpeed = knockbackSpeed;
            damageTax.Kind = AttackKind.Melee;
            damageTax.StaggerPower = staggerPower;
            damageTax.WeaponId = effectWeaponId;
            damageTax.Slot = effectSlot;

            for (int i = 0; i < tracks.Count; i++)
            {
                Track track = tracks[i];
                AttackPose pose = MakePose(track);
                AttackSweepData sweepData = MakeSweepData(track, pose);

                bool isBlocked;
                Collider blockCollider;
                Vector3 blockPoint;
                AttackResolver.Resolve(sweepData, owner, hitTargets, blockLayerMask, damageTax, 0, out isBlocked, out blockCollider, out blockPoint);

#if UNITY_EDITOR
                if (drawDebug)
                {
                    for (int k = 0; k < pose.TrackCount; k++)
                    {
                        Debug.DrawLine(track.PrevPose.TrackPoints[k], pose.TrackPoints[k], Color.red, 2f);
                    }
                    if (isBlocked)
                    {
                        Debug.DrawRay(blockPoint, Vector3.up * 0.3f, Color.yellow, 2f);
                    }
                }
#endif

                if (isBlocked)
                {
                    Debug.Log("[AttackTracker] Blocked by " + blockCollider.name + ". Attack tracking ends.");
                    if (Blocked != null)
                    {
                        Blocked(blockPoint, effectWeaponId, effectSlot);
                    }
                    StopTracking(); // B안: 어느 모양이든 막히면 이번 공격 판정 끝
                    return;
                }

                track.PrevPose = pose;
            }
        }

        // 판정 점 사이를 간격 depth 이하로 채운다 (판정 모양 기준 좌표). 공격마다 한 번 만든다.
        // 간격이 depth 이하면 각 선이 덮는 범위(depth/2)가 이어져 점 사이 틈이 없다.
        private static Vector3[] MakeTrackLocalPoints(AttackTrackPoint attackShape)
        {
            Vector3[] points = attackShape.TrackPoints;
            float depth = attackShape.Depth;
            if (points.Length < 2 || depth <= Mathf.Epsilon)
            {
                return (Vector3[])points.Clone();
            }

            Transform root = attackShape.transform;
            List<Vector3> result = new List<Vector3>();
            result.Add(points[0]);
            for (int i = 0; i < points.Length - 1; i++)
            {
                Vector3 a = points[i];
                Vector3 b = points[i + 1];
                float worldDistance = Vector3.Distance(root.TransformPoint(a), root.TransformPoint(b));
                int steps = Mathf.Max(1, Mathf.CeilToInt(worldDistance / depth));
                for (int k = 1; k <= steps; k++)
                {
                    result.Add(Vector3.Lerp(a, b, (float)k / steps));
                }
            }

            return result.ToArray();
        }

        private static AttackPose MakePose(Track track)
        {
            AttackTrackPoint shape = track.Shape;
            Transform root = shape.transform;
            Vector3[] world = new Vector3[track.LocalPoints.Length];
            for (int i = 0; i < track.LocalPoints.Length; i++)
            {
                world[i] = root.TransformPoint(track.LocalPoints[i]);
            }

            AttackPose pose = new AttackPose();
            pose.Center = root.TransformPoint(shape.Center);
            pose.Rotation = root.rotation;
            pose.TrackPoints = world;
            pose.TrackCount = world.Length;
            pose.Depth = shape.Depth;
            return pose;
        }

        private static AttackSweepData MakeSweepData(Track track, AttackPose currentPose)
        {
            Vector3[] points = track.Shape.TrackPoints;

            AttackSweepData data = new AttackSweepData();
            data.PreviousPose = track.PrevPose;
            data.CurrentPose = currentPose;
            data.LocalBase = points[0];
            data.LocalTip = points[points.Length - 1];
            data.Depth = track.Shape.Depth;
            return data;
        }
    }
}
