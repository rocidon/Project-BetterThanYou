using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace ClaudeScript
{
    // 광선 공격 (GamePlay, 레이저 헬멧 2026-12-25). 광선의 값과 규칙은 BeamData의 주석을 따른다.
    // 1. 공격 직전 PlayerWeaponHolder가 StartBeam을 부른다 (서버). 쏘는 시간은 클립이 아니라 BeamData.duration이다
    // 2. 쏘는 동안 (서버)
    //    - tickInterval마다 무기 슬롯(머리)에서 조준점 방향으로 굵은 선 하나를 AttackResolver로 판정한다 (가장 먼저 닿은 한 명, 막는 레이어에 막힘)
    //      조준 거리는 판정 간격마다 다시 잰다 (aimSource.MeasureAimDistance, 2026-12-27). 판정 길이는 Range 그대로. 다른 화면은 aimDistance로 같은 방향을 그린다
    //      다른 공격과 같은 경직·무적 규칙을 따른다 (경직치 = 무기 경직치 × 칸 배율, 2026-12-26. 이전에는 무적 무시·반응 없음)
    //    - 에너지를 쏘는 시간만큼 쓴다 (Holder.DrainEnergy). 다 떨어지면 멈춘다
    //    - 몸을 조준 반대 방향으로 민다 (PlayerMovement 공격 이동. pushVertical이면 위아래 포함 = 반동). 방향은 조준을 따라 갱신한다
    //    - 사망, 경직이면 멈춘다. 무기를 바꾸면 Holder가 멈춘다
    // 3. 쏘는 동안은 공격 중이다 (PlayerActionGate). 몸은 카메라를 따라 돌고, 오너 카메라는 느려진다 (LookSpeedMultiplier, PlayerCameraController)
    // 4. 화면 표시: 쏘는 중인 무기 ID와 칸을 NetworkVariable로 알리고, 각 화면이 BeamData.visualPrefab을 그린다 (2026-12-25, WeaponEffect.md "B. 광선 막대")
    //    - 루트를 무기 슬롯(머리)에 두고 +Z를 조준 방향으로 돌린다
    //    - 끝점 거리 d: 굵기의 구를 쏴서 벽·바닥(blockLayerMask)과 상대 몸(bodyLayerMask, 자기 몸 제외) 중 처음 닿은 곳. 없으면 사거리
    //    - 루트 아래 모든 LineRenderer를 로컬 (0, 0, 0) → (0, 0, d)로, 자식 BeamEnd를 (0, 0, d)로 옮기고 닿았을 때만 켠다. 굵기·색은 Prefab 값 그대로
    //    - 끝나면 선은 바로 끄고 파티클은 꼬리가 사라진 뒤 지운다 (EffectFade)
    public class PlayerBeamCaster : NetworkBehaviour
    {
        [SerializeField] private PlayerWeaponHolder weaponHolder;
        [SerializeField] private PlayerActionGate actionGate;
        [SerializeField] private PlayerMovement playerMovement;
        [SerializeField] private PlayerProjectileLauncher aimSource; // 조준점 계산 (카메라 yaw/pitch, 투척과 같은 방식)
        [SerializeField] private PlayerAnimator playerAnimator; // 광선 동안 자세 유지 (IsBeaming, 2026-12-26). 비면 Player 아래에서 찾는다
        [SerializeField] private LayerMask blockLayerMask; // 광선을 막는 레이어 (Wall, Ground)
        [SerializeField] private LayerMask bodyLayerMask; // 화면의 선이 멈추는 몸 레이어 (Player). 비면 "Player" 레이어
        [SerializeField] private bool drawDebug = false; // Scene 뷰에 판정 선을 그린다 (에디터)

        private NetworkVariable<int> firingWeaponId = new NetworkVariable<int>(
            PlayerWeaponHolder.NoWeapon,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
            );
        private NetworkVariable<int> chargingWeaponId = new NetworkVariable<int>( // 차지 중인 무기 ID (2026-12-26). 칸은 firingSlot
            PlayerWeaponHolder.NoWeapon,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
            );
        private NetworkVariable<int> firingSlot = new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
            );

        private NetworkVariable<float> aimDistance = new NetworkVariable<float>( // 조준 거리 (2026-12-27). 0이면 Range
            0f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
            );

        // 서버
        private bool isFiring; // 차지 중에도 true (공격 중)
        private bool isCharging;
        private float chargeEndTime;
        private int chargeWeaponId;
        private BeamData data;
        private float staggerPower; // 이번 광선의 경직치 (2026-12-26)
        private float damageMultiplier = 1f; // 서버: 쏘기 시작할 때의 공격력 증가 배율 (2026-12-27)
        private float endTime;
        private float nextTickTime;
        private bool isPushing;
        private readonly List<IHurtTarget> hitTargets = new List<IHurtTarget>();
        private IHurtTarget owner;

        // 모든 화면
        private const string BeamEndName = "BeamEnd";
        private GameObject visualObject;
        private LineRenderer[] visualLines;
        private Transform visualEnd; // 끝점 이펙트 (없어도 된다)
        private BeamData visualData;
        private readonly RaycastHit[] visualHits = new RaycastHit[8];

        public bool IsFiring { get { return isFiring; } } // 서버

        // 모든 화면: 쏘는 중인 광선의 무기 ID와 칸 (쏘지 않으면 NoWeapon). 공격 이펙트가 쓴다 (2026-12-25)
        public int FiringWeaponId { get { return firingWeaponId.Value; } }
        public AttackSlot FiringSlot { get { return (AttackSlot)firingSlot.Value; } }
        // 모든 화면: 차지 중인 광선의 무기 ID (차지 중이 아니면 NoWeapon). 칸은 FiringSlot. 차지 이펙트가 쓴다 (2026-12-26)
        public int ChargingWeaponId { get { return chargingWeaponId.Value; } }

        // 모든 화면: 쏘는 동안 카메라 회전 배율 (아니면 1)
        public float LookSpeedMultiplier
        {
            get
            {
                BeamData firing = GetFiringData();
                return firing != null ? firing.LookSpeedMultiplier : 1f;
            }
        }

        private void Awake()
        {
            owner = GetComponentInParent<IHurtTarget>();
            if (playerAnimator == null)
            {
                playerAnimator = transform.root.GetComponentInChildren<PlayerAnimator>(true);
            }

            if (bodyLayerMask.value == 0)
            {
                bodyLayerMask = LayerMask.GetMask("Player");
            }
        }

        public override void OnNetworkDespawn()
        {
            HideVisual();
            isFiring = false;
            base.OnNetworkDespawn();
        }

        // 서버: 광선 시작 (Holder.PrepareAttack)
        public void StartBeam(AttackEntry entry, int weaponId, AttackSlot slot, float beamStaggerPower, float beamDamageMultiplier = 1f)
        {
            if (!IsServer || entry == null || entry.Beam == null)
            {
                return;
            }

            StopBeam();
            data = entry.Beam;
            staggerPower = beamStaggerPower;
            damageMultiplier = beamDamageMultiplier; // 광선이 끝날 때까지 같은 값 (공격력 증가, 2026-12-27)
            isFiring = true;
            if (playerAnimator != null)
            {
                playerAnimator.SetBeaming(true); // 차지부터 광선 끝까지 자세 유지
            }

            firingSlot.Value = (int)slot;
            isPushing = false;

            if (data.ChargeTime > 0f)
            {
                // 차지: 피해·밀려남·에너지 소모 없이 기다린 뒤 쏜다 (2026-12-26)
                isCharging = true;
                chargeEndTime = Time.time + data.ChargeTime;
                chargeWeaponId = weaponId;
                chargingWeaponId.Value = weaponId;
                return;
            }

            BeginFiring(weaponId);
        }

        // 서버: 실제로 쏘기 시작 (차지가 없으면 StartBeam에서 바로)
        private void BeginFiring(int weaponId)
        {
            isCharging = false;
            if (chargingWeaponId.Value != PlayerWeaponHolder.NoWeapon)
            {
                chargingWeaponId.Value = PlayerWeaponHolder.NoWeapon;
            }

            endTime = Time.time + data.Duration;
            nextTickTime = Time.time; // 쏘는 순간 첫 피해
            firingWeaponId.Value = weaponId;
            UpdateAimDistance(); // 밀려남 방향도 이 거리 기준

            if (data.PushSpeed > 0f && playerMovement != null)
            {
                playerMovement.StartAttackMove(GetPushVelocity(data), data.Duration, null, data.PushVertical);
                isPushing = true;
            }
        }

        // 서버: 광선을 멈춘다 (시간이 다 됨, 에너지 없음, 사망, 경직, 무기 교체)
        public void StopBeam()
        {
            if (!IsServer)
            {
                return;
            }

            isFiring = false;
            isCharging = false;
            data = null;
            if (playerAnimator != null)
            {
                playerAnimator.SetBeaming(false); // 시간 끝, 에너지 없음, 사망, 경직, 무기 교체 모두 여기를 지난다
            }

            if (chargingWeaponId.Value != PlayerWeaponHolder.NoWeapon)
            {
                chargingWeaponId.Value = PlayerWeaponHolder.NoWeapon;
            }

            if (firingWeaponId.Value != PlayerWeaponHolder.NoWeapon)
            {
                firingWeaponId.Value = PlayerWeaponHolder.NoWeapon;
            }

            if (aimDistance.Value != 0f)
            {
                aimDistance.Value = 0f;
            }

            if (isPushing && playerMovement != null)
            {
                playerMovement.StopAttackMove();
            }
            isPushing = false;
        }

        private void Update()
        {
            if (!IsServer || !isFiring)
            {
                return;
            }

            if (actionGate != null && (actionGate.IsDead || actionGate.IsHitReacting))
            {
                StopBeam();
                return;
            }

            if (isCharging)
            {
                if (Time.time < chargeEndTime)
                {
                    return;
                }

                BeginFiring(chargeWeaponId);
            }

            while (isFiring && Time.time >= nextTickTime && nextTickTime < endTime)
            {
                Tick();
                nextTickTime += data.TickInterval;
            }

            if (weaponHolder != null && !weaponHolder.DrainEnergy(Time.deltaTime * data.EnergyPerSecond))
            {
                Debug.Log("[PlayerBeamCaster] Out of energy. Beam stops.");
                StopBeam();
                return;
            }

            if (Time.time >= endTime)
            {
                StopBeam();
                return;
            }

            if (isPushing && playerMovement != null)
            {
                playerMovement.SetAttackMoveVelocity(GetPushVelocity(data));
            }
        }

        // 서버: 피해 한 번. 시작점에서 사거리 끝까지 선 하나를 궤적으로 보고 공용 판정을 쓴다
        private void Tick()
        {
            UpdateAimDistance(); // 간격마다 조준 거리를 다시 잰다 (2026-12-27)
            Vector3 origin;
            Vector3 direction;
            GetBeam(data, out origin, out direction);
            Vector3 end = origin + direction * data.Range;

            AttackSweepData sweepData = MakeSweepData(origin, end, data.Thickness);
            DamageTax damageTax = new DamageTax();
            damageTax.StandardDamage = data.TickDamage * damageMultiplier;
            damageTax.StaggerPower = staggerPower;
            damageTax.Kind = AttackKind.Beam; // 흘리기는 쏜 위치(머리) 쪽을 본다
            damageTax.WeaponId = firingWeaponId.Value;
            damageTax.Slot = (AttackSlot)firingSlot.Value;

            hitTargets.Clear(); // 간격마다 다시 맞는다
            bool isBlocked;
            Collider blockCollider;
            Vector3 blockPoint;
            AttackResolver.Resolve(sweepData, owner, hitTargets, blockLayerMask, damageTax, 1, out isBlocked, out blockCollider, out blockPoint);

#if UNITY_EDITOR
            if (drawDebug)
            {
                Debug.DrawLine(origin, isBlocked ? blockPoint : end, hitTargets.Count > 0 ? Color.red : Color.magenta, data.TickInterval);
            }
#endif
        }

        // 시작점 = 무기 슬롯(머리), 방향 = 시작점에서 조준점(카메라 정중앙, 사거리 앞)으로
        private void GetBeam(BeamData beam, out Vector3 origin, out Vector3 direction)
        {
            Transform mount = weaponHolder != null ? weaponHolder.CurrentMountSlot : null;
            origin = mount != null ? mount.position : transform.root.position + Vector3.up * 1.6f;
            float aim = aimDistance.Value > 0f ? aimDistance.Value : beam.Range; // 조준 거리 (2026-12-27)
            Vector3 aimPoint = aimSource != null ? aimSource.GetAimPoint(aim) : origin + transform.root.forward * beam.Range;
            Vector3 delta = aimPoint - origin;
            direction = delta.sqrMagnitude > Mathf.Epsilon ? delta.normalized : transform.root.forward;
        }

        // 서버: 조준 거리를 재서 알린다. 거의 같으면 쓰지 않는다
        private void UpdateAimDistance()
        {
            if (data == null)
            {
                return;
            }

            float distance = aimSource != null ? aimSource.MeasureAimDistance(data.Range) : data.Range;
            if (Mathf.Abs(aimDistance.Value - distance) > 0.01f)
            {
                aimDistance.Value = distance;
            }
        }

        // 조준 반대 방향. 수평만이면 위아래를 뺀다
        private Vector3 GetPushVelocity(BeamData beam)
        {
            Vector3 origin;
            Vector3 direction;
            GetBeam(beam, out origin, out direction);
            Vector3 push = -direction;
            if (!beam.PushVertical)
            {
                push.y = 0f;
                push = push.sqrMagnitude > Mathf.Epsilon ? push.normalized : -transform.root.forward;
            }

            return push * beam.PushSpeed;
        }

        private static AttackSweepData MakeSweepData(Vector3 start, Vector3 end, float thickness)
        {
            AttackPose previousPose = new AttackPose();
            previousPose.Center = start; // 넉백 기준점 (광선은 피격 반응이 없어 쓰지 않는다)
            previousPose.Rotation = Quaternion.identity;
            previousPose.TrackPoints = new Vector3[] { start };
            previousPose.TrackCount = 1;
            previousPose.Depth = thickness;

            AttackPose currentPose = previousPose;
            currentPose.TrackPoints = new Vector3[] { end };

            AttackSweepData sweepData = new AttackSweepData();
            sweepData.PreviousPose = previousPose;
            sweepData.CurrentPose = currentPose;
            sweepData.LocalBase = Vector3.zero;
            sweepData.LocalTip = Vector3.zero;
            sweepData.Depth = thickness;
            return sweepData;
        }

        // 모든 화면: 쏘는 중인 광선의 값 (없으면 null)
        private BeamData GetFiringData()
        {
            if (firingWeaponId.Value == PlayerWeaponHolder.NoWeapon || weaponHolder == null)
            {
                return null;
            }

            AttackEntry entry = weaponHolder.GetAttackEntry(firingWeaponId.Value, (AttackSlot)firingSlot.Value);
            return entry != null ? entry.Beam : null;
        }

        private void LateUpdate()
        {
            BeamData firing = GetFiringData();
            if (firing == null)
            {
                HideVisual();
                return;
            }

            if (visualObject == null || visualData != firing)
            {
                ShowVisual(firing);
            }

            Vector3 origin;
            Vector3 direction;
            GetBeam(firing, out origin, out direction);
            bool hasHit;
            float length = GetVisualLength(firing, origin, direction, out hasHit);

            visualObject.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(direction));
            Vector3 end = new Vector3(0f, 0f, length);
            for (int i = 0; i < visualLines.Length; i++)
            {
                if (visualLines[i] != null)
                {
                    visualLines[i].SetPosition(1, end);
                }
            }

            if (visualEnd != null)
            {
                visualEnd.localPosition = end;
                if (visualEnd.gameObject.activeSelf != hasHit)
                {
                    visualEnd.gameObject.SetActive(hasHit); // 허공(사거리 끝)에서는 끈다
                }
            }
        }

        // 모든 화면: 선의 길이. 벽·바닥과 상대 몸 중 처음 닿은 곳 (자기 몸 제외). 판정과 따로 매 프레임 각 화면이 잰다
        private float GetVisualLength(BeamData beam, Vector3 origin, Vector3 direction, out bool hasHit)
        {
            hasHit = false;
            float length = beam.Range;
            int count = Physics.SphereCastNonAlloc(origin, beam.Thickness * 0.5f, direction, visualHits, beam.Range,
                blockLayerMask.value | bodyLayerMask.value, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider hitCollider = visualHits[i].collider;
                if (hitCollider == null || hitCollider.transform.root == transform.root)
                {
                    continue;
                }

                if (visualHits[i].distance < length)
                {
                    length = visualHits[i].distance;
                    hasHit = true;
                }
            }

            return length;
        }

        // 화면용 광선 생성 / 삭제
        private void ShowVisual(BeamData beam)
        {
            HideVisual();
            visualData = beam;
            if (beam.VisualPrefab != null)
            {
                visualObject = Instantiate(beam.VisualPrefab);
                visualLines = visualObject.GetComponentsInChildren<LineRenderer>(true);
                visualEnd = FindChild(visualObject.transform, BeamEndName);
            }

            if (visualLines == null || visualLines.Length == 0)
            {
                // Prefab이 없거나 선이 없으면 빨간 선 하나
                if (visualObject == null)
                {
                    visualObject = new GameObject("BeamVisual");
                }

                LineRenderer line = visualObject.AddComponent<LineRenderer>();
                line.startWidth = beam.VisualWidth;
                line.endWidth = beam.VisualWidth;
                line.startColor = Color.red;
                line.endColor = Color.red;
                visualLines = new LineRenderer[] { line };
            }

            for (int i = 0; i < visualLines.Length; i++)
            {
                visualLines[i].useWorldSpace = false;
                visualLines[i].positionCount = 2;
                visualLines[i].SetPosition(0, Vector3.zero);
            }
        }

        private void HideVisual()
        {
            if (visualObject != null)
            {
                EffectFade.Release(visualObject); // 선은 바로 끄고, 파티클(MuzzleGlow, BeamEnd)은 꼬리가 사라진 뒤
            }

            visualObject = null;
            visualLines = null;
            visualEnd = null;
            visualData = null;
        }

        private static Transform FindChild(Transform parent, string childName)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child.name == childName)
                {
                    return child;
                }

                Transform found = FindChild(child, childName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
