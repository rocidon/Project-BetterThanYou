using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace ClaudeScript
{
    // 투척 공격 발사기 (GamePlay). 투사체 규칙은 ProjectileData의 주석을 따른다.
    // 1. 공격 직전 PlayerWeaponHolder가 이번 공격 항목을 맡긴다 (SetPending, 서버)
    // 2. 투척 클립의 애니메이션 이벤트 OnThrowProjectile(손을 떠나는 순간)을 PlayerAnimator가 받아 FirePending을 부른다 (서버)
    //    - 탄창에서 하나를 쓴다 (Holder.TryConsumeAmmo). 탄창이 비면 Holder가 자동 재장전하거나 버린다
    //    - 발사 위치 = 무기가 붙은 슬롯(오른손, 머리), 발사 방향 = 조준점 방향으로 effectiveRange 앞의 점을 지나는 포물선 (속도 고정). 직선(Linear)이면 그 점을 향해 곧게
    //    - 조준점: 서버가 받은 카메라 yaw/pitch와 카메라 Rig의 기본 오프셋으로 계산한다 (카메라가 벽에 당겨진 상태는 반영하지 않음)
    //    - 조준 거리 (2026-12-27): 공격을 누른 순간(SetPending) 카메라 정중앙으로 Ray를 쏴, 처음 맞은 것이 상대면 그 거리, 아니면 effectiveRange (MeasureAimDistance)
    //      lockAimOnStart(레이저 단발)와 치는 공은 누른 순간의 조준점으로 쏜다. 나머지(돌멩이)는 발사 순간의 방향 + 누른 순간 잰 거리
    // 3. 서버는 투사체를 데이터 목록으로 들고 매 프레임 이전 위치 → 현재 위치를 AttackResolver로 판정한다
    //    부위에 닿으면 데미지와 반응 후 사라진다. 막는 레이어(벽, 바닥)에 닿거나 최대 비행 시간이 지나면 사라진다
    // 4. 화면 표시: 발사와 끝을 RPC로 모든 화면에 알리고, 각 화면이 같은 포물선으로 모델을 직접 움직인다 (네트워크 오브젝트 아님)
    //    모델을 만들고 지우는 곳은 SpawnVisual / DespawnVisual 두 곳뿐이다. 풀링이 필요해지면 여기만 바꾼다
    //    끝날 때 모델을 끝난 위치로 옮긴 뒤 꼬리가 사라지면 지운다 (EffectFade, 2026-12-25). 모델은 회전하지 않는다
    // 치는 공 (StrikeBall, 2026-12-26): 공격 시작에 SpawnStrikeBall로 공을 띄우고(탄 사용, 조준점 기억, HeldBallRpc), FirePending에서 그 자리에서 날린다.
    //   치기 전에 공격이 끝나면(피격, 사망, 다른 공격) 공을 지운다 (Update, ClearPending, ClearAll)
    // 던진 사람이 맞아도 이미 던진 투사체는 계속 날아간다. 던진 사람이 죽거나 재시작하면 모두 사라진다 (ClearAll, Player가 부른다)
    public class PlayerProjectileLauncher : NetworkBehaviour
    {
        [Header("Launch")]
        [SerializeField] private Transform launchPoint; // RWeaponSlot
        [SerializeField] private PlayerWeaponHolder weaponHolder;
        [SerializeField] private LayerMask blockLayerMask; // 투사체를 막는 레이어 (Wall, Ground)

        [Header("Aim (owner camera rig)")]
        [SerializeField] private PlayerMovementNetworkBridge movementBridge; // 카메라 yaw/pitch
        [SerializeField] private Transform pitchPivot; // CameraTarget (궤도 중심)
        [SerializeField] private Transform cameraPivot; // CameraPivot (카메라 기본 위치, pitchPivot 기준)

        [SerializeField] private bool drawDebug = false; // Scene 뷰에 투사체 경로와 조준점을 그린다 (에디터)

        [Header("Aim Ray (2026-12-27)")]
        [SerializeField] private LayerMask aimRayLayerMask; // 조준 Ray가 맞는 레이어 (Wall, Ground, Player)
        [SerializeField] private float aimMinDistance = 1.5f; // 조준 Ray가 캐릭터(궤도 중심)에서 이 거리 안에 맞으면 무시하고 기본 거리 (2026-12-30)
        [SerializeField] private bool drawAimRayDebug = false; // 조준 Ray를 선으로 그린다 (에디터, 서버). 초록 = 상대, 노랑 = 벽·바닥, 흰색 = 없음
        [SerializeField] private float aimRayDebugDuration = 2f; // 선이 남는 시간 (초)
        private readonly RaycastHit[] aimHits = new RaycastHit[8];

        private class Flight
        {
            public int Id;
            public Vector3 Origin;
            public Vector3 Velocity;
            public float Gravity;
            public float Radius;
            public float MaxLifetime;
            public float Damage;
            public float KnockbackSpeed;
            public float StaggerPower; // 던질 때의 경직치 (2026-12-26)
            public float HitStartDelay; // 이 나이 전에는 Player를 맞히지 않는다 (2026-12-30)
            public float Age;
            public Vector3 PreviousPosition;
            public int WeaponId; // 던진 무기 ID와 칸 (타격 이펙트, 2026-12-25)
            public AttackSlot Slot;
            public readonly List<IHurtTarget> HitTargets = new List<IHurtTarget>();
        }

        private class Visual
        {
            public GameObject Object;
            public Vector3 Origin;
            public Vector3 Velocity;
            public float Gravity;
            public float MaxLifetime;
            public float Age;
            public bool FollowRoot; // 치기 전의 치는 공: Player를 따라온다 (2026-12-30, 배트 특수 중 이동)
            public Vector3 LocalOffset; // FollowRoot일 때 Player 루트 기준 자리
        }

        private readonly List<Flight> flights = new List<Flight>(); // 서버
        private readonly Dictionary<int, Visual> visuals = new Dictionary<int, Visual>(); // 모든 화면
        private readonly List<int> expiredVisuals = new List<int>();
        private IHurtTarget owner;
        private int nextId;

        // 서버: Holder가 맡긴 이번 공격
        private AttackEntry pendingEntry;
        private int pendingWeaponId = PlayerWeaponHolder.NoWeapon;
        private AttackSlot pendingSlot;
        private float pendingStaggerPower;
        private float pendingDamageMultiplier = 1f; // 공격력 증가 (공격 시작 때 값, 2026-12-27)
        private float pendingStaggerBonus;
        private float pendingAimDistance; // 누른 순간 잰 조준 거리 (2026-12-27)
        private bool hasLockedAimPoint; // lockAimOnStart: 누른 순간의 조준점으로 쏜다
        private Vector3 lockedAimPoint;

        // 서버: 떠 있는 치는 공 (StrikeBall). 치는 순간 이 자리에서 기억한 조준점으로 날아간다
        private bool hasHeldBall;
        private int heldBallId;
        private Vector3 heldBallPosition;

        public bool HasPending { get { return pendingEntry != null; } }

        // 모든 화면: 투사체가 발사됐다 (무기 ID, 공격 칸, 발사 위치). 소리가 쓴다 (2026-12-28)
        public event System.Action<int, AttackSlot, Vector3> ProjectileLaunched;

        // 모든 화면: 투사체가 막는 레이어(벽·바닥)에 닿아 사라졌다 (무기 ID, 공격 칸, 닿은 위치). 벽 타격 이펙트·소리가 쓴다 (2026-12-28)
        public event System.Action<int, AttackSlot, Vector3> ProjectileHitWall;

        private void Awake()
        {
            owner = GetComponentInParent<IHurtTarget>();
        }

        public override void OnNetworkDespawn()
        {
            flights.Clear();
            foreach (var pair in visuals)
            {
                DespawnVisual(pair.Value);
            }
            visuals.Clear();
            pendingEntry = null;
            base.OnNetworkDespawn();
        }

        // 서버: 이번 공격 항목을 맡는다 (Holder.Prepare...)
        public void SetPending(AttackEntry entry, int weaponId, AttackSlot slot, float staggerPower, float damageMultiplier = 1f, float staggerBonus = 0f)
        {
            if (!IsServer)
            {
                return;
            }

            pendingEntry = entry;
            pendingWeaponId = weaponId;
            pendingSlot = slot;
            pendingStaggerPower = staggerPower;
            pendingDamageMultiplier = damageMultiplier;
            pendingStaggerBonus = staggerBonus;

            // 조준은 발사 순간에 정한다 (2026-12-30, 마지막 조준점). lockAimOnStart를 켠 칸만 누른 순간 잰다
            ProjectileData data = entry != null ? entry.Projectile : null;
            hasLockedAimPoint = data != null && data.LockAimOnStart && !data.IsStrikeBall;
            pendingAimDistance = hasLockedAimPoint ? MeasureAimDistance(data.EffectiveRange) : 0f;
            if (hasLockedAimPoint)
            {
                lockedAimPoint = GetAimPoint(pendingAimDistance);
            }
        }

        public void ClearPending()
        {
            pendingEntry = null;
            DropHeldBall();
        }

        // 서버: 치는 공을 띄운다 (Holder.PrepareAttack, SetPending 다음). 탄은 이때 쓴다. 탄이 없으면 공도 없다
        public void SpawnStrikeBall()
        {
            if (!IsServer || pendingEntry == null || pendingEntry.Projectile == null || !pendingEntry.Projectile.IsStrikeBall)
            {
                return;
            }

            DropHeldBall();
            if (weaponHolder == null || !weaponHolder.TryConsumeShot(pendingEntry))
            {
                pendingEntry = null;
                return;
            }

            ProjectileData data = pendingEntry.Projectile;
            hasHeldBall = true;
            heldBallId = nextId++;
            heldBallPosition = transform.root.TransformPoint(data.StrikeBallOffset);
            HeldBallRpc(heldBallId, heldBallPosition, pendingWeaponId, (int)pendingSlot);
        }

        // 서버: 떠 있는 공을 지운다 (치기 전에 공격이 끝남). 쓴 탄은 돌아오지 않는다
        private void DropHeldBall()
        {
            if (!hasHeldBall)
            {
                return;
            }

            hasHeldBall = false;
            EndRpc(heldBallId, heldBallPosition);
        }

        private void Update()
        {
            // 치기 전에 공격이 끝나면(피격, 사망, 무기 교체) 떠 있는 공을 지운다
            if (IsServer && hasHeldBall && (weaponHolder == null || !weaponHolder.IsAttackInProgress))
            {
                pendingEntry = null;
                DropHeldBall();
            }
        }

        // 서버: 애니메이션 이벤트 OnThrowProjectile. 맡은 공격이 없으면 무시한다
        public void FirePending()
        {
            if (!IsServer || pendingEntry == null || pendingEntry.Projectile == null)
            {
                return;
            }

            AttackEntry entry = pendingEntry;
            pendingEntry = null;
            ProjectileData data = entry.Projectile;
            int id;
            Vector3 origin;
            Vector3 aimPoint;

            if (data.IsStrikeBall)
            {
                // 치는 공: 탄은 띄울 때 썼다. 떠 있던 자리에서 기억한 조준점으로
                if (!hasHeldBall)
                {
                    return;
                }

                hasHeldBall = false;
                id = heldBallId;
                heldBallPosition = transform.root.TransformPoint(data.StrikeBallOffset); // 치기 전 공은 Player를 따라온다 (2026-12-30)
                origin = heldBallPosition;
                aimPoint = GetAimPoint(MeasureAimDistance(data.EffectiveRange)); // 치는 순간의 조준점 (2026-12-30, 이전에는 누른 순간 고정)
            }
            else
            {
                if (weaponHolder == null || !weaponHolder.TryConsumeShot(entry))
                {
                    return;
                }

                // 발사 위치: 무기가 붙은 슬롯 (돌멩이 = 오른손, 레이저 헬멧 = 머리)
                Transform mount = weaponHolder.CurrentMountSlot != null ? weaponHolder.CurrentMountSlot : launchPoint;
                origin = mount != null ? mount.position : transform.position;
                aimPoint = hasLockedAimPoint ? lockedAimPoint : GetAimPoint(MeasureAimDistance(data.EffectiveRange)); // 발사 순간의 조준점과 거리 (2026-12-30)
                id = nextId++;
            }

            Vector3 velocity = ComputeLaunchVelocity(origin, aimPoint, data.Speed, data.Gravity);

            Flight flight = new Flight();
            flight.Id = id;
            flight.Origin = origin;
            flight.Velocity = velocity;
            flight.Gravity = data.Gravity;
            flight.Radius = data.Radius;
            flight.MaxLifetime = data.MaxLifetime;
            flight.Damage = (data.HasDamageOverride ? data.DamageOverride : entry.Damage) * pendingDamageMultiplier; // 고정 데미지에도 공격력 증가 (2026-12-27)
            flight.KnockbackSpeed = data.IsStrikeBall ? 0f : entry.KnockbackSpeed; // 치는 공은 휘두르기 칸의 넉백을 쓰지 않는다 (기본값, 2026-12-28 사용자 결정)
            flight.StaggerPower = (data.HasStaggerPowerOverride ? data.StaggerPowerOverride : pendingStaggerPower) + pendingStaggerBonus;
            flight.HitStartDelay = data.HitStartDelay;
            flight.PreviousPosition = origin;
            flight.WeaponId = pendingWeaponId;
            flight.Slot = pendingSlot;
            flights.Add(flight);

#if UNITY_EDITOR
            if (drawDebug)
            {
                Debug.DrawLine(origin, aimPoint, Color.cyan, 3f);
            }
#endif

            LaunchRpc(flight.Id, origin, velocity, data.Gravity, data.MaxLifetime, pendingWeaponId, (int)pendingSlot);
        }

        // 서버: 투사체를 모두 지운다 (던진 사람 사망, 매치 재시작)
        public void ClearAll()
        {
            if (!IsServer)
            {
                return;
            }

            pendingEntry = null;
            DropHeldBall();
            for (int i = flights.Count - 1; i >= 0; i--)
            {
                EndRpc(flights[i].Id, PositionAt(flights[i].Origin, flights[i].Velocity, flights[i].Gravity, flights[i].Age));
            }
            flights.Clear();
        }

        // 조준점: 카메라 정중앙에서 range만큼 앞의 점. 카메라 위치는 궤도 중심 + (yaw, pitch) 회전 × 카메라 기본 오프셋
        public Vector3 GetAimPoint(float range)
        {
            Vector3 cameraPosition;
            Vector3 forward;
            GetAimRay(out cameraPosition, out forward);
            return cameraPosition + forward * range;
        }

        // 서버 기준 카메라 위치와 정면 (조준점, 조준 Ray 공용)
        private void GetAimRay(out Vector3 cameraPosition, out Vector3 forward)
        {
            float yaw = movementBridge != null ? movementBridge.LookYaw : transform.root.eulerAngles.y;
            float pitch = movementBridge != null ? movementBridge.LookPitch : 0f;
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(pitch, 0f, 0f);

            Vector3 center = pitchPivot != null ? pitchPivot.position : transform.root.position + Vector3.up * 1.5f;
            Vector3 cameraOffset = cameraPivot != null ? cameraPivot.localPosition : Vector3.zero;
            Quaternion cameraRotation = cameraPivot != null ? cameraPivot.localRotation : Quaternion.identity;

            cameraPosition = center + rotation * cameraOffset;
            forward = rotation * cameraRotation * Vector3.forward;
        }

        // 조준 거리 (2026-12-27, 2026-12-30 바뀜). 카메라 정중앙으로 range 길이의 Ray를 쏴, 내 캐릭터보다 앞에서 처음 맞은 것(자기 몸 제외)이
        // 무엇이든(벽, 바닥, 상대) 그 거리. 아무것도 없거나 캐릭터 바로 근처(aimMinDistance 이내)면 range
        public float MeasureAimDistance(float range)
        {
            Vector3 cameraPosition;
            Vector3 forward;
            GetAimRay(out cameraPosition, out forward);

            // 내 캐릭터(궤도 중심)보다 카메라 쪽에 있는 것은 뒤라서 건너뛴다. 남은 것 중 가장 가까운 것이 무엇이든(벽, 바닥, 상대) 그 지점을 조준한다 (2026-12-30)
            Vector3 center = pitchPivot != null ? pitchPivot.position : transform.root.position + Vector3.up * 1.5f;
            float minDistance = Vector3.Dot(center - cameraPosition, forward);
            Collider first = null;
            float firstDistance = range;
            int count = Physics.RaycastNonAlloc(cameraPosition, forward, aimHits, range, aimRayLayerMask.value, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider hitCollider = aimHits[i].collider;
                if (hitCollider == null || hitCollider.transform.root == transform.root || aimHits[i].distance <= minDistance)
                {
                    continue;
                }

                if (first == null || aimHits[i].distance < firstDistance)
                {
                    first = hitCollider;
                    firstDistance = aimHits[i].distance;
                }
            }

            // 캐릭터 바로 근처(aimMinDistance 이내, 발밑 바닥 등)에 맞으면 발사 방향이 꺾이므로 기본 거리
            bool tooClose = first != null && Vector3.Distance(cameraPosition + forward * firstDistance, center) < aimMinDistance;
            bool useHit = first != null && !tooClose;
            float result = useHit ? firstDistance : range;
            IHurtTarget target = useHit ? first.GetComponentInParent<IHurtTarget>() : null;
            bool isOpponent = target != null && target != owner;

#if UNITY_EDITOR
            if (drawAimRayDebug)
            {
                Color color = isOpponent ? Color.green : (useHit ? Color.yellow : Color.white); // 초록 상대, 노랑 벽·바닥, 흰색 없음 또는 너무 가까움
                Debug.DrawLine(cameraPosition, cameraPosition + forward * firstDistance, color, aimRayDebugDuration);
            }
#endif
            return result;
        }

        // origin에서 target을 지나는 포물선의 발사 속도. 속도 크기(speed)는 고정하고 각도만 정한다 (낮은 궤적).
        // 닿지 못하면 45°. 중력이 없거나 거의 바로 위·아래면 target을 향해 곧게 쏜다
        public static Vector3 ComputeLaunchVelocity(Vector3 origin, Vector3 target, float speed, float gravity)
        {
            Vector3 delta = target - origin;
            Vector3 flat = new Vector3(delta.x, 0f, delta.z);
            float x = flat.magnitude;
            float y = delta.y;

            if (gravity <= Mathf.Epsilon || x < 0.01f)
            {
                return delta.sqrMagnitude > Mathf.Epsilon ? delta.normalized * speed : Vector3.forward * speed;
            }

            float v2 = speed * speed;
            float discriminant = v2 * v2 - gravity * (gravity * x * x + 2f * y * v2);
            float angle = discriminant < 0f
                ? 45f * Mathf.Deg2Rad
                : Mathf.Atan((v2 - Mathf.Sqrt(discriminant)) / (gravity * x));

            Vector3 direction = flat / x;
            return direction * (Mathf.Cos(angle) * speed) + Vector3.up * (Mathf.Sin(angle) * speed);
        }

        private static Vector3 PositionAt(Vector3 origin, Vector3 velocity, float gravity, float time)
        {
            return origin + velocity * time + Vector3.down * (0.5f * gravity * time * time);
        }

        private void LateUpdate()
        {
            if (IsServer)
            {
                UpdateFlights(Time.deltaTime);
            }

            UpdateVisuals(Time.deltaTime);
        }

        // 서버: 이동과 판정
        private void UpdateFlights(float deltaTime)
        {
            for (int i = flights.Count - 1; i >= 0; i--)
            {
                Flight flight = flights[i];
                flight.Age += deltaTime;
                Vector3 current = PositionAt(flight.Origin, flight.Velocity, flight.Gravity, flight.Age);

                AttackSweepData sweepData = MakeSweepData(flight.PreviousPosition, current, flight.Radius);
                DamageTax damageTax = new DamageTax();
                damageTax.StandardDamage = flight.Damage;
                damageTax.KnockbackSpeed = flight.KnockbackSpeed;
                damageTax.Kind = AttackKind.Projectile;
                damageTax.StaggerPower = flight.StaggerPower;
                damageTax.WeaponId = flight.WeaponId;
                damageTax.Slot = flight.Slot;
                Vector3 travel = current - flight.PreviousPosition;
                damageTax.TravelDirection = travel.sqrMagnitude > 0.000001f ? travel.normalized : Vector3.zero; // 흘리기는 날아온 방향을 본다

                bool isBlocked;
                Collider blockCollider;
                Vector3 blockPoint;
                int hits = 0;
                if (flight.Age < flight.HitStartDelay)
                {
                    // 아직 Player를 맞히지 않는 시간: 벽·바닥에만 막힌다 (야구공, 휘두르기가 먼저 맞히게, 2026-12-30)
                    float blockT;
                    isBlocked = AttackResolver.FindBlock(sweepData, blockLayerMask, out blockT, out blockCollider, out blockPoint);
                }
                else
                {
                    hits = AttackResolver.Resolve(sweepData, owner, flight.HitTargets, blockLayerMask, damageTax, 1,
                        out isBlocked, out blockCollider, out blockPoint);
                }

#if UNITY_EDITOR
                if (drawDebug)
                {
                    Debug.DrawLine(flight.PreviousPosition, current, Color.yellow, 3f);
                }
#endif

                if (hits > 0 || isBlocked || flight.Age >= flight.MaxLifetime)
                {
                    if (isBlocked && hits == 0)
                    {
                        WallHitRpc(blockPoint, flight.WeaponId, (int)flight.Slot); // 상대가 아니라 벽·바닥에 닿음 (2026-12-28)
                    }

                    EndRpc(flight.Id, isBlocked ? blockPoint : current);
                    flights.RemoveAt(i);
                    continue;
                }

                flight.PreviousPosition = current;
            }
        }

        private static AttackSweepData MakeSweepData(Vector3 previous, Vector3 current, float radius)
        {
            AttackPose previousPose = new AttackPose();
            previousPose.Center = previous;
            previousPose.Rotation = Quaternion.identity;
            previousPose.TrackPoints = new Vector3[] { previous };
            previousPose.TrackCount = 1;
            previousPose.Depth = radius * 2f;

            AttackPose currentPose = previousPose;
            currentPose.Center = current; // 넉백 기준점: 투사체 위치
            currentPose.TrackPoints = new Vector3[] { current };

            AttackSweepData data = new AttackSweepData();
            data.PreviousPose = previousPose;
            data.CurrentPose = currentPose;
            data.LocalBase = Vector3.zero;
            data.LocalTip = Vector3.zero;
            data.Depth = radius * 2f;
            return data;
        }

        [Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Reliable)]
        private void LaunchRpc(int id, Vector3 origin, Vector3 velocity, float gravity, float maxLifetime, int weaponId, int slot)
        {
            if (ProjectileLaunched != null)
            {
                ProjectileLaunched(weaponId, (AttackSlot)slot, origin); // 소리 (2026-12-28)
            }

            AttackEntry entry = weaponHolder != null ? weaponHolder.GetAttackEntry(weaponId, (AttackSlot)slot) : null;
            GameObject prefab = entry != null && entry.Projectile != null ? entry.Projectile.VisualPrefab : null;
            if (prefab == null)
            {
                return;
            }

            Visual visual;
            if (!visuals.TryGetValue(id, out visual)) // 치는 공은 떠 있던 모델을 그대로 날린다
            {
                visual = new Visual();
                visual.Object = SpawnVisual(prefab, origin);
                visuals[id] = visual;
            }

            visual.FollowRoot = false;
            visual.Origin = origin;
            visual.Velocity = velocity;
            visual.Gravity = gravity;
            visual.MaxLifetime = maxLifetime;
            visual.Age = 0f;
        }

        // 모든 화면: 떠 있는 치는 공 (움직이지 않는다. LaunchRpc가 같은 id로 날리고, EndRpc가 지운다)
        [Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Reliable)]
        private void HeldBallRpc(int id, Vector3 position, int weaponId, int slot)
        {
            AttackEntry entry = weaponHolder != null ? weaponHolder.GetAttackEntry(weaponId, (AttackSlot)slot) : null;
            GameObject prefab = entry != null && entry.Projectile != null ? entry.Projectile.VisualPrefab : null;
            if (prefab == null)
            {
                return;
            }

            Visual visual = new Visual();
            visual.Origin = position;
            visual.Velocity = Vector3.zero;
            visual.Gravity = 0f;
            visual.MaxLifetime = 10f; // 치기 전 최대 (클립 2.2초보다 넉넉히)
            visual.FollowRoot = true; // 치기 전까지 Player를 따라온다 (2026-12-30)
            visual.LocalOffset = entry.Projectile.StrikeBallOffset;
            visual.Object = SpawnVisual(prefab, position);
            visuals[id] = visual;
        }

        // 모든 화면: 투사체가 벽·바닥에 닿음 (2026-12-28)
        [Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Reliable)]
        private void WallHitRpc(Vector3 position, int weaponId, int slot)
        {
            if (ProjectileHitWall != null)
            {
                ProjectileHitWall(weaponId, (AttackSlot)slot, position);
            }
        }

        [Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Reliable)]
        private void EndRpc(int id, Vector3 position)
        {
            Visual visual;
            if (visuals.TryGetValue(id, out visual))
            {
                if (visual.Object != null)
                {
                    visual.Object.transform.position = position; // 꼬리가 끝난 위치까지 이어진다
                }

                DespawnVisual(visual);
                visuals.Remove(id);
            }
        }

        // 모든 화면: 같은 포물선으로 움직인다. 끝 RPC가 오지 않아도 최대 비행 시간이 조금 지나면 지운다
        private void UpdateVisuals(float deltaTime)
        {
            expiredVisuals.Clear();
            foreach (var pair in visuals)
            {
                Visual visual = pair.Value;
                visual.Age += deltaTime;
                if (visual.Object != null)
                {
                    visual.Object.transform.position = visual.FollowRoot
                        ? transform.root.TransformPoint(visual.LocalOffset)
                        : PositionAt(visual.Origin, visual.Velocity, visual.Gravity, visual.Age);
                }

                if (visual.Age > visual.MaxLifetime + 1f)
                {
                    expiredVisuals.Add(pair.Key);
                }
            }

            for (int i = 0; i < expiredVisuals.Count; i++)
            {
                DespawnVisual(visuals[expiredVisuals[i]]);
                visuals.Remove(expiredVisuals[i]);
            }
        }

        // 화면용 모델 생성 / 삭제 (풀링이 필요해지면 여기만 바꾼다)
        private GameObject SpawnVisual(GameObject prefab, Vector3 position)
        {
            return Instantiate(prefab, position, Quaternion.identity);
        }

        private void DespawnVisual(Visual visual)
        {
            if (visual != null && visual.Object != null)
            {
                EffectFade.Release(visual.Object);
                visual.Object = null;
            }
        }
    }
}
