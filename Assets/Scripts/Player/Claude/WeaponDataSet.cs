using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace ClaudeScript
{
    // 판정 부위.
    // - Weapon: 무기로 친다. 무기 Prefab의 AttackTrackPoint(판정 점, 두께)를 쓴다 (이전의 Right)
    // - LeftHand / RightFoot / LeftFoot: 몸으로 친다. 그 부위 슬롯의 AttackTrackPoint(판정 점, 두께)를 쓴다.
    //   무기를 든 채 발차기해도 무기 길이로 맞지 않는다 (사용자 결정, 2026-12-23)
    // 값(0, 1)은 이전 AttackHand(Right, Left)와 같아 기존 에셋이 그대로 읽힌다.
    public enum AttackPart
    {
        Weapon = 0,
        LeftHand = 1,
        RightFoot = 2,
        LeftFoot = 3,
        RightHand = 4, // 몸으로 친다(오른손). RWeaponSlot의 AttackTrackPoint (리팩토링 2단계)
        None = 5, // 판정 없음 (글러브 스텝처럼 몸만 움직이는 공격, 2026-12-25)
        Body = 6, // 몸으로 친다 (망치 돌진). 루트의 BodySlot 판정 (몸 Collider보다 조금 큰 캡슐, 2026-12-25)
        BothFeet = 7 // 두 발로 친다. LFootSlot과 RFootSlot의 판정을 함께 따라간다 (맨손 점프 특수, 2026-12-28)
    }

    // 공격 역할 칸 (Override 슬롯과 같은 6개). 투사체 화면 표시가 무기 ID와 이 칸으로 투척 DataSet을 찾는다
    public enum AttackSlot
    {
        Combo1 = 0,
        Combo2 = 1,
        Combo3 = 2,
        Special = 3,
        JumpAttack = 4,
        JumpSpecial = 5
    }

    // 돌진 방향 (2026-12-25). CameraForward = 서버가 받은 카메라 yaw의 수평 정면 (글러브 스텝)
    public enum DashDirection
    {
        BodyForward = 0,
        CameraForward = 1,
        CameraAim = 2 // 카메라 조준 방향, 위아래 포함 (2026-12-30, 맨손 플라잉킥). 위·아래 각도 제한은 PlayerWeaponHolder.aimDashMaxUpAngle / aimDashMaxDownAngle
    }

    // 무기 모델을 붙일 곳 (2026-12-25). Head = 머리 슬롯(HeadSlot, 레이저 헬멧). 투사체와 광선도 이 슬롯에서 나간다
    public enum WeaponMount
    {
        RightHand = 0,
        Head = 1
    }

    // 공격 하나의 값 (콤보의 한 타, 지상 특수, 점프 일반, 점프 특수)
    [System.Serializable]
    public class AttackEntry
    {
        [SerializeField] private AnimationClip clip; // 비어 있으면 이 공격은 없다
        [SerializeField] private float damage = 10f;
        [FormerlySerializedAs("hand")]
        [SerializeField] private AttackPart part = AttackPart.Weapon;
        [SerializeField] private bool canMove = true; // 이 공격 중 이동할 수 있는지. 전신 공격(지상 특수 등)은 끈다 (발이 미끄러져 보이므로)
        [SerializeField] private ProjectileData projectile; // 투척 공격의 값. 비어 있으면 근접 공격 (2026-12-25)

        [Header("Effect (2026-12-25)")]
        [SerializeField] private float moveSpeedMultiplier = 1f; // 이 공격 중 이동 속도 배율 (canMove가 켜져 있을 때). 1 = 그대로
        [SerializeField] private float knockbackSpeed = 0f; // 맞은 상대의 넉백 시작 속도 (m/s). 0 = 기본값(4)
        [SerializeField] private float dashSpeed = 0f; // 돌진 속도 (m/s). 0 = 돌진 없음. 판정 시작 순간 몸 정면으로 민다
        [SerializeField] private float dashDuration = 0f; // 돌진 시간 (초)
        [SerializeField] private float dashWallStunTime = 1f; // 돌진 중 벽(Wall)에 닿으면 멈추고 이 시간 동안 경직 (무적 없음). 0 = 멈추기만
        [SerializeField] private DashDirection dashDirection = DashDirection.BodyForward; // 돌진 방향 (2026-12-25)
        [SerializeField] private bool airHover = false; // 공중에서 시작하면 판정 시작(차지 끝)까지 그 자리에 떠 있는다 (2026-12-30, 망치 점프 특수)
        [SerializeField] private float airHoverRiseSpeed = 0f; // 공중 정지 동안 위로 오르는 속도 (m/s, 2026-12-30). 수평은 누른 순간의 속도를 유지한다. 0 = 높이 유지
        [SerializeField] private float comboInputTime = 0f; // 콤보 칸: 이 타의 판정이 끝난 뒤 다음 입력을 받는 시간(초). 0 = PlayerAnimator의 공통 값 (2026-12-30, 배트 1타 0.8)
        [SerializeField] private bool lockMoveWhileActive = false; // canMove가 켜진 공격에서 판정 구간(OnStartAttackTracking ~ OnStopAttackTracking) 동안만 이동을 막는다 (2026-12-30, 배트 특수)
        [SerializeField] private float slamSpeed = 0f; // 판정 시작 순간 아래로 내려꽂는 속도 (m/s, 2026-12-30). 0 = 내려꽂지 않고 떠 있던 것만 푼다
        [SerializeField] private bool dashOnPress = false; // 켜면 판정 시작 이벤트를 기다리지 않고 누르는 즉시 돌진한다 (2026-12-25)
        [SerializeField] private ShockwaveData shockwave; // 착지 충격파의 값 (점프 공격). 비어 있으면 없다

        [Header("Laser (2026-12-25)")]
        [SerializeField] private BeamData beam; // 광선 공격의 값. 있으면 판정 모양 대신 PlayerBeamCaster가 쏜다. 시간은 클립이 아니라 BeamData가 정한다
        [SerializeField] private float energyCost = 0f; // 한 번 쓸 때 쓰는 양 (무기 게이지 총량과 같은 단위. 레이저 일반 0.3초분, 글러브 콤보 2·스텝 10). 광선은 쏘는 시간만큼 따로 쓴다
        [SerializeField] private float cooldown = 0f; // 쿨타임 (초). 0 = 없음. 공격을 시작할 때부터 센다
        [SerializeField] private bool cooldownStartsAtEnd = false; // 켜면 쿨타임을 공격 모션이 끝난 순간부터 센다(맨손 흘리기). 반격으로 빠져나오면 그 순간부터 (2026-12-27)
        [SerializeField] private float durabilityCost = 0f; // 이 공격을 쓸 때 줄어드는 내구도 (무기 내구도 총량과 같은 단위. 글러브 콤보 2, 스텝 10). 공격을 시작할 때 쓴다 (2026-12-25)

        [Header("Step (2026-12-25)")]
        [SerializeField] private float invincibleTime = 0f; // 공격 시작부터 무적인 시간 (초). 모든 공격(광선 포함)이 통과한다
        [SerializeField] private float lookSpeedMultiplier = 1f; // 이 공격 중 카메라 회전 속도 배율 (2026-12-30, 투사체 공격 0.5). 1 = 그대로
        [SerializeField] private bool followCamera = false; // 켜면 이 공격 중에도 몸이 카메라 좌우 방향을 따라 돈다 (끄면 시작 방향 고정, 2026-12-25)
        [SerializeField] private bool cancelsCombo = false; // 켜면 지상 콤보 도중(판정 중 포함) 언제든 이 공격으로 빠져나간다 (지상 특수 칸)

        [Header("Parry (2026-12-25)")]
        [SerializeField] private ParryData parry; // 공격 흘리기의 값 (맨손 특수). 있으면 클립의 OnStartParry ~ OnStopParry 동안 정면 공격을 흘린다

        [Header("Effect Prefab (2026-12-25)")]
        [SerializeField] private GameObject attackEffect; // 공격 중 이펙트. 판정 시작(OnStartAttackTracking) ~ 끝(OnStopAttackTracking) 동안 치는 부위에 붙인다. 광선은 쏘는 동안 장착 슬롯에. 비어 있으면 없음
        [SerializeField] private GameObject chargeEffect; // 차지 이펙트 (2026-12-26). 공격 State에 들어간 순간 ~ 판정 시작 동안 치는 부위의 끝(무기 끝점)에 붙인다. 광선은 차지 시간(BeamData.chargeTime) 동안 장착 슬롯에. 비어 있으면 없음
        [SerializeField] private GameObject hitEffect; // 타격 이펙트. 이 공격이 맞은 위치에 한 번 생성한다. 비어 있으면 없음

        [Header("Sound (2026-12-28)")]
        [SerializeField] private SoundCue attackSound; // 공격음. 근접은 판정 시작, 투척은 발사 순간, 광선은 쏘기 시작, 스텝은 스텝 시작에 한 번 (공간음). 비면 없음
        [SerializeField] private SoundCue hitSound; // 타격음. 이 공격이 맞은 위치에 한 번 (흘리면 ParryData.parrySound)
        [SerializeField] private SoundCue chargeSound; // 차지음. 차지 이펙트가 시작되는 순간 한 번
        [SerializeField] private SoundCue wallStunSound; // 돌진이 벽에 막혀 경직되는 순간 한 번 (망치 돌진)

        [Header("Wall Hit (2026-12-28)")]
        [SerializeField] private GameObject wallHitEffect; // 벽 타격 이펙트. 근접은 Wall에 막힌 위치, 투사체는 벽·바닥에 닿은 위치에 회전 없이 한 번, 2초 뒤 지운다. 비면 없음
        [SerializeField] private SoundCue wallHitSound; // 벽 타격 소리. 같은 순간·위치에서 한 번 (공간음). 비면 없음

        [Header("Stagger (2026-12-26)")]
        [SerializeField] private float resistanceMultiplier = 1f; // 이 공격 중 무기 저항치에 곱한다 (WeaponDesign.md "경직")
        [SerializeField] private float staggerMultiplier = 1f; // 이 공격의 경직치 = 무기 경직치 × 이 값
        [SerializeField] private float hitStop = 0f; // 맞은 순간 맞은 쪽과(근접·충격파면) 공격한 쪽의 애니메이션을 멈추는 시간 (초, 2026-12-29 히트스톱). 0 = 없음

        public AnimationClip Clip { get { return clip; } }
        public float Damage { get { return damage; } }
        public AttackPart Part { get { return part; } }
        public bool CanMove { get { return canMove; } }
        public ProjectileData Projectile { get { return projectile; } }
        public float MoveSpeedMultiplier { get { return Mathf.Max(0f, moveSpeedMultiplier); } }
        public float KnockbackSpeed { get { return knockbackSpeed; } }
        public bool HasDash { get { return dashSpeed > 0f && dashDuration > 0f; } }
        public float DashSpeed { get { return dashSpeed; } }
        public float DashDuration { get { return dashDuration; } }
        public float DashWallStunTime { get { return Mathf.Max(0f, dashWallStunTime); } }
        public ShockwaveData Shockwave { get { return shockwave; } }
        public BeamData Beam { get { return beam; } }
        public float EnergyCost { get { return Mathf.Max(0f, energyCost); } }
        public float Cooldown { get { return Mathf.Max(0f, cooldown); } }
        public bool CooldownStartsAtEnd { get { return cooldownStartsAtEnd; } }
        public float DurabilityCost { get { return Mathf.Max(0f, durabilityCost); } }
        public DashDirection DashDirection { get { return dashDirection; } }
        public bool DashOnPress { get { return dashOnPress; } }
        public bool AirHover { get { return airHover; } }
        public float AirHoverRiseSpeed { get { return airHoverRiseSpeed; } }
        public float SlamSpeed { get { return Mathf.Max(0f, slamSpeed); } }
        public bool LockMoveWhileActive { get { return lockMoveWhileActive; } }
        public float ComboInputTime { get { return Mathf.Max(0f, comboInputTime); } }
        public float InvincibleTime { get { return Mathf.Max(0f, invincibleTime); } }
        public bool CancelsCombo { get { return cancelsCombo; } }
        public bool FollowCamera { get { return followCamera; } }
        public float LookSpeedMultiplier { get { return lookSpeedMultiplier > 0f ? lookSpeedMultiplier : 1f; } }
        public ParryData Parry { get { return parry; } }
        public GameObject AttackEffect { get { return attackEffect; } }
        public GameObject ChargeEffect { get { return chargeEffect; } }
        public GameObject HitEffect { get { return hitEffect; } }
        public SoundCue AttackSound { get { return attackSound; } }
        public SoundCue HitSound { get { return hitSound; } }
        public SoundCue ChargeSound { get { return chargeSound; } }
        public SoundCue WallStunSound { get { return wallStunSound; } }
        public GameObject WallHitEffect { get { return wallHitEffect; } }
        public SoundCue WallHitSound { get { return wallHitSound; } }
        public float ResistanceMultiplier { get { return resistanceMultiplier; } }
        public float StaggerMultiplier { get { return staggerMultiplier; } }
        public float HitStop { get { return Mathf.Max(0f, hitStop); } }
        public bool IsValid { get { return clip != null; } }
    }

    // 무기별 값(공격 목록, 표시 데이터)을 담는 데이터 에셋.
    // 무기 Prefab이 참조하고, 무기가 손에 생성될 때(Initialize) 각 머신이 이 값을 읽어 초기화한다.
    // 모든 빌드에 같은 에셋이 들어 있으므로 값을 네트워크로 보내지 않는다. 장착한 무기 ID만 동기화한다.
    // 판정 위치(트랙 포인트)와 두께(depth)는 모델 모양에 맞춰 Gizmo로 잡으므로 무기 Prefab에 둔다(사용자 결정).
    // 공격 역할 (사용자 결정, 2026-12-23). Override 슬롯은 무기가 아니라 역할마다 하나이다
    // - comboAttacks: 지상 좌클릭 콤보(최대 3타, 상체). 앞에서부터 클립이 있는 항목까지가 콤보 수
    // - specialAttack: 지상 우클릭(전신). 콤보의 마무리로도 나간다
    // - jumpAttack / jumpSpecialAttack: 공중 좌클릭 / 우클릭(전신, 한 번만)
    // 클립이 비어 있는 역할은 그 입력을 무시한다.
    [CreateAssetMenu(fileName = "WeaponDataSet", menuName = "ClaudeScript/Weapon DataSet")]
    public class WeaponDataSet : ScriptableObject
    {
        public const int MaxComboCount = 3; // Animator의 Attack, Attack2, Attack3 State 수

        [Header("Ground")]
        [SerializeField] private List<AttackEntry> comboAttacks = new List<AttackEntry>(); // 1타, 2타, 3타
        [SerializeField] private AttackEntry specialAttack = new AttackEntry(); // 우클릭

        [Header("Air (once)")]
        [SerializeField] private AttackEntry jumpAttack = new AttackEntry(); // 공중 좌클릭
        [SerializeField] private AttackEntry jumpSpecialAttack = new AttackEntry(); // 공중 우클릭

        [Header("Mount / Energy (2026-12-25)")]
        [SerializeField] private WeaponMount mount = WeaponMount.RightHand; // 무기 모델을 붙일 곳
        [SerializeField] private float energyCapacity = 0f; // 에너지 총량 (탄 쪽, AMMO). 레이저 = 광선을 쏠 수 있는 초(30). 0 = 쓰지 않는 무기. 다 쓰면 버려진다
        [SerializeField] private float durabilityCapacity = 0f; // 내구도 총량 (글러브 100). 0 = 내구도 없는 무기. 0이 되면 버려진다 (탄과 따로, 2026-12-25)

        [Header("Move (2026-12-28)")]
        [SerializeField] private float moveSpeedBonus = 0f; // 장착 중 최대 이동 속도에 더하는 값 (m/s). 기본 최대 속도(PlayerData.MaxSpeed 5) + 이 값. 글러브 2.5

        [Header("Stagger (2026-12-26)")]
        [SerializeField] private float staggerResistance = 0f; // 기본 저항치. 받은 경직치가 이보다 낮으면 데미지와 넉백만 받는다
        [SerializeField] private float staggerPower = 0f; // 기본 경직치. 상대 저항치 이상이면 경직시킨다

        [Header("Upper Locomotion (2026-12-26)")]
        // 무기를 들었을 때 상체 대기·이동 클립 (UpperBody 레이어, claude/WeaponLocomotionClipRequest.md). 다리는 기본 걷기 그대로. 비어 있으면 기본 클립
        // 클립 이름은 Upper로 시작하면 안 된다 (UpperBodyFacingCorrector가 Upper로 시작하는 클립을 기본 상체 클립으로 본다)
        [SerializeField] private AnimationClip upperIdleClip; // 대기 (UpperIdle 슬롯)
        [SerializeField] private AnimationClip upperForwardClip; // 전진 (UpperWalking)
        [SerializeField] private AnimationClip upperBackwardClip; // 후진 (UpperWalkingBackward)
        [SerializeField] private AnimationClip upperLeftClip; // 왼쪽 (UpperLeftStrafeWalking)
        [SerializeField] private AnimationClip upperRightClip; // 오른쪽 (UpperRightStrafeWalking)

        [Header("Display (UI)")]
        [SerializeField] private string displayName; // 무기 정보 UI에 표시할 이름(영어. 한글 폰트가 없다). 비어 있으면 UI가 기본 문구를 표시한다
        [SerializeField] private Sprite icon; // 무기 정보 UI 아이콘. 없으면 비워 둔다

        // 콤보 수 (0~3). 앞에서부터 클립이 있는 항목만 센다
        public int ComboCount
        {
            get
            {
                int count = 0;
                int max = Mathf.Min(comboAttacks.Count, MaxComboCount);
                for (int i = 0; i < max; i++)
                {
                    if (comboAttacks[i] == null || !comboAttacks[i].IsValid)
                    {
                        break;
                    }

                    count++;
                }

                return count;
            }
        }

        // step: 1부터. 콤보 수를 넘으면 null
        public AttackEntry GetComboAttack(int step)
        {
            if (step < 1 || step > ComboCount)
            {
                return null;
            }

            return comboAttacks[step - 1];
        }

        public bool HasSpecialAttack { get { return IsValid(specialAttack); } }
        public AttackEntry SpecialAttack { get { return HasSpecialAttack ? specialAttack : null; } }
        public bool HasJumpAttack { get { return IsValid(jumpAttack); } }
        public AttackEntry JumpAttack { get { return HasJumpAttack ? jumpAttack : null; } }
        public bool HasJumpSpecialAttack { get { return IsValid(jumpSpecialAttack); } }
        public AttackEntry JumpSpecialAttack { get { return HasJumpSpecialAttack ? jumpSpecialAttack : null; } }

        // 역할 칸의 공격 항목. 없으면 null
        public AttackEntry GetEntry(AttackSlot slot)
        {
            switch (slot)
            {
                case AttackSlot.Combo1: return GetComboAttack(1);
                case AttackSlot.Combo2: return GetComboAttack(2);
                case AttackSlot.Combo3: return GetComboAttack(3);
                case AttackSlot.Special: return SpecialAttack;
                case AttackSlot.JumpAttack: return JumpAttack;
                case AttackSlot.JumpSpecial: return JumpSpecialAttack;
                default: return null;
            }
        }

        // 탄창 값. 한 무기 안의 투척 공격들은 탄창 하나를 같이 쓴다. 칸 순서(콤보 1~3, 특수, 점프, 점프 특수)로 처음 찾은 투척 DataSet의 값을 쓴다
        public ProjectileData AmmoData
        {
            get
            {
                for (int i = 0; i <= (int)AttackSlot.JumpSpecial; i++)
                {
                    AttackEntry entry = GetEntry((AttackSlot)i);
                    if (entry != null && entry.Projectile != null)
                    {
                        return entry.Projectile;
                    }
                }

                return null;
            }
        }

        public WeaponMount Mount { get { return mount; } }
        public float EnergyCapacity { get { return Mathf.Max(0f, energyCapacity); } }
        public bool UsesEnergy { get { return energyCapacity > 0f; } }
        public float DurabilityCapacity { get { return Mathf.Max(0f, durabilityCapacity); } }
        public bool UsesDurability { get { return durabilityCapacity > 0f; } }
        public float MoveSpeedBonus { get { return moveSpeedBonus; } }
        public float StaggerResistance { get { return staggerResistance; } }
        public float StaggerPower { get { return staggerPower; } }
        public string DisplayName { get { return displayName; } }
        public Sprite Icon { get { return icon; } }
        public AnimationClip UpperIdleClip { get { return upperIdleClip; } }
        public AnimationClip UpperForwardClip { get { return upperForwardClip; } }
        public AnimationClip UpperBackwardClip { get { return upperBackwardClip; } }
        public AnimationClip UpperLeftClip { get { return upperLeftClip; } }
        public AnimationClip UpperRightClip { get { return upperRightClip; } }

        private static bool IsValid(AttackEntry entry)
        {
            return entry != null && entry.IsValid;
        }
    }
}
