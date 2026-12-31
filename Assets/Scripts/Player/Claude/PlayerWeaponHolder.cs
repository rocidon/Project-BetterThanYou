using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace ClaudeScript
{
    // 무기 장착 관리. 무기 하나 = Prefab 하나이고, 목록 순서가 무기 ID이다.
    // 1. 서버가 장착 ID(NetworkVariable)를 바꾼다. (Equip)
    // 2. ID가 바뀌면 서버와 모든 클라이언트가 각자 손(weaponSlot) 아래의 무기를 교체하고 공격 클립을 교체한다.
    //    (NGO는 NetworkObject를 본 아래에 둘 수 없어서, 무기는 각자 생성하는 일반 오브젝트이다)
    // 3. 무기의 값은 무기 Prefab의 PlayerWeapon.DataSet(WeaponDataSet)에서 읽는다. DataSet은 모든 머신에 같은 에셋이라 동기화하지 않는다.
    // 공격 슬롯 6개: 지상 Attack/Attack2/Attack3(상체), Special(전신), 공중 JumpAttack/JumpSpecial(전신).
    //   장착할 때 Override 슬롯을 모두 다시 쓴다. 무기에 없는 슬롯은 자리표시용 클립(판정 이벤트 없음)으로 되돌린다.
    //   (실제 방어는 Combat이 무기에 있는 공격만 Trigger를 보내는 정책. 슬롯 다시 쓰기는 보조)
    // 공격 직전 준비(Prepare..., 서버): 그 공격의 판정 모양(AttackTrackPoint)과 데미지를 AttackTracker에 넘기고, 이동 가능 여부(canMove)를 기억한다.
    //   판정 모양: Weapon = 무기 Prefab의 AttackTrackPoint, RightHand/LeftHand/RightFoot/LeftFoot = 그 부위 슬롯의 AttackTrackPoint
    // 무기 정보 UI(WeaponInfoUI)가 읽는 표시 데이터(IReadOnlyWeaponDisplayData)도 제공한다.
    // 투척 무기 (2026-12-25): 투척 공격(AttackEntry.projectile)은 판정 모양 대신 PlayerProjectileLauncher에 맡긴다.
    //   남은 수(탄창, 예비)는 여기에 두고 동기화한다. 장착할 때 투척 DataSet 값으로 채운다. 같은 무기를 다시 주워도 새로 채운다
    //   탄창이 비고 예비가 있으면 자동 재장전, R(StartReload)은 미리 채우기. 재장전 시간은 투척 DataSet의 reloadTime
    //   탄창과 예비가 모두 0이면 던지는 모션이 끝난 뒤 버린다(Discard → 맨손)
    // 레이저 헬멧 (2026-12-25): 머리 슬롯 장착(WeaponDataSet.mount), 에너지(energyCapacity, 탄창 대신. 0~1 비율로 동기화), 공격별 쿨타임(AttackEntry.cooldown),
    //   광선 공격(AttackEntry.beam)은 PlayerBeamCaster에 맡긴다. 에너지가 0이 되면 공격이 끝난 뒤 버린다
    // 내구도 (2026-12-25): 탄(탄창·에너지)과 따로 둔다(durability, 0~1). 공격 항목의 durabilityCost만큼 공격을 시작할 때 쓴다. 둘 중 하나라도 0이 되면 버린다.
    // 권투 글러브 (2026-12-25): 내구도를 쓴다. 왼손 모델(PlayerWeapon.leftHandModel)은 왼손 슬롯으로 옮긴다.
    //   누르자마자 돌진(dashOnPress, 카메라 방향 가능), 시작 무적(invincibleTime), 판정 없는 공격(AttackPart.None)
    // 무기 정보 UI의 AMMO 칸 문자열(AmmoText): 투척 = 탄창/예비, 게이지 = 남은 % 정수, 제한 없음 = "-" (UI 요청 claude/WeaponAmmoUIRequest.md)
    public class PlayerWeaponHolder : NetworkBehaviour, IReadOnlyWeaponDisplayData
    {
        public const int NoWeapon = -1;

        [Header("Weapon")]
        [SerializeField] private List<GameObject> weaponPrefabs = new List<GameObject>(); // 인덱스 = 무기 ID
        [SerializeField] private int defaultWeaponId = 0;
        [SerializeField] private Transform weaponSlot; // RWeaponSlot. 무기 장착 위치이자 오른손 판정(AttackPart.RightHand) 기준
        [SerializeField] private Transform leftWeaponSlot; // LWeaponSlot. 왼손 판정(AttackPart.LeftHand) 기준. 이후 양손 무기의 왼손 장착 위치 후보
        [SerializeField] private Transform rightFootSlot; // RFootSlot. 오른발 판정 기준
        [SerializeField] private Transform leftFootSlot; // LFootSlot. 왼발 판정 기준
        [SerializeField] private AttackTracker attackTracker; // 공격 판정 추적 (GamePlay)
        [SerializeField] private PlayerProjectileLauncher projectileLauncher; // 투척 공격 발사 (GamePlay)
        [SerializeField] private PlayerAnimator attackAnimator; // 다 쓴 투척 무기는 던지는 모션이 끝난 뒤 버린다 (IsAttacking)
        [SerializeField] private PlayerMovement playerMovement; // 돌진 (공격 중 몸 이동)
        [SerializeField] private LayerMask shockwaveBlockMask; // 충격파를 가리는 레이어 (Wall)
        [SerializeField] private LayerMask shockwaveGroundMask; // 충격파 중심을 내릴 바닥 레이어 (Ground). 비면 "Ground" 레이어
        [SerializeField] private Transform bodySlot; // BodySlot. 몸 판정(AttackPart.Body) 기준. 루트에 붙어 모션과 관계없이 몸통을 따라간다 (망치 돌진, 2026-12-25)
        [SerializeField] private Transform headSlot; // HeadSlot. 머리에 쓰는 무기의 장착 위치이자 투사체·광선이 나가는 위치 (2026-12-25)
        [SerializeField] private PlayerBeamCaster beamCaster; // 광선 공격 (GamePlay, 2026-12-25)

        [Header("Break Dissolve")] // 버려지는 무기가 녹아 사라지는 연출 (claude/WeaponBreakDissolveRequest.md, 2026-12-27)
        [SerializeField] private Material breakDissolveTemplate; // M_DissolveBreak (빨간 테두리). 비면 연출 없이 바로 사라진다
        [SerializeField] private float breakDissolveDuration = 1f; // 초
        [SerializeField, Range(0f, 1f)] private float breakDissolveEndProgress = 0f; // 이 진행도에서 끝내고 지운다 (0 = 끝까지)
        [SerializeField] private float airHoverMaxTime = 1.5f; // 공중 정지의 최대 시간 (초, 2026-12-30). 판정 시작이 오지 않아도 이 시간이 지나면 떨어진다
        [SerializeField] private float slamMaxTime = 1f; // 내려꽂기의 최대 시간 (초). 보통 그 전에 착지해서 멈춘다
        [SerializeField] private float aimDashMaxUpAngle = 10f; // 조준 방향 돌진(CameraAim)의 위쪽 최대 각도 (2026-12-30). 하늘로 날아다니지 않게
        [SerializeField] private float aimDashMaxDownAngle = 60f; // 아래쪽 최대 각도
        [SerializeField] private float pickupInvincibleTime = 0.5f; // 무기를 주운 순간 무적 시간 (초, 2026-12-29). 맨손 구간 완화. 줍기(Equip(GameObject))만
        [SerializeField] private SoundCue breakSound; // 무기가 다 닳아 버려지는 소리 (2026-12-28, 모든 무기 공통). 비면 없음

        [Header("Animation")]
        [SerializeField] private Animator playerAnimator;
        [SerializeField] private AnimationClip baseAttackClip; // 원본 컨트롤러의 Attack State 클립 (Override 슬롯 기준, 콤보 1타)
        [SerializeField] private AnimationClip combo2SlotClip; // Attack2 State의 자리표시용 클립 (AttackSlot_Combo2)
        [SerializeField] private AnimationClip combo3SlotClip; // Attack3 State의 자리표시용 클립 (AttackSlot_Combo3)
        [SerializeField] private AnimationClip specialSlotClip; // Special State의 자리표시용 클립 (AttackSlot_Special)
        [SerializeField] private AnimationClip jumpAttackSlotClip; // JumpAttack State의 자리표시용 클립 (AttackSlot_JumpAttack)
        [SerializeField] private AnimationClip jumpSpecialSlotClip; // JumpSpecial State의 자리표시용 클립 (AttackSlot_JumpSpecial)

        [Header("Upper Locomotion Slots (2026-12-26)")]
        // 무기별 상체 대기·이동 클립으로 바꿔 끼울 원본 클립 (Override 슬롯 키). 무기 DataSet의 칸이 비어 있으면 원본 그대로
        [SerializeField] private AnimationClip upperIdleSlotClip; // UpperIdle
        [SerializeField] private AnimationClip upperForwardSlotClip; // UpperWalking
        [SerializeField] private AnimationClip upperBackwardSlotClip; // UpperWalkingBackward
        [SerializeField] private AnimationClip upperLeftSlotClip; // UpperLeftStrafeWalking
        [SerializeField] private AnimationClip upperRightSlotClip; // UpperRightStrafeWalking

        private NetworkVariable<int> equippedWeaponId = new NetworkVariable<int>(
            NoWeapon,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
            );

        // 투척 무기의 남은 수 (서버 쓰기). UI가 읽을 수 있다
        private NetworkVariable<int> magazineAmmo = new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
            );
        private NetworkVariable<int> reserveAmmo = new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
            );
        // 에너지 무기의 남은 양 (0~1, 서버 쓰기). UI가 읽을 수 있다 (2026-12-25)
        private NetworkVariable<float> energy = new NetworkVariable<float>(
            0f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
            );
        // 내구도 (0~1, 서버 쓰기). 탄과 따로이다 (2026-12-25)
        private NetworkVariable<float> durability = new NetworkVariable<float>(
            0f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
            );
        // 칸별 쿨타임이 끝나는 서버 시각 (NGO ServerTime). 모든 화면에 동기화해 UI가 남은 시간을 읽는다 (2026-12-27, 이전에는 서버만 앎). 0 = 없음
        // 지금 공격의 카메라 회전 속도 배율 (2026-12-30). 서버가 공격 준비 때 쓰고 공격이 끝나면 1. 오너 카메라가 읽는다
        private NetworkVariable<float> attackLookSpeed = new NetworkVariable<float>(
            1f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private NetworkVariable<CooldownTimes> cooldownEnds = new NetworkVariable<CooldownTimes>(
            default(CooldownTimes),
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
            );
        // 서버: 모션이 끝나면 시작할 쿨타임 (AttackEntry.CooldownStartsAtEnd, 맨손 흘리기)
        private bool hasPendingEndCooldown;
        private AttackSlot pendingEndCooldownSlot;
        private float pendingEndCooldownDuration;
        private Transform currentMountSlot; // 지금 무기가 붙은 슬롯 (오른손 또는 머리). 모든 인스턴스
        private GameObject currentLeftObject; // 왼손 슬롯으로 옮긴 모델 (양손 글러브). 모든 인스턴스

        private ProjectileData ammoData; // 장착 무기의 탄창 값 (투척 무기가 아니면 null)
        private bool isReloading; // 서버
        private float reloadEndTime; // 서버
        private bool pendingDiscard; // 서버: 다 쓴 무기. 공격 모션이 끝나면 버린다. 내구도 무기는 내구도가 0일 때만 (탄이 다 떨어져도 들고 있고, 탄 공격만 못 쓴다)

        private GameObject currentWeaponObject;
        // 모든 인스턴스: 공격 클립 이벤트 OnSwapWeaponToLeftHand로 무기를 잠시 왼손에 든다(배트 특수 마무리). 공격이 끝나면 장착 위치로 돌아간다 (2026-12-26)
        private bool weaponInLeftHand;
        private Vector3 weaponLocalPosition;
        private Quaternion weaponLocalRotation;
        private Vector3 weaponLocalScale;
        private WeaponDataSet currentDataSet; // 장착 무기의 DataSet
        private AnimatorOverrideController overrideController;
        private bool isStepping; // 서버: 지상 특수 스텝 돌진 중 (IsStepping 자세 유지, 2026-12-26)
        private float stepEndTime;
        private bool isInit;

        public int EquippedWeaponId { get { return equippedWeaponId.Value; } }
        public int WeaponCount { get { return weaponPrefabs.Count; } }

        // 장착 무기의 콤보 수 (0~3)
        public int ComboCount { get { return currentDataSet != null ? currentDataSet.ComboCount : 0; } }
        public bool HasSpecialAttack { get { return currentDataSet != null && currentDataSet.HasSpecialAttack; } }
        public bool HasJumpAttack { get { return currentDataSet != null && currentDataSet.HasJumpAttack; } }
        public bool HasJumpSpecialAttack { get { return currentDataSet != null && currentDataSet.HasJumpSpecialAttack; } }

        // 서버: 지금(마지막으로 준비한) 공격 중 이동할 수 있는지. PlayerActionGate.CanMove가 읽는다
        private bool currentAttackCanMove = true;
        // 판정 구간 동안만 이동을 막는 공격(lockMoveWhileActive, 배트 특수)은 그 구간에 false (2026-12-30)
        public bool CurrentAttackCanMove { get { return currentAttackCanMove && !activeMoveLocked; } }
        private bool currentAttackLocksMoveWhileActive; // 서버: 지금 공격의 lockMoveWhileActive
        private bool activeMoveLocked; // 서버: 지금 판정 구간이라 이동을 막는 중

        // 서버: 지금 공격 중 이동 속도 배율 (PlayerActionGate.MoveSpeedMultiplier)
        private float currentAttackMoveSpeedMultiplier = 1f;
        public float CurrentAttackMoveSpeedMultiplier { get { return currentAttackMoveSpeedMultiplier; } }

        // 서버: 지금 공격 중 몸이 카메라를 따라 도는지 (PlayerActionGate.CanRotate, 2026-12-25)
        private bool currentAttackFollowsCamera = false;
        public bool CurrentAttackFollowsCamera { get { return currentAttackFollowsCamera; } }

        // 서버: 지금 공격이 스텝이고 스텝 이동이 끝났는지 (2026-12-28). Animator가 스텝 State를 빠져나오는 전환(0.1초) 동안에도
        // 공격 중이 아닌 것으로 보아 바로 다음 행동을 할 수 있게 한다 (PlayerActionGate)
        private bool currentAttackIsStep;
        public bool IsStepRecovering { get { return currentAttackIsStep && !isStepping; } }

        // 모든 인스턴스: 장착 무기의 이동 속도 보너스 (m/s, 2026-12-28). Player가 최대 이동 속도에 더한다
        public float CurrentMoveSpeedBonus { get { return currentDataSet != null ? currentDataSet.MoveSpeedBonus : 0f; } }

        private ParryData currentParry; // 서버: 이번 공격의 흘리기 값 (맨손 특수, 2026-12-25)
        private AttackEntry currentAttackEntry; // 서버: 마지막으로 준비한 공격 (기술 중 저항치, 2026-12-26)
        // 서버: 지금 공격 칸의 다음 타 입력 시간 (0 = 공통 값, PlayerAnimator.IsInComboWindow, 2026-12-30)
        public float CurrentComboInputTime { get { return currentAttackEntry != null ? currentAttackEntry.ComboInputTime : 0f; } }

        // 서버: 지금 저항치 (WeaponDesign.md "경직"). 기술 중이면 무기 저항치 × 그 칸의 배율, 아니면 무기 저항치
        public float CurrentStaggerResistance
        {
            get
            {
                if (currentDataSet == null)
                {
                    return 0f;
                }

                bool inAttack = currentAttackEntry != null && ((attackAnimator != null && attackAnimator.IsAttacking) || IsBeamActive);
                return currentDataSet.StaggerResistance * (inAttack ? currentAttackEntry.ResistanceMultiplier : 1f);
            }
        }

        // 서버: 공격 중인지 (Animator의 공격 State 또는 광선). 떠 있는 치는 공을 지울지 정한다 (2026-12-26)
        public float AttackLookSpeedMultiplier { get { return attackLookSpeed.Value; } }
        public bool IsAttackInProgress { get { return (attackAnimator != null && attackAnimator.IsAttacking) || IsBeamActive; } }

        // 서버: 이 공격의 경직치 = 무기 경직치 × 칸 배율
        private float GetStaggerPower(AttackEntry entry)
        {
            return currentDataSet != null && entry != null ? currentDataSet.StaggerPower * entry.StaggerMultiplier : 0f;
        }
        private AttackSlot pendingShockwaveSlot; // 서버: 충격파 공격의 칸 (타격 이펙트, 2026-12-25)

        // 서버: 공격력 증가 아이템 (claude/ItemEffectPlayerRequest.md, claude/MatchPlayerSync.md, 2026-12-27).
        // 공격을 시작한 순간(PrepareAttack) 한 번 읽어, 그 공격의 근접·투척·광선·충격파에 같은 값을 쓴다 (던진 순간 기준, 사용자 결정)
        private PlayerItemEffects itemEffects;
        private float attackDamageMultiplier = 1f;
        private float attackStaggerBonus;
        private float pendingShockwaveDamageMultiplier = 1f;
        private float pendingShockwaveStaggerBonus;

        private void ReadItemEffects()
        {
            if (itemEffects == null)
            {
                itemEffects = transform.root.GetComponentInChildren<PlayerItemEffects>();
            }

            attackDamageMultiplier = itemEffects != null ? itemEffects.DamageMultiplier : 1f;
            attackStaggerBonus = itemEffects != null ? itemEffects.StaggerBonus : 0f;
        }

        // 서버: 이번 공격의 돌진과 충격파 (2026-12-25)
        private AttackEntry pendingSlamEntry; // 서버: 공중 정지 중인 공격 (판정 시작에 내려꽂는다, 2026-12-30)
        private AttackEntry pendingDashEntry; // 판정 시작 순간(OnAttackActiveStart) 돌진한다
        private AttackEntry pendingShockwaveEntry; // 착지 순간(OnLanded) 충격파가 일어난다
        private bool shockwaveSlamDone; // 판정 끝 이벤트가 왔는지 (본타가 끝났는지)
        private bool shockwaveLanded; // 본타가 끝나기 전에 착지했는지 → 판정 끝 순간 충격파
        private readonly List<IHurtTarget> shockwaveHits = new List<IHurtTarget>();
        private Player ownerPlayer;

        // >> : IReadOnlyWeaponDisplayData (무기 정보 UI)
        public string WeaponName { get { return currentDataSet != null ? currentDataSet.DisplayName : string.Empty; } }
        public Sprite WeaponIcon { get { return currentDataSet != null ? currentDataSet.Icon : null; } }
        // 서버와 모든 클라이언트에서 무기가 교체된 뒤 발행한다. 재시작(ResetToDefault)으로 맨손이 될 때도 같은 경로로 발행된다.
        public event System.Action WeaponChanged;
        // AMMO 칸 문자열 (UI가 그대로 표시). 탄 = "탄창/예비" 또는 에너지 "73%", 내구도 = "[98%]", 둘 다 = "1/2 [98%]"(공백 하나), 둘 다 없음 = "-"
        public string AmmoText
        {
            get
            {
                string ammo = AmmoPart;
                string durabilityText = UsesDurability ? "[" + ToPercent(durability.Value) + "]" : null;
                if (ammo != null && durabilityText != null)
                {
                    return ammo + " " + durabilityText;
                }

                return ammo ?? durabilityText ?? "-";
            }
        }

        // 남은 % 정수(올림, 0이 되기 전에는 0%로 보이지 않게). 부동소수점 오차(0.98 → 98.0000019)로 1 올라가지 않게 여유를 둔다
        private static string ToPercent(float value)
        {
            return Mathf.CeilToInt(Mathf.Clamp01(value) * 100f - 0.001f) + "%";
        }

        // 탄 부분. 없으면 null
        private string AmmoPart
        {
            get
            {
                if (UsesEnergy)
                {
                    return ToPercent(energy.Value);
                }

                if (ammoData != null)
                {
                    return magazineAmmo.Value + "/" + reserveAmmo.Value;
                }

                return null;
            }
        }

        // 남은 수 NetworkVariable이 바뀔 때 발행한다 (모든 인스턴스). 무기를 바꿀 때는 WeaponChanged도 발행된다
        public event System.Action AmmoChanged;

        // 모든 화면: 충격파가 일어났다 (중심, 무기 ID, 공격 칸). 이펙트가 쓴다 (2026-12-25)
        public event System.Action<Vector3, int, AttackSlot> ShockwaveEffectRequested;

        // 모든 화면: 돌진이 벽에 막혀 경직됐다 (위치, 무기 ID, 공격 칸). 소리가 쓴다 (2026-12-28)
        public event System.Action<Vector3, int, AttackSlot> WallStunEffectRequested;

        // 모든 화면: 근접 공격이 벽(Wall)에 막혔다 (막힌 위치, 무기 ID, 공격 칸). 벽 타격 이펙트·소리가 쓴다 (2026-12-28)
        public event System.Action<Vector3, int, AttackSlot> WallHitEffectRequested;

        // 쿨타임이 시작되거나 초기화될 때 발행한다 (모든 인스턴스, 2026-12-27). 남은 시간은 GetCooldownRemaining을 매 프레임 읽는다
        public event System.Action CooldownChanged;

        // 모든 인스턴스: 그 칸의 쿨타임 전체 시간 (초). 0이면 쿨타임이 없는 칸 (장착 무기의 DataSet 값)
        public float GetCooldownDuration(AttackSlot slot)
        {
            AttackEntry entry = currentDataSet != null ? currentDataSet.GetEntry(slot) : null;
            return entry != null ? entry.Cooldown : 0f;
        }
        // << : IReadOnlyWeaponDisplayData

        public bool UsesAmmo { get { return ammoData != null; } }
        public int MagazineAmmo { get { return magazineAmmo.Value; } }
        public int ReserveAmmo { get { return reserveAmmo.Value; } }
        public bool IsReloading { get { return isReloading; } } // 서버
        public bool UsesEnergy { get { return currentDataSet != null && currentDataSet.UsesEnergy; } }
        public bool UsesDurability { get { return currentDataSet != null && currentDataSet.UsesDurability; } }
        public float Durability { get { return durability.Value; } } // 0~1
        public float Energy { get { return energy.Value; } } // 0~1
        public bool IsBeamActive { get { return beamCaster != null && beamCaster.IsFiring; } } // 서버
        public Transform CurrentMountSlot { get { return currentMountSlot != null ? currentMountSlot : weaponSlot; } } // 투사체·광선이 나가는 위치
        public bool SpecialCancelsCombo { get { return HasSpecialAttack && currentDataSet.SpecialAttack.CancelsCombo; } } // 지상 콤보 도중 특수로 빠져나갈 수 있는지 (글러브 스텝)

        private double ServerNow { get { return NetworkManager != null ? NetworkManager.ServerTime.Time : 0; } }

        // 모든 인스턴스: 그 칸의 쿨타임이 남은 시간 (초). 끝나는 서버 시각만 동기화하고 각 화면이 서버 시간으로 계산한다 (IReadOnlyWeaponDisplayData)
        public float GetCooldownRemaining(AttackSlot slot)
        {
            return Mathf.Max(0f, (float)(cooldownEnds.Value.Get(slot) - ServerNow));
        }

        // 서버: 그 칸의 쿨타임을 지금부터 시작한다
        private void StartCooldown(AttackSlot slot, float duration)
        {
            CooldownTimes times = cooldownEnds.Value;
            times.Set(slot, ServerNow + duration);
            cooldownEnds.Value = times;
        }

        // 서버: 모션이 끝나면 시작하기로 한 쿨타임을 지금 시작한다
        private void StartPendingEndCooldown()
        {
            if (!hasPendingEndCooldown)
            {
                return;
            }

            hasPendingEndCooldown = false;
            StartCooldown(pendingEndCooldownSlot, pendingEndCooldownDuration);
        }

        // 서버와 모든 클라이언트에서 호출된다. (Combat.Initialize)
        public void Initialize()
        {
            if (isInit)
            {
                return;
            }

            overrideController = new AnimatorOverrideController(playerAnimator.runtimeAnimatorController);
            playerAnimator.runtimeAnimatorController = overrideController;

            equippedWeaponId.OnValueChanged += OnEquippedWeaponChanged;
            magazineAmmo.OnValueChanged += OnAmmoValueChanged;
            reserveAmmo.OnValueChanged += OnAmmoValueChanged;
            energy.OnValueChanged += OnEnergyValueChanged;
            durability.OnValueChanged += OnEnergyValueChanged;
            cooldownEnds.OnValueChanged += OnCooldownValueChanged;
            if (IsServer)
            {
                if (ownerPlayer == null) ownerPlayer = GetComponentInParent<Player>();
                if (ownerPlayer != null) ownerPlayer.Parried += OnParried; // 흘리기 반격 (2026-12-27)
                if (attackTracker != null) attackTracker.Blocked += OnAttackBlocked; // 벽 타격 (2026-12-28)
            }
            isInit = true;

            if (IsServer && equippedWeaponId.Value == NoWeapon)
            {
                Equip(defaultWeaponId); // 값이 바뀌면 서버에서도 OnValueChanged로 적용된다
            }
            else
            {
                ApplyWeapon(equippedWeaponId.Value);
            }
        }

        public override void OnNetworkDespawn()
        {
            if (isInit)
            {
                equippedWeaponId.OnValueChanged -= OnEquippedWeaponChanged;
                magazineAmmo.OnValueChanged -= OnAmmoValueChanged;
                reserveAmmo.OnValueChanged -= OnAmmoValueChanged;
                energy.OnValueChanged -= OnEnergyValueChanged;
                durability.OnValueChanged -= OnEnergyValueChanged;
                cooldownEnds.OnValueChanged -= OnCooldownValueChanged;
                if (ownerPlayer != null) ownerPlayer.Parried -= OnParried;
            }

            isInit = false;
            base.OnNetworkDespawn();
        }

        // 서버: 무기 장착
        public void Equip(int weaponId)
        {
            if (!IsServer)
            {
                return;
            }

            if (!IsValidId(weaponId))
            {
                Debug.LogWarning($"Invalid weapon id : {weaponId}");
                return;
            }

            if (equippedWeaponId.Value == weaponId)
            {
                RefillAmmo(); // 같은 무기를 다시 장착 = 버리고 새로 장착. 남은 수만 처음 값으로
                return;
            }

            equippedWeaponId.Value = weaponId;
        }

        // 서버: 무기 Prefab으로 장착한다. 줍기(WeaponPickup)는 무기 ID 숫자를 몰라도 된다.
        public void Equip(GameObject weaponPrefab)
        {
            int weaponId = IndexOf(weaponPrefab);
            if (weaponId < 0)
            {
                Debug.LogWarning($"Weapon prefab is not in the holder list : {(weaponPrefab != null ? weaponPrefab.name : "null")}");
                return;
            }

            Equip(weaponId);
            if (ownerPlayer != null)
            {
                ownerPlayer.ApplyInvincible(pickupInvincibleTime); // 줍기 무적 (2026-12-29)
            }
        }

        // 서버: 기본 무기(맨손, defaultWeaponId)로 되돌린다. 매치 재시작, 이후 내구도 소진에 사용한다.
        public void ResetToDefault()
        {
            Equip(defaultWeaponId);
        }

        // 서버: 지금 무기를 버린다 (맨손으로). 다 쓴 투척 무기, 이후 내구도 소진이 쓴다. 필드에 떨어뜨리지 않는다
        public void Discard()
        {
            if (!IsServer)
            {
                return;
            }

            pendingDiscard = false;
            int brokenId = equippedWeaponId.Value;
            if (brokenId != defaultWeaponId && IsValidId(brokenId))
            {
                WeaponBrokenRpc(brokenId); // 모든 화면: 그 무기 모델을 손(머리) 위치에 새로 만들어 녹여 없앤다
            }

            ResetToDefault();
        }

        // 모든 화면: 버려진 무기의 모델을 장착 위치에 새로 하나 만들어 녹여 없앤다 (2026-12-27).
        // 손의 모델을 떼어 내지 않는 이유: 맨손 전환(무기 ID 동기화)과 이 RPC의 도착 순서가 화면마다 달라, 손의 모델이 이미 지워졌을 수 있다
        [Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Reliable)]
        private void WeaponBrokenRpc(int weaponId)
        {
            if (breakDissolveTemplate == null || !IsValidId(weaponId))
            {
                return;
            }

            GameObject prefab = weaponPrefabs[weaponId];
            PlayerWeapon prefabWeapon = prefab.GetComponent<PlayerWeapon>();
            WeaponDataSet data = prefabWeapon != null ? prefabWeapon.DataSet : null;
            Transform mount = data != null && data.Mount == WeaponMount.Head && headSlot != null ? headSlot : weaponSlot;
            if (mount == null)
            {
                return;
            }

            SoundManager sound = breakSound != null ? SoundManager.Instance : null; // 2026-12-28
            if (sound != null)
            {
                sound.PlaySfxAt(breakSound, mount.position);
            }

            // 장착과 같은 방법으로 붙였다가 그 자리에서 월드로 떼어 낸다 (위치·회전·크기 그대로)
            GameObject copy = Instantiate(prefab, mount, false);
            PlayerWeapon copyWeapon = copy.GetComponent<PlayerWeapon>();
            GameObject left = copyWeapon != null ? copyWeapon.LeftHandModel : null;
            if (left != null && leftWeaponSlot != null)
            {
                left.transform.SetParent(leftWeaponSlot, false);
                left.transform.SetParent(null, true);
                WeaponBreakDissolve.Play(left, breakDissolveTemplate, breakDissolveDuration, breakDissolveEndProgress);
            }

            copy.transform.SetParent(null, true);
            foreach (AttackTrackPoint point in copy.GetComponentsInChildren<AttackTrackPoint>(true)) Destroy(point);
            if (copyWeapon != null) Destroy(copyWeapon);
            WeaponBreakDissolve.Play(copy, breakDissolveTemplate, breakDissolveDuration, breakDissolveEndProgress);
        }

        // 목록에 있는 무기인지
        public bool HasWeapon(GameObject weaponPrefab)
        {
            return IndexOf(weaponPrefab) >= 0;
        }

        // 지금 그 무기를 들고 있는지
        public bool IsEquipped(GameObject weaponPrefab)
        {
            int weaponId = IndexOf(weaponPrefab);
            return weaponId >= 0 && weaponId == equippedWeaponId.Value;
        }

        private int IndexOf(GameObject weaponPrefab)
        {
            return weaponPrefab != null ? weaponPrefabs.IndexOf(weaponPrefab) : -1;
        }

        private void OnEquippedWeaponChanged(int previous, int current)
        {
            ApplyWeapon(current);
        }

        private void OnAmmoValueChanged(int previous, int current)
        {
            AmmoChanged?.Invoke();
        }

        private void OnEnergyValueChanged(float previous, float current)
        {
            AmmoChanged?.Invoke();
        }

        private void OnCooldownValueChanged(CooldownTimes previous, CooldownTimes current)
        {
            CooldownChanged?.Invoke();
        }

        // 서버: 공격 흘리기 성공 (Player.Parried). 근접 공격을 흘렸으면 반격 효과: 남은 흘리기 모션을 기다리지 않고 바로 빠져나온다 (2026-12-27)
        private void OnParried(ParryInfo info)
        {
            if (!IsServer || !info.CanCounter || currentParry == null)
            {
                return; // 투사체·광선·충격파는 반격 효과 없음 (기획서)
            }

            // 반격 경직 (2026-12-29): 흘린 근접 공격을 한 쪽이 경직된다. 무적이 없어 흘린 쪽이 바로 칠 수 있다
            if (currentParry.CounterStunTime > 0f)
            {
                info.Attacker.ApplyStun(currentParry.CounterStunTime);
            }

            // Animator에 ParryRelease가 아직 없으면 이전처럼 모션 끝까지 (방어 구간도 그대로)
            if (attackAnimator == null || !attackAnimator.PlayParryRelease())
            {
                return;
            }

            if (ownerPlayer != null) ownerPlayer.EndParry();
            currentParry = null;
            StartPendingEndCooldown(); // 쿨타임은 빠져나온 순간부터
            Debug.Log("[PlayerWeaponHolder] Parry counter: leaving the parry motion now.");
        }

        // 서버와 모든 클라이언트: 손 아래의 무기와 공격 클립 교체
        private void ApplyWeapon(int weaponId)
        {
            if (!IsValidId(weaponId))
            {
                return;
            }

            // 진행 중인 판정은 이전 무기의 모양을 따라가므로 끝낸다
            if (attackTracker != null)
            {
                attackTracker.StopTracking();
            }

            if (currentWeaponObject != null)
            {
                Destroy(currentWeaponObject);
            }

            if (currentLeftObject != null)
            {
                Destroy(currentLeftObject);
                currentLeftObject = null;
            }

            // 붙일 곳: 무기 DataSet의 mount (머리 무기는 HeadSlot)
            PlayerWeapon prefabWeapon = weaponPrefabs[weaponId].GetComponent<PlayerWeapon>();
            WeaponDataSet prefabData = prefabWeapon != null ? prefabWeapon.DataSet : null;
            currentMountSlot = prefabData != null && prefabData.Mount == WeaponMount.Head && headSlot != null ? headSlot : weaponSlot;
            currentWeaponObject = Instantiate(weaponPrefabs[weaponId], currentMountSlot, false);
            weaponInLeftHand = false;
            weaponLocalPosition = currentWeaponObject.transform.localPosition;
            weaponLocalRotation = currentWeaponObject.transform.localRotation;
            weaponLocalScale = currentWeaponObject.transform.localScale;
            var weapon = currentWeaponObject.GetComponent<PlayerWeapon>();
            currentDataSet = weapon != null ? weapon.DataSet : null;

            // 양손 무기: 왼손 모델을 왼손 슬롯으로 옮긴다 (로컬 위치·회전은 Prefab 값 그대로)
            if (weapon != null && weapon.LeftHandModel != null && leftWeaponSlot != null)
            {
                currentLeftObject = weapon.LeftHandModel;
                currentLeftObject.transform.SetParent(leftWeaponSlot, false);
            }

            if (currentDataSet == null)
            {
                Debug.LogWarning($"Weapon prefab has no PlayerWeapon or DataSet : {weaponPrefabs[weaponId].name}");
            }

            ammoData = currentDataSet != null && !currentDataSet.UsesEnergy ? currentDataSet.AmmoData : null; // 에너지 무기는 탄창을 쓰지 않는다
            pendingDashEntry = null;
            pendingSlamEntry = null;
            pendingShockwaveEntry = null;
            shockwaveSlamDone = false;
            shockwaveLanded = false;
            if (IsServer)
            {
                if (projectileLauncher != null)
                {
                    projectileLauncher.ClearPending(); // 이전 무기의 투척 공격은 나가지 않는다 (날아가는 투사체는 그대로)
                }

                if (beamCaster != null)
                {
                    beamCaster.StopBeam(); // 쏘던 광선은 멈춘다
                }

                RefillAmmo();
            }

            ApplyAttackSlots();
            WeaponChanged?.Invoke();
        }

        // 서버와 모든 클라이언트: Override 슬롯 6개를 모두 다시 쓴다. 무기에 없는 슬롯은 자리표시용 클립으로 되돌린다
        // 상체 대기·이동 슬롯 5개도 함께 다시 쓴다 (2026-12-26, 무기 칸이 비면 원본 클립)
        private void ApplyAttackSlots()
        {
            StopStepping(); // 무기 교체: 스텝 자세를 남기지 않는다
            SetSlot(baseAttackClip, GetComboClip(1));
            SetSlot(combo2SlotClip, GetComboClip(2));
            SetSlot(combo3SlotClip, GetComboClip(3));
            SetSlot(specialSlotClip, HasSpecialAttack ? currentDataSet.SpecialAttack.Clip : null);
            SetSlot(jumpAttackSlotClip, HasJumpAttack ? currentDataSet.JumpAttack.Clip : null);
            SetSlot(jumpSpecialSlotClip, HasJumpSpecialAttack ? currentDataSet.JumpSpecialAttack.Clip : null);

            // 상체 대기·이동 (2026-12-26). 무기 칸이 비어 있으면 원본 클립으로 되돌린다
            bool hasData = currentDataSet != null;
            SetSlot(upperIdleSlotClip, hasData ? currentDataSet.UpperIdleClip : null);
            SetSlot(upperForwardSlotClip, hasData ? currentDataSet.UpperForwardClip : null);
            SetSlot(upperBackwardSlotClip, hasData ? currentDataSet.UpperBackwardClip : null);
            SetSlot(upperLeftSlotClip, hasData ? currentDataSet.UpperLeftClip : null);
            SetSlot(upperRightSlotClip, hasData ? currentDataSet.UpperRightClip : null);
        }

        private AnimationClip GetComboClip(int step)
        {
            AttackEntry entry = currentDataSet != null ? currentDataSet.GetComboAttack(step) : null;
            return entry != null ? entry.Clip : null;
        }

        // 서버: 스텝 자세 끄기 (클라이언트에서는 PlayerAnimator가 무시)
        private void StopStepping()
        {
            if (!isStepping)
            {
                return;
            }

            isStepping = false;
            if (attackAnimator != null) attackAnimator.SetStepping(false);
        }

        private void SetSlot(AnimationClip slotClip, AnimationClip clip)
        {
            if (slotClip == null)
            {
                return;
            }

            overrideController[slotClip] = clip != null ? clip : slotClip;
        }

        // 서버: 콤보 step(1~3)타를 쏘기 직전에 호출한다
        public void PrepareComboAttack(int step)
        {
            PrepareAttack(currentDataSet != null ? currentDataSet.GetComboAttack(step) : null, (AttackSlot)(Mathf.Clamp(step, 1, 3) - 1));
        }

        // 서버: 지상 특수 공격 직전에 호출한다
        public void PrepareSpecialAttack()
        {
            PrepareAttack(HasSpecialAttack ? currentDataSet.SpecialAttack : null, AttackSlot.Special);
        }

        // 서버: 점프 일반 공격 직전에 호출한다
        public void PrepareJumpAttack()
        {
            PrepareAttack(HasJumpAttack ? currentDataSet.JumpAttack : null, AttackSlot.JumpAttack);
        }

        // 서버: 점프 특수 공격 직전에 호출한다
        public void PrepareJumpSpecialAttack()
        {
            PrepareAttack(HasJumpSpecialAttack ? currentDataSet.JumpSpecialAttack : null, AttackSlot.JumpSpecial);
        }

        // 서버: 그 칸의 공격을 지금 쓸 수 있는지. 투척 공격은 재장전 중이 아니고 탄창이 남아 있어야 한다 (Combat이 공격 전에 묻는다)
        public bool CanUse(AttackSlot slot)
        {
            AttackEntry entry = currentDataSet != null ? currentDataSet.GetEntry(slot) : null;
            if (entry == null)
            {
                return false;
            }

            if (ServerNow < cooldownEnds.Value.Get(slot))
            {
                return false; // 쿨타임
            }

            if (UsesDurability && durability.Value <= 0f)
            {
                return false; // 내구도
            }

            if (UsesEnergy && (entry.EnergyCost > 0f || entry.Beam != null))
            {
                return energy.Value > 0f; // 에너지를 쓰는 공격만 막는다 (내구도 무기가 에너지를 다 써도 다른 공격은 쓸 수 있게)
            }

            if (entry.Projectile == null)
            {
                return true;
            }

            return !isReloading && magazineAmmo.Value > 0;
        }

        // 무기 ID와 칸으로 공격 항목을 찾는다 (무기 Prefab의 DataSet). 투사체 화면 표시가 쓴다 (던진 뒤 무기가 바뀌어도 찾을 수 있게)
        public AttackEntry GetAttackEntry(int weaponId, AttackSlot slot)
        {
            if (!IsValidId(weaponId))
            {
                return null;
            }

            PlayerWeapon weapon = weaponPrefabs[weaponId].GetComponent<PlayerWeapon>();
            return weapon != null && weapon.DataSet != null ? weapon.DataSet.GetEntry(slot) : null;
        }

        // 서버: 탄창에서 하나를 쓴다 (발사 순간, PlayerProjectileLauncher). 탄창이 비면 자동 재장전하거나, 다 썼으면 버리기를 예약한다
        // 에너지 무기는 공격 항목의 energyCost만큼 에너지를 쓴다. 0이 되면 버리기를 예약한다
        public bool TryConsumeShot(AttackEntry entry)
        {
            if (IsServer && UsesEnergy)
            {
                if (energy.Value <= 0f)
                {
                    return false;
                }

                ConsumeEnergy(entry != null ? entry.EnergyCost / currentDataSet.EnergyCapacity : 0f);
                return true;
            }

            if (!IsServer || ammoData == null || magazineAmmo.Value <= 0)
            {
                return false;
            }

            magazineAmmo.Value -= 1;
            if (magazineAmmo.Value <= 0)
            {
                if (reserveAmmo.Value > 0)
                {
                    BeginReload();
                }
                else if (!UsesDurability) // 내구도 무기는 내구도가 0일 때만 버린다 (내구도 우선, 사용자 결정)
                {
                    pendingDiscard = true;
                }
            }

            return true;
        }

        // 서버: 광선이 쏘는 시간만큼 에너지를 쓴다 (PlayerBeamCaster). 에너지 무기가 아니면 그대로 true. 다 떨어지면 false
        public bool DrainEnergy(float seconds)
        {
            if (!IsServer || !UsesEnergy)
            {
                return true;
            }

            ConsumeEnergy(seconds / currentDataSet.EnergyCapacity);
            return energy.Value > 0f;
        }

        // 서버: 내구도를 쓴다. 0이 되면 공격이 끝난 뒤 버린다
        private void ConsumeDurability(float amount)
        {
            float next = durability.Value - amount;
            durability.Value = next <= 0.0001f ? 0f : next;
            if (durability.Value <= 0f)
            {
                pendingDiscard = true;
            }
        }

        private void ConsumeEnergy(float amount)
        {
            float next = energy.Value - amount;
            energy.Value = next <= 0.0001f ? 0f : next; // 부동소수점 나머지는 0으로 (0.02씩 50번 = 0)
            if (energy.Value <= 0f && !UsesDurability) // 내구도 무기는 내구도가 0일 때만 버린다 (내구도 우선, 사용자 결정)
            {
                pendingDiscard = true; // 공격이 끝난 뒤 버린다
            }
        }

        // 서버: 재장전 (R). 탄창이 가득이거나 예비가 없거나 이미 재장전 중이면 무시한다. 행동 가능 여부는 Combat이 Gate로 먼저 본다
        public void StartReload()
        {
            if (!IsServer || ammoData == null || isReloading)
            {
                return;
            }

            if (magazineAmmo.Value >= ammoData.MagazineSize || reserveAmmo.Value <= 0)
            {
                return;
            }

            BeginReload();
        }

        private void BeginReload()
        {
            isReloading = true;
            reloadEndTime = Time.time + ammoData.ReloadTime;
        }

        // 서버: 장착할 때 남은 수를 투척 DataSet 값으로 채운다
        private void RefillAmmo()
        {
            if (!IsServer)
            {
                return;
            }

            isReloading = false;
            pendingDiscard = false;
            magazineAmmo.Value = ammoData != null ? ammoData.MagazineSize : 0;
            reserveAmmo.Value = ammoData != null ? ammoData.TotalCount : 0;
            energy.Value = UsesEnergy ? 1f : 0f;
            durability.Value = UsesDurability ? 1f : 0f;
            cooldownEnds.Value = default(CooldownTimes);
            hasPendingEndCooldown = false;
        }

        private void Update()
        {
            // 모든 인스턴스: 왼손에 옮겨 둔 무기는 공격이 끝나면(끝까지 재생, 피격·사망으로 끊김 모두) 장착 위치로 되돌린다
            if (weaponInLeftHand && (attackAnimator == null || !attackAnimator.IsAttacking))
            {
                ReturnWeaponToMount();
            }

            if (!IsServer || !isInit)
            {
                return;
            }

            // 스텝 자세는 돌진 시간이 지나면 항상 끈다 (벽에 막힘, 경직, 사망도 이 시간 안에 끝난다)
            // 모션이 끝난 순간부터 세는 쿨타임 (맨손 흘리기): 끝까지 재생, 피격·사망으로 끊김 모두
            // 공격이 끝나면(끝까지 재생, 피격·사망·무기 교체로 끊김 모두) 카메라 감속을 푼다 (2026-12-30)
            if (attackLookSpeed.Value != 1f && !IsAttackInProgress)
            {
                attackLookSpeed.Value = 1f;
            }

            // 판정 끝 이벤트 없이 공격이 끝나면(피격·사망·무기 교체) 이동 잠금을 푼다 (2026-12-30)
            if (activeMoveLocked && !IsAttackInProgress)
            {
                activeMoveLocked = false;
            }

            if (hasPendingEndCooldown && !IsAttackInProgress) // 광선은 차지·쏘기가 끝날 때까지 (2026-12-27)
            {
                StartPendingEndCooldown();
            }

            if (isStepping && Time.time >= stepEndTime)
            {
                StopStepping();
                // 스텝 이동이 끝난 순간 쿨타임을 시작한다 (2026-12-30 버그 수정). 바로 행동할 수 있게 한 틈(IsStepRecovering)에
                // Animator가 스텝 State를 빠져나오기 전이라 쿨타임이 아직 시작되지 않아, 우클릭이 한 번 더 통과해 스텝이 두 번 나갔다
                if (hasPendingEndCooldown)
                {
                    StartPendingEndCooldown();
                }
            }

            if (isReloading && Time.time >= reloadEndTime)
            {
                isReloading = false;
                if (ammoData != null)
                {
                    int amount = Mathf.Min(ammoData.MagazineSize - magazineAmmo.Value, reserveAmmo.Value);
                    if (amount > 0)
                    {
                        magazineAmmo.Value += amount;
                        reserveAmmo.Value -= amount;
                    }
                }
            }

            // 다 쓴 투척 무기: 던지는 모션이 끝난 뒤 버린다 (모션 도중에 바꾸면 재생 중인 클립이 교체된다)
            if (pendingDiscard && (attackAnimator == null || !attackAnimator.IsAttacking) && !IsBeamActive)
            {
                Debug.Log("[PlayerWeaponHolder] Out of ammo or energy. Weapon discarded.");
                Discard();
            }
        }

        // 모든 인스턴스: 공격 클립 이벤트 OnSwapWeaponToLeftHand (PlayerAnimator가 넘긴다).
        // 지금 위치·방향을 그대로 둔 채 부모만 왼손 슬롯으로 바꿔, 순간이동 없이 그 뒤로 왼손을 따라가게 한다
        public void SwapWeaponToLeftHand()
        {
            if (weaponInLeftHand || currentWeaponObject == null || leftWeaponSlot == null)
            {
                return;
            }

            PlayerWeapon weapon = currentWeaponObject.GetComponent<PlayerWeapon>();
            if (weapon != null && weapon.UseLeftHandGrip)
            {
                // 왼손 쥐는 자세 (2026-12-27): 오른손 쪽 위치를 바꿔도 왼손 자세에 영향이 없다
                Transform t = currentWeaponObject.transform;
                t.SetParent(leftWeaponSlot, false);
                t.localPosition = weapon.LeftHandGripPosition;
                t.localRotation = weapon.LeftHandGripRotation;
                t.localScale = weaponLocalScale;
            }
            else
            {
                currentWeaponObject.transform.SetParent(leftWeaponSlot, true);
            }
            weaponInLeftHand = true;
        }

        private void ReturnWeaponToMount()
        {
            weaponInLeftHand = false;
            if (currentWeaponObject == null || currentMountSlot == null)
            {
                return;
            }

            Transform t = currentWeaponObject.transform;
            t.SetParent(currentMountSlot, false);
            t.localPosition = weaponLocalPosition;
            t.localRotation = weaponLocalRotation;
            t.localScale = weaponLocalScale;
        }

        // 서버: 그 공격의 판정 모양과 데미지를 Tracker에 넘긴다. 투척 공격이면 발사기에 맡긴다
        private void PrepareAttack(AttackEntry entry, AttackSlot slot)
        {
            currentAttackCanMove = true;
            currentAttackLocksMoveWhileActive = false;
            activeMoveLocked = false;
            currentAttackMoveSpeedMultiplier = 1f;
            currentAttackFollowsCamera = false;
            currentAttackIsStep = false;
            currentParry = null;
            currentAttackEntry = entry;
            pendingDashEntry = null;
            pendingSlamEntry = null;
            pendingShockwaveEntry = null;
            shockwaveSlamDone = false;
            shockwaveLanded = false;
            if (!IsServer || entry == null)
            {
                return;
            }

            StartPendingEndCooldown(); // 이전 공격의 끝 쿨타임이 남아 있으면 지금 시작 (다음 공격이 바로 이어진 경우)
            ReadItemEffects();
            currentAttackCanMove = entry.CanMove;
            currentAttackLocksMoveWhileActive = entry.LockMoveWhileActive;
            currentAttackMoveSpeedMultiplier = entry.MoveSpeedMultiplier;
            currentAttackFollowsCamera = entry.FollowCamera;
            if (!Mathf.Approximately(attackLookSpeed.Value, entry.LookSpeedMultiplier)) attackLookSpeed.Value = entry.LookSpeedMultiplier; // 카메라 감속 (2026-12-30)
            currentParry = entry.Parry;
            pendingDashEntry = entry.HasDash ? entry : null;
            // 공중 정지 → 내려찍기 (2026-12-30): 공중에서 시작하면 판정 시작(차지 끝)까지 그 자리에 떠 있는다 (속도 0 돌진 = 중력 없음)
            pendingSlamEntry = null;
            if (entry.AirHover && playerMovement != null && attackAnimator != null && attackAnimator.IsAirborne)
            {
                pendingSlamEntry = entry;
                // 점프하던 방향(수평 속도)은 유지하고 위로 일정 속도로 오른다 (2026-12-30, 사용자 결정 A안)
                Vector3 hoverVelocity = playerMovement.GetHorizontalVelocity();
                hoverVelocity.y = entry.AirHoverRiseSpeed;
                playerMovement.StartAttackMove(hoverVelocity, airHoverMaxTime, null, true);
            }
            pendingShockwaveEntry = entry.Shockwave != null ? entry : null;
            pendingShockwaveSlot = slot;
            pendingShockwaveDamageMultiplier = attackDamageMultiplier;
            pendingShockwaveStaggerBonus = attackStaggerBonus;
            if (entry.Cooldown > 0f)
            {
                if (entry.CooldownStartsAtEnd)
                {
                    hasPendingEndCooldown = true; // 모션이 끝나면(또는 반격으로 빠져나오면) 센다
                    pendingEndCooldownSlot = slot;
                    pendingEndCooldownDuration = entry.Cooldown;
                }
                else
                {
                    StartCooldown(slot, entry.Cooldown);
                }
            }

            // 내구도: 공격을 시작할 때 쓴다 (맞든 빗나가든)
            if (UsesDurability && entry.DurabilityCost > 0f)
            {
                ConsumeDurability(entry.DurabilityCost / currentDataSet.DurabilityCapacity);
            }

            // 시작 무적 (글러브 스텝)
            if (entry.InvincibleTime > 0f)
            {
                if (ownerPlayer == null)
                {
                    ownerPlayer = GetComponentInParent<Player>();
                }
                if (ownerPlayer != null)
                {
                    ownerPlayer.ApplyInvincible(entry.InvincibleTime);
                }
            }

            // 누르자마자 돌진 (판정 시작 이벤트를 기다리지 않는다)
            if (entry.HasDash && entry.DashOnPress)
            {
                pendingDashEntry = null;
                pendingSlamEntry = null;
                StartDash(entry);
                if (slot == AttackSlot.Special)
                {
                    // 지상 특수 스텝: 돌진 동안 Special 자세 유지 (IsStepping)
                    isStepping = true;
                    currentAttackIsStep = true;
                    stepEndTime = Time.time + entry.DashDuration;
                    if (attackAnimator != null) attackAnimator.SetStepping(true);
                }
            }

            bool strikeBall = entry.Projectile != null && entry.Projectile.IsStrikeBall; // 치는 공: 투사체 + 휘두르기 판정 (2026-12-26)
            if (entry.Projectile != null)
            {
                if (projectileLauncher != null)
                {
                    projectileLauncher.SetPending(entry, equippedWeaponId.Value, slot, GetStaggerPower(entry), attackDamageMultiplier, attackStaggerBonus);
                    if (strikeBall)
                    {
                        projectileLauncher.SpawnStrikeBall();
                    }
                }
                else
                {
                    Debug.LogWarning("[PlayerWeaponHolder] No PlayerProjectileLauncher. This throw will not fire.");
                }

                if (!strikeBall)
                {
                    return;
                }
            }
            else if (projectileLauncher != null)
            {
                projectileLauncher.ClearPending();
            }

            // 광선 공격: 판정 모양 대신 광선 발사기에 맡긴다 (시간은 BeamData)
            if (entry.Beam != null)
            {
                if (beamCaster != null)
                {
                    beamCaster.StartBeam(entry, equippedWeaponId.Value, slot, GetStaggerPower(entry) + attackStaggerBonus, attackDamageMultiplier);
                }
                else
                {
                    Debug.LogWarning("[PlayerWeaponHolder] No PlayerBeamCaster. This beam will not fire.");
                }

                return;
            }

            // 근접 공격이 에너지를 쓰는 경우 (지금은 없음): 휘두를 때 쓴다
            if (UsesEnergy)
            {
                ConsumeEnergy(entry.EnergyCost / currentDataSet.EnergyCapacity);
            }

            // 판정 없는 공격 (스텝): 진행 중인 판정(콤보 취소 시 이전 타)은 끝낸다
            if (entry.Part == AttackPart.None)
            {
                if (attackTracker != null)
                {
                    attackTracker.StopTracking();
                }

                return;
            }

            // 두 발(BothFeet)은 왼발·오른발 판정을 함께 넘긴다 (2026-12-28). 그 밖에는 부위 하나
            AttackTrackPoint[] shapes = entry.Part == AttackPart.BothFeet
                ? new AttackTrackPoint[] { GetAttackShape(AttackPart.LeftFoot), GetAttackShape(AttackPart.RightFoot) }
                : new AttackTrackPoint[] { GetAttackShape(entry.Part) };
            bool hasShape = false;
            for (int i = 0; i < shapes.Length; i++)
            {
                if (shapes[i] != null && shapes[i].IsValid)
                {
                    hasShape = true;
                }
            }
            if (!hasShape)
            {
                Debug.LogWarning($"[PlayerWeaponHolder] No AttackTrackPoint for {entry.Part}. This attack will not hit.");
            }

            if (attackTracker != null)
            {
                attackTracker.SetAttack(shapes, entry.Damage * attackDamageMultiplier, entry.KnockbackSpeed, equippedWeaponId.Value, slot, GetStaggerPower(entry) + attackStaggerBonus);
            }
        }

        // 서버: 방어 구간 시작·끝 (애니메이션 이벤트 OnStartParry, OnStopParry, PlayerAnimator가 부른다, 2026-12-25)
        public void OnParryStart()
        {
            if (!IsServer || currentParry == null)
            {
                return;
            }

            Player player = ownerPlayer != null ? ownerPlayer : GetComponentInParent<Player>();
            if (player != null) player.BeginParry(currentParry);
        }

        public void OnParryEnd()
        {
            if (!IsServer)
            {
                return;
            }

            Player player = ownerPlayer != null ? ownerPlayer : GetComponentInParent<Player>();
            if (player != null) player.EndParry();
        }

        // 서버: 공격 판정이 시작되는 순간 (애니메이션 이벤트 OnStartAttackTracking, PlayerAnimator가 부른다). 돌진이 있으면 몸 정면으로 민다
        public void OnAttackActiveStart()
        {
            if (!IsServer)
            {
                return;
            }

            // 판정 구간 동안 이동을 막는다 (배트 특수: 치는 동안 정지, 2026-12-30)
            if (currentAttackLocksMoveWhileActive)
            {
                activeMoveLocked = true;
            }

            if (playerMovement == null)
            {
                return;
            }

            // 공중 정지가 끝나는 순간(차지 끝): 아래로 내려꽂는다 (2026-12-30). 착지하면 Movement가 멈춘다
            if (pendingSlamEntry != null)
            {
                AttackEntry slam = pendingSlamEntry;
                pendingSlamEntry = null;
                if (slam.SlamSpeed > 0f)
                {
                    playerMovement.StartAttackMove(Vector3.down * slam.SlamSpeed, slamMaxTime, null, true);
                }
                else
                {
                    playerMovement.StopAttackMove();
                }
            }

            if (pendingDashEntry == null)
            {
                return;
            }

            AttackEntry entry = pendingDashEntry;
            pendingDashEntry = null;
            pendingSlamEntry = null;
            StartDash(entry);
        }

        // 서버: 돌진 시작. 방향은 몸 정면 또는 카메라 정면(수평)
        private void StartDash(AttackEntry entry)
        {
            if (playerMovement == null)
            {
                return;
            }

            bool aim = entry.DashDirection == DashDirection.CameraAim; // 조준 방향 돌진 (위아래 포함, 2026-12-30)
            Vector3 forward = aim ? playerMovement.GetCameraAimForward(-aimDashMaxUpAngle, aimDashMaxDownAngle)
                : (entry.DashDirection == DashDirection.CameraForward ? playerMovement.CameraForward : playerMovement.transform.root.forward);
            if (!aim)
            {
                forward.y = 0f;
            }
            float stunTime = entry.DashWallStunTime;
            int dashWeaponId = equippedWeaponId.Value;
            AttackSlot dashSlot = FindSlot(dashWeaponId, entry);
            playerMovement.StartAttackMove(forward.normalized * entry.DashSpeed, entry.DashDuration, () => OnDashBlocked(stunTime, dashWeaponId, dashSlot), aim);
        }

        // 그 무기에서 이 공격 항목이 있는 칸 (2026-12-28, 벽 충돌 소리용)
        private AttackSlot FindSlot(int weaponId, AttackEntry entry)
        {
            foreach (AttackSlot s in System.Enum.GetValues(typeof(AttackSlot)))
            {
                if (GetAttackEntry(weaponId, s) == entry)
                {
                    return s;
                }
            }

            return AttackSlot.Special;
        }

        // 서버: 근접 공격이 벽에 막힘 → 모든 화면에 알린다 (2026-12-28)
        private void OnAttackBlocked(Vector3 point, int weaponId, AttackSlot slot)
        {
            WallHitRpc(point, weaponId, (int)slot);
        }

        [Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Reliable)]
        private void WallHitRpc(Vector3 point, int weaponId, int slot)
        {
            if (WallHitEffectRequested != null)
            {
                WallHitEffectRequested(point, weaponId, (AttackSlot)slot);
            }
        }

        // 모든 화면: 돌진이 벽에 막힘 (2026-12-28)
        [Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Reliable)]
        private void WallStunRpc(Vector3 position, int weaponId, int slot)
        {
            if (WallStunEffectRequested != null)
            {
                WallStunEffectRequested(position, weaponId, (AttackSlot)slot);
            }
        }

        // 서버: 돌진이 벽에 닿음 → 멈추고 경직 (사용자 결정, 무적 없음)
        private void OnDashBlocked(float stunTime, int weaponId, AttackSlot slot)
        {
            if (stunTime <= 0f)
            {
                return; // 멈추기만 (글러브 콤보 전진, 스텝)
            }

            WallStunRpc(transform.root.position + Vector3.up, weaponId, (int)slot); // 모든 화면: 벽 충돌 소리 (2026-12-28)

            if (ownerPlayer == null)
            {
                ownerPlayer = GetComponentInParent<Player>();
            }

            Debug.Log("[PlayerWeaponHolder] Dash hit a wall. Stunned " + stunTime + "s.");
            if (ownerPlayer != null)
            {
                ownerPlayer.ApplyStun(stunTime);
            }
        }

        // 서버: 착지 순간 (PlayerAnimator.SetGrounded(true)). 충격파가 있는 공격 중이면 무기 머리 아래 바닥에서 일어난다(2026-12-26, 이전에는 발밑). 본타에 맞은 상대는 빼고 한 번만
        public void OnLanded()
        {
            if (!IsServer || pendingShockwaveEntry == null)
            {
                return;
            }

            // 본타가 끝나기 전에 착지했으면 판정 끝 순간(OnAttackActiveEnd)까지 기다린다 (사용자 결정: 내려찍은 뒤에 충격파)
            if (!shockwaveSlamDone)
            {
                shockwaveLanded = true;
                return;
            }

            FireShockwave();
        }

        // 서버: 공격 판정이 끝나는 순간 (애니메이션 이벤트 OnStopAttackTracking, PlayerAnimator가 부른다). 먼저 착지했으면 이때 충격파가 일어난다
        public void OnAttackActiveEnd()
        {
            if (!IsServer)
            {
                return;
            }

            activeMoveLocked = false; // 판정 구간 끝: 다시 움직일 수 있다 (2026-12-30)
            if (pendingShockwaveEntry == null)
            {
                return;
            }

            shockwaveSlamDone = true;
            if (shockwaveLanded)
            {
                FireShockwave();
            }
        }

        private void FireShockwave()
        {
            AttackEntry entry = pendingShockwaveEntry;
            pendingShockwaveEntry = null;

            // 피격·사망으로 공격이 취소됐으면 일어나지 않는다
            if (attackAnimator != null && !attackAnimator.IsAttacking)
            {
                return;
            }

            ShockwaveData data = entry.Shockwave;
            DamageTax damageTax = new DamageTax();
            damageTax.StandardDamage = data.Damage * pendingShockwaveDamageMultiplier; // 공격 시작 때 읽은 공격력 증가 (2026-12-27)
            damageTax.KnockbackSpeed = data.KnockbackSpeed;
            damageTax.Kind = AttackKind.Shockwave; // 흘리기는 충격파 중심 쪽을 본다
            damageTax.StaggerPower = GetStaggerPower(entry) + pendingShockwaveStaggerBonus; // 공격의 일부라 그 공격의 경직치 (2026-12-26)
            damageTax.WeaponId = equippedWeaponId.Value;
            damageTax.Slot = pendingShockwaveSlot;

            if (ownerPlayer == null)
            {
                ownerPlayer = GetComponentInParent<Player>();
            }

            Vector3 center = GetShockwaveCenter(); // 무기 머리 바로 아래 바닥 (2026-12-26, 판정과 이펙트가 같은 중심)
            shockwaveHits.Clear();
            int hits = AttackResolver.ResolveArea(center, data.Radius, ownerPlayer, attackTracker != null ? attackTracker.LastAttackHits : null,
                shockwaveHits, shockwaveBlockMask, damageTax);
            Debug.Log("[PlayerWeaponHolder] Shockwave at " + center + " radius " + data.Radius + ": " + hits + " hit");

            // 맞은 사람이 없어도 모든 화면에 충격파 이펙트를 알린다 (빠지면 눈에 띄므로 Reliable)
            ShockwaveEffectRpc(center, damageTax.WeaponId, (int)damageTax.Slot);
        }

        [Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Reliable)]
        private void ShockwaveEffectRpc(Vector3 center, int weaponId, int slot)
        {
            if (ShockwaveEffectRequested != null)
            {
                ShockwaveEffectRequested(center, weaponId, (AttackSlot)slot);
            }
        }

        // 서버: 충격파 중심. 무기 끝점(AttackTrackPoint.Tip, 망치 머리)의 바로 아래 바닥. 바닥이 없으면 무기 끝의 수평 위치 + 발 높이, 무기 모델이 없으면 발밑
        private Vector3 GetShockwaveCenter()
        {
            Vector3 feet = transform.root.position;
            if (currentWeaponObject == null)
            {
                return feet;
            }

            AttackTrackPoint trackPoint = currentWeaponObject.GetComponent<AttackTrackPoint>();
            Vector3 head = currentWeaponObject.transform.TransformPoint(trackPoint != null ? trackPoint.Tip : Vector3.zero);
            int groundMask = shockwaveGroundMask.value != 0 ? shockwaveGroundMask.value : LayerMask.GetMask("Ground");
            RaycastHit hit;
            if (Physics.Raycast(head + Vector3.up, Vector3.down, out hit, 4f, groundMask, QueryTriggerInteraction.Ignore))
            {
                return hit.point;
            }

            return new Vector3(head.x, feet.y, head.z);
        }

        // 모든 화면: 공격 이펙트를 붙일 위치 (2026-12-25). 무기 = 무기 모델(없으면 장착 슬롯), 몸 부위 = 그 슬롯, 판정 없음 = 몸
        public Transform GetEffectAnchor(AttackPart part)
        {
            switch (part)
            {
                case AttackPart.Weapon: return currentWeaponObject != null ? currentWeaponObject.transform : CurrentMountSlot;
                case AttackPart.RightHand: return weaponSlot;
                case AttackPart.LeftHand: return leftWeaponSlot;
                case AttackPart.RightFoot: return rightFootSlot;
                case AttackPart.LeftFoot: return leftFootSlot;
                case AttackPart.BothFeet: return leftFootSlot; // 두 발: 차는 발(왼발) 기준 (2026-12-28)
                case AttackPart.Body: return bodySlot != null ? bodySlot : transform.root;
                default: return transform.root;
            }
        }

        // 공격 부위의 판정 모양. 무기로 치기는 무기 Prefab의 것, 몸으로 치기는 부위 슬롯의 것
        private AttackTrackPoint GetAttackShape(AttackPart part)
        {
            Transform source;
            switch (part)
            {
                case AttackPart.Weapon: source = currentWeaponObject != null ? currentWeaponObject.transform : null; break;
                case AttackPart.RightHand: source = weaponSlot; break;
                case AttackPart.LeftHand: source = leftWeaponSlot; break;
                case AttackPart.RightFoot: source = rightFootSlot; break;
                case AttackPart.LeftFoot: source = leftFootSlot; break;
                case AttackPart.Body: source = bodySlot; break;
                default: source = null; break;
            }

            return source != null ? source.GetComponent<AttackTrackPoint>() : null;
        }

        private bool IsValidId(int weaponId)
        {
            return weaponId >= 0 && weaponId < weaponPrefabs.Count && weaponPrefabs[weaponId] != null;
        }
    }

    // 칸별 쿨타임이 끝나는 서버 시각 (2026-12-27). NetworkVariable 하나로 묶어 동기화한다. 0 = 없음
    public struct CooldownTimes : INetworkSerializable, System.IEquatable<CooldownTimes>
    {
        public double Combo1, Combo2, Combo3, Special, JumpAttack, JumpSpecial;

        public double Get(AttackSlot slot)
        {
            switch (slot)
            {
                case AttackSlot.Combo1: return Combo1;
                case AttackSlot.Combo2: return Combo2;
                case AttackSlot.Combo3: return Combo3;
                case AttackSlot.Special: return Special;
                case AttackSlot.JumpAttack: return JumpAttack;
                case AttackSlot.JumpSpecial: return JumpSpecial;
                default: return 0;
            }
        }

        public void Set(AttackSlot slot, double endTime)
        {
            switch (slot)
            {
                case AttackSlot.Combo1: Combo1 = endTime; break;
                case AttackSlot.Combo2: Combo2 = endTime; break;
                case AttackSlot.Combo3: Combo3 = endTime; break;
                case AttackSlot.Special: Special = endTime; break;
                case AttackSlot.JumpAttack: JumpAttack = endTime; break;
                case AttackSlot.JumpSpecial: JumpSpecial = endTime; break;
            }
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Combo1);
            serializer.SerializeValue(ref Combo2);
            serializer.SerializeValue(ref Combo3);
            serializer.SerializeValue(ref Special);
            serializer.SerializeValue(ref JumpAttack);
            serializer.SerializeValue(ref JumpSpecial);
        }

        public bool Equals(CooldownTimes other)
        {
            return Combo1 == other.Combo1 && Combo2 == other.Combo2 && Combo3 == other.Combo3
                && Special == other.Special && JumpAttack == other.JumpAttack && JumpSpecial == other.JumpSpecial;
        }
    }
}
