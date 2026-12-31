using UnityEngine;

namespace ClaudeScript
{
    // 투척 공격의 값 (투척 DataSet). 무기 DataSet의 공격 항목(AttackEntry.projectile)이 참조한다. 비어 있으면 근접 공격이다.
    // 투사체 규칙 (모든 투척물, 사용자 결정 2026-12-24)
    // - 포물선. 조준점 방향으로 effectiveRange만큼 앞의 점을 지나가도록 발사 각도를 계산한다(영점). 발사 속도는 고정(speed), 닿지 못하면 45°
    // - 예상 궤적 선은 없다. 던질 때마다 새로 생성해서 날린다
    // - 판정은 서버가 하고, 각 화면이 같은 포물선을 직접 그린다 (B 방식)
    // - 탄창: 탄창당 투척 수(magazineSize)와 예비 수(totalCount, 탄창에 든 것 제외). 탄창이 비고 예비가 있으면 자동 재장전, R로 미리 채우기
    //   탄창과 예비가 모두 0이면 자동으로 버려지고 맨손으로 돌아간다
    // 실행 중 바뀌는 남은 수는 여기에 두지 않고 PlayerWeaponHolder(NetworkVariable)에 둔다.
    // 투사체 궤적 (2026-12-25). Linear = 중력 없이 조준점을 향해 곧게 날아간다 (레이저 헬멧 일반 공격)
    public enum ProjectileTrajectory
    {
        Parabolic = 0,
        Linear = 1
    }

    // 발사 방식 (2026-12-26). StrikeBall = 치는 공 (배트 야구공 치기)
    // - 공격을 시작할 때(누른 순간) 탄 1을 쓰고, 조준점을 기억하고, 몸 기준 strikeBallOffset 자리에 공이 떠 있다 (판정 없음)
    // - 클립 이벤트 OnThrowProjectile(치는 순간)에 그 자리에서 기억한 조준점으로 날아간다
    // - 같은 공격의 휘두르기 판정(부위 Weapon)도 함께 한다. 치기 전에 공격이 끝나면(피격 등) 공은 사라지고 탄은 돌아오지 않는다
    public enum ProjectileLaunch
    {
        Throw = 0,
        StrikeBall = 1
    }

    [CreateAssetMenu(fileName = "ProjectileData", menuName = "ClaudeScript/Projectile Data")]
    public class ProjectileData : ScriptableObject
    {
        [Header("Flight")]
        [SerializeField] private ProjectileTrajectory trajectory = ProjectileTrajectory.Parabolic; // 궤적. Linear면 gravity를 쓰지 않는다
        [SerializeField] private float speed = 15f; // 발사 속도 (m/s, 고정)
        [SerializeField] private float gravity = 9.81f; // 중력 가속도 (m/s²)
        [SerializeField] private float effectiveRange = 15f; // 조준점 유효 거리 (m). 카메라에서 이 거리만큼 앞의 점을 지나간다
        [SerializeField] private float radius = 0.06f; // 판정 반지름 (m)
        [SerializeField] private float maxLifetime = 5f; // 최대 비행 시간 (초). 지나면 사라진다

        [Header("Visual")]
        [SerializeField] private GameObject visualPrefab; // 화면용 모델 (네트워크 오브젝트 아님, Collider 없음)

        [Header("Launch (2026-12-26)")]
        [SerializeField] private ProjectileLaunch launchStyle = ProjectileLaunch.Throw; // Throw = 손을 떠나는 순간 생겨서 날아간다 (돌멩이, 레이저 단발)
        [SerializeField] private Vector3 strikeBallOffset = Vector3.zero; // StrikeBall: 공이 떠 있는 자리 (Player 루트 기준, 치는 순간 배트 머리 위치)
        [SerializeField] private float damageOverride = -1f; // 0 이상이면 투사체 데미지 (공격 칸 데미지 대신, 야구공 15)
        [SerializeField] private float staggerPowerOverride = -1f; // 0 이상이면 투사체 경직치 (고정, 야구공 5)
        [SerializeField] private float hitStartDelay = 0f; // 발사 후 이 시간(초) 동안은 Player를 맞히지 않는다(벽·바닥에는 막힌다). 야구공: 휘두르기 판정이 끝날 때까지 0.12 (2026-12-30)
        [SerializeField] private bool lockAimOnStart = false; // 공격을 누른 순간의 조준점으로 쏜다 (레이저 단발, 2026-12-27). 치는 공은 이 값과 관계없이 항상 고정
        [SerializeField] private SoundCue launchSound; // 발사 순간 발사 위치에서 한 번 (2026-12-28). 치는 공은 배트가 공을 치는 소리. 공격음(AttackEntry.attackSound)과 따로 난다

        [Header("Ammo")]
        [SerializeField] private int magazineSize = 1; // 탄창당 투척 수
        [SerializeField] private int totalCount = 2; // 예비 수 (탄창에 든 것 제외)
        [SerializeField] private float reloadTime = 0.5f; // 재장전 시간 (초)

        public float Speed { get { return speed; } }
        public ProjectileTrajectory Trajectory { get { return trajectory; } }
        public float Gravity { get { return trajectory == ProjectileTrajectory.Linear ? 0f : gravity; } }
        public float EffectiveRange { get { return effectiveRange; } }
        public float Radius { get { return radius; } }
        public float MaxLifetime { get { return maxLifetime; } }
        public GameObject VisualPrefab { get { return visualPrefab; } }
        public int MagazineSize { get { return Mathf.Max(1, magazineSize); } }
        public int TotalCount { get { return Mathf.Max(0, totalCount); } }
        public float ReloadTime { get { return Mathf.Max(0f, reloadTime); } }
        public ProjectileLaunch LaunchStyle { get { return launchStyle; } }
        public bool IsStrikeBall { get { return launchStyle == ProjectileLaunch.StrikeBall; } }
        public Vector3 StrikeBallOffset { get { return strikeBallOffset; } }
        public bool HasDamageOverride { get { return damageOverride >= 0f; } }
        public float DamageOverride { get { return damageOverride; } }
        public bool HasStaggerPowerOverride { get { return staggerPowerOverride >= 0f; } }
        public float StaggerPowerOverride { get { return staggerPowerOverride; } }
        public bool LockAimOnStart { get { return lockAimOnStart; } }
        public float HitStartDelay { get { return Mathf.Max(0f, hitStartDelay); } }
        public SoundCue LaunchSound { get { return launchSound; } }
    }
}
