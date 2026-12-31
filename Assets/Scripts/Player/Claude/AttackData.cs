using UnityEngine;

namespace ClaudeScript
{
    // 공격 판정 데이터. AttackTracker가 만들고, 피격 대상이 판정에 쓴다.
    // (리팩토링 3단계, 2026-12-24: SettingTest의 WeaponPose, WeaponSweepData, DamageTax, IDummyDamageable에서 옮김.
    //  무기뿐 아니라 몸 부위 공격도 쓰므로 Weapon 대신 Attack 이름을 쓴다)
    // (피격 판정 재설계, 2026-12-24: 판정과 적용 분리, 궤적을 따라 가장 먼저 닿은 부위 선택, 막는 오브젝트. WeaponSystem.md)

    // 한 프레임의 판정 모양 (월드 좌표)
    public struct AttackPose
    {
        public Vector3 Center; // 판정 기준점 (넉백 방향 계산)
        public Quaternion Rotation;
        public Vector3[] TrackPoints; // 판정 점 (보간된 점 포함. 첫 점 = 시작, 마지막 점 = 끝)
        public int TrackCount;
        public float Depth; // 판정 두께 (월드 값)
    }

    // 이전 프레임과 현재 프레임 사이의 이동 (스윕). 두 포즈의 판정 점은 개수와 순서가 같다
    public struct AttackSweepData
    {
        public AttackPose PreviousPose;
        public AttackPose CurrentPose;

        public Vector3 LocalBase; // 판정 시작점의 로컬 위치
        public Vector3 LocalTip; // 판정 끝점의 로컬 위치

        public float Depth;
    }

    // 피해 정보. 피해 처리는 피격 대상이 한다 (사용자 결정). 담을 정보는 확장 예정이다
    public struct DamageTax
    {
        public float StandardDamage;
        public float KnockbackSpeed; // 넉백 시작 속도 (m/s). 0이면 피격 대상의 기본값 (2026-12-25, 공격별 넉백)
        public float StaggerPower; // 경직치. 맞는 쪽의 저항치 이상이면 경직 (2026-12-26, WeaponDesign.md "경직")
        public AttackKind Kind; // 공격 종류. 공격 흘리기(맨손 특수)의 반격 여부에 쓴다 (2026-12-25)
        public Vector3 TravelDirection; // 투사체가 날아가는 방향 (정규화). 0이면 없음. 공격 흘리기가 날아온 방향을 읽는다 (2026-12-25)
        public Player Attacker; // 공격한 Player. AttackResolver가 채운다 (2026-12-25)
        public int WeaponId; // 공격한 무기 ID와 칸. 타격 이펙트(AttackEntry.HitEffect)를 찾는 데 쓴다 (2026-12-25)
        public AttackSlot Slot;
    }

    // 타격 이펙트 요청 (2026-12-25). 맞은 Player가 서버에서 RPC로 모든 화면에 보내고, Player.HitEffectRequested로 나간다
    public struct HitEffectInfo
    {
        public Vector3 Point; // 맞은 위치 (맞은 부위)
        public AttackKind Kind;
        public int WeaponId; // 공격한 무기 ID와 칸 (이펙트를 찾는 키)
        public AttackSlot Slot;
        public bool Parried; // 공격 흘리기로 막았다 (타격 이펙트 대신 흘리기 이펙트)
        public ulong AttackerObjectId; // 공격한 Player의 NetworkObjectId (없으면 ulong.MaxValue). 히트스톱이 공격한 쪽도 멈춘다 (2026-12-29)
    }

    // 공격 종류 (2026-12-25)
    public enum AttackKind
    {
        Melee = 0, // 근접 (무기, 몸 부위)
        Projectile = 1, // 투사체 (돌멩이, 레이저 단발)
        Beam = 2, // 광선 (레이저 헬멧)
        Shockwave = 3, // 충격파 (양손 망치)
    }

    // 공격 흘리기(맨손 특수) 성공 정보. Player.Parried가 서버에서 보낸다 (2026-12-25)
    public struct ParryInfo
    {
        public Player Attacker; // 흘린 공격을 한 Player (없으면 null)
        public AttackKind Kind;
        public Vector3 SourcePosition; // 공격이 온 위치

        // 반격 효과는 근접 공격을 흘렸을 때만 (투사체, 광선, 충격파는 반격 효과에 영향 없음. 사용자 결정)
        public bool CanCounter { get { return Kind == AttackKind.Melee && Attacker != null; } }
    }

    // 부위 판정 결과: 이번 프레임 궤적을 따라 가장 먼저 닿은 부위
    public struct HurtContact
    {
        public PlayerHurtBox HurtBox; // 맞은 부위
        public float T; // 진입 비율 (0~1). 판정 점이 이번 프레임 이동의 몇 % 지점에서 부위 겉면에 닿았는가
        public float Closeness; // 닿은 지점에서 부위 중심선까지 거리 / 판정 반지름. 작을수록 깊다 (T가 같을 때 비교)
        public Vector3 SourcePosition; // 넉백 기준점 (판정 기준점)
        public Vector3 Point; // 범위 판정에서 부위 위의 가장 가까운 점 (벽 가림 검사용)
    }

    // 피격 대상 목록(DetectSystem)에 등록되는 대상 (Player).
    // 판정과 적용을 나눈다. 막는 오브젝트와의 순서를 정하기 전에 데미지가 들어가면 안 되기 때문이다.
    public interface IHurtTarget
    {
        // 판정만 한다 (데미지 없음). 닿은 부위가 없거나 무적이면 false
        bool TryGetContact(AttackSweepData sweepData, out HurtContact contact);

        // 범위 판정 (충격파). 중심에서 반경 안에 부위가 있는지만 본다. 판정만 하고, 무적이면 false
        bool TryGetAreaContact(Vector3 center, float radius, out HurtContact contact);

        // AttackTracker가 순서와 막힘을 정한 뒤 부른다. 데미지와 반응
        void ApplyHit(HurtContact contact, DamageTax damageTax);
    }

    // 물리 질의로 찾은 막는 오브젝트 중 부서지는 것. 막는 레이어의 Collider와 같은 오브젝트나 그 부모에 둔다
    public interface IDamageable
    {
        void ApplyHit(DamageTax damageTax, Vector3 hitPoint);
    }
}
