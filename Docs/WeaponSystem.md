# WeaponSystem

> 이 문서는 공격 요청부터 피해 처리까지의 흐름을 정리한 문서이다.
> 나중에 무기와 전투를 구체화할 때 파악하고 적용하는 기준 문서로 사용한다.
> 공격 시스템 개발 중 만든 설계 문서(공격 요청 및 처리 흐름)와 현재 코드(`ClaudeScript`)를 바탕으로 한다.
> 최종 Player 제작 시 무기가 간접적으로 연관되므로 `Player.md`와 함께 참고한다.

---

# 개요

- **목적:** 공격 요청, 서버 검증, 공격 궤적 검사, 피격 부위 판정, 피해 처리, 피격 반응으로 이어지는 흐름과 각 구성요소의 책임을 기록한다.
- **권한 구조:** 서버 권위(Server Authority). 클라이언트는 공격 의도만 서버에 요청하고, 공격 가능 여부와 타격 결과는 서버가 판정한다.
- **관련 문서:** Player 구조는 `Player.md`, Animator 구조는 `PlayerBlendTree.md`, 무기 줍기 상호작용은 `InteractionSystem.md`, 매치 상태(공격 가능 여부 검사에 사용)는 `GameMatchRuler.md`에 기록되어 있다.
- **테스트 Scene:** SampleScene은 Player 기능 확인용이며 `GameMatchRuler`가 없어 항상 공격할 수 있다(혼자서도 타격 확인 가능). 매치 상태에 따른 공격 차단은 Title → ProtoField 입장 흐름에서 확인한다(`EntrySystem.md`). 피격 반응은 테스트 키 H로 혼자서도 확인할 수 있다(아래 "피격 반응").
- **리팩토링 완료 (2026-12-23 ~ 24):** Player와 무기를 3단계(옮기기, 공격 판정 분리, 정리)로 리팩토링했다. 이 문서는 리팩토링 후의 구조를 기준으로 한다.
  - 코드: namespace `ClaudeScript`, 스크립트 `Assets/Scripts/Player/Claude/`(UTF-8).
  - Player Prefab: `Assets/Prefabs/Claude/Player.prefab`. 무기 Prefab: `Assets/Prefabs/Claude/Weapon/`. 무기 DataSet: `Assets/GameData/Claude/Weapon/`.
  - 원본 프로토타입(Player 스크립트, 이전 무기 Prefab과 DataSet, `DummyPlayerBlendVer1.prefab`, namespace `SettingTest`/`ClaudeTest`)은 리팩토링 중 참고용으로 두었다가, Play 확인(SampleScene, Title → ProtoField)이 끝난 뒤 2026-12-24에 지웠다.
  - 이전 이름과 새 이름의 대응표는 `claude/PlayerRefactor.md`에 있다.

---

# 전체 처리 흐름

설계 문서의 전체 처리 흐름이다.

```text
[Client]
    |
    v
Input System
    |
    v
CombatComponent
    |
    v
CombatNetworkBridge
    |
    | AttackRpc
    v
================================
             [Server]
================================
    |
    v
CombatComponent
    |
    +-- 1. 공격 가능 여부 검사
    |
    +-- 2. 공격 애니메이션 실행
    |
    v
Weapon
    |
    +-- 공격 시작
    |
    +-- Animation Event
    |
    v
WeaponCollision
    |
    +-- 이전 Pose 샘플링
    +-- 현재 Pose 샘플링
    +-- Sweep Collision
    |
    v
ColliderDetectorSystem
    |
    v
피격 대상 Player 탐색
    |
    v
Target Player.Hited()
    |
    v
HurtBoxManager.Hited()
    |
    +-- HeadHurtBox
    +-- BodyHurtBox
    +-- LegHurtBox
    |
    v
피격 부위 및 Hit 정보 반환
    |
    v
후속 데미지 처리
```

현재 구현의 흐름이다. 설계의 `Weapon`/`WeaponCollision` 역할은 `PlayerWeaponHolder`(공격 준비)와 `AttackTracker`(궤적 추적)가 나누어 맡는다.

```text
[Client] PlayerCombat.OnAttack → PlayerCombatNetworkBridge.RequestAttack
    |
    | AttackRpc
    v
[Server] PlayerCombat.AttackEvent
    |
    +-- 1. 매치 상태 검사 → PlayerActionGate 검사
    +-- PlayerWeaponHolder.PrepareComboAttack(step)
    |       → 부위(AttackPart)에 맞는 AttackTrackPoint를 골라 AttackTracker.SetAttack(shape, damage, …, 경직치)
    +-- 2. PlayerAnimator.PlayAttack(step)
    |
    v
애니메이션 이벤트 OnStartAttackTracking → AttackTracker.StartTracking
    |
    v
AttackTracker.LateUpdate (추적 중)
    +-- 이전 Pose / 현재 Pose → AttackSweepData (보간된 판정 점)
    +-- 막는 오브젝트: 판정 점마다 물리 질의 (blockLayerMask = Wall) → 막힘 시점 tb
    +-- Player: DetectSystem.HurtTargets의 각 대상 (자기 자신, 이미 맞은 대상 제외)
    |       IHurtTarget.TryGetContact → Player.TryGetContact → PlayerHurtBoxManager.TryGetContact
    |       → PlayerHurtBox.TryGetEntry (Head / Body / Leg, 판정만)
    |       → 궤적을 따라 가장 먼저 닿은 부위와 t
    +-- t < tb 인 접촉만 t 순서로 적용
    |
    v
IHurtTarget.ApplyHit → Player.ApplyHit → PlayerHurtBox.ApplyDamage → Player.SetHealth, 경직 판정, Player.OnHitApplied (피격 반응)
    |
    +-- 막혔으면: 오브젝트가 IDamageable이면 ApplyHit → 이번 공격 판정 종료
    v
애니메이션 이벤트 OnStopAttackTracking → AttackTracker.StopTracking
```

---

# 단계별 처리

## 1. 클라이언트의 공격 요청

**설계:** Input System에서 공격 입력을 받고, `CombatComponent`가 입력을 처리해 `CombatNetworkBridge`로 `AttackRpc`를 서버에 요청한다. 클라이언트는 공격 의도만 전달하며, 타격 대상이나 결과를 직접 확정하지 않는다.

**현재 구현:**
1. `PlayerCombat.OnAttack`이 Attack 입력(마우스 왼쪽)을 받는다. 오너에서만 동작한다.
2. `PlayerCombatNetworkBridge.RequestAttack`이 `AttackRpc`를 호출한다. 오너에서만 동작한다.
3. `AttackRpc`는 `SendTo.Server`, 호출 권한 Owner, Reliable 전송이다.
4. 특수 공격(마우스 오른쪽, Input Action `SpecialAttack`)은 `PlayerCombat.OnSpecialAttack` → `Bridge.RequestSpecialAttack` → `SpecialAttackRpc`(같은 설정)로 같은 경로를 따른다(아래 "콤보 공격과 특수 공격").

## 2. 서버의 공격 검증 및 실행

**설계:** 서버는 Player가 공격 가능한 상태인지 검사하고, 가능하면 공격 애니메이션을 실행한다. 애니메이션 이벤트 또는 공격 시작·종료 신호에 따라 타격 판정을 활성화한다.

**현재 구현:**
1. `AttackRpc`가 서버에서 `PlayerCombat.AttackEvent`를 호출한다. `IsServer`가 아니면 반환한다.
2. 공격 가능 여부 검사(`//1.` 주석 자리)에서 **매치 상태**를 확인한다. Scene에 `GameMatchRuler`가 있고 상태가 `InProgress`가 아니면(대기 중, 종료 후) 로그(`Attack ignored. Match state: ...`)를 남기고 반환한다. Ruler가 없는 Scene(현재 SampleScene)에서는 검사를 건너뛰고 공격한다. 상세는 `GameMatchRuler.md`를 참고한다.
3. 매치 상태 검사 다음에 **행동 가능 여부 검사**를 한다. 공중이면 점프 공격만 판단한다(아래 "점프 공격과 전신 지상 특수"). 지상에서는 콤보 입력 구간이고(`actionGate.CanComboAttack`) 무기에 다음 타가 있으면 다음 타로 넘어가고, 아니면 `actionGate.CanAttack`이 true일 때 콤보 1타로 시작한다. 그 외에는(사망, 피격 경직, 판정 중, 마지막 타) 요청을 버리고 반환한다. `actionGate`가 비어 있으면 항상 1타로 시작한다. 판단은 `PlayerActionGate`가 한다(아래 "행동 가능 여부는 `PlayerActionGate` 한곳에서 판단한다"). 공격 중의 입력은 보관하지 않는다(아래 "공격 중 행동 제한").
4. `weaponHolder.PrepareComboAttack(step)`으로 그 타의 판정 모양과 데미지를 `AttackTracker`에 넘긴 뒤(아래 3번), `playerBlendAnimator.PlayAttack(step)`을 호출한다.
5. `PlayerAnimator.PlayAttack(step)`은 `UpperAction` 레이어 Weight를 1로 올리고, 타에 맞는 Trigger(`Attack`, `Attack2`, `Attack3`)를 `NetworkAnimator.SetTrigger`로 보낸다.
6. 판정 추적은 `PlayerAnimator.OnStartAttackTracking` / `OnStopAttackTracking`(공격 클립의 애니메이션 이벤트)이 `AttackTracker.StartTracking` / `StopTracking`을 호출해서 시작하고 끝난다. 두 메서드는 서버에서만 동작한다. 피격, 사망, 무기 교체로 공격이 취소되면 종료 이벤트가 오지 않으므로 코드가 `StopTracking`을 직접 호출한다(아래 "피격 반응", "무기 장착과 교체").

## 3. 공격 궤적 검사

**설계:** `WeaponCollision`이 무기를 기준으로 이전 프레임 Pose와 현재 프레임 Pose를 샘플링하고, 그 사이를 Sweep Collision으로 검사한다. 하나의 공격에서 같은 대상을 중복 타격하지 않도록 공격별 피격 대상 집합을 관리한다. 무기별 충돌 형상과 크기 등은 무기 데이터 또는 무기별 설정으로 제공하는 방향으로 논의했다.

**현재 구현:**
1. `ClaudeScript.AttackTracker`(`Assets/Scripts/Player/Claude/AttackTracker.cs`, `MonoBehaviour`, Player의 GamePlay 오브젝트에 있음, 서버)가 담당한다. 리팩토링 2단계에서 무기에 있던 추적 코드를 Player 시스템으로 옮겼다(아래 "공격 판정 추적은 Player의 `AttackTracker`가 한다").
2. **판정 모양:** 공격 직전 `PlayerWeaponHolder.Prepare…`가 공격 항목의 부위(`AttackPart`)에 맞는 `AttackTrackPoint`를 골라 `AttackTracker.SetAttack(shape, damage, knockbackSpeed, weaponId, slot, staggerPower)`로 넘긴다. 무기로 치는 공격(`Weapon`)은 무기 Prefab 루트의 `AttackTrackPoint`, 몸으로 치는 공격은 부위 슬롯(`RWeaponSlot`, `LWeaponSlot`, `RFootSlot`, `LFootSlot`)의 `AttackTrackPoint`를 쓴다(아래 "판정 부위"). 추적 중에 `SetAttack`이 오면 진행 중인 추적을 먼저 끝낸다.
3. **`AttackTrackPoint`** (`AttackTrackPoint.cs`, 이전 `BodyAttackPoint`): 붙은 Transform 기준 로컬 좌표의 판정 점 `trackPoints`(첫 점 = 시작 `LocalBase`, 마지막 점 = 끝 `LocalTip`), 두께 `depth`(월드 값), 판정 기준점 `center`(로컬, 넉백 방향 계산용)를 가진다. 선택하면 Gizmo(하늘색)로 보인다.
4. `StartTracking`에서 판정 모양이 없거나 점이 없으면 경고(`[AttackTracker] No attack shape is set. Tracking is skipped.`)를 남기고 추적하지 않는다. 있으면 맞은 대상 목록을 비우고 첫 Pose를 만든 뒤 추적을 시작한다.
5. **판정 점 보간 (2026-12-24):** `SetAttack`에서 판정 점 사이를 간격 `depth` 이하로 채운 점 목록을 만들어 둔다(판정 모양 기준 좌표, 공격마다 한 번). 각 점의 이동선은 위아래로 `depth/2`씩 덮으므로, 간격이 `depth` 이하면 점 사이에 틈이 없다. 작은 부위(손 등)가 점 사이로 빠지지 않게 하려는 것이다. 배트(길이 0.8, 두께 0.15)는 점 3개 → 7개, 맨손(길이 0.1, 두께 0.1)은 그대로 2개이다. `AttackTrackPoint`의 값은 바꾸지 않는다.
6. 추적 중 `LateUpdate`에서 보간된 판정 점을 월드 좌표로 바꿔 현재 `AttackPose`(`Center`, `Rotation`, `TrackPoints`, `TrackCount`, `Depth`)를 만들고, 이전 Pose와 함께 `AttackSweepData`(`PreviousPose`, `CurrentPose`, `LocalBase`, `LocalTip`, `Depth`)를 만든다. 두 Pose의 점은 개수와 순서가 같다. `UpperBodyFacingCorrector`(`[DefaultExecutionOrder(-100)]`)보다 늦게 돌아, 보정된 자세로 판정한다. 판정 시작 시각(`AttackTimer`)은 부위 선택에 쓰지 않게 되어 지웠다(사용자 결정, 2026-12-24).
7. **막는 오브젝트 찾기:** 판정 점마다 이전 위치 → 현재 위치로 반지름 `depth/2` 구를 밀어(`Physics.SphereCast`) 막는 레이어(`blockLayerMask`, Player Prefab 값 `Wall`)의 Collider를 찾는다. 시작부터 겹친 Collider는 SphereCast가 찾지 못하므로 먼저 겹침 검사(`OverlapSphereNonAlloc`)를 한다(t = 0). Trigger는 무시한다. 판정 점들 중 가장 작은 t가 막힘 시점(tb)이다.
8. **Player 접촉 모으기:** `DetectSystem`의 피격 대상 목록(`HurtTargets`)에 있는 대상마다 `TryGetContact(sweepData, out contact)`로 **판정만** 질의한다(데미지 없음). 대상은 궤적을 따라 가장 먼저 닿은 부위와 그 t를 돌려준다(아래 5번). 자기 자신(`Awake`에서 `GetComponentInParent<IHurtTarget>()`로 찾은 Player)과 이번 공격에서 이미 맞은 대상은 질의하지 않는다.
9. **적용:** 막힘 시점보다 먼저 닿은 접촉(t < tb, 같으면 막힘이 먼저)만 t 순서로(같으면 더 깊이 들어간 순서로) `ApplyHit(contact, damageTax)`를 호출하고, 맞은 대상 목록(`hitTargets`)에 넣는다. 한 공격에서 같은 대상은 한 번만 맞는다. 첫 접촉 프레임에 부위를 놓쳐도 다음 프레임에 다시 판정된다. 목록은 `StartTracking`과 `StopTracking`에서 비운다. 적용은 대상 목록 순회가 끝난 뒤에 한다.
10. **막혔을 때 (B안, 사용자 결정):** 막은 Collider(또는 부모)에 `IDamageable`이 있으면 `ApplyHit(damageTax, 닿은 위치)`로 데미지를 주고, `StopTracking`으로 **이번 공격의 판정을 끝낸다.** 벽 뒤의 상대는 맞지 않는다. 로그 `[AttackTracker] Blocked by <이름>. Attack tracking ends.`를 남긴다.
11. `drawDebug`를 켜면 Scene 뷰에 판정 점의 이동선(빨강, 2초)과 막힌 지점(노랑)을 그린다(에디터).

## 4. 충돌 대상 탐색

**설계:** `ColliderDetectorSystem`이 무기 충돌 검사 결과를 바탕으로 피격 후보를 찾고, 대상 Player에 피격 처리를 요청한다.

**현재 구현:** 대상을 두 갈래로 찾는다(피격 판정 재설계, 2026-12-24, 사용자 결정 A안).

| 대상 | 판정 영역 | 찾는 방법 |
|---|---|---|
| Player | 애니메이션으로 움직이는 부위 영역(가상 캡슐). Collider와 다르다 | `DetectSystem`의 피격 대상 목록(Player만) |
| 막는 오브젝트 (벽, 부서지는 것, 안 부서지는 것) | 움직이지 않으니 Collider가 곧 판정 영역 | 등록 없이 `AttackTracker`가 물리 질의로 직접 찾는다 (위 3번의 7) |

1. `ClaudeScript.DetectSystem`(`Assets/Scripts/GameSystem/Claude/DetectSystem.cs`, 이전 `ColliderDetectorTest`)이 Player 목록을 맡는다. Scene 싱글톤이며 `Awake`에서 `Instance`로 등록된다(두 번째 인스턴스는 컴포넌트를 지운다). SampleScene과 ProtoField에 하나씩 있다(GUID 유지로 Scene 배치 그대로).
2. **피격 대상(`IHurtTarget`) 목록만 가진다.** `Player`가 서버에서 `OnNetworkSpawn`에 `RegisterHurtTarget`으로 등록하고 `OnNetworkDespawn`에 `UnregisterHurtTarget`으로 해제한다(이전 `RegisterDamageable`/`UnregisterDamageable`, 목록 `DamageableTargets` → `HurtTargets`). 씬에 인스턴스가 없으면 경고를 남기고 등록하지 않는다.
3. **막는 오브젝트는 등록하지 않는다.** 벽처럼 부서지지 않는 오브젝트까지 상위 시스템이 감시하지 않게 하려는 것이다(사용자 의견). `Wall` 레이어에 Collider만 있으면 막는다. 부서지는 오브젝트는 같은 오브젝트나 부모에 `IDamageable`을 둔다. 막힘은 **레이어**로, 데미지는 **인터페이스 유무**로 정한다(Flag 없음).

   | 닿은 것 | 레이어 | `IDamageable` | 결과 |
   |---|---|---|---|
   | 벽 | `Wall` | 없음 | 막힘 |
   | 부서지는 오브젝트 | `Wall` | 있음 | 데미지 + 막힘 |

4. 막는 레이어에 `Ground`는 넣지 않는다. 누운 상대를 내려칠 때 무기가 바닥에 먼저 닿으면 막혀서 맞지 않기 때문이다(사용자 승인). **Player의 Capsule은 `Wall` 레이어에 두지 않는다.** 두면 Player Capsule이 무기를 막아, 아래 5번의 문제가 다시 생긴다.
5. Player 후보를 Root Collider 물리 질의로 찾지 않는 이유: Root Collider는 몸 충돌용이라, 부위가 Collider 밖으로 나오면(부위 추가, 무기별 클립, 눕는 자세 등) 궤적이 부위를 지나가도 후보에서 빠진다. 부위 판정 기준인 HurtBox를 직접 검사하면 이 문제가 없다. 막는 오브젝트는 애니메이션이 없어 이 문제가 없다.
6. 쓰지 않던 물리 질의 코드(`AttackDectect`, `DetectTargets`, `CheckDouble`, `HitResult`)는 리팩토링 3단계에서 지웠다. 이전 이름 `ColliderDetector`는 `DetectSystem`으로 바꿨다(사용자 결정, 2026-12-24).

## 5. 피격 부위 판정

**설계:** 대상 Player는 `Hited()`로 피격 요청을 받고 `HurtBoxManager.Hited()`에 판정을 위임한다. `HurtBoxManager`는 부위별 가상 피격 영역(Sphere, 캐릭터 Bone을 따라감)을 기준으로 최종 피격 부위를 판정하고, 피격 부위와 Hit 정보를 반환한다. 맞은 부위가 여럿이면 먼저 맞은 부위를 고른다(처음 의도).

**현재 구현 (피격 판정 재설계, 2026-12-24):**
1. **판정과 적용을 나눈다.** `AttackData.cs`(`Assets/Scripts/Player/Claude/`)에 `IHurtTarget`(목록에 등록되는 Player가 구현: `TryGetContact` 판정만, `ApplyHit` 적용)과 `IDamageable`(부서지는 오브젝트가 구현: `ApplyHit(damageTax, hitPoint)`), 판정 결과 `HurtContact`(`HurtBox`, `T`, `Closeness`, `SourcePosition`)가 있다. 이전에는 `IDamageable.Hit` 하나가 판정과 피해 적용을 한 번에 했다. 막는 오브젝트와 무엇이 먼저인지 정하기 전에 데미지가 들어가면 안 되기 때문에 나눴다.
2. `Player.TryGetContact`는 먼저 **무적인지** 확인한다(피격 무적 `IsHitInvincible` 또는 시작 무적 `IsInvincible`, 2026-12-26). 무적이면 접촉 없음(false)이고, 공격이 통과한다(Tracker는 빗나간 것으로 처리). 아니면 `PlayerHurtBoxManager.TryGetContact`를 호출하고, 접촉에 넉백 기준점(`sweepData.CurrentPose.Center`)을 넣는다.
3. **부위 모양은 캡슐이다.** `PlayerHurtBox`는 본(`targetBone`) 기준 두 점(`localPointA`, `localPointB`)과 반지름(`radius`)으로 캡슐을 만든다. A와 B가 같으면 구이다. 이전 구 값은 `localOffset` → `localPointA`(`FormerlySerializedAs`)로 옮겼다. 부위는 15개이다(머리, 가슴, 아랫배, 좌우 위팔·아래팔·손·허벅지·정강이·발, 2026-12-24, 값과 정한 방법은 `Player.md`의 "부위별 HurtBox"). 선택하면 Gizmo(빨강)로 캡슐이 보인다.
4. **처음 닿은 지점 t:** `PlayerHurtBox.TryGetEntry`는 판정 점마다 이번 프레임 이동선(p0 → p1)이 캡슐 겉면에 **처음 들어가는 비율 t**(0~1)를 구한다.
   - 판정 두께(`depth/2`)를 캡슐 반지름에 더해, "점이 움직이는 선 vs 굵어진 캡슐" 문제로 바꾼다.
   - 캡슐을 원통 몸통과 양 끝 구로 나눠, 세 곳 중 가장 먼저 들어간 지점을 쓴다. 시작점이 이미 안에 있으면 t = 0이다.
   - 판정 점이 여럿이면 가장 작은 t가 그 부위의 t이다. 함께 `Closeness`(닿은 지점에서 캡슐 중심선까지 거리 ÷ 굵어진 반지름, 작을수록 깊다)를 돌려준다.
   - 맞는가 안 맞는가는 이전 식("이동 구간과 중심 사이 최단거리 < 판정 거리")과 같다. 바뀐 것은 부위를 고르는 기준뿐이다.
5. **부위 선택 (`PlayerHurtBoxManager.TryGetContact`):** 부위 목록(`pairHurtBoxPoint`, 15개) 중 **t가 가장 작은 부위**, 즉 궤적을 따라 가장 먼저 닿은 부위를 고른다. t가 같으면 `Closeness`가 작은(더 깊이 들어간) 부위이다. 이전에는 판정 시작 시각(`AttackTimer`)과 현재 시각의 차이로 고르려 했는데, 같은 호출 안에서는 모든 부위가 같은 값이라 실제로는 목록 순서(Head → Body → Leg)로 결정되었다.
6. **t를 비교할 수 있는 이유와 근사:** 모든 판정 점은 같은 한 프레임 동안 이전 위치에서 현재 위치로 움직인다. 그래서 t는 "몇 m 지점"이 아니라 "프레임 안의 몇 % 시점"이고, 끝 점(많이 움직임)과 손잡이 점(조금 움직임)을 같은 기준으로 비교할 수 있다. 한 프레임의 움직임을 직선·등속으로 보는 근사이다(아래 "임시 구현과 알려진 약점").
7. 부위 반지름(`radius`, 이전 오타 `raidus`)은 0.05(손) ~ 0.15(아랫배)이고, 부위 계수(`coefficient`)는 모두 1.0이다(`Player.md`).

## 6. 피해 처리

**설계(원문):** 반환된 피격 정보는 이후 데미지 처리 단계에서 사용한다. 실제 데미지 계산·적용은 당시 설계에서 확정하지 않았다.

**결정:** 데미지 적용은 현재 구현된 흐름이 맞다. 공격 받은 주체가 피해 처리를 하기 때문이다. 관련 정보는 `DamageTax`를 통해 전달할 예정이다.

**현재 구현:**
1. 선택된 부위의 `PlayerHurtBox.ApplyDamage(ISetStatsData, DamageTax)`가 호출된다.
2. `SetHealth(-(StandardDamage × coefficient))`로 HP를 감소시킨다.
3. `DamageTax`는 `StandardDamage`(데미지), `KnockbackSpeed`(넉백), `StaggerPower`(경직치, 2026-12-26), `Kind`(공격 종류), `TravelDirection`(투사체 방향), `Attacker`, `WeaponId`, `Slot`(타격 이펙트)을 가진다. 데미지는 그 공격 항목(`AttackEntry`)의 `damage`이며, 공격 직전 Holder가 `AttackTracker.SetAttack`(투척은 `SetPending`, 광선은 `StartBeam`)으로 넘긴다.
4. 피해를 적용한 뒤 `Player.ApplyHit`가 **경직 판정**(경직치 ≥ 저항치)을 하고 `Player.OnHitApplied`가 피격 반응을 시작한다. 경직이면 경직, 피격 무적, `Hit` Trigger와 공격 취소, 넉백이고, 아니면 넉백만이다. 이 공격으로 HP가 0이 되었으면 피격 반응 없이 사망 처리만 된다(아래 "피격 반응").
5. HP가 0이 되었을 때의 승패 판정은 `GameMatchRuler`가 서버에서 HP 변화를 구독해 처리한다(`GameMatchRuler.md`). 피해 처리 흐름 자체는 바뀌지 않았다. Ruler가 없는 SampleScene에서는 HP가 0이 되어도 승패 판정과 재시작이 없고, `PlayerActionGate`의 사망 중 행동 차단과 Animator의 사망 State만 적용된다. 그래서 SampleScene에서 죽은 Player는 다시 접속할 때까지 되살아나지 않는다(사용자 확인).

## 피격 반응 (경직, 무적, 넉백, 사망)

`PlayerBlendTree.md`의 "다른 작업에서의 요청 — 피격 반응과 사망"에서 Player 코드 쪽에 요청된 내용을 구현했다(2026-12-22). Animator 쪽(`Hit`, `IsDead`, `Hit`/`Death` State, 공격 취소 Transition)은 Animator 담당이 먼저 만들었다. **2026-12-26에 경직 규칙을 바꿨다**(무기 기획서 `WeaponDesign.md`의 "경직"). 이전에는 맞으면 항상 1초 경직(= 무적)이었다.

**흐름 (모두 서버):**

```text
AttackTracker → Player.TryGetContact(sweepData)   (판정만)
    |
    +-- 무적(IsHitInvincible 또는 IsInvincible)? → 접촉 없음 (공격이 통과, 피해·피격 반응 없음. 광선 포함)
    |
    +-- PlayerHurtBoxManager.TryGetContact 부위 판정 → 빗나감이면 접촉 없음
    |
AttackTracker → Player.ApplyHit(contact, damageTax)   (막힘보다 먼저 닿은 접촉만)
    |
    +-- 공격 흘리기(TryParry)면 여기서 끝
    +-- PlayerHurtBox.ApplyDamage → SetHealth(-damage)
    |       |
    |       +-- healthPoint.OnValueChanged → OnHealthChangedServer
    |               → PlayerAnimator.SetDead(HP <= 0)   (사망/재시작)
    |
    +-- 경직 판정: damageTax.StaggerPower ≥ 저항치(PlayerWeaponHolder.CurrentStaggerResistance)
    |
    +-- OnHitApplied(판정 기준점 = contact.SourcePosition, 넉백 세기, 경직 시간)
            |
            +-- HP 0이면 여기서 끝 (사망은 위에서 처리됨)
            +-- 경직이면 (경직 시간 > 0):
            |       +-- hitStunEndTime = 지금 + 경직 시간,  hitInvincibleEndTime = 지금 + 경직 시간 + 0.1초
            |       +-- 공격 흘리기 구간 닫기
            |       +-- PlayerAnimator.PlayHit(경직 시간)
            |               +-- HitSpeed = 0.9 ÷ (경직 시간 − 0.1)   (Hit Trigger보다 먼저)
            |               +-- AttackTracker.StopTracking() (공격 취소 시 종료 이벤트가 오지 않으므로)
            |               +-- 콤보 구간 닫기
            |               +-- 남은 공격 Trigger 지우기 (Attack, Attack2, Attack3, SpecialAttack, JumpAttack, JumpSpecial)
            |               +-- NetworkAnimator.SetTrigger(Hit) → Base Layer Hit, UpperAction 공격 취소
            +-- PlayerMovement.ApplyKnockback(판정 기준점에서 멀어지는 수평 방향 × 넉백 세기)   (경직이 아니어도)
```

**경직 판정 (2026-12-26):**
- **저항치와 경직치:** 무기 DataSet에 기본값(`staggerResistance`, `staggerPower`), 공격 칸(`AttackEntry`)마다 배율(`resistanceMultiplier`, `staggerMultiplier`, 기본 1)이 있다. 값은 `WeaponDesign.md`의 "경직" 표와 같다.
- **경직치:** 공격 쪽 Holder가 공격을 준비할 때 "무기 경직치 × 그 칸의 배율"을 계산해 근접(`AttackTracker.SetAttack`), 투사체(`PlayerProjectileLauncher.SetPending`, 던질 때 투사체에 저장), 광선(`PlayerBeamCaster.StartBeam`), 충격파(같은 공격의 값)에 넘기고, 각각 `DamageTax.StaggerPower`에 담는다. 던진 뒤 무기를 바꿔도 투사체는 던질 때의 값이다.
- **저항치:** 맞는 쪽 `PlayerWeaponHolder.CurrentStaggerResistance`. 공격 중이면(`IsAttacking` 또는 광선 중) 마지막으로 준비한 공격 칸의 배율을 곱하고, 아니면 무기 기본값이다. 흘리기·스텝은 배율이 1이라 기본값이다. DataSet이 없으면 0이다.
- **판정:** 경직치 ≥ 저항치이면 경직이다. 경직치는 쌓지 않는다(맞을 때마다 그 순간만 비교). `[Player] <id> stagger power <값> vs resistance <값>: stun / no stun` 로그를 남긴다.
- **경직이 아닐 때:** **데미지만** 들어간다. 넉백도 없다(2026-12-31 사용자 결정, `Player.OnHitApplied`가 경직 시간 0이면 넉백 전에 끝난다. 이전: 2026-12-26 "데미지와 넉백", 2026-12-28 버그 수정으로 실제 적용). 하던 공격과 판정은 그대로 이어지고, 무적이 없어 바로 다시 맞을 수 있다.
- 기본값이 모두 0인 무기(헤비배트, 사용 안 함)는 0 ≥ 0이라 이전처럼 항상 경직된다.

**경직과 무적 시간 (2026-12-26, 사용자 확정):**
- **경직 시간** = min(0.5초 + 0.1초 × (경직치 − 저항치), 1.5초). 차이 0이면 0.5초이고 끊김 없이 늘어난다.
- **피격 무적 시간** = 경직 시간 + 0.1초. 경직이 풀린 직후 바로 다시 경직되지 않게 하려는 것이다.
- 경직 중인지는 `Player.IsHitStunned`(`hitStunEndTime`), 피격 무적인지는 `Player.IsHitInvincible`(`hitInvincibleEndTime`)로 판단한다. 이전에는 하나(`IsHitStunned` = 무적)였다.
- 경직 중에는 `PlayerActionGate`가 이동, 회전, 점프, 공격, 상호작용을 모두 막는다(사용자 결정: 피격 중 이동 불가). 경직이 풀리면 몸이 카메라 방향으로 부드럽게 돌아간다(`ClientCamera.md`의 복귀 회전). 무적은 판정(`TryGetContact`, `TryGetAreaContact`)만 본다.
- 재시작(`ResetRuntimeData`)과 사망 시 경직과 무적을 해제한다.
- **피격 모션 길이:** `Hit` State 재생 속도가 Float 파라미터 `HitSpeed`에 연결되어 있다(Animator 담당, `claude/HitStunMotionRequest.md`). `PlayHit(경직 시간)`이 Trigger 직전에 `0.9 ÷ (max(경직 시간, 0.2) − 0.1)`을 넣어, Exit Time 0.9 + 전환 0.1초가 경직 시간에 끝나게 한다(0.5초 → 2.25배속, 1.5초 → 0.64배속). 망치 돌진의 벽 경직(`ApplyStun`)도 그 경직 시간으로 부른다.

**넉백:**
- 시작 속도 `knockbackSpeed` 4 m/s(`Player`, 공격 항목의 `knockbackSpeed`가 있으면 그 값), 감속 `knockbackDeceleration` 20 m/s²(`PlayerMovement`). 약 0.2초 동안 약 0.4m 밀린다(사용자 결정: 약간).
- 방향은 Player 위치에서 판정 기준점(`sweepData.CurrentPose.Center`, 판정 모양의 `center`를 월드 좌표로 바꾼 값)을 뺀 수평 방향이다. 배트는 무기 Prefab의 기준점 (0, -0.21, 0), 몸 부위는 슬롯 위치(기준점 (0, 0, 0))이다. 거의 같은 위치면 몸 뒤쪽으로 민다.
- 경직이 아니어도 넉백은 들어간다(2026-12-26). `PlayerMovement`가 넉백을 처리하는 방식(이동이 막혔을 때 수평 속도를 0으로 만든 뒤 넉백 속도를 적용)은 그대로이다.

**사망 (Animator `IsDead`):**
- 서버의 `Player`가 `healthPoint.OnValueChanged`를 구독해, HP가 바뀔 때 `PlayerAnimator.SetDead(HP <= 0)`를 호출한다. 값이 바뀔 때만 Animator에 적용한다.
- 죽는 순간 `AttackTracker.StopTracking()`을 호출하고 콤보 구간을 닫는다(공격 중 사망 시 종료 이벤트가 오지 않으므로).
- 되살아날 때(재시작으로 HP 복구) 남아 있을 수 있는 `Hit`, `Jump`, 공격 Trigger(`Attack`, `Attack2`, `Attack3`, `SpecialAttack`, `JumpAttack`, `JumpSpecial`)를 지운다(`PlayerBlendTree.md`의 "피격·사망 주의사항" 4번).
- 스폰 직후 HP가 0 → 최대값으로 초기화될 때는 사망이 아니었던 상태 그대로라 Animator에는 아무 일도 일어나지 않는다.

**테스트 키 (H, 테스트 전용):**
- `ClaudeScript.PlayerHitTest`(`Assets/Scripts/Player/Claude/PlayerHitTest.cs`, Player Root에 있음). Virtual Player 없이 혼자서 피격 반응을 확인하려고 만들었다(사용자 요청: 연속 공격에 의한 피격 처리도 확인).
- **남겨 둔다(사용자 결정, 리팩토링 3단계):** 무기 쪽 피격 수치를 시험하기 위해서이다.
- **에디터에서만 동작 (2026-12-29, 사용자 결정):** `PlayerHitTest.cs`의 입력 등록과 RPC 안의 처리를 `#if UNITY_EDITOR`로 감쌌다. 빌드에서는 H를 눌러도 아무 일도 없고, 빌드 서버(Host)는 에디터 Client가 보낸 요청도 무시한다. 컴포넌트와 `TestHitRpc`는 두 빌드의 RPC 목록이 같도록 그대로 남겼다.
- 오너가 `TestHit`(H)를 누르면 `TestHitRpc`로 서버가 `Player.TestHit(testDamage)`(기본 10)를 호출한다. 정면에서 맞은 것처럼 피해와 피격 반응이 적용되며(뒤로 밀림), 부위 판정과 경직 판정은 건너뛴다. **항상 1초 경직**이다(2026-12-26). 피격 무적 중에 누르면 `[HitTest] Ignored: invincible (hit stun)` 로그를 남기고 무시한다.
- 입력 에셋 `Assets/InputMap/Claude/PlayerInputAction.inputactions`의 `Player` 맵에 `TestHit`(Button, `<Keyboard>/h`) 액션이 있다.
- **지울 때:** Player Prefab Root의 `PlayerHitTest` 컴포넌트, `PlayerHitTest.cs`, 입력 에셋의 `TestHit` 액션과 바인딩을 함께 지운다. `Player.TestHit`은 이 컴포넌트만 호출하므로 함께 지워도 된다.

**Inspector 조정 값:**

| 위치 | 필드 | 기본값 | 내용 |
|---|---|---|---|
| `Player` (Root) | `baseStunTime` | 0.5 (초) | 차이 0일 때 경직 시간 |
| | `stunPerDiff` | 0.1 (초) | 차이 1당 늘어나는 경직 시간 |
| | `maxStunTime` | 1.5 (초) | 최대 경직 시간 |
| | `invincibleExtraTime` | 0.1 (초) | 피격 무적이 경직보다 긴 시간 |
| | `knockbackSpeed` | 4 (m/s) | 기본 넉백 시작 속도 |
| | `weaponHolder` | GamePlay의 `PlayerWeaponHolder` | 저항치를 읽는 곳 (비면 자식에서 찾는다) |
| 무기 DataSet | `staggerResistance`, `staggerPower` | 무기마다 (`WeaponDesign.md`) | 기본 저항치, 경직치 |
| 공격 칸 (`AttackEntry`) | `resistanceMultiplier`, `staggerMultiplier` | 1 | 그 공격 중 저항치 배율, 그 공격의 경직치 배율 |
| `PlayerMovement` (GamePlay) | `knockbackDeceleration` | 20 (m/s²) | 넉백 감속. 밀리는 거리 = 속도² ÷ (2 × 감속) |
| `PlayerHitTest` (Root, 테스트) | `testDamage` | 10 | H 테스트 피해량 |

**설계 결정:**
- **경직 판단은 코드의 시간 값으로 한다(Animator Tag `"Hit"`을 쓰지 않는다):** 처음 요청은 `IsAttacking`처럼 Tag `"Hit"`으로 판단하는 방식이었다. 결정 당시 `Hit` State는 클립이 비어 있어 Exit Time(0.9)으로 언제 나가는지 알 수 없었고, Animator가 판정 기준이 되면 클립 길이와 전환 타이밍에 따라 행동 제한이 바뀐다. 그래서 서버 코드가 경직 시간을 정하고, Animator는 `Hit`을 받아 모션만 재생한다. 경직 시간이 공격마다 달라진 뒤(2026-12-26)에는 코드가 `HitSpeed`로 모션 길이를 맞춘다. Tag `"Hit"`은 그대로 두며 코드에서 쓰지 않는다.
- **경직 시간과 무적 시간을 나눈다 (2026-12-26):** 무적이 경직보다 0.1초 길어야 해서(기획서) 두 시각을 따로 둔다. 행동 제한(`PlayerActionGate`)은 경직만, 판정은 무적만 본다.
- **저항치는 맞는 쪽의 지금 공격으로 정한다:** 맞는 쪽 Holder가 마지막으로 준비한 공격 칸을 기억하고, 공격 중일 때만 그 배율을 쓴다. 기획서의 "맞는 순간 하고 있는 기술의 저항치"를 따른다. 새 상태를 두지 않고 Holder가 이미 가진 "지금 공격" 정보를 썼다.
- **광선도 같은 규칙이다 (2026-12-26):** 이전의 예외(`AttackSweepData.IgnoreInvincible`, `DamageTax.NoReaction`)를 지웠다. 기획서 결정대로 규칙에 예외를 두지 않고 광선을 바꿨다. 광선 데미지 조정은 사용자가 한다.
- **무적 중에는 접촉이 없다:** 피격 무적 중이면 `TryGetContact`가 false를 반환해 공격이 통과한다. Tracker는 빗나간 것으로 처리해 맞은 대상 목록(`hitTargets`)에 넣지 않는다. 같은 공격의 추적이 무적보다 길게 이어지면 무적이 끝난 뒤 다시 맞을 수 있다. 경직이 아닌 피격은 대상 목록에 들어가므로 같은 공격에 다시 맞지 않는다.
- **넉백은 Movement가 처리한다:** 이동이 막히면 Movement가 매 프레임 수평 속도를 0으로 만들어, 밖에서 Rigidbody 속도를 넣으면 바로 지워진다. Rigidbody 속도를 다루는 곳을 Movement 한곳으로 유지하려고 `ApplyKnockback`을 Movement에 두었다. 넉백 위치는 `NetworkTransform`(서버 권한)으로 동기화된다.
- **사망은 HP 변화로 Animator에 알린다:** `Hit`에서 사망을 판정하지 않고 HP `OnValueChanged`에서 처리하므로, 무기 피해 외의 HP 변화(재시작으로 복구 등)에도 `IsDead`가 맞춰진다.

**Play 모드 확인(사용자):** SampleScene에서 H를 누르면 혼자서 피격 모션이 재생된다(리팩토링 전, 리팩토링 후 모두 확인). 계속 맞아 사망하면 SampleScene에는 Ruler가 없어 되살아나지 않는다. 재시작 시 되살아나는지는 실제 플레이 흐름(Title → ProtoField)에서 확인할 예정이다. **새 경직 규칙(2026-12-26)은 Play 모드에서 확인하지 않았다**(아래 "미검증 항목").

## 무기 장착과 교체

**구조:** 무기는 하나의 Prefab이다. 무기 Prefab 루트에 모델(`MeshFilter`, `MeshRenderer`), `PlayerWeapon`(DataSet 연결), 무기로 치는 공격이 있으면 `AttackTrackPoint`(판정 점, 두께, 기준점)를 둔다. 공격 값(클립, 데미지, 부위, `canMove`)과 표시 데이터는 무기 DataSet(`WeaponDataSet`)에 있다(아래 "무기 DataSet").

- **`ClaudeScript.PlayerWeapon`** (`PlayerWeapon.cs`): `dataSet` 하나만 가지며 `DataSet`으로 읽게 한다. **DataSet은 반드시 넣는다.** 판정 코드는 없다(`AttackTracker`로 옮겼다). 이전 인터페이스 `IPlayerWeapon`(원본 `IDummyWeapon`)은 구현이 하나뿐이고 추적이 빠져 남는 역할이 없어 삭제했다.
- **`ClaudeScript.PlayerWeaponHolder`** (`PlayerWeaponHolder.cs`, `NetworkBehaviour`, GamePlay에 있음): 무기 Prefab 목록(`weaponPrefabs`)을 가지며, 목록의 index가 무기 ID이다. 장착 상태는 `equippedWeaponId`(`NetworkVariable<int>`, 초기값 -1 = 없음, 읽기 Everyone, 쓰기 Server)로 동기화한다. `EquippedWeaponId`, `WeaponCount`, `ComboCount`, `HasSpecialAttack`, `HasJumpAttack`, `HasJumpSpecialAttack`, `CurrentAttackCanMove`, `CurrentStaggerResistance`(2026-12-26)를 노출한다.
- Holder의 슬롯 참조: `weaponSlot`(`RWeaponSlot`, 무기 장착 위치이자 오른손 판정 기준), `leftWeaponSlot`(`LWeaponSlot`), `rightFootSlot`(`RFootSlot`), `leftFootSlot`(`LFootSlot`), `attackTracker`(GamePlay의 `AttackTracker`).

**Holder 메서드 (서버 전용):**

| 메서드 | 내용 |
|---|---|
| `Equip(int id)` | 범위 검사 후 `equippedWeaponId`를 바꾼다. 같은 ID는 무시한다. 장착 자체에는 공격 중 검사가 없다(재시작 초기화 같은 강제 변경이 항상 되어야 하므로) |
| `Equip(GameObject weaponPrefab)` | 목록에서 Prefab의 index를 찾아 `Equip(id)`를 호출한다. 목록에 없으면 경고를 남긴다. 무기 줍기가 사용한다 |
| `ResetToDefault()` | `Equip(defaultWeaponId)`. 맨손(ID 0)으로 되돌린다. 매치 재시작과 이후의 내구도 소진에 쓴다 |
| `HasWeapon(weaponPrefab)` | 목록에 이 Prefab이 있는지 |
| `IsEquipped(weaponPrefab)` | 지금 이 Prefab을 장착하고 있는지 |
| `PrepareComboAttack(step)`, `PrepareSpecialAttack()`, `PrepareJumpAttack()`, `PrepareJumpSpecialAttack()` | 공격 직전 그 공격 항목의 판정 모양(`AttackTrackPoint`)과 데미지·경직치를 `AttackTracker.SetAttack`으로 넘기고, `canMove`와 공격 칸(저항치용)을 기억한다. 판정 모양이 없으면 경고(`No AttackTrackPoint for ...`)를 남긴다 |

| ID | 이름 | Prefab 경로 | 모델 | DataSet | `AttackTrackPoint` |
|---|---|---|---|---|---|
| 0 | `UnarmedWeapon` (맨손) | `Assets/Prefabs/Claude/Weapon/UnarmedWeapon.prefab` | 없음 (Transform + `PlayerWeapon`만) | `UnarmedWeapon_Data` | 없음 (몸 부위로만 친다) |
| 1 | `BatWeapon` (Bat, 원본 `DummyDefaultWeapon`) | `Assets/Prefabs/Claude/Weapon/BatWeapon.prefab` | `baseball_bat_001` | `Bat_Data` | 점 (0, 0.8, 0), (0, 0.4, 0), (0, 0, 0), 두께 0.15, 기준점 (0, -0.21, 0) |
| 2 | `HeavyBatWeapon` | `Assets/Prefabs/Claude/Weapon/HeavyBatWeapon.prefab` | `baseball_bat_001` (scale 1.5) | `HeavyBat_Data` | 같은 점, 두께 0.22, 같은 기준점 (점은 scale 1.5를 따라 커진다) |
| 3 | `StoneWeapon` (돌멩이, 투척) | `Assets/Prefabs/Claude/Weapon/StoneWeapon.prefab` | 구(Sphere, scale 0.12, 임시) | `Stone_Data` | 없음 (투척 공격은 투사체가 판정한다) |
| 4 | `HammerWeapon` (양손 망치) | `Assets/Prefabs/Claude/Weapon/HammerWeapon.prefab` | 원기둥 손잡이 + 상자 머리 (임시) | `Hammer_Data` | 점 (0, -0.30, 0) → (0, 0.76, 0) → 머리 가로 (-0.14, 0.76, 0) ↔ (0.14, 0.76, 0) → (0, 0.76, 0) → (0, 0.95, 0), 두께 0.3, 기준점 (0, -0.21, 0) (2026-12-28 손잡이 끝·머리 폭 추가) |
| `LaserHelmet_Data` | `Throw Object`(임시), 10, 직선 투사체 `LaserBolt_Projectile`, 에너지 1% | 없음 | 없음 | 자리표시용 클립, 광선 `LaserBeam_Special`(1.5초), 이동 입력 없음 | 없음 | 자리표시용 클립, 광선 `LaserBeam_Jump`(0.4초 + 반동), 쿨타임 6초, 이동 입력 없음 | `LASER HELMET` | `RazerHelmet` | `LaserHelmetWeapon` |
| `Glove_Data` | `hp_straight_right_A2`(임시), 15, `RightHand`, 전진 | `hp_straight_A`(임시), 16, `LeftHand`, 전진 | `hp_straight_right_A2`(임시), 18, `RightHand`, 전진 | 자리표시용 클립, 판정 없음(`None`), 스텝 | 없음 | 없음 | `BOXING GLOVE` | `Glove` | `GloveWeapon` |
| 5 | `LaserHelmetWeapon` (레이저 헬멧, 머리에 착용) | `Assets/Prefabs/Claude/Weapon/LaserHelmetWeapon.prefab` | 구 + 빨간 바이저 (임시) | `LaserHelmet_Data` | 없음 (투사체와 광선이 판정한다) |
| 6 | `GloveWeapon` (권투 글러브, 양손) | `Assets/Prefabs/Claude/Weapon/GloveWeapon.prefab` | 양손에 빨간 구 (임시). 왼손 모델은 `PlayerWeapon.leftHandModel` | `Glove_Data` | 없음 (몸 부위 `RightHand`/`LeftHand` 슬롯의 판정 모양) |

- 공격 클립, 데미지, 부위는 DataSet의 값이다(아래 "무기 DataSet"). 맨손은 콤보 2타와 점프 공격 2개, 두 배트는 콤보 1타이며, 지상 특수 공격이 있는 무기는 아직 없다.

- **공격 클립과 판정 이벤트 (2026-12-23):** Animator 담당의 요청(`claude/AnimationClipWeaponRequest.md`)으로 세 무기의 공격 클립을 새 클립으로 바꾸고, `OnStartAttackTracking`(판정 시작)과 `OnStopAttackTracking`(판정 끝)을 등록했다. 클립 선택은 Animator 담당 추천을 사용자가 승인했다. 메서드 이름이 그대로라 리팩토링 후에도 같은 이벤트로 `PlayerAnimator`가 받는다.

  | 무기 | 공격 클립 | 경로 | 길이 | 판정 시작 | 판정 끝 | `Attack` → `Empty` 전환 (90%) |
  |---|---|---|---|---|---|---|
  | 맨손 1타 | `hp_straight_right_A2` (오른손 스트레이트) | `Assets/Animation/FightingMotionsVolume1/FBX/nomove/` | 0.40초 | 0.02초 | 0.16초 | 약 0.36초 |
  | 맨손 2타 | `hp_straight_left_A.fbx` (클립 이름 `hp_straight_A`, 왼손 잽) | `Assets/Animation/FightingMotionsVolume1/FBX/` | 0.20초 | 0.01초 | 0.09초 | 약 0.18초 |
  | 배트 | `HumanM@Attack1H01_R` (오른손 한손 공격) | `Assets/Animation/Kevin Iglesias/Human Animations/Animations/Male/Combat/1H/` | 1.10초 | 0.18초 | 0.40초 | 약 0.99초 |
  | 헤비배트 | `HumanM@Attack2H01` (양손 공격) | `Assets/Animation/Kevin Iglesias/Human Animations/Animations/Male/Combat/2H/` | 1.60초 | 0.45초 | 0.70초 | 약 1.44초 |

  - **시점을 정한 방법:** Player Prefab의 Y Bot에 클립을 시간대별로 재생해, 오른손이 가장 빠르게 움직이는 구간(맨손 0.00~0.14초, 배트 0.20~0.35초, 헤비배트 0.45~0.65초)을 판정 구간으로 잡았다. 맨손 2타는 왼손이 빠르게 뻗는 구간(0.01~0.08초)에 맞췄다. 처음 값이며, 사용자가 플레이하며 조정한다(사용자 결정).
  - 판정 끝은 모두 `Attack` → `Empty` 전환보다 앞이라 종료 이벤트를 놓치지 않는다. 전환 뒤에 두면 종료 이벤트가 오지 않을 수 있다.
  - 판정 시간은 이전 클립(0.47초)보다 짧다(맨손 1타 0.14초, 2타 0.08초, 배트 0.22초, 헤비배트 0.25초).
  - **등록 위치:** 클립이 FBX 안에 있어 각 FBX의 Import 설정(Animation 탭 → 클립 → Events)에 저장했다. 조정할 때도 FBX를 선택하고 같은 곳에서 바꾼 뒤 Apply한다. Import 설정의 이벤트 시간은 클립 길이에 대한 비율로 저장된다.
  - **Avatar는 바꾸지 않았다.** 이벤트만 추가했다(`PlayerBlendTree.md`의 "클립과 Avatar"). `hp_straight_right_A2`, `hp_straight_left_A`는 Reimport 때 기존 Import 경고(Avatar 리그 설정 불일치)가 나오며, 이벤트 추가와는 관계없다.
  - 이전 클립: 맨손과 배트는 `Sword And Shield Attack`(0.61초 ~ 1.08초), 헤비배트는 이벤트가 없는 `Standing Melee Attack Downward`였다. 기준 클립 `Sword And Shield Attack`은 Animator `Attack` State와 Holder의 `baseAttackClip`에 그대로 있다(Override 슬롯 기준이라 바꾸지 않는다).
- 세 무기 Prefab 모두 루트의 위치와 회전이 (0, 0, 0)이다. 그래서 생성된 무기는 `RWeaponSlot`의 위치와 회전을 그대로 따라간다(아래 "무기 Prefab의 루트 회전은 0으로 둔다" 참고). `HeavyBatWeapon`은 배트의 복사본이며 scale만 1.5이다.
- 기본 무기 ID(`defaultWeaponId`)는 0(맨손)이다. 매치는 맨손으로 시작하고, 무기는 필드에서 줍는다(사용자 결정).
- Player Prefab의 `RWeaponSlot`에는 무기가 없고(오른손 판정용 `AttackTrackPoint`만 있다), 무기는 실행 중에 그 아래에 생성된다.

**초기화 흐름:** 서버와 모든 클라이언트에서 실행된다.

```text
Player.OnNetworkSpawn
    |
    v
InitializeComponents → PlayerCombat.Initialize
    |
    v
PlayerWeaponHolder.Initialize()
    |
    +-- Animator의 Controller를 런타임 AnimatorOverrideController로 감싼다
    +-- equippedWeaponId 변경 구독
    |
    +-- [Server] 장착 무기가 없으면 Equip(defaultWeaponId)
    +-- [Other]  현재 ID를 적용
```

**교체 흐름:**

```text
[Server] Equip(id)  (범위 검사, 같은 ID는 무시)
    |
    v
equippedWeaponId (NetworkVariable) 변경
    |
    v
[Server + 모든 Client] 각 인스턴스에서 ApplyWeapon
    |
    +-- AttackTracker.StopTracking() (진행 중인 판정은 이전 무기의 모양을 따라가므로)
    +-- 이전 무기 오브젝트 파괴
    +-- 새 무기 Prefab을 RWeaponSlot 하위에 생성
    +-- 무기의 PlayerWeapon.DataSet을 읽어 둔다 (없으면 경고)
    +-- Override 슬롯 6개를 모두 다시 쓴다 (ApplyAttackSlots)
    |       Attack(Sword And Shield Attack)          ← 1타 클립
    |       Attack2(AttackSlot_Combo2)               ← 2타 클립, 없으면 자리표시용 클립
    |       Attack3(AttackSlot_Combo3)               ← 3타 클립, 없으면 자리표시용 클립
    |       Special(AttackSlot_Special)              ← 지상 특수 클립, 없으면 자리표시용 클립
    |       JumpAttack(AttackSlot_JumpAttack)        ← 점프 일반 클립, 없으면 자리표시용 클립
    |       JumpSpecial(AttackSlot_JumpSpecial)      ← 점프 특수 클립, 없으면 자리표시용 클립
    +-- WeaponChanged 발행 (PlayerAnimator는 콤보 구간을 닫는다, UI는 표시 갱신)
```

- 타격 판정은 서버의 `AttackTracker`만 한다. 클라이언트의 무기 인스턴스는 보이기용이다.
- 공격 클립 교체는 모든 인스턴스에서 하므로, 상대 화면에서도 무기에 맞는 공격 모션이 보인다.
- **Play 모드 확인(사용자):** 무기를 교체하면 공격 모션이 바뀌고, 무기가 이전과 같은 방향으로 손에 든다. Client에서 무기를 바꾸면 Host 화면에서도 그 Client의 무기가 커진 것(`HeavyBatWeapon`)이 보인다. 무기 ID 동기화가 다른 머신에도 적용되는 것이 확인되었다. (당시에는 테스트 교체 키 Q로 확인했다.)

**교체 경로:** 무기는 줍기(`Equip(weaponPrefab)`), 버리기(`Holder.Discard()`, 다 쓴 투척 무기), 매치 재시작(`Holder.ResetToDefault()`)으로 바뀐다. Ruler가 없는 SampleScene에서는 재시작이 없으므로 줍기로만 바뀐다. 테스트 교체 키(Q, `WeaponSwapTest`)는 무기 줍기를 확인한 뒤 삭제했다(아래 "테스트 키는 별도 컴포넌트로 둔다"). 지금 입력 에셋(`Assets/InputMap/Claude/PlayerInputAction.inputactions`)의 `Player` 맵 Action은 `Move`, `Attack`, `Jump`, `Look`, `Interact`, `TestHit`, `SpecialAttack`, `Reload`(R, 2026-12-25)이다.

## 무기 DataSet

무기의 공격 값과 표시 데이터는 ScriptableObject DataSet으로 초기화한다. 처음에는 Damage와 AnimationClip만 두었고(사용자 결정), 콤보와 특수 공격을 넣으면서 공격 목록으로 바꿨다(2026-12-23).

- **클래스:** `ClaudeScript.WeaponDataSet`(`Assets/Scripts/Player/Claude/WeaponDataSet.cs`). CreateAssetMenu는 `ClaudeScript/Weapon DataSet`이다(원본 `ClaudeTest/Weapon DataSet`과 겹치지 않게 바꿨다).
- **필드:**
  - `comboAttacks`(`AttackEntry` 목록): 지상 좌클릭 콤보의 1타, 2타, 3타. 앞에서부터 클립이 있는 항목까지가 콤보 수이고, 최대 3개(`MaxComboCount`)이다. 4번째부터는 쓰지 않는다.
  - `specialAttack`(`AttackEntry`): 지상 우클릭 특수 공격. 클립이 비어 있으면 특수 공격이 없는 무기이다(우클릭 무시).
  - `jumpAttack`, `jumpSpecialAttack`(`AttackEntry`): 공중 좌클릭 / 우클릭(아래 "점프 공격과 전신 지상 특수"). 클립이 비어 있으면 그 입력을 무시한다.
  - `staggerResistance`, `staggerPower`: 기본 저항치, 경직치(2026-12-26, 위 "피격 반응").
  - `displayName`(표시 이름, 영어), `icon`(아이콘, Sprite): UI 요청으로 추가했다.
- **`AttackEntry`:** `clip`(공격 클립, 비어 있으면 그 공격은 없다), `damage`(데미지, 기본 10), `part`(판정 부위 `AttackPart`, 이전 `hand`, `FormerlySerializedAs`), `canMove`(그 공격 중 이동 가능 여부, 기본 켬), `projectile`(투척 DataSet `ProjectileData`, 비어 있으면 근접 공격, 2026-12-25, 아래 "투척 무기"). 효과 칸(2026-12-25, 아래 "양손 망치"): `moveSpeedMultiplier`(공격 중 이동 속도 배율, 기본 1), `knockbackSpeed`(맞은 상대의 넉백 시작 속도, 0 = 기본 4 m/s), `dashSpeed`·`dashDuration`(돌진, 0 = 없음), `dashWallStunTime`(돌진이 벽에 닿았을 때 경직, 기본 1초), `shockwave`(충격파 DataSet `ShockwaveData`, 비어 있으면 없음). 경직 칸(2026-12-26): `resistanceMultiplier`, `staggerMultiplier`(기본 1).
- **없앤 필드:** 처음의 `damage`, `attackClip` 필드는 공격 목록으로 바꿀 때 없앴다. 그 뒤 남아 있던 `Damage`, `AttackClip` 속성(1타 값)은 리팩토링 3단계에서 읽는 곳이 없어 지웠다.
- **에셋:** `Assets/GameData/Claude/Weapon/`에 있다. 세 무기 모두 에셋이 있고 Prefab에 연결되어 있다. 값은 사용자가 이 에셋에서 직접 입력한다(사용자 결정).

| 에셋 | 1타 | 2타 | 3타 | 지상 특수 | 점프 일반 | 점프 특수 | `displayName` | `icon` | 연결된 무기 Prefab |
|---|---|---|---|---|---|---|---|---|---|
| `UnarmedWeapon_Data` | `hp_straight_right_A2`, 10, `RightHand` | `hp_straight_A`, 10, `LeftHand` | 없음 | 없음 | `JumpKick`, 10, `RightFoot` | `Flying Kick`, 10, `BothFeet` (2026-12-28, 이전 `LeftFoot`) | `UNARMED` | `UnArmed` | `UnarmedWeapon` |
| `Bat_Data` | `BatSwing1` (2026-12-30, 이전 `Melee Combo V2 Hit1`, `HumanM@Attack1H01_R`), 14, `Weapon`, 내구도 5 | `BatSwing2` (2026-12-30, 이전 `Melee Combo V2 Hit2`), 16, `Weapon` | 없음 | `Baseball Hit`, 20, `Weapon` + 치는 공 `Baseball_Projectile`(15, 경직치 5), 이동 가능(판정 구간만 정지), 넉백 20 m/s (2026-12-30), 내구도 15, 이펙트 차지 `FX_Charge_Mix`·베기 `FX_Slash_B_Bat`·타격 `FX_Hit_Heavy` (2026-12-26) | `Melee Combo V2 Hit3` (2026-12-30, 이전 `Standing Melee Attack Downward`), 12, `Weapon` | 없음 | `BAT` | `BaseBallBet` | `BatWeapon` |
| `HeavyBat_Data` | `HumanM@Attack2H01`, 50, `Weapon` | 없음 | 없음 | 없음 | 없음 | 없음 | `HEAVY BAT` | 없음 | `HeavyBatWeapon` |
| `Stone_Data` | `Throw Object`, 15, `Weapon` + 투사체 `Stone_Projectile` | 없음 | 없음 | 없음 | `Throw Object`, 15, `Weapon` + 투사체 | 없음 | `STONE` | `Stone` | `StoneWeapon` |
| `Hammer_Data` | `HumanM@Attack2H01`, 25, `Weapon`, 이동 속도 50%, 내구도 3 | 없음 | 없음 | `Mutant Run`, 15, `Body`, 돌진 30 m/s × 0.4초 (2026-12-30, 이전 8 m/s), 넉백 10.95 m/s (이전 10) | 없음 (2026-12-26 비움, 이전 `JumpKick` 임시) | `Standing Melee Run Jump Attack`, 20, `Weapon` + 충격파 `Hammer_Shockwave`, 이동 입력 없음 | `HAMMER` | `Hammer` | `HammerWeapon` |

- 배트·망치 내구도 총량(`durabilityCapacity`) 100 (2026-12-26). 망치 돌진 내구도 15, 내려찍기 20.
- 표의 값은 클립, 데미지, 부위 순이다. `canMove`는 콤보와 점프 칸이 켬, 지상 특수 칸이 끔이다(세 에셋 같음).
- **연결:** 각 무기 Prefab의 `PlayerWeapon.dataSet`에 해당 에셋을 넣는다.
- **읽는 시점:** Holder가 무기를 생성할 때(`ApplyWeapon`) 무기의 `PlayerWeapon.DataSet`을 읽어 둔다. 공격 클립 교체(Override 슬롯)와 표시 데이터는 이 값을 쓴다. 각 공격의 데미지, 부위, `canMove`는 공격 직전에 Holder의 `Prepare…`가 이 DataSet에서 읽어 `AttackTracker`에 넘긴다. **대체 경로는 없다.** DataSet이 비어 있으면 경고를 남기고 그 무기는 공격이 없는 것으로 처리된다.
- **트랙 포인트와 depth:** DataSet에 넣지 않고 무기 Prefab의 `AttackTrackPoint`에 둔다. 사용자가 무기마다 Gizmo를 보며 설정한다(사용자 결정).
- **Play 모드:** 맨손 데미지 10이 들어가는 것을 사용자가 확인했다(리팩토링 전). 리팩토링 후 맨손 2타, 배트, 점프 발차기가 원본과 같이 동작하는 것을 확인했다(아래 "확인된 사항").

## 콤보 공격과 특수 공격 (2026-12-23)

무기마다 좌클릭 콤보(최대 3타)와 우클릭 특수 공격을 둔다. 맨손은 오른손 잽 → 왼손 잽 콤보이다. 설계와 Animator 담당과의 조율은 `claude/WeaponAttackExtensionRequest.md`에 있다. Animator 쪽(`Attack2`, `Attack3`, `Special` State, 타마다 Trigger, 자리표시용 클립, Weight 복귀)은 Animator 담당이 적용했다(`PlayerBlendTree.md`).

**사용자와 정한 규칙:**

| 항목 | 결정 |
|---|---|
| 콤보 수 | 최대 3타. 무기마다 1~3개 |
| 콤보 입력 | 입력을 기억해 두지 않는다. 콤보 입력 구간에서 누른 좌클릭만 다음 타로 받고, 나머지는 버린다 |
| 특수 공격 | 콤보와 독립. 특수 공격 중 좌클릭은 버린다. 콤보 입력 구간의 우클릭은 마무리 특수로 받는다(아래 "연계 규칙") |
| 특수 공격이 없는 무기 | 우클릭을 무시한다 |
| 쿨타임, MP 소모 | 아직 없다 |
| 공격 중 다른 입력 | 지금처럼 버린다. 공격 중 점프 같은 입력 허용은 나중에 검토한다 |

**입력 규칙 (서버, 지상):**

| 지금 상태 | 좌클릭 | 우클릭 | 점프, 줍기 |
|---|---|---|---|
| 공격 안 함 | 1타 시작 | 특수 공격 (있으면) | 가능 |
| 콤보 중, 판정 중 | 버림 | 버림 | 버림 |
| 콤보 중, 콤보 입력 구간 | 다음 타가 있으면 다음 타, 없으면 버림 | 특수 공격 (있으면, 마무리) | 버림 |
| 특수 공격 중 | 버림 | 버림 | 버림 |
| 피격 경직, 사망 | 버림 | 버림 | 버림 |

- **콤보 입력 구간(`PlayerAnimator.IsInComboWindow`):** 현재 콤보 타의 `OnStopAttackTracking`이 온 순간부터 **`comboInputTime`초 동안**이다(모든 무기 공통 값, 처음 값 0.2초, 사용자 결정 2026-12-23). 클립 길이와 떼어 놓은 시간 값이라, 공격 모션이 끝나 `Empty`로 돌아간 뒤에도 남은 시간 안이면 다음 타가 나간다(Animator의 `Empty` → `Attack2`/`Attack3` 경로). 남은 공격 Trigger가 있으면 구간이 아니다. 새 애니메이션 이벤트는 쓰지 않는다.
- **조정 위치:** Player Prefab(`Assets/Prefabs/Claude/Player.prefab`)의 `Y Bot (1)` > `PlayerAnimator` > Combo > `comboInputTime`(초). 사용자가 플레이하며 조정한다.
- 처음 구현은 "종료 이벤트 ~ `Empty`로 빠지기 시작할 때(클립의 90%)"였다. 맨손은 약 0.2초뿐이고 클립마다 달라져, 사용자 요청으로 공통 시간 값으로 바꿨다.
- Combat은 콤보 입력 구간을 1타 시작보다 먼저 확인한다(구간이 `Empty` 뒤까지 이어질 수 있어서). 구간이 지나면 다음 좌클릭은 1타부터 시작한다. 마지막 타 뒤의 좌클릭도 1타부터이다(공격이 끝난 뒤).
- 피격, 사망, 무기 교체(`WeaponChanged`) 때 콤보 구간을 닫는다. 다음 공격은 1타부터이다.
- 판정 끝 이벤트가 없는 클립은 입력 구간이 생기지 않는다.

**서버 흐름 (좌클릭, 지상):**

```text
AttackRpc → PlayerCombat.AttackEvent
    |
    +-- 매치 상태 검사
    +-- (공중이면 점프 일반 공격으로. 아래 "점프 공격과 전신 지상 특수")
    +-- Gate.CanComboAttack && 현재 타 < 무기 콤보 수 → step = 현재 타 + 1
    |   Gate.CanAttack → step = 1
    |   그 외 → 버림
    |
    +-- Holder.PrepareComboAttack(step)   그 타의 판정 모양과 데미지를 AttackTracker에 넘긴다 (SetAttack)
    +-- PlayerAnimator.PlayAttack(step)   Weight 1 → Attack / Attack2 / Attack3 Trigger
```

**서버 흐름 (우클릭, 지상):**

```text
SpecialAttackRpc → PlayerCombat.SpecialAttackEvent
    |
    +-- 매치 상태 검사
    +-- (공중이면 점프 특수 공격으로)
    +-- Gate.CanAttack 또는 Gate.CanComboAttack (아니면 버림) → Holder.HasSpecialAttack (없으면 무시)
    +-- Holder.PrepareSpecialAttack()
    +-- PlayerAnimator.PlaySpecialAttack()  SpecialAttack Trigger (전신, Weight는 올리지 않는다)
```

**타마다 Trigger를 쓰는 이유:** 처음에는 Int `AttackStep`과 `Attack` Trigger를 함께 보내려 했다. `NetworkAnimator`는 Trigger를 호출 즉시 따로 보내고 Int는 다음 갱신 때 모아 보내므로, Client에 Trigger가 먼저 도착해 이전 값의 타가 재생될 수 있다(Animator 담당 제안). Trigger 하나에 몇 타째인지가 담기면 이 문제가 없다. 느린 Client가 이미 `Empty`에 있어도 `Empty` → `Attack2`/`Attack3` 경로로 맞는 타가 재생된다.

**남은 클립 방어:**
- **정책(실제 방어):** 서버는 무기의 콤보 수까지만 다음 타 Trigger를 보내고, 무기에 없는 공격(특수, 점프)의 Trigger는 보내지 않는다. 이전 무기 클립이 남은 슬롯에는 들어가지 않는다.
- **보조:** 장착할 때 Holder가 Override 슬롯 6개를 모두 다시 쓴다(위 "교체 흐름"). 무기에 없는 슬롯은 자리표시용 클립(판정 이벤트 없음)으로 되돌린다. 해제 단계가 없는 늦게 접속한 Client에서도 맞는 상태가 된다. 사용자가 생각한 Release(해제 시 되돌리기)와 같은 목적이며, 시점만 장착 때로 옮겼다.

**맨손 콤보의 판정 부위:**
- 1타(오른손 잽)는 `RightHand`: `RWeaponSlot`의 `AttackTrackPoint`(점 (0, 0.1, 0), (0, 0, 0), 두께 0.1)로 판정한다.
- 2타(왼손 잽)는 `LeftHand`: `LWeaponSlot`의 `AttackTrackPoint`(같은 점, 두께 0.1)로 판정한다. `LWeaponSlot`(`mixamorig:LeftHand/LWeaponSlot`)은 `RWeaponSlot`을 좌우 대칭으로 둔 것이다(위치 (0, 0.09, 0.04), 회전 `RWeaponSlot` (0, 0, 90), `LWeaponSlot` (0, 0, -90)).
- 무기 오브젝트는 오른손 슬롯에 있다. 몸 부위 판정은 슬롯의 모양을 쓰므로 무기와 관계없다(맨손은 모델이 없어 보이는 문제도 없다).

**Trigger 정리 (`PlayerAnimator`):**

| 위치 | 정리하는 Trigger |
|---|---|
| `IsAttacking`의 "남은 Trigger" 검사 | `Attack`, `Attack2`, `Attack3`, `SpecialAttack`, `JumpAttack`, `JumpSpecial` |
| 피격 (`PlayHit`) | 위 여섯 개 |
| 부활 (`SetDead(false)`) | `Hit`, `Jump`, 위 여섯 개 |
| 착지 (`SetGrounded(true)`) | `JumpAttack`, `JumpSpecial` |

- `JumpAttack`, `JumpSpecial`은 Controller에 없으면 보내지도 검사하지도 않는다(`Init`에서 한 번 확인).

**Weight:** 코드는 지상 콤보 Trigger를 보내기 직전에 `UpperAction` Weight를 1로 올린다(1타, 다음 타). 0으로 되돌리는 것은 Animator의 `LayerWeightOnExitBehaviour`이며, 다음 State가 Tag `"Attack"`이면 되돌리지 않는다(콤보 사이에는 유지, `Empty`로 갈 때 0). 전신 공격의 Weight는 아래 "점프 공격과 전신 지상 특수"를 참고한다.

**새 공격 클립 추가:** 콤보 3타와 특수·점프 공격 칸 안에서는 Animator 작업 없이 무기 DataSet에 클립을 넣고 판정 이벤트만 등록하면 된다. 조건은 Humanoid, 제자리이다. 콤보는 상체 동작이어야 한다. 절차는 `claude/WeaponAttackExtensionRequest.md`의 "새 공격 클립을 추가하는 방법"을 따른다.

**에디터에서 확인한 것:** 세 무기를 차례로 장착했을 때 Override 슬롯이 무기 값으로 바뀌고, 맨손에서 배트로 바꾸면 2타 슬롯이 자리표시용 클립으로 돌아온다. 맨손의 콤보 수는 2, 배트는 1이다. `LWeaponSlot`의 판정 점이 `RWeaponSlot`과 좌우 대칭 위치에 있다.

## 점프 공격과 전신 지상 특수 (2026-12-23)

조율은 `claude/FullBodyAttackRequest.md`, 연결 방법은 `claude/JumpAndSpecialAttackRequest.md`에 있다. Animator 쪽(지상 `Special`을 `Base Layer`로 옮김, `JumpAttack`/`JumpSpecial` State·Trigger, 자리표시용 클립, `LayerWeightFadeOnEnterBehaviour`)은 Animator 담당이 적용했다.

**공격 역할 (사용자 결정):** 공격 키는 일반(좌클릭)과 특수(우클릭) 두 개이다.

| 공격 | 키 | 상황 | Layer | Trigger | 이동 |
|---|---|---|---|---|---|
| 콤보 1~3타 | 좌클릭 | 지상 | `UpperAction`(상체) | `Attack`/`Attack2`/`Attack3` | 걷기 가능 |
| 지상 특수 | 우클릭 | 지상 | `Base Layer`(전신) | `SpecialAttack` | 불가(`canMove` 끔) |
| 점프 일반 | 좌클릭 | 공중 | `Base Layer`(전신) | `JumpAttack` | DataSet `canMove`(지금 켬) |
| 점프 특수 | 우클릭 | 공중 | `Base Layer`(전신) | `JumpSpecial` | DataSet `canMove`(지금 켬) |

- 공중 공격은 한 번만이고, 착지해도 끝까지 재생한다. 공중 콤보(체공 늘리기)는 나중으로 미뤘다.
- 지상 ↔ 공중은 연계하지 않는다. 특수는 마무리기이다(특수 → 일반 연계 없음, 무한 연계 방지).
- 발차기는 전신 역할(지상 특수, 점프 공격)에서만 나온다. 상체 Layer 역할(콤보)은 다리가 움직이지 않는다.

**연계 규칙 (서버):**

| 지금 공격 | 연계 구간 안 좌클릭 | 연계 구간 안 우클릭 |
|---|---|---|
| 없음 (지상) | 콤보 1타 | 지상 특수 |
| 없음 (공중) | 점프 일반 | 점프 특수 |
| 지상 콤보 N타 | 다음 타 | 지상 특수 (마무리) |
| 지상 특수, 점프 일반, 점프 특수 | 버림 | 버림 |

- 연계 구간은 콤보와 같다(판정 끝 이벤트 뒤 `comboInputTime`초). 특수·점프 공격 뒤에는 구간이 열리지 않는다(`CurrentComboStep`이 0).
- "공중"은 서버의 `IsGrounded` 값(`PlayerAnimator.IsAirborne`)으로 판단한다. 공중에서는 콤보 구간을 보지 않고, `CanAttack`일 때만 점프 공격을 한다.
- 이륙(`JumpStart`) 중에 받은 점프 공격 Trigger는 `JumpAir` 진입 때 발동한다. 그 전에 착지하면 `SetGrounded(true)`가 Trigger를 지운다(다음 점프에서 저절로 나가지 않게).
- 무기에 없는 공격(클립이 빈 칸)의 입력은 무시한다. 지금 맨손만 점프 일반·점프 특수 클립이 있고, 지상 특수 클립은 세 무기 모두 비어 있다(사용자가 고른다).

**맨손 점프 공격 클립:**

| 칸 | 클립 | 경로 | 길이 | 판정 시작 | 판정 끝 | 부위 |
|---|---|---|---|---|---|---|
| 점프 일반 | `JumpKick` (`Y Bot@JumpKick.fbx`) | `Assets/Animation/Test/DummyPlayer/` | 0.87초 | 0.35초 | 0.60초 | `RightFoot` |
| 점프 특수 | `Flying Kick` (`Y Bot@Flying Kick.fbx`) | `Assets/Animation/Test/DummyPlayer/` | 1.00초 | 0.25초 | 0.65초 | `LeftFoot` |

**Weight:** 지상 콤보만 `UpperAction` Weight를 1로 올린다. 전신 공격(지상 특수, 점프 공격)은 올리지 않는다. 콤보 중 특수로 넘어가면 `Special`의 Behaviour가 진입 전환 동안 상체 Weight를 0으로 줄인다.

**공격 중 판단:** `IsAttacking`이 `Base Layer`의 Tag `"Attack"` State도 본다(전신 공격 중 재공격·점프·회전·상호작용 차단). 남은 Trigger 검사와 피격·부활 정리에 `JumpAttack`, `JumpSpecial`을 더했다.

**이동 가능 여부:** 공격 항목마다 `canMove`를 둔다. `PlayerActionGate.CanMove`는 공격 중이면 Holder의 `CurrentAttackCanMove`(마지막으로 준비한 공격의 값)를 따른다. 지상 특수는 발이 미끄러져 보이지 않도록 끈다.

**판정 부위 (`AttackPart`):** 이전 `AttackHand`를 넓혔다. 기존 값(0~3)은 그대로이고 `RightHand = 4`를 끝에 추가해(리팩토링 2단계) 기존 에셋이 그대로 읽힌다.

| 값 | 판정 모양 (`AttackTrackPoint`) |
|---|---|
| `Weapon` = 0 (이전 `Right`) | 무기 Prefab 루트의 것(무기 scale 포함) |
| `LeftHand` = 1 (이전 `Left`) | `LWeaponSlot`의 것 |
| `RightFoot` = 2 / `LeftFoot` = 3 | `mixamorig:RightFoot/RFootSlot`, `mixamorig:LeftFoot/LFootSlot`의 것 |
| `RightHand` = 4 | `RWeaponSlot`의 것 |
| `None` = 5 / `Body` = 6 | 판정 없음 / `BodySlot`의 것 |
| `BothFeet` = 7 (2026-12-28) | `LFootSlot`과 `RFootSlot`의 것을 함께 (맨손 점프 특수) |

- **무기로 치기와 몸으로 치기를 나눈 이유:** 몸 부위가 무기의 판정 점을 쓰면, 배트를 든 채 발차기할 때 배트 길이(0.8m)가 발에 붙는다. 몸 부위는 슬롯이 가진 판정 점을 쓴다(사용자 결정).
- Holder는 슬롯 오브젝트 자신의 `AttackTrackPoint`만 읽는다(`GetComponent`). 그래서 `RWeaponSlot`의 오른손 판정 모양과, 그 아래에 생성된 무기 Prefab 루트의 무기 판정 모양이 겹치지 않는다.

| 슬롯 | 판정 점 | 두께 |
|---|---|---|
| `RWeaponSlot` / `LWeaponSlot` | (0, 0, 0) → 주먹 앞쪽 15 cm (R (0.149, -0.003, 0.013), L (-0.144, -0.035, 0.021), 2026-12-28. 이전 (0, 0.1, 0), (0, 0, 0)은 손 옆을 향했다) | 0.3 (이전 0.1) |
| `RFootSlot` / `LFootSlot` | 정강이 가운데 → 발목 → 발끝 3점 (정강이 쪽 0.21m, 발끝 쪽 0.25m) | 0.15 |

- 몸 부위 슬롯의 기준점(`center`)은 (0, 0, 0)이라, 넉백 방향은 슬롯 위치를 기준으로 계산된다.

**오른손 판정 위치 (사용자 결정: A안, 리팩토링 2단계):**
- 맨손을 판정 모양이 없는 무기로 바꾸면서, 오른손 판정을 `RWeaponSlot`의 `AttackTrackPoint`로 두었다. 이전 맨손 판정(맨손 무기가 `RWeaponSlot` 아래에서 같은 점을 씀)과 위치가 같다.
- `LWeaponSlot`이 이미 왼손 판정을 맡고 있어 좌우가 대칭이다. 이후 양손 무기가 추가될 때 두 손 슬롯을 같은 방식으로 쓸 수 있다(사용자 의견).
- `RWeaponSlot`은 무기 장착 위치이기도 하다. 무기 자신의 판정 모양은 무기 Prefab 루트에 있으므로 겹치지 않는다(위).

**Holder 슬롯 6개:** `Attack`(`Sword And Shield Attack`), `Attack2`(`AttackSlot_Combo2`), `Attack3`(`AttackSlot_Combo3`), `Special`(`AttackSlot_Special`), `JumpAttack`(`AttackSlot_JumpAttack`), `JumpSpecial`(`AttackSlot_JumpSpecial`). 장착할 때 모두 다시 쓴다. 새 공격 클립은 DataSet 칸에 넣고 판정 이벤트만 등록하면 된다(전신 역할의 클립은 제자리여야 한다).

**Play 모드:** 맨손 점프 발차기는 사용자가 확인했다(2026-12-24, 리팩토링 후 확인). 지상 특수는 클립이 없어 확인하지 않았다.

## 투척 무기 (2026-12-25)

무기 기획서의 돌멩이를 위해 만든 원거리(투척) 공격이다. 앞으로의 모든 투척물이 같은 규칙을 쓴다(사용자 결정).

**규칙 (사용자 결정):**

| 항목 | 결정 |
|---|---|
| 궤적 | 포물선. 조준점 방향으로 유효 거리(`effectiveRange`)만큼 앞의 점을 지나가도록 발사 각도를 계산한다(영점). 그보다 가까우면 조준점보다 위로, 멀면 아래로 지나간다. 조준 방식 (가)를 택했다(조준점이 가리키는 지점에 떨어지게 계산하는 (나)는 택하지 않음) |
| 발사 속도 | 고정(`speed`). 각도만 계산한다(낮은 궤적). 닿지 못하면 45° |
| 예상 궤적 선 | 없다 |
| 투사체 | 던질 때마다 새로 생성해서 날린다. 손에 든 모델은 그대로이다 |
| 던진 사람이 맞으면 | 이미 던진 투사체는 계속 날아간다 |
| 던진 사람이 죽으면 | 투사체가 사라진다. 매치 재시작 때도 사라진다 |
| 네트워크 (B 방식) | 판정은 서버가 하고, 각 화면이 같은 포물선을 직접 그린다. 투사체는 네트워크 오브젝트가 아니다. (a) 네트워크 오브젝트 방식은 네트워크 Prefab 등록과 Spawn 관리, 보간 지연 때문에 택하지 않았다 |
| 탄창 | 탄창당 투척 수(`magazineSize`)와 예비 수(`totalCount`, **탄창에 든 것 제외**). 탄창이 비고 예비가 있으면 자동 재장전, R은 덜 썼을 때 미리 채우기. 재장전 시간(`reloadTime`) |
| 공격 효과 (감속, 넉백 세기, 돌진, 충격파) | 공격 중 이동 속도, 맞은 상대 넉백, 공격 중 몸 이동과 벽 경직, 착지 범위 판정 | `AttackEntry`의 효과 칸, `ShockwaveData`, `PlayerMovement.StartAttackMove`, `Player.ApplyStun`, `PlayerWeaponHolder.OnAttackActiveStart`/`OnLanded`, `AttackResolver.ResolveArea` |
| 다 쓰면 | 탄창과 예비가 모두 0이면 자동으로 버려지고 맨손으로 돌아간다(`Holder.Discard()`, 모든 무기가 쓰는 공통 버리기) |
| 줍기 | 들던 무기를 버리고 새 무기를 장착한다. 같은 무기도 주울 수 있고, 남은 수가 처음 값으로 돌아간다(갱신 기능은 따로 없음) |
| 남은 수 표시 | UI 담당이 디자인 후 알려 준다. 무기 쪽은 남은 수를 동기화만 해 둔다 |

**구성:**
- **`ProjectileData`** (`Assets/Scripts/Player/Claude/ProjectileData.cs`, Create > `ClaudeScript/Projectile Data`, 에셋 `Assets/GameData/Claude/Projectile/`): `speed`, `gravity`, `effectiveRange`, `radius`(판정 반지름), `maxLifetime`, `visualPrefab`(화면용 모델, Collider 없음), `magazineSize`, `totalCount`, `reloadTime`. 무기 DataSet을 상속하지 않고 **공격 항목(`AttackEntry.projectile`)이 참조**한다. 투사체는 무기가 아니라 공격 하나의 성질이라, 한 무기 안에 근접과 투척이 섞여도 표현할 수 있고 Holder에 타입 분기가 생기지 않는다.
- **`PlayerProjectileLauncher`** (`Assets/Scripts/Player/Claude/PlayerProjectileLauncher.cs`, `NetworkBehaviour`, GamePlay): 발사, 서버 비행·판정, 화면 표시 RPC. 서버의 투사체는 GameObject가 아니라 데이터 목록이다(풀링 대상 없음). 화면 모델을 만들고 지우는 곳은 `SpawnVisual`/`DespawnVisual` 두 곳이라, 풀링이 필요해지면 여기만 바꾼다(사용자 질문에 대한 결정: 지금은 풀링 없음).
- **`AttackResolver`** (`Assets/Scripts/Player/Claude/AttackResolver.cs`, static): 궤적 하나의 판정(막는 오브젝트 찾기, Player 접촉 모으기, t 순서 적용, 막힘)을 근접(`AttackTracker`)과 투사체가 같이 쓴다. `AttackTracker` 안에 있던 처리를 옮긴 것이며 근접 판정의 동작은 같다. 투사체는 한 대상만 맞힌다(`maxHits` 1).
- **조준 방향:** 서버가 카메라 위아래 각도를 알도록 `PlayerMovementNetworkBridge.lookPitch`(NetworkVariable, 오너 쓰기, yaw와 같은 방식)를 더했다. `PlayerCameraController`가 매 프레임 보낸다. 조준점 = 궤도 중심(`CameraTarget`) + (yaw, pitch) 회전 × 카메라 기본 오프셋(`CameraPivot` (0.5, 0.7, -2))에서 카메라 정면으로 유효 거리만큼 앞의 점. 조준점 UI(`CrosshairUI`)는 화면 정중앙 이미지라 이 방향과 같다.
- **Holder (탄창):** 남은 수 `magazineAmmo`, `reserveAmmo`(NetworkVariable, 서버 쓰기)를 가진다. 장착할 때 투척 DataSet 값으로 채운다. 한 무기 안의 투척 공격들은 탄창 하나를 같이 쓴다(칸 순서로 처음 찾은 투척 DataSet의 값). `CanUse(slot)`(재장전 중이 아니고 탄창이 남았는지), `TryConsumeAmmo()`(발사 순간), `StartReload()`(R), `Discard()`.
- **입력:** `Reload`(R, `<Keyboard>/r`). `PlayerCombat.OnReload` → `PlayerCombatNetworkBridge.RequestReload` → `ReloadRpc` → `PlayerCombat.ReloadEvent`(서버, `PlayerActionGate.CanAttack`일 때만) → `Holder.StartReload`.
- **Gate:** 재장전 중에는 공격(`CanAttack`, `CanComboAttack`)과 재장전이 막힌다. 이동, 점프, 회전, 상호작용은 된다.

**흐름 (서버):**

```text
좌클릭 → PlayerCombat.AttackEvent
    +-- 매치 상태, Gate.CanAttack, Holder.CanUse(칸) (탄창 0 또는 재장전 중이면 버림)
    +-- Holder.PrepareComboAttack(1) → 투척 공격이면 PlayerProjectileLauncher.SetPending(항목, 무기 ID, 칸, 경직치)
    +-- PlayerAnimator.PlayAttack(1)
    v
투척 클립의 애니메이션 이벤트 OnThrowProjectile (손을 떠나는 순간) → PlayerAnimator → Launcher.FirePending
    +-- Holder.TryConsumeAmmo (탄창 -1. 0이 되면 예비가 있으면 자동 재장전, 없으면 버리기 예약)
    +-- 발사 위치 = RWeaponSlot, 속도 = 조준점 유효 거리 지점을 지나는 포물선
    +-- 서버 목록에 추가 → LaunchRpc(모든 화면: 같은 포물선으로 모델을 움직임)
    v
Launcher.LateUpdate (서버, 투사체마다): 이전 위치 → 현재 위치 = 궤적 하나 (두께 = 반지름 × 2)
    +-- AttackResolver.Resolve (막는 레이어 = Wall + Ground, 최대 1명)
    +-- 부위에 닿음 → 데미지·피격 반응(넉백 기준 = 투사체 위치) → 끝
    +-- 벽·바닥에 닿음, 최대 비행 시간 → 끝
    +-- 끝 → EndRpc(모든 화면: 모델 삭제)
    v
Holder.Update: 재장전 시간이 지나면 예비에서 탄창을 채움. 버리기 예약이 있으면 던지는 모션이 끝난 뒤 Discard → 맨손
```

- 탄은 버튼을 누를 때가 아니라 손을 떠나는 순간 준다. 던지기 전에 맞아 취소되면 탄은 그대로이다.
- 투사체를 막는 레이어에는 `Ground`가 들어간다(근접은 `Wall`만. 누운 상대를 내려칠 때 바닥에 막히지 않게).
- 무기를 바꾸면 아직 던지지 않은 투척 공격은 나가지 않는다. 날아가는 투사체는 그대로이다.

**돌멩이 (`Stone_Data`, 처음 값, 사용자가 에셋에서 바꾼다):** 데미지 15, 속도 15 m/s, 유효 거리 15 m, 반지름 0.06 m, 최대 비행 5초, 탄창 1, 예비 **10**(총 11번, 2026-12-30 사용자 변경, 이전 예비 2), 재장전 0.5초. 지상 좌클릭(콤보 1타 칸)과 공중 좌클릭(점프 일반 칸)이 같은 탄을 쓴다. 특수·점프 특수는 없다(입력 무시).
- **투척 클립 (2026-12-25):** Animator 담당이 가공한 `Throw Object`(`Assets/Animation/Mixamo/Y Bot@Throw Object.fbx`, 1.30초, 90% 전환 약 1.17초)를 지상·공중 두 칸에 등록했다. 발사 이벤트 `OnThrowProjectile`은 FBX Import 설정의 클립 Events에 0.63초(손을 떠나는 순간, Animator 담당 측정값)로 넣었다. 지상 칸은 상체 재생이라 골반 데이터(`AttackPelvisYawData.asset`, -28.6° ~ 61.3°)를 구웠다. 공중 칸은 서서 던지는 클립이라 다리가 서 있는 자세이고, 클립이 체공(약 1초)보다 길어 대부분 착지한 뒤에 끝난다. 공중에서 어색하면 공중 전용 클립을 따로 찾는다. 처음에 쓰던 임시 클립 `Stone_Throw_Temp.anim`은 지웠다. 경위는 `claude/ThrowWeaponRequest.md`.
- **임시 에셋:** 모델은 구(무기 scale 0.12, Pickup 0.2, 날아가는 모델 `Assets/Prefabs/Claude/Projectile/StoneVisual.prefab`).
- **Pickup:** `Assets/Prefabs/Claude/Pickup/StonePickup.prefab`(`BatPickup` 복사, `DefaultNetworkPrefabs` 등록). SampleScene `FieldItemSpawner`에 `SpawnPoint_StonePickup`(4.5, 1, 2.7)으로 배치했다. ProtoField에는 넣지 않았다.
- **재장전 애니메이션:** 돌멩이는 탄창이 1이라 재장전 모션이 필요 없어 시간만 적용한다. 다음 투척 무기 때 Animator State의 속도 배율(Speed Multiplier) 파라미터로 클립을 재장전 시간에 맞춰 재생한다(`클립 길이 ÷ reloadTime`).

**로직 검수 (에디터, 2026-12-25):** 발사 각도 계산으로 쏜 포물선이 목표점을 지나는지(5가지 목표, 오차 0), 닿지 못하는 거리(40 m)에서 45°, 투사체는 바닥(`Ground`)에 막히고 근접 마스크(`Wall`)는 바닥에 막히지 않음, 근접 벽 막힘 t가 이전과 같음, 조준점 계산이 실제 카메라 정면 Ray와 일치(차이 0)를 확인했다. Play 모드 확인은 아래 "미검증 항목"이다.

## 양손 망치 (2026-12-25)

무기 기획서의 양손 망치이다. 새로 만든 기능(감속, 공격별 넉백, 돌진, 착지 충격파)은 공격 항목의 칸이라 다른 무기도 쓸 수 있다.

**결정 (사용자):**

| 항목 | 결정 |
|---|---|
| 감속 | 지상 일반 공격만, 이동 속도 50% |
| 돌진 (지상 특수) | 0.4초 동안 8 m/s(약 3 m). 방향은 시작할 때 몸 정면으로 고정 |
| 돌진이 벽에 닿으면 | 멈추고 **돌진한 쪽이 경직**(1초, `Hit` 모션). 피격 경직과 달리 **무적이 아니다**(상대가 벽에 부딪힌 망치를 칠 수 있게) |
| 날리기 | 돌진에 맞으면 수평으로 멀리 밀린다(넉백 10 m/s, 약 2.5 m). 일정이 남으면 띄우기로 바꾼다 |
| 충격파 (점프 특수) | 착지 순간 발밑 중심, 반경 3 m, 데미지 20(본타와 같음). 맞으면 중심 반대 방향으로 밀린다(8 m/s, 약 1.6 m). 반경은 사용자가 충격파 DataSet에서 조절한다 |
| 본타 + 충격파 | 한 번만. 내려찍기 본타에 맞은 상대는 충격파를 맞지 않는다 |
| 점프 공격 중 이동 | 지금 점프 공격과 같다(가능) |
| 데미지 | 일반 25 / 돌진 15 / 점프 일반 25 / 내려찍기 20 |
| 일반 공격 클립 | 헤비배트의 양손 공격 `HumanM@Attack2H01`을 쓴다(사용자 결정) |
| 양손 쥐기 | 이번에는 하지 않는다. 헤비배트처럼 오른손에 붙인다(왼손 IK는 시간이 남으면) |

**데이터 구조 (사용자 질문에 대한 결정):** 값이 여러 개 묶이고 일부 공격만 쓰는 효과는 별도 DataSet으로 두고 공격 항목이 참조한다(투척 DataSet `ProjectileData`, 충격파 DataSet `ShockwaveData`). 모든 공격에 있는 숫자 하나짜리 값(이동 속도 배율, 넉백 세기, 돌진 속도·시간·벽 경직)은 공격 항목에 바로 둔다.

**구성:**
- **감속:** `PlayerActionGate.MoveSpeedMultiplier`(공격 중이면 지금 공격의 `moveSpeedMultiplier`)를 `PlayerMovement.ApplyMovement`가 곱한다. `canMove`가 꺼진 공격은 원래대로 움직이지 않는다.
- **공격별 넉백:** `DamageTax.KnockbackSpeed`(0 = 기본값). `AttackTracker.SetAttack(shape, damage, knockbackSpeed)`와 투사체가 넘기고, `Player.OnHitApplied`가 쓴다.
- **돌진:** 판정 시작 이벤트(`OnStartAttackTracking`) 순간 `PlayerAnimator` → `PlayerWeaponHolder.OnAttackActiveStart` → `PlayerMovement.StartAttackMove(몸 정면 × dashSpeed, dashDuration, 벽에 닿으면 부를 함수)`. 이동이 막힌 공격(`canMove` 끔) 중에도 몸을 민다. 매 물리 프레임 몸 Collider로 한 걸음 앞을 검사(`Rigidbody.SweepTestAll`)해 `Wall` 레이어(`attackMoveBlockMask`)가 있으면 멈추고 `Player.ApplyStun(dashWallStunTime)`. 맞으면(넉백) 돌진이 끊긴다.
- **경직 (무적 없음):** `Player.IsStunned`(`stunEndTime`). `PlayerActionGate`가 피격 경직과 같이 모든 행동을 막는다. 피격 판정의 무적 검사(`IsHitInvincible`)에는 들어가지 않는다. 재시작과 사망 때 풀린다. `Hit` 모션은 이 경직 시간에 맞춰 재생된다(`HitSpeed`, 1초면 1.0).
- **충격파:** `ShockwaveData`(`Assets/Scripts/Player/Claude/ShockwaveData.cs`, Create > `ClaudeScript/Shockwave Data`, 에셋 `Assets/GameData/Claude/Shockwave/Hammer_Shockwave.asset`: `radius` 3, `damage` 20, `knockbackSpeed` 8). 충격파가 있는 공격을 준비하면 Holder가 기억하고, 착지 순간(`PlayerAnimator.SetGrounded(true)` → `PlayerWeaponHolder.OnLanded`) 아직 공격 중이면 `AttackResolver.ResolveArea`로 범위 판정을 한다. 피격·사망으로 공격이 취소됐으면 일어나지 않는다. 경직치는 그 공격(내려찍기)의 경직치이다(2026-12-26).
- **범위 판정:** `IHurtTarget.TryGetAreaContact`(Player) → `PlayerHurtBoxManager.TryGetAreaContact` → `PlayerHurtBox.TryGetAreaEntry`(중심에서 캡슐 겉면까지 거리). 반경 안의 부위 중 가장 가까운 부위를 고른다. 무적(피격 무적, 시작 무적)이면 맞지 않는다. 중심(0.5 m 위)에서 부위까지 사이가 `Wall`(`PlayerWeaponHolder.shockwaveBlockMask`)에 가리면 맞지 않는다.
- **본타 제외:** `AttackTracker.LastAttackHits`(이번 공격에서 맞은 대상, 판정이 끝난 뒤에도 다음 공격 준비 때까지 남긴다)를 충격파에서 뺀다.

**에셋 (임시 포함):**
- 무기 Prefab `HammerWeapon`(원기둥 손잡이 0.8 m + 상자 머리, 임시 모델), DataSet `Hammer_Data`, Pickup `Assets/Prefabs/Claude/Pickup/HammerPickup.prefab`(`HeavyBatPickup` 복사, `DefaultNetworkPrefabs` 등록), SampleScene `SpawnPoint_HammerPickup`(7.5, 1, 2.7). Holder 목록 ID 4.
- 클립: 일반은 확정(`HumanM@Attack2H01`). 돌진은 같은 클립(임시, 판정 0.45 ~ 0.70초라 0.45초에 돌진 시작), 점프 일반은 `JumpKick`(임시, 2026-12-26 기획에서 빠져 비움). 돌진 클립은 Animator 담당에게 요청했다(`claude/HammerWeaponRequest.md`).
- **내려찍기 클립 (2026-12-25):** Animator 담당이 가공한 `Standing Melee Run Jump Attack`(`Assets/Animation/Mixamo/Y Bot@Standing Melee Run Jump Attack.fbx`, 전신)을 점프 특수 칸에 등록했다(사용자 지정). 처음 0.967초 클립에 판정 0.70 ~ 0.87초로 넣었고, 사용자가 클립을 **1.500초**(착지 후 웅크림까지, 높이 기준 Feet, 90% 전환 1.35초)로 바꾼 뒤 **0.70 ~ 0.95초**로 다시 넣었다(사용자 결정). 오른손 속도를 재서, 내려오기 시작(0.70초)부터 바닥 근처(0.32m)에서 멈추는 순간(0.93 ~ 0.97초)까지이다. 누운 상대도 맞는다. 이벤트는 FBX Import 설정의 클립 Events에 넣었다(길이에 대한 비율로 저장되므로 **클립 길이를 바꾸면 다시 맞춘다**). 전신 칸이라 골반 데이터는 굽지 않는다.
- **점프 특수 중 입력 차단 (2026-12-25, 사용자 결정):** 모션이 끝날 때까지 입력을 받지 않는다. 공격·점프·회전·줍기는 원래 공격 중(`IsAttacking`, 1.35초 + 전환)에 막혀 있고, 이동은 `Hammer_Data` 점프 특수의 `canMove`를 꺼서 막았다. **`canMove`가 꺼진 공격 중 공중이면** `PlayerMovement`가 수평 속도를 건드리지 않아 점프 관성은 그대로이고(입력만 무시, `PlayerActionGate.IsAttackInputLocked`), 착지하면 멈춘다. 그래서 착지 후 웅크림 동안 미끄러지지 않는다. 지상에서 `canMove`가 꺼진 공격(지상 특수)은 이전과 같이 멈춘다.
- **충격파 시점 (2026-12-25, 사용자 결정):** 판정 끝 이벤트 전에 착지하면(늦게 누른 경우) 착지 순간이 아니라 **판정 끝 순간**(`OnStopAttackTracking` → `PlayerAnimator` → `PlayerWeaponHolder.OnAttackActiveEnd`)에 충격파가 일어난다. 망치가 내려오기 전에 터지지 않게 하려는 것이다. 공중에서 판정이 끝났으면 지금처럼 착지 순간이다. 어느 쪽이든 본타 판정이 끝난 뒤라 본타에 맞은 상대는 빠진다.
- 충격파 이펙트는 없다(판정만).

**로직 검수 (에디터, 2026-12-25):** 범위 판정이 반경 3 m 안의 가장 가까운 부위를 고르고(발 앞 2 m·3.1 m → 발, 옆 2.5 m → 손) 밖이면 빗나감(4 m, 머리 위 5 m), 돌진의 한 걸음 앞 검사가 벽 0.15 m 앞에서 `Wall`을 감지하고 바닥을 따라 움직일 때는 감지하지 않음을 확인했다.

## 레이저 헬멧 (2026-12-25)

무기 기획서의 레이저 헬멧이다. 머리에 쓰고, 에너지 하나로 세 공격을 모두 쓴다. 새로 만든 기능(직선 투사체, 광선, 에너지, 쿨타임, 머리 장착, 반동)은 모두 데이터 칸이라 다른 무기도 쓸 수 있다.

**결정 (사용자):**

| 항목 | 결정 |
|---|---|
| 일반 (지상 좌클릭) | 단발 레이저. **직선 투사체**(포물선이 아님). 돌멩이와 같은 발사기, 조준 방식, 판정. 공격 중 이동 가능 |
| 특수 (지상 우클릭) | 제자리에서 광선을 **1.5초** 쏜다. 사거리 30 m. 쏘는 동안 몸이 뒤로 조금씩 밀린다(1 m/s) |
| 점프 특수 (공중 우클릭) | 광선을 **0.4초** 쏘고, 그동안 조준 반대 방향(위아래 포함)으로 반동(8 m/s). 쿨타임 6초 |
| 점프 일반 | 없다(입력 무시) |
| 광선 피해 | 0.2초마다 5. **2026-12-26부터 다른 공격과 같은 경직·무적 규칙**(위 "피격 반응")이다. 이전(2026-12-25 A안)에는 경직·무적과 관계없이 들어가고 피격 반응이 없었다 |
| 광선 조준 | 쏘는 동안 카메라를 따라 움직인다. 쏘는 동안 카메라 회전 속도는 평소의 20%(DataSet에서 조절). 몸도 카메라를 따라 돈다 |
| 에너지 | 특수 30초 분량을 처음부터 갖는다. 광선은 쏘는 시간만큼(초당 약 3.3%, 특수 1회 5%, 점프 특수 1회 약 1.3%), 일반은 한 발에 1%. 다 쓰면 버려지고 맨손으로. 다시 차지 않는다 |
| 애니메이션 | 기능 먼저, 클립은 나중(사용자 결정). 사용자가 고른 광선 자세 클립은 1프레임이라, 광선 시간은 코드가 정하고 Animator가 자세를 유지한다(`claude/LaserHelmetRequest.md`) |

**구성:**
- **머리 장착:** 무기 DataSet의 `mount`(`RightHand`/`Head`). Holder가 장착할 때 `Head`면 `HeadSlot`(`mixamorig:Head` 아래, 얼굴 앞 눈높이. 머리 본 기준 (0, 0.10, 0.13)) 아래에 무기를 만든다. `Holder.CurrentMountSlot`이 투사체와 광선이 나가는 위치이다(돌멩이는 그대로 오른손).
- **직선 투사체:** 투척 DataSet의 `trajectory`(`Parabolic`/`Linear`). `Linear`면 중력 0이라 발사기가 조준점(유효 거리 앞)을 향해 곧게 쏜다. `LaserBolt_Projectile`: 속도 30 m/s, 유효 거리 30 m, 반지름 0.05 m, 최대 비행 1초.
- **광선:** 새 광선 DataSet `BeamData`(`Assets/Scripts/Player/Claude/BeamData.cs`, Create > `ClaudeScript/Beam Data`, 에셋 `Assets/GameData/Claude/Beam/`): `duration`, `range`, `thickness`, `tickInterval`, `tickDamage`, `pushSpeed`, `pushVertical`, `lookSpeedMultiplier`, `visualPrefab`. 공격 항목의 `beam`이 참조한다.
- **`PlayerBeamCaster`** (`Assets/Scripts/Player/Claude/PlayerBeamCaster.cs`, `NetworkBehaviour`, GamePlay): Holder가 공격을 준비할 때 `StartBeam(항목, 무기 ID, 칸, 경직치)`(서버). 시간은 클립이 아니라 `duration`이 정한다. 간격마다 머리 슬롯에서 조준점 방향으로 사거리만큼 선 하나를 `AttackResolver.Resolve`로 판정한다(가장 먼저 닿은 한 명, 막는 레이어 `Wall` + `Ground`). 쏘는 순간 첫 피해이다(특수 8번, 점프 특수 2번). 사망·경직·에너지 없음·무기 교체면 멈춘다. 화면 표시는 쏘는 중인 무기 ID와 칸을 NetworkVariable로 알리고, 각 화면이 선(`LaserBeamVisual`, LineRenderer)을 그린다.
- **경직·무적 (2026-12-26):** 광선의 예외(`AttackSweepData.IgnoreInvincible`, `DamageTax.NoReaction`)를 지웠다. 피해마다 경직치(무기 경직치 × 칸 배율, 지상 특수 18, 점프 특수 6)를 담아 다른 공격과 같이 경직 판정을 한다. 첫 피해에 경직되면 무적(최대 1.6초) 동안 다음 피해가 막힌다. 광선 데미지는 사용자가 다시 정한다(`WeaponDesign.md`의 "경직").
- **밀려남·반동:** 망치 돌진 기능(`PlayerMovement.StartAttackMove`)에 위아래 포함(`keepVertical`)과 실행 중 방향 바꾸기(`SetAttackMoveVelocity`)를 더했다. 광선이 쏘는 동안 조준 반대 방향으로 갱신한다. 벽에 닿으면 멈추기만 한다(경직 없음). 반동이 끝난 뒤 공중이면 남은 관성으로 떨어진다(이동 입력 차단 규칙, 망치 점프 특수와 같음).
- **공격 중 판정:** `PlayerActionGate`가 광선을 쏘는 동안도 공격 중으로 친다(클립 길이와 관계없음). 그동안 회전만 허용한다(`CanRotate`). 입력 이동은 `canMove` 끔으로 막는다.
- **카메라:** `PlayerCameraController`가 시점 감도에 `PlayerBeamCaster.LookSpeedMultiplier`를 곱한다(쏘는 동안만, 오너 화면).
- **에너지:** 무기 DataSet의 `energyCapacity`(초, 30). Holder가 남은 양 `energy`(NetworkVariable, 0~1, UI용)를 가진다. 일반은 발사 순간 `TryConsumeShot`이 공격 항목의 `energyCost`(0.3, 총량과 같은 단위. 2026-12-25 글러브 때 비율 0.01에서 실제 양으로 바꿈)만큼, 광선은 `DrainEnergy`로 시간만큼 쓴다. 0이 되면 공격·광선이 끝난 뒤 버린다(`Discard`). 에너지 무기는 탄창을 쓰지 않는다.
- **쿨타임:** 공격 항목의 `cooldown`(초). 공격을 시작할 때부터 센다(`cooldownStartsAtEnd`를 켠 칸은 모션이 끝난 순간부터, 2026-12-27). **2026-12-27부터 모든 화면에 동기화한다**(아래 "공격 쿨타임 동기화").

**에셋 (임시 포함):** 무기 Prefab `LaserHelmetWeapon`(구 + 빨간 바이저, 임시), DataSet `LaserHelmet_Data`, 투척 DataSet `LaserBolt_Projectile`, 광선 DataSet `LaserBeam_Special`·`LaserBeam_Jump`, 화면 모델 `Assets/Prefabs/Claude/Projectile/LaserBoltVisual.prefab`·`LaserBeamVisual.prefab`(머티리얼 `LaserRed.mat`), Pickup `Assets/Prefabs/Claude/Pickup/LaserHelmetPickup.prefab`(`HammerPickup` 복사, `DefaultNetworkPrefabs` 등록), SampleScene `SpawnPoint_LaserHelmetPickup`(10.5, 1, 2.7). Holder 목록 ID 5. 클립은 일반 `Throw Object`(임시, 발사 이벤트 0.63초), 특수·점프 특수는 자리표시용 클립이다.

**로직 검수 (에디터, 2026-12-25):** 직선 투사체가 세 방향의 조준점을 오차 0으로 지나감(돌멩이 포물선은 그대로), 머리에서 10 m 앞 상대를 겨눈 광선이 가슴·머리·정강이를 고르고 위·옆 1 m·사거리 밖은 빗나감, 에너지 계산(특수 1회 5% = 20번, 점프 특수 1.33%, 일반 1%, 특수 1회 피해 8번 × 5)을 확인했다. Play 모드 확인은 아래 "미검증 항목"이다.

## 권투 글러브 (2026-12-25)

무기 기획서의 권투 글러브이다. 새 기능(누르자마자 돌진, 카메라 방향 돌진, 콤보 취소, 시작 무적, 판정 없는 공격, 왼손 모델, 근접 내구도)은 모두 데이터 칸이다.

**결정 (사용자):**

| 항목 | 결정 |
|---|---|
| 콤보 | 스트레이트(오른손) 15 → 훅(왼손) 16 → 어퍼컷(오른손) 18. 콤보 중 이동 불가, 대신 한 타마다 앞으로 약 0.5 m 전진 |
| 스텝 (지상 우클릭) | 카메라 정면(수평)으로 12 m/s × 0.2초. 누르는 즉시 나간다. 판정 없음 |
| 콤보 탈출 | 지상 콤보 도중(판정 중 포함) 스텝을 누르면 바로 빠져나간다 |
| 시작 무적 | 0.05초. 모든 공격(광선 포함)이 통과한다 |
| 쿨타임 | 스텝 1.5초 |
| 공격 중 회전 | 콤보와 스텝 중에도 몸이 카메라 좌우 방향을 따라 돈다(2026-12-25). 스텝이 끝나면 이미 카메라 방향이라 부드러운 복귀 회전이 없다. 스텝 이동 방향은 누른 순간의 카메라 정면 그대로 |
| 내구도 | 100. 콤보 한 타 2, 스텝 10. 0이면 공격이 끝난 뒤 맨손으로. **투척은 탄창, 근접은 내구도**(사용자 결정) |

**구성:**
- **게이지 = 에너지 = 내구도:** 레이저의 에너지와 같은 기능이다(무기 DataSet `energyCapacity` = 총량, 공격 항목 `energyCost` = 한 번에 쓰는 실제 양, Holder `energy` NetworkVariable 0~1). 근접 공격은 휘두르는 순간(Holder `PrepareAttack`) 쓴다(맞든 빗나가든). 게이지 무기는 남은 양이 있어야 모든 공격을 쓸 수 있다(`CanUse`). 부동소수점 나머지(0.0001 이하)는 0으로 본다(0.02 × 50번 = 0).
- **콤보 전진:** 망치 돌진 기능을 판정 시작 순간 5 m/s × 0.1초로 쓴다. 벽 경직 0이면 벽에 닿아도 멈추기만 한다.
- **스텝:** 공격 항목의 `dashOnPress`(판정 이벤트를 기다리지 않고 공격 준비 순간 돌진), `dashDirection = CameraForward`(서버가 받은 카메라 yaw, `PlayerMovement.CameraForward`).
- **판정 없는 공격:** `AttackPart.None`. Holder가 판정 모양을 넘기지 않고, 진행 중인 판정(콤보 취소 시 이전 타)을 끝낸다.
- **콤보 탈출:** 공격 항목의 `cancelsCombo`(지상 특수 칸). `PlayerCombat.SpecialAttackEvent`가 `PlayerActionGate.CanCancelCombo`(지상 콤보 중, 사망·경직·재장전·광선 아님)이면 공격 중이어도 특수를 낸다. Animator는 콤보 1~3타 State가 `SpecialAttack` Trigger로 바로(Exit Time 없이) `Empty`로 나가고 `Base Layer`가 `Special`로 들어가는 기존 구조 그대로이다.
- **시작 무적:** 공격 항목의 `invincibleTime`. Holder가 공격 준비 순간 `Player.ApplyInvincible`. `Player.IsInvincible`이면 `TryGetContact`, `TryGetAreaContact`가 접촉 없음이다. 광선도 통과한다(2026-12-26부터는 피격 무적도 광선을 막는다).
- **공격 중 카메라 따라 회전:** 공격 항목의 `followCamera`. Holder가 공격 준비 때 기억하고(`CurrentAttackFollowsCamera`), `PlayerActionGate.CanRotate`가 공격 중에도 회전을 허용한다(광선 예외와 같은 자리). 끈 공격은 지금처럼 시작 방향 고정이다. 근접 판정은 손 궤적이라 몸을 따라 돈다.
- **양손 모델:** `PlayerWeapon.leftHandModel`(무기 Prefab의 자식). Holder가 장착할 때 왼손 슬롯(`LWeaponSlot`)으로 옮기고(로컬 위치·회전 그대로), 무기를 바꿀 때 지운다.

**에셋 (임시 포함):** 무기 Prefab `GloveWeapon`(양손에 빨간 구), DataSet `Glove_Data`, Pickup `Assets/Prefabs/Claude/Pickup/GlovePickup.prefab`(`HammerPickup` 복사, `DefaultNetworkPrefabs` 등록). SampleScene `FieldItemSpawner`에 `SpawnPoint_GlovePickup`(13.5, 1, 2.7, 레이저 헬멧 Pickup 오른쪽)으로 배치했다(사용자 지시 후). Holder 목록 ID 6. 클립은 맨손 잽을 임시로 쓴다(판정 이벤트가 이미 있다). 스텝은 자리표시용 클립이다.

**로직 검수 (에디터, 2026-12-25):** DataSet 값(콤보 3타, 점프 공격 없음, 스텝 칸), 기존 무기(돌멩이, 망치)는 새 칸의 기본값 그대로(게이지 없음, 몸 정면 돌진, 판정 이벤트 순간 돌진), 게이지 계산(글러브 50번 휘두르면 0, 스텝 10번, 레이저 일반 100발)과 AMMO 표시(98 → 96 …, 스텝 뒤 80, 남은 0.4%는 1)를 확인했다. Play 모드 확인은 아래 "미검증 항목"이다.

## 배트 야구공 치기와 망치·배트 내구도 (2026-12-26)

무기 기획서(`WeaponDesign.md`)의 배트 지상 특수 "야구공 치기"와, 배트·망치 내구도이다. 내구도와 "탄 + 내구도" 표시, "내구도 우선 버리기"는 글러브 때 만든 공통 기능이라 데이터만 넣었다.

**결정 (사용자):**

| 항목 | 결정 |
|---|---|
| 데미지 | 휘두르기 20, 야구공 **15** (기획서 10에서 2026-12-26 변경) |
| 경직치 | 휘두르기 12(무기 6 × 2), 야구공 **5 고정** |
| 탄 | 탄창 1, 예비 5(총 6발), 재장전 0초. **공이 생기는 순간(누른 순간)** 1발을 쓴다 |
| 궤적 | 포물선(투척물 공통 규칙), 25 m/s, 유효 거리 **20 m**(2026-12-30 사용자 변경. 2026-12-26에 20 m → 5 m였다). 방향은 누른 순간의 조준점으로 고정 |
| 판정 반지름 | **0.12 m** (2026-12-26 사용자 결정, 공 크기 2배와 함께. 처음 값 0.06 m) |
| 다 쓰면 | 배트는 유지(내구도 우선). 탄을 쓰는 지상 특수만 막힌다 |
| 치기 전에 취소되면 | 공은 사라지고 탄은 돌아오지 않는다 |
| 내구도 | 배트·망치 모두 최대 **100**(사용자 결정 2026-12-26). 배트 일반 5, 특수 15(2026-12-26 변경, 이전 25) / 망치 일반 3, 돌진 15, 내려찍기 20. 0이면 공격이 끝난 뒤 맨손으로 |

**구성:**
- **투척 DataSet의 발사 방식** `ProjectileData.launchStyle`: `Throw`(기본, 돌멩이·레이저 단발. 손을 떠나는 순간 생겨서 날아감) / `StrikeBall`(치는 공). 치는 공 전용 칸 `strikeBallOffset`(공이 떠 있는 자리, Player 루트 기준). 모든 투사체가 쓸 수 있는 칸 `damageOverride`, `staggerPowerOverride`(0 이상이면 공격 칸 값 대신 쓴다. 음수 = 쓰지 않음).
- **흐름 (서버):**
  1. 우클릭 → `PlayerWeaponHolder.PrepareAttack`: 치는 공이면 `Launcher.SetPending` 뒤 `Launcher.SpawnStrikeBall`(탄 1 사용, 그 순간 조준점 기억, 루트 기준 `strikeBallOffset` 자리에 공 → `HeldBallRpc`로 모든 화면에 떠 있는 공). 투척 공격과 달리 **휘두르기 판정(`AttackTracker.SetAttack`, 부위 `Weapon`)도 이어서 준비한다.**
  2. 휘두르기 판정 1.30 ~ 1.53초(`OnStartAttackTracking`/`OnStopAttackTracking`).
  3. 치는 순간 1.417초 `OnThrowProjectile` → `Launcher.FirePending`: 떠 있던 자리에서 기억한 조준점으로 포물선 발사(`LaunchRpc`, 같은 id라 화면의 떠 있던 공이 그대로 날아간다). 데미지·경직치는 투척 DataSet의 덮어쓰기 값(15, 5).
  4. 치기 전에 공격이 끝나면(피격, 사망, 무기 교체, 다른 공격 준비) `Launcher.Update`/`ClearPending`/`ClearAll`이 공을 지운다(`EndRpc`). 공격 중인지는 `PlayerWeaponHolder.IsAttackInProgress`(Animator 공격 State 또는 광선).
- **공 자리 정한 방법:** Player Prefab에 `Baseball Hit`을 1/30초마다 재생해 배트 끝(판정 점 (0, 0.8, 0))을 쟀다. 1.40 ~ 1.433초에 배트가 몸 오른쪽에서 앞(+Z)으로 휘둘러 나가 이 사이(1.417초)를 치는 순간으로 정했다. 배트 머리 쪽(0.7 지점) 위치 **(1.15, 0.67, 0.44)**(루트 기준, 몸 오른쪽 앞 무릎 높이)가 `strikeBallOffset`이다. 클립이 옆으로 선 타격 자세라 공이 몸 오른쪽 1 m쯤에 뜬다.

**에셋:** 투척 DataSet `Assets/GameData/Claude/Projectile/Baseball_Projectile.asset`, 화면 모델 **`Assets/Prefabs/Claude/Projectile/FX_Proj_Baseball.prefab`** (2026-12-27: `FX_Proj_Stone`을 복사해 돌 메시를 야구공 모델 `Assets/Model/Sport_Balls/Baseball.fbx`로 바꿈. 지름 0.15 m가 되게 크기 1.974, 꼬리 Trail·`TailDust`는 돌멩이와 같음.). 이전 임시 공 `BaseballVisual.prefab`(흰 구 지름 0.15 m, 머티리얼 `BaseballWhite.mat`, Collider 없음). `Bat_Data` 특수 칸에 `projectile` = `Baseball_Projectile`, 데미지 20, 내구도 소모 25(2026-12-26 15로 변경). `Baseball Hit` FBX 이벤트에 `OnThrowProjectile` 1.417초(비율 0.654)를 더했다.

**마무리에서 왼손으로 들기 (2026-12-26, 사용자 결정):** `Baseball Hit`은 휘두른 뒤 오른손을 놓고 왼손으로 배트를 든다(클립 측정: 1.40초까지 두 손 간격 0.2 m, 1.50초부터 벌어져 1.80초에 1 m). 그래서 그동안 배트를 왼손에 붙인다.
- **옮기기:** 클립 이벤트 `OnSwapWeaponToLeftHand` 1.50초(판정 끝 1.53초 직전) → `PlayerAnimator` → `PlayerWeaponHolder.SwapWeaponToLeftHand`. 지금 위치·방향을 그대로 둔 채 부모만 `LWeaponSlot`으로 바꾼다(`SetParent(..., true)`). 순간이동이 없고, 왼손 쥐는 각도 값을 따로 두지 않는다. 애니메이션 이벤트라 **모든 화면에서** 같은 순간에 일어난다(RPC 없음).
- **되돌리기:** 모든 인스턴스의 `Holder.Update`가 왼손에 든 상태에서 공격이 끝나면(`PlayerAnimator.IsAttacking` false) 장착 위치(`currentMountSlot`)에 장착할 때의 로컬 위치·회전·크기로 되돌린다. 끝까지 재생, 피격·사망으로 끊김 모두 같다. 무기를 바꾸면 모델을 새로 만들어 상태가 풀린다.
- 판정 점·이펙트는 무기 모델을 따라가므로 함께 옮겨진다(판정은 1.53초에 끝난다). 다른 무기도 클립에 같은 이벤트를 넣으면 쓸 수 있다.
- 에디터 확인: Player Prefab에 클립을 재생해 1.50초에 옮긴 뒤 2.16초까지 배트가 왼손을 따라 바닥 위(손잡이 높이 0.41 m 이상)에 있다. Play 모드 미확인.

**이펙트·크기·콤보 데미지 (2026-12-26, 사용자 결정):**
- `Bat_Data` 특수 칸: `chargeEffect` = `FX_Charge_Mix`(누른 순간 ~ 휘두르기 판정 시작 1.30초, 배트 끝점), `attackEffect` = `FX_Slash_B_Bat`(휘두르기 판정 동안), `hitEffect` = `FX_Hit_Heavy`. 타격 이펙트는 공격 칸 기준이라 **휘두르기와 야구공 모두** `FX_Hit_Heavy`이다. 차지 이펙트 Prefab은 무기 담당이 골랐다(망치 내려찍기 `FX_Charge_Mix_Strong`보다 한 단계 약한 것). 코드 변경 없음(차지 칸은 망치 때 만든 공통 기능).
- 야구공: `BaseballVisual` 크기 0.075 → 0.15, `Baseball_Projectile.radius` 0.06 → 0.12.
- `Bat_Data` 콤보 1타 데미지 50 → **14** (기획서 반영).
- Play 모드 미확인(이펙트 위치·크기, 공 크기).

## 글러브 이동 속도, 스텝 후 딜레이, 흘리기 구간, 구조물 착지 (2026-12-28)

사용자 요청, 설계안 승인 후 구현.

| 항목 | 내용 |
|---|---|
| 무기별 이동 속도 | 무기 DataSet `moveSpeedBonus`(m/s, 기본 0). `Player.SetAccelerator`가 상한을 `PlayerData.MaxSpeed`(5) + 장착 무기 보너스(`PlayerWeaponHolder.CurrentMoveSpeedBonus`)로 계산한다. 인터페이스는 만들지 않았다(Player가 이미 Holder를 참조). `Glove_Data` 2.5 → 최대 7.5. 같은 날 이동을 고정 속도로 바꿔(`Player.md`의 "고정 속도 이동") 누르는 순간 7.5이다(이전 가속 방식 `PLAYER_ACCEL_MOVE`에서는 0 → 7.5 약 3초). 다른 무기로 바꾸면 다음 물리 프레임에 5 |
| 스텝 후 딜레이 제거 (A안) | 원인: 스텝 이동 0.2초가 끝난 뒤 Animator `Special` → `Idle/Movement` 전환(0.1초) 동안 `PlayerAnimator.IsAttacking`이 true라 공격·이동·점프가 막혔다. `PlayerWeaponHolder.IsStepRecovering`(지금 공격이 스텝이고 스텝 이동이 끝남, 서버)이면 `PlayerActionGate`가 공격 중이 아닌 것으로 본다. 새 공격을 준비하면 풀린다. 스텝 중 입력은 기억하지 않는다(B안은 택하지 않음, 사용자 결정) |
| 흘리기 구간 | `Blocking` 클립 이벤트 `OnStartParry` 0.157초, `OnStopParry` 0.700초(FBX Import 설정, 비율 0.1308 / 0.5833). 이전 0.247 ~ 0.353초. **2026-12-29 `OnStopParry` 0.557초(비율 0.4642, 구간 0.4초)로 줄였다**(사용자 결정,). 코드 변경 없음. 영향은 `WeaponDesign.md` 맨손 "고유 효과" |
| 구조물 위 착지 | ProtoField의 상자·기둥·낮은 벽·높은 벽·난간은 `Wall` 레이어라 위에 올라가면 접지가 안 되어 `Falling`이었다(단상·경사로만 `Ground`). `PlayerMovement.groundLayerMask`를 `Ground` + `Wall`(값 136)로 바꿨다. 경사 법선(`TryGetGroundNormal`)도 같은 마스크를 쓴다. 접지 구(반지름 0.1)는 몸 캡슐(0.35) 안 발밑이라 벽 옆면에 닿아 접지되지 않는다. 필드 쪽 변경 없음 |

- **경직 값 조정 (2026-12-30, 사용자 결정):** 망치 기본 경직치 6 → **7**(일반·돌진 7, 점프 특수·충격파 14), 레이저 지상 특수 저항 배율 × 2 → **× 1.3**(저항 6.5, 사용자 확정. 같은 날 × 1.5, × 1.2를 거침. 망치 일반 7로는 끊기고 배트 일반 6으로는 안 끊긴다). 야구공 유효 거리 → 20 m. 돌멩이 예비 10은 사용자가 바꾼 값을 기획서에 반영했다. 표는 `WeaponDesign.md`.
- **스텝 두 번 나가는 버그 수정 (2026-12-30, 사용자 테스트 보고):** 스텝 이동이 끝난 뒤 Animator가 `Special`을 빠져나올 때까지(약 0.1초) 쿨타임이 아직 시작되지 않았는데, 위 A안으로 그 사이 행동이 허용되어 우클릭이 한 번 더 통과했다(두 번 이동, 내구도 두 번). `Holder.Update`에서 스텝 이동이 끝나는 순간(`StopStepping`) 쿨타임을 바로 시작한다. 에디터 Play(Host)에서 매 프레임 우클릭을 보내도 한 번만 나가는 것을 확인했다.
- **패링 후 상대 경직:** 흘리기 성공 시 공격한 쪽은 경직되지 않는다(기획서에 없음, 2026-12-28 사용자 확인 질문). 반격 효과는 흘린 쪽이 바로 빠져나오는 것뿐이다.
- 컴파일 오류 0건, Player Prefab `GlobalObjectIdHash` 그대로. **Play 모드 미확인** (7.5에서 걷기 모션이 미끄러져 보이는지, 스텝 직후 점프 모션이 0.1초 늦게 나오는지도 본다).

## 조준 돌진, 공중 공격 1회, 조준 Ray, 카메라 오프셋 (2026-12-30)

사용자 승인. 기획은 `WeaponDesign.md`의 "플라잉킥 조준 돌진…". 컴파일 오류 0건, Player Prefab `GlobalObjectIdHash` 그대로. **Play 모드 미확인.**

| 기능 | 구현 |
|---|---|
| 조준 방향 돌진 | 돌진 방향 `DashDirection.CameraAim`(= 2)을 더했다. `PlayerWeaponHolder.StartDash`가 `PlayerMovement.GetCameraAimForward(-aimDashMaxUpAngle, aimDashMaxDownAngle)`(서버가 받은 yaw·pitch, pitch는 제한)로 방향을 정하고 `StartAttackMove(..., keepVertical: true)`로 위아래 속도까지 준다(레이저 반동과 같은 방식, 그동안 중력 없음). Holder 칸 `aimDashMaxUpAngle` 10, `aimDashMaxDownAngle` 60 |
| 플라잉킥 데이터 | `UnarmedWeapon_Data` 점프 특수: `dashSpeed` 10, `dashDuration` 0.3, `dashDirection` CameraAim, `dashOnPress` 끔(판정 시작 0.25초에 출발), `dashWallStunTime` 0(벽에 닿으면 멈추기만). 수평으로 쏘면 0.3초 동안 높이를 유지하고, 끝나면 다시 떨어진다 |
| 공중 공격 1회 | `PlayerCombat.airAttackUsed`(서버). 공중 공격(점프 일반·특수)을 내면 켜고, 착지(`PlayerAnimator.IsAirborne` false)하면 `Update`에서 끈다. 켜져 있으면 공중 입력을 버린다. 모든 무기 같음 |
| 조준 Ray | `PlayerProjectileLauncher.MeasureAimDistance`: 내 캐릭터(궤도 중심)보다 카메라 쪽에 있는 것과 자기 몸을 뺀 Ray 맞은 것 중 가장 가까운 것을 쓴다(무엇이든). 그 지점이 궤도 중심에서 `aimMinDistance`(1.5 m) 안이면 기본 거리. 디버그 선: 초록 상대, 노랑 벽·바닥, 흰색 없음·너무 가까움. 투척·레이저 단발·야구공·광선이 같이 쓴다 |
| 카메라 | Player Prefab `CameraRig/CameraTarget/CameraPivot` 로컬 X 0.5 → 0.25. 서버 조준(`GetAimRay`)이 이 값을 읽는다(`ClientCamera.md`) |

## 투사체 마지막 조준점과 공격 중 카메라 감속 (2026-12-30)

사용자 승인. 기획은 `WeaponDesign.md`의 "투사체: 마지막 조준점…". 컴파일 오류 0건. **Play 모드 미확인.**

| 기능 | 구현 |
|---|---|
| 발사 순간 조준 | `PlayerProjectileLauncher.FirePending`이 발사 순간 `MeasureAimDistance`로 거리를 재고 그 순간의 조준점으로 쏜다(투척, 치는 공 모두). `SetPending`은 `lockAimOnStart`를 켠 칸(치는 공 제외)만 누른 순간 잰다. 치는 공이 띄울 때 기억하던 조준점(`heldBallAimPoint`)은 지웠다. `LaserBolt_Projectile.lockAimOnStart` 끔. 위 "조준 거리: 카메라 정중앙 Ray"의 측정 시점 표는 이 내용으로 바뀌었다 |
| 카메라 따라 회전 | `Stone_Data` 콤보 1타·점프 일반, `LaserHelmet_Data` 콤보 1타에 `followCamera` 켬 (기존 기능) |
| 카메라 감속 | `AttackEntry.lookSpeedMultiplier`(기본 1, 0 이하는 1). 서버 `PrepareAttack`이 `PlayerWeaponHolder.attackLookSpeed`(`NetworkVariable<float>`, 서버 쓰기)에 넣고, `Holder.Update`가 `IsAttackInProgress`가 false가 되면(끝까지 재생, 피격·사망·무기 교체) 1로 되돌린다. `PlayerCameraController`가 광선 배율과 `AttackLookSpeedMultiplier` 중 작은 값을 감도에 곱한다(Holder는 같은 Player에서 처음 읽을 때 찾는다). 위 세 칸에 0.5 |

- 감속은 서버를 거치므로 누른 뒤 왕복 지연만큼 늦게 걸리고 늦게 풀린다.

## 배트 특수 중 이동, 넉백·돌진 값 (2026-12-30)

사용자 결정. 컴파일 오류 0건. **Play 모드 미확인.**

| 기능 | 구현 |
|---|---|
| 판정 구간만 이동 정지 | `AttackEntry.lockMoveWhileActive`(기본 끔). `PlayerWeaponHolder.CurrentAttackCanMove` = 그 공격의 `canMove` && 판정 구간이 아님. `OnAttackActiveStart`(판정 시작 이벤트)에 잠그고 `OnAttackActiveEnd`에 푼다. 끝 이벤트 없이 공격이 끝나면(피격·사망·무기 교체) `Holder.Update`가 풀고, 다음 공격을 준비할 때도 푼다 |
| 배트 특수 | `Bat_Data` 특수 칸 `canMove` 켬, `lockMoveWhileActive` 켬 → 0 ~ 1.30초 걸을 수 있음, 1.30 ~ 1.53초 정지, 그 뒤 다시 걸을 수 있음. 몸 방향 고정과 점프·회전·줍기 차단은 그대로(공격 중 규칙). 이동 속도 100%. 전신 클립이라 다리가 미끄러져 보인다(사용자 수용) |
| 떠 있는 공이 따라옴 | 치는 공은 띄울 때 월드 위치에 고정이었다. 이제 치기 전까지 Player 루트 기준 `strikeBallOffset` 자리를 따라간다. 서버는 치는 순간 그 자리에서 날리고(`FirePending`), 각 화면의 모델은 `Visual.FollowRoot`이면 매 프레임 `transform.root.TransformPoint(LocalOffset)`로 옮긴다(`LaunchRpc`에서 끔). 새 네트워크 값 없음 |
| 넉백 값 | 배트 특수 휘두르기 `knockbackSpeed` 6.3 → **20** (약 10 m, 약 1초). 망치 돌진 10 → **10.95** (약 3 m). 야구공은 기본 4 m/s 그대로 |
| 망치 돌진 거리 | `Hammer_Data` 특수 `dashSpeed` 8 → **30** (× 0.4초 = 12 m). 시간은 클립(0.5초)·판정 구간(0.03 ~ 0.43초)과 맞춰 그대로 두었다 |
| 배트 1·2타 클립 | `BatSwing1`, `BatSwing2`(`Assets/Animation/Claude/Base/`, Animator 담당 복사본, `claude/BatSwingTwistRequest.md`). 판정 이벤트는 `.anim`에 이미 있음(0.40 ~ 0.67초, 0.17 ~ 0.43초). 골반 데이터 구움 (`BatSwing1` 키 55개 -7.6° ~ 19.6°, `BatSwing2` 키 35개 -0.7° ~ 24.5°) |

- 알아 둘 점: 넉백은 감속 20 m/s²로 줄어 10 m 넉백은 약 1초 걸린다. 기본 상대의 경직(배트 특수 경직치 12 기준 0.8 ~ 1.1초)보다 길 수 있고, 넉백이 남은 동안은 이동 입력이 무시된다(2026-12-28 규칙).
- 망치 돌진 30 m/s는 한 물리 프레임(0.02초)에 0.6 m 움직인다. 벽 검사(한 걸음 앞 `SweepTestAll`)와 몸 판정(프레임 사이 보간)은 이 속도에서도 동작하지만, Play에서 얇은 벽을 뚫지 않는지 본다.

## 야구공은 휘두르기 판정이 끝난 뒤부터 맞힌다 (2026-12-30)

사용자 결정 (A안). 문제: 배트 특수의 휘두르기(경직치 12)와 야구공(5)은 서로 모르는 공격이라 먼저 닿은 쪽이 적용됐다. 공(1.417초 출발)이 먼저 닿으면 저항 5 이하인 상대는 공 기준 짧은 경직·무적이 걸려, 이어지는 휘두르기의 경직 12와 10 m 넉백이 무적에 막혔다.

- `ProjectileData.hitStartDelay`(초, 기본 0). `PlayerProjectileLauncher.UpdateFlights`가 비행 시간이 이 값보다 작으면 Player 판정(`AttackResolver.Resolve`) 대신 벽·바닥 막힘(`AttackResolver.FindBlock`)만 본다.
- `Baseball_Projectile` 0.12 (치는 순간 1.417초 + 0.12 ≈ 휘두르기 판정 끝 1.53초, 25 m/s라 약 3 m). 다른 투사체는 0이라 그대로이다.
- 결과: 가까운 상대는 휘두르기만 맞는다. 휘두르기가 빗나간 가까운 상대(약 3 m 안)는 공도 통과한다.
- 컴파일 오류 0건. **Play 모드 미확인.**

## 경직 없는 피격은 넉백 없음, 배트 특수 카메라 따라 회전 (2026-12-31)

사용자 결정. 컴파일 오류 0건. **Play 모드 미확인.**

- **넉백:** `Player.OnHitApplied`가 경직 시간이 0(경직치 < 저항치)이면 넉백을 주지 않는다. 경직이 걸린 피격은 그대로 넉백(배트 특수 10 m, 망치 돌진 3 m 등).
  - 계기: 레이저 지상 특수 광선(경직치 6)이 해머(저항 9)를 0.2초마다 기본 넉백으로 계속 밀었다. 2026-12-26 규칙은 "경직이 아니어도 넉백"이었지만 이동 처리 버그로 실제로는 밀리지 않았고, 2026-12-28 "배트 특수 넉백과 경직 없는 넉백"에서 버그를 고치며 보이기 시작했다.
  - 같이 바뀌는 것: 야구공(5)에 맞은 배트·글러브·망치, 돌멩이·글러브 1·2타(5)에 맞은 배트·글러브·망치 등 경직 없는 피격이 모두 밀리지 않는다(12-28 전에 실제로 보이던 동작). 휘두르기·야구공 겹침(12-30 `hitStartDelay`)과는 관계없다.
  - 아래 "배트 특수 넉백과 경직 없는 넉백 (2026-12-28)"의 셋째 줄 처리는 이 변경으로 경직이 걸린 피격에만 해당한다(경직 중 넉백 속도 적용과 경직이 풀린 뒤 남은 넉백 적용은 그대로).
- **배트 특수 카메라 따라 회전:** `Bat_Data` 특수 칸 `followCamera` 켬. 특수 중 몸이 카메라 yaw를 따라 돌고(`PlayerActionGate.CanRotate`), 이동 방향도 카메라 기준이다. 판정 구간(1.30 ~ 1.53초)은 이동만 멈추고 회전은 따라간다. 떠 있는 야구공은 Player 루트 기준 자리라 몸과 같이 돈다. 카메라 감속(`lookSpeedMultiplier`)은 1 그대로.

## 칸별 콤보 입력 시간 (2026-12-30)

사용자 결정: 배트 콤보만 다음 타 입력 시간을 0.2초 → 0.8초로. 컴파일 오류 0건. **Play 모드 미확인.**

- `AttackEntry.comboInputTime`(초, 기본 0 = 공통 값). `PlayerWeaponHolder.CurrentComboInputTime`(지금 준비한 칸의 값)이 0보다 크면 `PlayerAnimator.IsInComboWindow`가 공통 `comboInputTime`(Player Prefab, 0.2초) 대신 이 값을 쓴다.
- `Bat_Data` 콤보 1타 0.8 → 1타 판정 끝(0.67초)부터 1.47초까지 2타를 받는다(1타 클립 0.9초가 끝난 뒤에도 `Empty` → `Attack2` 경로로 나간다). 2타 칸은 0(공통 0.2초).
- 이 구간은 콤보 마무리 특수(우클릭)도 받는 구간이라, 배트 1타 뒤 0.8초 안의 우클릭은 야구공 치기로 나간다.
- 히트스톱(2026-12-29)은 이 시간을 줄이지 않는다. 판정 끝 이벤트 자체가 그만큼 늦게 온다.

## 망치 점프 특수 공중 떠오르기와 내려꽂기 (2026-12-30)

사용자 승인. 기획은 `WeaponDesign.md`의 "망치 점프 특수: 공중에서 떠오르다 내려찍기"., 떠오르기로 바꿀 때 백업 폴더(`WeaponDataSet.cs`, `PlayerWeaponHolder.cs`, `PlayerMovement.cs`, `Hammer_Data.asset`). 컴파일 오류 0건. **Play 모드 미확인.**

| 기능 | 구현 |
|---|---|
| 데이터 | `AttackEntry.airHover`(bool, 기본 끔), `airHoverRiseSpeed`(m/s, 기본 0), `slamSpeed`(m/s, 기본 0). `Hammer_Data` 점프 특수: `airHover` 켬, `airHoverRiseSpeed` 1.5, `slamSpeed` 20. 다른 무기는 기본값이라 동작이 같다 |
| 떠오르기 | `PlayerWeaponHolder.PrepareAttack`이 `airHover`이고 공중(`PlayerAnimator.IsAirborne`)이면 `PlayerMovement.StartAttackMove(누른 순간 수평 속도 + 위 airHoverRiseSpeed, airHoverMaxTime, null, keepVertical: true)`(중력 없음)를 걸고 `pendingSlamEntry`를 기억한다. 수평 속도는 새 `PlayerMovement.GetHorizontalVelocity()`. 처음 구현(같은 날)은 속도 0 완전 정지였다. Holder 칸 `airHoverMaxTime` 1.5초(판정 시작이 오지 않아도 풀리는 안전 시간) |
| 내려꽂기 | `OnAttackActiveStart`(판정 시작 0.70초)가 `pendingSlamEntry`가 있으면 `StartAttackMove(Vector3.down × slamSpeed, slamMaxTime, null, true)`. `slamSpeed` 0이면 정지만 푼다. Holder 칸 `slamMaxTime` 1초. 그 뒤 기존 돌진 처리(이 칸은 돌진 없음) |
| 착지 | `PlayerMovement.ApplyAttackMove`가 위아래 포함 이동이고 아래로 움직이는 중에 `IsGround`면 이동을 멈춘다(`StopAttackMove`, `StopHorizontal`). 충격파는 기존 `OnLanded`/`OnAttackActiveEnd` 그대로 |
| 취소 | 피격·경직은 기존처럼 공격 이동을 멈춘다. `pendingSlamEntry`는 `pendingDashEntry`를 지우는 곳(네 곳)에서 같이 지운다 |

- 아래로 꽂히는 동안 한 걸음 앞 검사(`attackMoveBlockMask` = `Wall`)가 있어 `Wall` 레이어 구조물 위에 떨어지면 거기서 멈춘다(벽 경직 없음).

## 재미 개선: 히트스톱, 반격 경직, 줍기 무적, 콤보 연결 (2026-12-29)

사용자 승인. 기획은 `WeaponDesign.md`의 "재미 개선". 컴파일 오류 0건. **Play 모드 미확인.**

| 기능 | 구현 |
|---|---|
| 히트스톱 | `AttackEntry.hitStop`(초, 기본 0). 맞은 쪽 서버가 보내는 타격 신호(`Player.HitEffectRpc`, 모든 화면)에 공격한 Player의 `NetworkObjectId`를 더했다(`HitEffectInfo.AttackerObjectId`, 없으면 `ulong.MaxValue`). 각 화면의 `PlayerEffectSpawner.ApplyHitStop`이 공격한 쪽 무기·칸의 `hitStop`을 찾아 맞은 쪽 `PlayerAnimator.HitStop(초)`, 근접·충격파면 공격한 쪽도 부른다. `HitStop`은 `Animator.speed`를 0으로 두고 시간이 지나면 1로 되돌린다. 게임 시간(`timeScale`)은 건드리지 않는다. 서버(Host)도 같이 멈추므로 판정 이벤트도 그만큼 늦어진다(모든 화면 같음). 흘리기로 막아도 같다 |
| 카메라 흔들림 | `PlayerCameraController.ShakeForHitStop(hitStop)`(오너만). 크기 `shakePerHitStop` 0.6 × 히트스톱(m), 시간 `shakeTimePerHitStop` 2.5 × 히트스톱, 끝으로 갈수록 줄어든다. 더 센 흔들림이 진행 중이면 무시. 내 캐릭터가 맞은 쪽이거나 (근접·충격파의) 공격한 쪽일 때만 |
| 흘리기 반격 경직 | `ParryData.counterStunTime`(0.6초). `PlayerWeaponHolder.OnParried`(서버)가 근접 공격(`ParryInfo.CanCounter`)이면 공격한 쪽 `Player.ApplyStun`(무적 없음, `Hit` 모션, 공격 취소). `ParryRelease` 유무와 관계없다 |
| 줍기 무적 | `PlayerWeaponHolder.pickupInvincibleTime`(0.5초). `Equip(GameObject)`(줍기만 쓰는 경로)가 장착 뒤 `Player.ApplyInvincible`. 재시작·버리기(`Equip(id)`)에는 없다 |
| 콤보 연결 | `Player.ApplyHit`이 `IsComboContinuation(damageTax)`(근접, 칸이 콤보 1·2타, 칸 + 1 < 공격한 쪽 `ComboCount`)면 경직만 주고 피격 무적을 주지 않는다(`OnHitApplied(..., grantInvincible: false)`). 공격한 쪽 무기는 새 `Player.WeaponHolder` 속성으로 읽는다 |
| 데이터 | `Glove_Data` 3타 `staggerMultiplier` 1.8, 지상 특수 `invincibleTime` 0.2, 점프 일반 = 1타 복사(데미지 12, 이동 가능, 전진 없음). `Stone_Data` `staggerPower` 5. `Bat_Data` 콤보 2타 = 1타 복사(데미지 16), 점프 일반 = 1타 복사(데미지 12, 이동 가능). 각 무기 `hitStop` 값(`WeaponDesign.md`) |

- 임시 클립: 배트 2타·점프 일반은 `HumanM@Attack1H01_R`(1타 클립, 판정 이벤트 그대로), 글러브 점프 일반은 `hp_straight_right_A2`. 공중에서는 상체 클립이 전신으로 재생되어 다리가 서 있는 자세이다. 클립 요청 `claude/WeaponComboJumpClipRequest.md`.
- 알아 둘 점: 히트스톱 동안 맞은 쪽 `Hit` 모션도 멈추므로, 모션이 경직 시간보다 최대 0.1초 늦게 끝날 수 있다(행동 제한은 서버 시간 기준이라 그대로). 타격 신호는 Unreliable이라 드물게 한 화면에서 히트스톱이 빠질 수 있다.

## 주먹 범위와 두 발 판정 (2026-12-28)

사용자 요청: 맨손·글러브 주먹이 너무 붙어야 맞는다. 맨손 점프 특수(플라잉킥)를 점프 높은 곳에서 쓰면 안 맞는다. 설계안 승인 후 구현.

**주먹 범위:**
- 원인: 손 슬롯 판정이 반지름 5 cm 공이고, 늘이는 점 (0, 0.1, 0)이 앞이 아니라 손 옆을 향했다(슬롯 로컬 Y가 손 옆, 주먹을 뻗었을 때 앞은 로컬 X).
- 처리: `RWeaponSlot`/`LWeaponSlot` 판정을 원점 → 주먹 앞 15 cm, 두께 0.3(반지름 0.15)으로 바꿨다. 맨손과 글러브 콤보가 같이 쓴다(다른 무기는 손 부위를 쓰지 않는다).
- 에디터 측정 (몸 닿는 거리 0.7 m, 상대 팔 제외): 맞는 최대 거리 오른손 1.10 → 1.34 m, 왼손 잽 0.96 → 1.22 m. 글러브는 한 타마다 0.5 m 전진하므로 더 멀리서 맞는다.

**두 발 판정 (`AttackPart.BothFeet` = 7):**
- 원인: 플라잉킥의 차는 발(왼발)은 몸 기준 1.0 ~ 1.55 m 높이로 지나가, 점프 꼭대기(1.27 m)에서 쓰면 상대 머리(1.81 m) 위로 지나간다. 접힌 오른발은 0.3 ~ 0.5 m 아래로 지나간다.
- 처리: 새 부위 `BothFeet`(끝에 추가, 기존 값 그대로). `PlayerWeaponHolder.PrepareAttack`이 왼발·오른발 판정 모양을 함께 넘기고, `AttackTracker`가 모양을 여럿 받아(`SetAttack(AttackTrackPoint[] …)`, 하나짜리 `SetAttack`은 그대로) 프레임마다 각각 판정한다. 맞은 대상 목록을 같이 써서 두 발에 같은 상대가 걸려도 한 번만 맞는다. 어느 모양이든 벽에 막히면 그 공격 판정을 끝낸다(B안). 공격 이펙트·소리 위치(`GetEffectAnchor`)는 왼발.
- `UnarmedWeapon_Data` 점프 특수 부위 `LeftFoot` → `BothFeet`.
- 에디터 측정 (꼭대기에서 사용, 판정 바깥면과 상대 몸 사이): 상대 0.8 m 왼발 0.59 m 떨어짐 / 오른발 겹침, 1.2 m 0.45 / 겹침, 1.6 m 0.09 / 0.05(반지름 0.075 안) → 두 발이면 모두 맞음.
- 알려진 근사: 두 모양은 한 프레임 안에서 모양 순서대로 처리한다. 같은 프레임에 한쪽은 벽, 다른 쪽은 상대에 닿으면 모양끼리의 t 순서는 비교하지 않는다(발 두 개라 영향이 작다).

**판정 범위 보기 (기존 기능):** 판정 모양은 `AttackTrackPoint`가 있는 오브젝트(Player Prefab의 `RWeaponSlot`, `LWeaponSlot`, `RFootSlot`, `LFootSlot`, `BodySlot`, 무기 Prefab 루트)를 선택하면 Scene 창에 하늘색 구와 선으로 보인다(채우기 전 점 기준). Play 중 실제로 지나간 궤적은 GamePlay의 `AttackTracker` > `drawDebug`를 켜면 빨간 선(2초)으로 남는다.

- 컴파일 오류 0건. **Play 모드 미확인.**

## 해머 판정 모양: 손잡이 끝과 머리 폭 (2026-12-28)

사용자 보고: 해머를 들고 딱 붙어 있으면 안 맞는다. 요청: 손잡이에 맞아도 맞게 무기 전체를 판정.

- **원인:** 판정은 이미 무기 전체(점 사이를 두께 간격으로 채움)를 따라간다. 다만 판정 모양이 모델보다 작았다. 모델은 쥐는 곳(원점) 아래로 손잡이가 0.30 m 더 있고(모델 범위 y -0.30 ~ 0.95), 머리는 좌우 ±0.28 m인데 판정은 원점 ~ 0.95, 반지름 0.15였다. 붙어서 휘두르면 상대에 가장 가까운 부분이 손잡이 아래쪽이다.
- **처리 (H1, 사용자 승인):** `HammerWeapon` `trackPoints`를 (0, -0.30, 0) → (0, 0.76, 0) → (-0.14, 0.76, 0) → (0.14, 0.76, 0) → (0, 0.76, 0) → (0, 0.95, 0)으로 바꿨다. 머리 높이(y 0.60 ~ 0.91)의 가운데를 가로지르는 선으로 좌우 폭(±0.29)을 덮는다. 두께 0.3, 기준점 그대로. 채운 점은 9개. 끝점(`Tip`, 차지 이펙트·충격파 중심)은 (0, 0.95, 0) 그대로이다.
- **에디터 측정 (콤보 클립 판정 0.45 ~ 0.70초, 60 fps, 상대 팔 제외 T자 자세):** 몸이 닿는 거리 0.7 m에서 판정 겹침 0.12 → 0.17 m, 0.8 ~ 1.2 m는 0.19 ~ 0.20 m.
- **하지 않은 것 (사용자 결정):** Player Animator `cullingMode`(`CullUpdateTransforms`)는 그대로 두었다. 호스트 카메라에 안 보이는 캐릭터는 서버에서 뼈가 멈춰 판정이 어긋날 수 있다는 점은 알려진 위험으로 남긴다.
- **Play 모드 미확인.**

## 배트 특수 넉백과 경직 없는 넉백 (2026-12-28)

사용자 보고: 배트 특수에 맞아도 잘 날아가지 않는다.

| 원인 | 처리 |
|---|---|
| `Bat_Data` 특수 칸 `knockbackSpeed`가 0이라 기본 4 m/s(약 0.4 m)였다. 기획은 약 1 m(6.3 m/s) | **6.3으로 넣었다** (약 0.99 m, 0.32초) |
| 야구공은 같은 칸의 넉백을 물려받는다(`flight.KnockbackSpeed = entry.KnockbackSpeed`) | **치는 공(`IsStrikeBall`)은 공격 칸 넉백을 쓰지 않고 기본값(0 → `Player.knockbackSpeed` 4)** (사용자 결정: 투사체는 휘두르기 넉백을 적용하지 않는다). 새 칸은 만들지 않았다 |
| **버그 (모든 무기):** 맞은 쪽이 움직일 수 있는 상태(경직 아님)면 `PlayerMovement.FixedUpdate`가 넉백 속도를 지우고 평소처럼 움직였다. 그래서 경직이 걸리지 않은 피격은 넉백이 없었다(기획서: 경직이 아니어도 넉백). 예: 야구공(경직치 5)에 맞은 배트·글러브·망치, 돌멩이에 맞은 망치 | 넉백이 남아 있으면 이동 입력보다 먼저 넉백 속도를 적용한다(`ApplyKnockbackVelocity`). 기본 넉백은 약 0.2초, 그동안 이동 입력은 무시된다. 경직이 풀린 뒤 남은 넉백도 끝까지 적용된다(이전에는 지웠다. 넉백이 경직보다 짧아 보통 이미 끝나 있다) |

- 컴파일 오류 0건. **Play 모드 미확인.**

## 벽 타격 이펙트·소리 (2026-12-28)

사용자 요청: 무기가 벽을 때리면 벽 타격 소리와 이펙트를 낸다. 칸과 신호를 먼저 만들었고 에셋은 담당에게 요청했다(`claude/WallHitEffectRequest.md`, `SoundEffect/WallHitSoundRequest.md`).

| 항목 | 내용 |
|---|---|
| 칸 | `AttackEntry.wallHitEffect`(GameObject), `wallHitSound`(SoundCue). 공격 항목마다. 비면 없음 |
| 근접 | `AttackTracker`가 `Wall` 레이어에 막힌 순간(B안: 그 공격 판정 끝) 서버 이벤트 `Blocked(위치, 무기 ID, 칸)` → `PlayerWeaponHolder.WallHitRpc`(Reliable) → 모든 화면 `WallHitEffectRequested`. 근접은 `Ground`에 막히지 않는다(누운 상대 내려치기) |
| 투사체 | 서버 비행 판정이 상대가 아니라 막는 레이어(`Wall` + `Ground`)에 닿아 끝나면 `PlayerProjectileLauncher.WallHitRpc` → 모든 화면 `ProjectileHitWall`. **벽과 바닥 모두** (사용자 결정, 추천안). 상대에 맞거나 시간이 다 돼 사라지면 나오지 않는다 |
| 표시 | `PlayerEffectSpawner`: 닿은 위치에 소리(공간음), 이펙트를 회전 없이 만들고 2초(`oneShotLifetime`) 뒤 지운다 |
| 광선 | 넣지 않았다. 0.2초마다 판정이라 벽에 계속 쏘면 계속 나온다. 필요하면 따로 정한다 |
| 등록 (지금) | 소리만: `Stone_Data` 콤보 1타·점프 = `SC_Stone_Impact`, `LaserHelmet_Data` 콤보 1타 = `SC_Laser_BoltImpact`(사운드 에셋 담당이 이미 만든 Cue). 근접 소리와 모든 이펙트는 비어 있다 |

- 배트 특수는 휘두르기와 야구공이 같은 칸이라, 휘두르기가 벽에 막혀도 야구공이 벽에 닿아도 같은 이펙트·소리이다.
- 망치 돌진이 벽에 닿으면 몸 판정이 막혀 벽 타격도 나오고, 돌진 벽 경직 소리(`wallStunSound`)도 함께 난다.
- 컴파일 오류 0건. **Play 모드 미확인.**

## 무기 효과음 (2026-12-28)

사운드 시스템 담당 요청(`claude/WeaponSoundRequest.md`)과 사운드 에셋 담당 전달(`claude/SoundDeliveryRequest.md`, 소리 목록 `SoundEffect/WeaponSoundEffectList.md`)을 처리했다. 재생은 `SoundManager.PlaySfxAt`(공간음, `claude/SoundSystem.md`)이고, 이펙트와 같은 곳(`PlayerEffectSpawner`)에서 같은 신호로 낸다. 각 화면이 자기 화면에서 낸다.

**칸 (비어 있으면 소리 없음, 오류 없음):**

| 파일 | 칸 | 나오는 때 · 위치 |
|---|---|---|
| `AttackEntry` | `attackSound` | 근접: 판정 시작(`AttackActiveStarted`), 치는 부위. 투척(돌멩이·레이저 단발): **발사 순간**(투척 클립에는 판정 이벤트가 없다), 발사 위치. 광선: 쏘기 시작(차지 뒤), 머리. 스텝: 스텝 시작(`IsStepping`), 몸. 치는 공(배트 특수): 휘두르기 판정 시작 |
| | `hitSound` | 맞은 위치(`Player.HitEffectRequested`, 광선은 0.2초마다). 흘렸으면 아래 `parrySound` |
| | `chargeSound` | 차지 이펙트가 시작되는 순간(공격 State 진입, 광선은 차지 시작) |
| | `wallStunSound` | 돌진이 벽에 막혀 경직되는 순간 (새 RPC `PlayerWeaponHolder.WallStunRpc` → `WallStunEffectRequested`, 몸 위치) |
| `ParryData` | `parrySound` | 흘리기 성공, 흘린 위치 |
| `ShockwaveData` | `sound` | 충격파 이펙트와 같은 순간·중심 |
| `ProjectileData` | `launchSound` | 발사 순간 발사 위치 (공격음과 따로). 야구공 = 배트가 공을 치는 소리 |
| `PlayerWeaponHolder` | `breakSound` | 무기가 다 닳아 버려지는 순간(`WeaponBrokenRpc`), 장착 위치. 모든 무기 공통 |

- 발사 신호: `PlayerProjectileLauncher.ProjectileLaunched(무기 ID, 칸, 위치)`(모든 화면, `LaunchRpc`에서). 투척 공격(치는 공 제외)은 판정 시작에 공격음을 내지 않고 여기서 낸다.

**등록 (Cue는 `Assets/GameData/Claude/Sound/`):**

| 무기 | 칸 | `attackSound` | `hitSound` | 그 밖 |
|---|---|---|---|---|
| 맨손 | 콤보 1·2타 | `SC_Atk_Unarmed_Combo1` | `SC_Hit_Light` | 흘리기 `Unarmed_Parry.parrySound` = `SC_Parry` |
| | 점프 / 점프 특수 | `SC_Atk_Unarmed_Jump` / `SC_Atk_Unarmed_JumpSpecial` | `SC_Hit_Medium` | |
| 배트 | 콤보 1타 | `SC_Atk_Bat_Combo1` | `SC_Hit_Medium` | |
| | 특수 | `SC_Atk_Bat_Special` | `SC_Hit_Heavy` | `chargeSound` `SC_Bat_SpecialCharge`, 야구공 `Baseball_Projectile.launchSound` `SC_Bat_BallHit` |
| 돌멩이 | 콤보 1타, 점프 | `SC_Atk_Stone_Throw` | `SC_Hit_Light` | |
| 양손 망치 | 콤보 1타 | `SC_Atk_Hammer_Combo1` | `SC_Hit_Heavy` | |
| | 특수 (돌진) | `SC_Atk_Hammer_Special` | `SC_Hit_Heavy` | `wallStunSound` `SC_Hammer_WallStun` |
| | 점프 특수 | `SC_Atk_Hammer_JumpSpecial` | `SC_Hit_Heavy` | `chargeSound` `SC_Hammer_JumpCharge`, `Hammer_Shockwave.sound` `SC_Hammer_Shockwave` |
| 레이저 헬멧 | 콤보 1타 | `SC_Atk_Laser_Combo1` | `SC_Hit_Light` | |
| | 특수 / 점프 특수 | `SC_Atk_Laser_Special` / `SC_Atk_Laser_JumpSpecial` | `SC_Hit_Laser_Beam` | 특수 `chargeSound` `SC_Laser_Charge` |
| 권투 글러브 | 콤보 1·2타 / 3타 | `SC_Atk_Glove_Combo1` / `SC_Atk_Glove_Combo3` | `SC_Hit_Light` / `SC_Hit_Medium` | |
| | 특수 (스텝) | `SC_Atk_Glove_Special` | - | |
| 공통 | - | - | - | `PlayerWeaponHolder.breakSound` `SC_Weapon_Break` |

- **배트 특수의 타격음은 휘두르기와 야구공 모두 `SC_Hit_Heavy`이다.** 같은 공격 칸이라 나눌 수 없다(타격 이펙트 `FX_Hit_Heavy`도 같음). 소리 목록은 야구공을 `SC_Hit_Medium`으로 제안했다. 나누려면 투사체 칸에 타격음을 따로 두어야 한다.
- **연결하지 않은 Cue:** `SC_Stone_Impact`, `SC_Laser_BoltImpact`(투사체 끝 RPC에 벽 충돌 여부가 없다), `SC_Weapon_Pickup`(줍기를 화면마다 알리는 신호가 없다). 사용자 결정(추천안: 무기 부서짐만 연결).
- 광선이 일찍 끝나도 광선 소리는 끝까지 난다(사운드 시스템에 효과음 멈추기가 없다).
- 스크립트 컴파일 오류 0건, Player Prefab `GlobalObjectIdHash` 그대로. **Play 모드 미확인.**

## 버려지는 무기 녹이기 (2026-12-27)

`claude/WeaponBreakDissolveRequest.md` (이펙트 담당 요청, 사용자 결정). 내구도·탄을 다 써서 버려지는 무기(배트, 양손 망치, 권투 글러브, 돌멩이, 레이저 헬멧)가 1초 동안 위에서부터 빨간 테두리로 타들어 가며 사라진다.

- **흐름:** 서버 `Discard` → `WeaponBrokenRpc(무기 ID)`(모든 화면, Reliable) → 각 화면이 그 무기 Prefab을 장착 슬롯 위치에 복사해 월드로 떼어 냄(글러브는 왼손 모델도) → `WeaponBreakDissolve`가 `DissolveDriver`(이펙트 담당)로 녹이고 지움. 장착 교체(맨손)는 그대로 무기 ID 동기화이다.
- **손의 모델을 떼어 내지 않고 새로 만드는 이유:** 맨손 전환과 RPC의 도착 순서가 화면마다 달라, 손의 모델이 이미 지워졌을 수 있다.
- **값:** Player Prefab `PlayerWeaponHolder`의 `breakDissolveTemplate`(`M_DissolveBreak`), `breakDissolveDuration`(1초), `breakDissolveEndProgress`(0). Play 모드 미확인.

## 공격 쿨타임 동기화와 흘리기 반격 (2026-12-27)

사용자 요청: 맨손 흘리기의 반격 효과·쿨타임 2초(기획서 2026-12-26 결정)와, 공격마다의 쿨타임을 UI에 넘기는 기능. 설계안 승인 후 구현(반격의 모션 끊기는 Animator Trigger 방식, 사용자 선택).

**쿨타임:**
- 칸별 쿨타임이 끝나는 **서버 시각**(NGO `ServerTime`)을 `PlayerWeaponHolder.cooldownEnds`(`NetworkVariable<CooldownTimes>`, 6칸을 묶은 구조체, 서버 쓰기)로 모든 화면에 동기화한다. 이전에는 서버의 `Time.time` 배열이라 서버만 알았다. 남은 시간은 각 화면이 계산한다(아이템 버프와 같은 방식).
- 공격 칸의 새 칸 `cooldownStartsAtEnd`(`AttackEntry.CooldownStartsAtEnd`): 켜면 공격을 준비할 때 쿨타임을 예약해 두고, 서버 `Holder.Update`가 공격이 끝난 순간(`IsAttacking` false: 끝까지 재생, 피격·사망으로 끊김 모두) 시작한다. 반격으로 빠져나오면 그 순간 시작한다. 예약이 남은 채로 다음 공격을 준비하면 그때 시작한다.
- 무기를 바꾸면(같은 무기 다시 줍기 포함) 모두 0이다(이전과 같음).
- **UI 전달:** `IReadOnlyWeaponDisplayData`(UI 폴더, 구현은 Holder)에 `GetCooldownRemaining(AttackSlot)`, `GetCooldownDuration(AttackSlot)`(0 = 쿨타임 없는 칸, DataSet 값), `CooldownChanged`(시작·초기화 때)를 더했다. 연결 안내는 `claude/CooldownUIRequest.md`.
- **모든 기술의 쿨타임은 그 상태가 끝난 뒤부터 센다 (2026-12-27 사용자 결정).** 쿨타임이 있는 여섯 칸 모두 `cooldownStartsAtEnd`를 켰다. 끝난 판단은 `Holder.IsAttackInProgress`(Animator 공격 State 또는 광선 차지·쏘기)가 false가 되는 순간이다.
- **광선 에너지 (2026-12-27):** 광선 DataSet `energyCost`(끝까지 쏘았을 때의 양, 음수 = 이전처럼 1초당 1)를 더했다. `PlayerBeamCaster`가 `Time.deltaTime × EnergyPerSecond`(= `energyCost / duration`)로 쓴다. 레이저 지상 특수 6(20%), 점프 특수 3(10%).
- **배트 왼손 쥐는 자세 (2026-12-27):** `PlayerWeapon`에 `useLeftHandGrip`, `leftHandGripPosition`, `leftHandGripRotation`을 더했다. 켜면 `SwapWeaponToLeftHand`가 옮기는 순간의 각도 대신 그 자세로 `LWeaponSlot`에 붙인다. `BatWeapon`은 켬(처음 값 0, 0).
- 지금 쿨타임이 있는 칸 (2026-12-27 사용자 결정): 맨손 지상 특수 2초(끝부터), 글러브 스텝 3초, 망치 돌진 4초, 망치 내려찍기 10초, 레이저 지상 특수 10초, 레이저 점프 특수 5초. 값은 무기 DataSet 공격 칸의 `cooldown`. 대응 무기별 경직 시간과 공격별 소모량 표는 `WeaponDesign.md`의 각 무기 "수치"에 있다.
- **레이저 광선 데미지 (2026-12-27):** 광선은 광선 DataSet의 `tickDamage`를 쓴다(공격 칸 `damage`는 쓰지 않음). 기획서 값 15를 `LaserBeam_Special`, `LaserBeam_Jump`의 `tickDamage`에 넣었다(이전 5).

**흘리기 반격 (근접 공격만):**
- 서버 `Holder`가 `Player.Parried`를 구독한다(`Initialize`에서, 서버만). 근접 공격(`ParryInfo.CanCounter`)이고 지금 흘리기 중이면 `PlayerAnimator.PlayParryRelease()`가 Trigger `ParryRelease`를 보내고, 성공하면 방어 구간을 닫고(`Player.EndParry`) 쿨타임을 바로 시작한다.
- Animator에 `ParryRelease`가 없으면(Animator 담당 작업 전) `PlayParryRelease`가 false를 돌려주고 아무것도 하지 않는다. 이전처럼 모션 끝까지 묶이고 방어 구간도 그대로이며, 쿨타임은 모션이 끝난 뒤 센다. Animator 요청은 `claude/ParryReleaseRequest.md`(Trigger 하나, `Special` → Idle/Movement 전환 두 개, Exit Time 없음).
- `ParryRelease`는 새 `SpecialAttack`을 보낼 때와 공격 Trigger 정리(피격·부활) 때 지운다.
- 빠져나온 뒤의 행동 허용은 기존 규칙 그대로이다(Animator가 Tag `Attack` State를 벗어나면 `PlayerActionGate`가 허용).

**백업:** 백업 폴더 (`PlayerWeaponHolder.cs`, `PlayerAnimator.cs`, `WeaponDataSet.cs`, `IReadOnlyWeaponDisplayData.cs`, `UnarmedWeapon_Data.asset`, `Player.prefab`). 컴파일 오류 0건. **Play 모드 미확인:** 쿨타임 2초가 모션 뒤부터 세지는지, 반격(Animator 작업 후), UI 표시(UI 작업 후), Client 화면의 남은 시간.

## 조준 거리: 카메라 정중앙 Ray (2026-12-27)

사용자 요청: 투사체(광선 포함) 공격을 누르면 카메라에서 조준점 방향으로 Ray를 쏘고, 처음 맞은 것이 Player이면 그 거리를 이번 공격의 유효 거리로 쓴다. 나머지 흐름은 같다. 설계안 승인 후 구현.

- **왜 필요한가:** 발사 위치(손, 머리)와 카메라(오른쪽 어깨 뒤)가 떨어져 있어(시차), 정해진 거리(돌멩이 15 m 등) 앞의 점에 영점을 맞추면 그보다 가까운 상대에게는 빗나갔다.
- **Orthographic 계산은 쓰지 않는다 (사용자 질문에 대한 판단):** 조준점(`CrosshairUI`)이 화면 정중앙이라, 정중앙 Ray는 Perspective와 Orthographic이 같은 선(카메라 위치 → 카메라 정면)이다. 괴리의 원인은 투영 방식이 아니라 위의 시차와, 서버가 실제(벽에 당겨진) 카메라 대신 기본 위치를 쓰는 것이다.
- **측정 (`PlayerProjectileLauncher.MeasureAimDistance(기본 거리)`, 서버):** `GetAimPoint`와 같은 카메라 위치·정면(`GetAimRay`로 나눠 공유)에서 기본 거리 길이의 Ray(두께 없음, `aimRayLayerMask` = `Wall` + `Ground` + `Player`, Trigger 무시)를 쏜다. 자기 몸(같은 루트)은 건너뛰고 가장 가까운 것을 본다. 그것이 상대(`IHurtTarget`, 자기 아님)면 그 거리, 벽·바닥이거나 없으면 기본 거리. 상대가 내 캐릭터(궤도 중심)보다 카메라 쪽에 있으면 뒤로 쏘지 않게 기본 거리.
- **측정 시점:**

| 공격 | 측정 시점 | 발사할 때 |
|---|---|---|
| 투척 (돌멩이) | 공격을 누른 순간 (`SetPending`) | 발사 순간의 카메라 방향 + 잰 거리 |
| 레이저 단발 (`LaserBolt_Projectile.lockAimOnStart` 켬) | 공격을 누른 순간 | **누른 순간의 조준점으로 고정** (배트 야구공처럼, 사용자 요청) |
| 치는 공 (배트 야구공) | 공을 띄우는 순간 (`SpawnStrikeBall`, 공격 시작) | 원래처럼 누른 순간의 조준점 고정 (`lockAimOnStart`와 관계없음) |
| 광선 (레이저 특수·점프 특수) | 쏘기 시작할 때와 **판정 간격마다** (사용자 결정) | 머리에서 그 거리 앞 조준점 방향. **판정 길이와 선 최대 길이는 `Range`(30 m) 그대로**라 상대 뒤로도 뻗는다 |

- **광선 동기화:** 다른 화면도 같은 방향으로 선을 그리도록 잰 거리를 `PlayerBeamCaster.aimDistance`(`NetworkVariable<float>`, 서버 쓰기, 0 = `Range`)로 알린다. 0.01 m보다 작게 바뀌면 쓰지 않는다. 광선이 끝나면 0으로 되돌린다. 밀려남 방향도 이 방향을 따른다.
- **새 칸:** `ProjectileData.lockAimOnStart`(기본 꺼짐). Launcher의 `aimRayLayerMask`(Player.prefab 값 200 = Wall·Ground·Player), `drawAimRayDebug`, `aimRayDebugDuration`(2초).
- **디버그 (사용자 요청):** Launcher의 `drawAimRayDebug`를 켜면 Ray를 쏠 때마다 카메라 위치에서 끝점까지 선을 그린다(에디터, 서버). 초록 = 상대에 맞음(선 끝이 맞은 곳), 노랑 = 벽·바닥에 막힘, 흰색 = 아무것도 안 맞음(기본 거리 끝). Host 에디터의 Scene 뷰에 보이고, Game 뷰는 Gizmos를 켜면 보인다. 광선은 판정 간격(0.2초)마다 선이 하나씩 생긴다.
- **한계:** 카메라가 벽에 당겨진 상태(벽에 등을 댐)에서는 기본 카메라 위치가 벽 너머라 Ray가 그 벽에 먼저 맞아 기본 거리가 된다(이전 동작과 같음). 두께 없는 Ray라 조준점이 상대 가장자리를 살짝 비껴가면 상대로 인정되지 않는다(불편하면 얇은 SphereCast로 바꿀 수 있다).
- 컴파일 오류 0건. **Play 모드 미확인.**

## 무기 정보 UI의 AMMO 칸 (2026-12-25)

UI 요청(`claude/WeaponAmmoUIRequest.md`)으로 `IReadOnlyWeaponDisplayData`에 `AmmoText`(string)와 `AmmoChanged`(event)를 더하고 `PlayerWeaponHolder`에 구현했다. 형식은 무기 쪽이 정한다(사용자 결정).

| 무기 | `AmmoText` | 예 |
|---|---|---|
| 투척 (탄창) | `magazineAmmo/reserveAmmo` | `1/2` |
| 게이지 (에너지, 내구도) | 남은 양의 % 정수(올림. 부동소수점 여유 0.001) + 단위 `%` | `73%` |
| 제한 없는 무기 (맨손, 배트, 헤비배트, 망치) | `-` | `-` |

- `AmmoChanged`는 `magazineAmmo`, `reserveAmmo`, `energy`의 `OnValueChanged`에서 발행한다(모든 인스턴스, 오너 Client 포함). 무기를 바꾸면 `WeaponChanged`도 발행된다. Client에서는 장착 ID와 남은 수가 따로 도착할 수 있으나, 값이 바뀔 때마다 `AmmoChanged`가 다시 오므로 UI는 최신 값을 다시 읽는다.
- UI는 받은 문자열을 Text로 그대로 표시한다(사용자, 2026-12-25). 무기마다 레이아웃이 달라 **단위도 무기 쪽이 붙인다**(게이지 무기만 `%`, 사용자 결정).

## 무기 정보 표시 (UI)

UI 담당이 만든 무기 정보 UI(`WeaponInfoUI`, 화면 오른쪽 아래, 지금은 SampleScene에만 있음)에 장착 무기의 이름과 아이콘을 넘기기 위한 무기 쪽 준비이다(UI 요청, 2026-12-22, `UISystem.md`의 "데이터 연결 인계").

- **표시 데이터:** 무기 DataSet의 `displayName`(영어. 한글 폰트가 없다)과 `icon`이다. 표시 이름은 처음 값으로 `UNARMED`, `BAT`, `HEAVY BAT`를 넣었다. **아이콘은 2026-12-26 등록했다**(에셋 `Assets/UIAssets/WeaponIcon/`, 사용자가 넣음. 헤비배트는 아이콘 없음). 화면 반영은 UI 담당에게 요청했다(`claude/WeaponIconUIRequest.md`). 사용자가 에셋에서 바꾼다. 이름이 비어 있으면 UI가 기본 문구(`UNARMED`)를 표시한다.
- **`PlayerWeaponHolder`가 `ClaudeScript.IReadOnlyWeaponDisplayData`를 구현한다.** 장착 무기를 아는 곳이 Holder이기 때문이다(UI 요청과 같다).
  - `WeaponName`, `WeaponIcon`: 지금 장착한 무기의 DataSet 값이다. 무기를 생성할 때(`ApplyWeapon`) 읽어 둔 `PlayerWeapon.DataSet`에서 돌려준다. DataSet이 없으면 빈 이름, null 아이콘이다.
  - `WeaponChanged`: `ApplyWeapon`이 끝날 때 발행한다. `ApplyWeapon`은 서버와 모든 클라이언트에서 `equippedWeaponId`가 바뀔 때 실행되므로, 오너 Client의 UI도 받는다. 줍기(`Equip`)와 재시작의 맨손 복귀(`ResetToDefault`)가 모두 같은 경로이다.
- **UI 연결은 UI 담당에게 요청했다.** `GameClient.RegisterLocalPlayer`에서 구현체를 찾아 `UIManager` → `WeaponInfoUI.Initialize`로 넘기는 부분은 UI 담당 파일이라 고치지 않았다(사용자 결정: 다른 담당 파일은 충돌을 피하려고 요청으로 넘긴다). 내용은 `Player.md`의 "다른 담당에게 요청"에 있다. Holder는 Player Root가 아니라 GamePlay 자식에 있어 `GetComponentInChildren`으로 찾아야 한다. 2026-12-24 기준 `GameClient.cs`에는 아직 연결이 없다.
- **`WeaponPickup.weaponName`과의 중복:** 줍기 안내 문구(`Pick Bat`)는 아직 Pickup의 `weaponName`을 쓴다. DataSet의 표시 이름으로 합칠지는 무기를 추가할 때 정한다(아래 "무기 DataSet 필드 추가 후보").

## 무기 줍기

필드의 `WeaponPickup`(`ClaudeScript`, `Assets/Scripts/GameSystem/Claude/Interaction/WeaponPickup.cs`)을 E로 주우면 서버가 `Holder.Equip(weaponPrefab)`을 호출하고, Pickup은 `FieldItemSpawner`의 Pool로 반납된다(Spawner 없이 Scene에 놓인 Pickup은 디스폰). 주운 무기가 장착되고 Pickup이 사라지는 것을 사용자가 Play 모드에서 확인했다(리팩토링 전, 리팩토링 후 모두). 들고 있던 무기는 사라지고(떨어뜨리지 않음), 같은 무기도 주울 수 있다(사용자 결정, 2026-12-25. 들던 무기를 버리고 새로 장착하는 것으로 보고, 투척 무기는 남은 수가 처음 값으로 돌아간다. 이전에는 같은 무기를 주울 수 없었다). Pickup은 무기 ID가 아니라 Holder 목록의 무기 Prefab을 직접 참조하므로, 목록 순서가 바뀌어도 영향이 없다. Pickup Prefab(`BatPickup`, `HeavyBatPickup`)의 `weaponPrefab`은 새 `BatWeapon`, `HeavyBatWeapon`이다(그래서 원본 `DummyPlayerBlendVer1`은 Pickup으로 무기를 주울 수 없다). 줍기 안내 문구(`InteractionText`)는 `"Pick " + weaponName`(`Pick Bat`, `Pick HeavyBat`)이며, UI가 Pickup 위에 표시한다. 구조, 흐름, Scene 배치는 `InteractionSystem.md`에 기록되어 있다.

맨손은 버릴 수 없다. 맨손은 줍기 대상이 아니며, 내구도 소진이나 재시작 때 `ResetToDefault()`로 돌아가는 상태이다.

## 무기 추가 방법

새 무기를 추가할 때 아래 순서를 따른다. 코드는 바꾸지 않아도 된다.

1. **무기 Prefab 만들기:** `Assets/Prefabs/Claude/Weapon/BatWeapon.prefab`을 복사해 만든다(`HeavyBatWeapon`과 같은 방식). Claude가 만드는 무기 Prefab은 `Assets/Prefabs/Claude/Weapon/`에 둔다. 새로 만들 경우 루트에 아래를 둔다.
   - 모델(`MeshFilter`, `MeshRenderer`)
   - `PlayerWeapon`: `dataSet`에 아래 3번의 DataSet을 **반드시** 넣는다
   - `AttackTrackPoint`: 무기로 치는 공격(부위 `Weapon`)이 있을 때만 둔다. 몸으로만 치는 무기(맨손 같은)는 두지 않는다
2. **루트 Transform 확인:** 위치와 회전을 (0, 0, 0)으로 둔다. 0이 아니면 무기가 손에서 그만큼 돌아가거나 밀려서 생성된다. 무기마다 쥐는 각도를 다르게 해야 하면 이 루트 회전 값으로 조정한다. 크기(scale)는 바꿔도 되며, 판정 점도 함께 커진다.
3. **무기 DataSet 만들기:** Project 창에서 Create > `ClaudeScript/Weapon DataSet`으로 에셋을 만들고 `Assets/GameData/Claude/Weapon/`에 둔다(기존 `<무기 이름>_Data` 이름을 따른다). 각 공격 칸에 클립, 데미지, 부위, `canMove`를 넣는다.
   - `comboAttacks`: 지상 콤보 1~3타. 한 번만 공격하는 무기는 1개만 넣는다. 콤보 클립은 상체 동작이어야 한다(`UpperAction`이 상체 Mask라 다리가 움직이지 않는다)
   - `specialAttack`: 지상 우클릭 특수(전신). 없으면 클립을 비워 둔다. 발이 미끄러져 보이지 않게 `canMove`를 끈다
   - `jumpAttack`, `jumpSpecialAttack`: 공중 좌클릭 / 우클릭(전신). 없으면 비워 둔다
   - 부위(`part`): 무기로 치면 `Weapon`, 몸으로 치면 `RightHand`/`LeftHand`/`RightFoot`/`LeftFoot`. `Weapon`은 1번의 `AttackTrackPoint`가 있어야 맞는다
   - 전신 역할의 클립은 제자리여야 한다. 컨트롤러는 건드리지 않는다
   - `staggerResistance`, `staggerPower`와 공격 칸의 배율: 경직 값(`WeaponDesign.md`의 "경직"). 0으로 두면 그 무기를 든 쪽은 어떤 공격에도 경직된다
   - `displayName`(영어), `icon`: 무기 정보 UI 표시용
4. **판정 모양 설정 (`AttackTrackPoint`):** 사용자가 Prefab에서 Gizmo(하늘색)를 보며 무기마다 설정한다.
   - `trackPoints`: 판정에 쓰는 무기 위의 로컬 좌표. 첫 점은 `LocalBase`, 마지막 점은 `LocalTip`으로 스윕 데이터에 들어간다(배트 (0, 0.8, 0), (0, 0.4, 0), (0, 0, 0)). 점 사이는 `AttackTracker`가 간격 `depth` 이하로 자동으로 채우므로(보간), 무기 모양이 꺾이는 곳에만 점을 두면 된다
   - `depth`: 판정 두께. 월드 값이라 scale을 따라가지 않으므로, 크기를 바꿨으면 직접 맞춘다
   - `center`: 판정 기준점(로컬). 피격 대상의 넉백 방향 계산에 쓰인다(배트 (0, -0.21, 0))
5. **공격 클립의 애니메이션 이벤트 등록:** 클립에 `OnStartAttackTracking`(판정 시작)과 `OnStopAttackTracking`(판정 끝) 이벤트를 등록한다. 이벤트가 없으면 공격 모션은 나오지만 타격 판정이 일어나지 않고, 콤보 입력 구간도 열리지 않는다. 클립이 FBX 안에 있으면 FBX Import 설정의 Events에 등록하고, 판정 끝은 `Attack` → `Empty` 전환(클립의 90%)보다 앞에 둔다(위 "공격 클립과 판정 이벤트").
6. **Holder에 등록:** Player Prefab(`Assets/Prefabs/Claude/Player.prefab`)의 GamePlay > `PlayerWeaponHolder` > `weaponPrefabs` 목록의 **끝에** 추가한다. 목록 순서가 무기 ID이므로, 중간에 넣거나 순서를 바꾸면 기존 무기의 ID가 바뀐다. ID 0은 맨손(`UnarmedWeapon`, `defaultWeaponId`)으로 예약되어 있으므로 바꾸지 않는다.
7. **Pickup 만들기:** 그 무기를 `weaponPrefab`으로 참조하는 Pickup Prefab을 만들고(`InteractionSystem.md`), `FieldItemSpawner`의 `spawnEntries`에 추가한다. Pickup Prefab은 루트에 `NetworkObject` 하나만 있어야 하고, `DefaultNetworkPrefabs`에 등록되어 있어야 한다. 상세는 `FieldItemSpawner.md`를 참고한다. SampleScene과 ProtoField에 각각 Spawner가 있으므로, 확인할 Scene의 Spawner에 넣는다.
8. **확인:** Play 모드에서 그 무기의 Pickup을 주워 손에 든 방향, 공격 모션, 타격 판정, 데미지를 확인한다. SampleScene에는 `GameMatchRuler`가 없어 매치 상태와 관계없이 공격이 나가므로, 혼자 접속해도 공격 모션과 판정 흐름을 확인할 수 있다(타격 대상이 필요하면 두 번째 Player를 접속시킨다). 판정 경로를 보려면 GamePlay의 `AttackTracker.drawDebug`를 켠다. 매치 중 공격 차단과 함께 확인하려면 Title → ProtoField 흐름을 쓴다(`EntrySystem.md`).

---

# 구성요소별 책임

| 구성요소 | 책임(설계) | 현재 구현 (`ClaudeScript`) |
|---|---|---|
| `CombatComponent` | 공격 입력 처리, 공격 요청, 서버에서 공격 가능 여부 검사 및 공격 흐름 관리 | `PlayerCombat` (GamePlay) |
| `CombatNetworkBridge` | RPC를 통한 서버 공격 요청 전달 | `PlayerCombatNetworkBridge` (`RequestAttack`, `RequestSpecialAttack`) |
| `Weapon` | 공격 실행 및 공격 상태 관리 | 공격 준비: `PlayerWeaponHolder.Prepare…` (판정 모양과 데미지 선택). 무기 Prefab 자체는 `PlayerWeapon`(DataSet만) + `AttackTrackPoint`(판정 모양) |
| `WeaponCollision` | 공격의 애니메이션 궤적을 기반으로 Sweep Collision 수행 | `AttackTracker` (GamePlay, 서버) |
| 판정 모양 | 판정 점, 두께, 기준점 | `AttackTrackPoint` (무기 Prefab 루트, 몸 부위 슬롯 4개) |
| 판정 데이터 | Pose, 스윕, 피해 정보, 부위 판정 결과 | `AttackPose`, `AttackSweepData`, `DamageTax`(`StaggerPower` 포함), `HurtContact`, `IHurtTarget`, `IDamageable` (`AttackData.cs`) |
| 무기 장착/교체 | 장착 무기 관리, 교체 동기화, 공격 클립 교체 | `PlayerWeaponHolder` |
| 무기 줍기 | 필드의 무기를 주워 장착 | `WeaponPickup` (`InteractionSystem.md`) |
| 무기 데이터 | 무기의 공격 목록(클립, 데미지, 부위, 이동 가능 여부), 경직 값, 표시 이름, 아이콘 제공 | `WeaponDataSet`, `AttackEntry`, `AttackPart` (ScriptableObject) |
| 투척 DataSet | 투사체 속도, 중력, 유효 거리, 반지름, 비행 시간, 화면 모델, 탄창 | `ProjectileData` (ScriptableObject, `AttackEntry.projectile`이 참조) |
| 투척 발사·비행 | 발사, 서버 판정, 화면 표시 RPC | `PlayerProjectileLauncher` (GamePlay) |
| 광선 DataSet | 쏘는 시간, 사거리, 굵기, 피해 간격·데미지, 밀려남·반동, 카메라 감속, 화면 선 | `BeamData` (ScriptableObject, `AttackEntry.beam`이 참조) |
| 광선 발사 | 시간 관리, 간격마다 판정, 밀려남, 화면 표시 | `PlayerBeamCaster` (GamePlay) |
| 궤적 판정 공용 계산 | 막힘, Player 접촉, t 순서 적용 | `AttackResolver` (static, 근접과 투사체가 같이 씀) |
| 탄창 | 남은 수, 재장전, 버리기 | `PlayerWeaponHolder` (`magazineAmmo`, `reserveAmmo`, `StartReload`, `Discard`) |
| 에너지, 쿨타임, 장착 위치 | 에너지 무기의 남은 양, 칸별 쿨타임, 머리 장착 | `PlayerWeaponHolder` (`energy`, `TryConsumeShot`, `DrainEnergy`, `GetCooldownRemaining`, `CurrentMountSlot`) |
| 콤보 탈출, 시작 무적, 왼손 모델 | 지상 콤보 중 특수로 빠져나가기, 공격 시작 무적, 양손 무기 | `PlayerActionGate.CanCancelCombo`, `Player.ApplyInvincible`, `PlayerWeapon.leftHandModel` |
| AMMO 표시 | 무기 정보 UI의 남은 수 문자열 | `PlayerWeaponHolder.AmmoText`, `AmmoChanged` (`IReadOnlyWeaponDisplayData`) |
| 무기 표시 데이터 (UI) | 장착 무기의 이름, 아이콘, 변경 이벤트 | `PlayerWeaponHolder` (`IReadOnlyWeaponDisplayData` 구현) |
| 행동 가능 여부 | 서버에서 Player가 공격, 점프, 회전, 상호작용, 이동을 할 수 있는지 판단 | `PlayerActionGate` (GamePlay) |
| Animation Event 수신 | 공격 시작·종료 신호 전달 | `PlayerAnimator` (`Y Bot (1)`, `OnStartAttackTracking`, `OnStopAttackTracking` → `AttackTracker`) |
| `ColliderDetectorSystem` | 충돌 대상 탐색 | Player: `DetectSystem` (피격 대상 `IHurtTarget` 목록만, Scene 싱글톤). 막는 오브젝트: `AttackTracker`의 물리 질의 (`blockLayerMask` = `Wall`) |
| 막는 오브젝트 | 공격을 막음 (벽 뒤는 못 때림), 부서지는 것은 피해를 받음 | `Wall` 레이어의 Collider. 부서지면 `IDamageable` 구현 (아직 없음) |
| `Player.Hited()` | 피격 요청을 받아 `HurtBoxManager`에 전달, 부위가 맞았는지 반환 | `Player.TryGetContact` (판정만, 무적이면 접촉 없음), `Player.ApplyHit` (피해, 경직 판정, 반응) (`IHurtTarget` 구현) |
| 경직 판정 | 경직치와 저항치 비교, 경직·무적 시간 계산 | `Player.ApplyHit`·`GetStunTime`, 저항치는 `PlayerWeaponHolder.CurrentStaggerResistance` (2026-12-26) |
| 피격 반응 | 경직, 피격 무적, `Hit` Trigger와 공격 취소, 넉백, 사망 시 Animator `IsDead` | `Player.OnHitApplied`, `OnHealthChangedServer` → `PlayerAnimator.PlayHit(경직 시간)`, `SetDead`, `PlayerMovement.ApplyKnockback` |
| 피격 테스트 (테스트 전용) | 혼자서 피격 반응과 피격 수치 확인 | `PlayerHitTest` (Root, H) |
| `HurtBoxManager` | 피격 부위 관리 및 최종 피격 부위 판정 | `PlayerHurtBoxManager.TryGetContact` (궤적을 따라 가장 먼저 닿은 부위) |
| `HeadHurtBox` / `BodyHurtBox` / `LegHurtBox` | 신체 부위별 가상 피격 영역 제공 | `PlayerHurtBox` (부위 15개, 가상 캡슐, `TryGetEntry`) |

---

# 설계 결정

## 서버 권위 판정

- 클라이언트는 공격 요청만 전송한다.
- 서버가 공격 가능 여부를 검증한다.
- 서버가 타격 판정을 수행한다.
- 클라이언트가 계산한 타격 결과를 서버의 최종 판정으로 사용하지 않는다.

## 공격 궤적과 피격 부위 판정의 분리

- 공격 측(`AttackTracker`)은 공격 궤적을 따라가며 판정을 요청한다.
- 대상의 `HurtBoxManager`는 궤적이 어느 신체 부위에 해당하는지 판정한다.
- 공격 측이 각 신체 부위의 내부 판정 로직을 직접 관리하지 않는다.

이 분리를 통해 무기별 공격 판정과 캐릭터별 피격 부위 판정의 책임을 구분한다.

## 공격 판정 추적은 Player의 `AttackTracker`가 한다 (리팩토링 2단계)

- 이전에는 무기(원본 `DummyPlayerDefaultWeapon`)가 추적 코드를 가졌다. 맨손 공격, 왼손 공격, 발차기도 무기 오브젝트가 판정 기준 Transform만 바꿔 가며 추적했다.
- 지금은 추적을 Player 시스템(`AttackTracker`, GamePlay)으로 옮겼다. 무기 Prefab은 판정 코드 없이 데이터(`PlayerWeapon`의 DataSet, `AttackTrackPoint`의 판정 모양)만 갖는다.
- **이유:** 몸 부위 공격과 무기 공격이 같은 경로(`AttackTrackPoint` 하나를 따라가는 추적)를 쓴다. 맨손은 판정 모양이 없는 무기가 되고, 오른손 부위(`RightHand`)가 추가되었다. 판정 계산식, 한 번만 맞기, 자기 자신 제외는 이전과 같다.
- 무기 공통 인터페이스(`IPlayerWeapon`)는 구현이 하나뿐이고 추적이 빠져 남는 역할이 없어 지웠다.
- 다른 담당(Ruler, Pickup, UI)은 Holder와 무기 Prefab만 보므로 영향이 없다. Animator 이벤트 이름도 그대로이다.

## HurtBox 판정 구조

공격 궤적이 지나가면, 피격 대상의 판정 질의(`TryGetContact`)를 거쳐 연산 책임이 `HurtBoxManager`로 인계되고, 부위를 고른 뒤 데미지를 계산하는 형태로 의도된 구조이다. 부위별 HurtBox는 Collider 없이 본을 따라가는 가상 영역(캡슐)이다. Player 후보 탐색은 Root Collider가 아니라 피격 대상 목록으로 한다(Root Collider는 몸 충돌만 맡는다).

## 피격 판정 재설계: 가장 먼저 닿은 부위, 막는 오브젝트 (2026-12-24)

사용자와 함께 정한 설계이다. 계기는 두 가지였다. 부위 선택이 목록 순서로 결정되는 문제(가장 치명적), 그리고 필드 오브젝트(벽 뒤의 상대는 때릴 수 없어야 한다)이다.

- **부위 선택 기준: 궤적을 따라 겉면에 닿을 때까지의 거리(t).** 처음 의도("먼저 맞은 부위")는 맞았지만, 당시에는 맞은 시각을 잴 방법이 없어 판정 시작 시각(`AttackTimer`)으로 대신했다. 그래서 실제로는 목록 순서로 결정되었다. 시작점에서 부위 **중심까지의 직선 거리**로 고르는 방식은 택하지 않았다. 큰 부위는 중심이 멀어도 겉면이 가깝고, 궤적 옆에 비껴 있는 부위도 가깝게 쳐지기 때문이다. 판정 점마다 이동 거리가 다르므로, 각 점의 이동 거리로 나눈 비율(t)로 비교한다.
- **같은 프레임 안에서만 비교한다.** 대상이 맞으면 그 공격에서는 다시 판정하지 않으므로(맞은 대상 목록), "무엇이 먼저였나"는 항상 한 프레임 안의 문제이다.
- **부위 영역은 겹치지 않게 배치한다 (규칙).** t는 부위 영역의 겉면에 처음 닿은 시점이라, 영역이 겹치면 겉이 넓은(바깥으로 더 나온) 부위가 항상 먼저 닿는다. 예를 들어 이전 몸통 구(반지름 0.33)는 판정 두께를 더하면 목 근처에서 머리 구와 겹쳐, 목 높이 공격이 몸통으로 갈 수 있었다. 우선순위(머리 > 몸통)나 깊이(가장 많이 파고든 부위) 기준도 검토했으나, "먼저 맞은 부위"라는 의도를 지키는 것은 겹치지 않게 만드는 방식뿐이라 이 규칙을 택했다. 부위 15개(2026-12-24)는 이 규칙으로 배치했다.
- **판정 점 보간:** 판정은 판정 점이 지나간 선마다 두께를 입혀 계산하므로, 점 사이 면은 보지 않는다. 부위를 세밀하게 나누면 작은 부위가 점 사이로 빠질 수 있어 점 사이를 채운다(위 3번의 5).
- **막는 오브젝트는 등록하지 않고 물리 질의로 찾는다 (A안).** 상위 시스템에 Flag를 단 오브젝트를 등록하는 방식은 안 부서지는 벽까지 감시해야 해서 택하지 않았다(사용자 의견). 오브젝트는 애니메이션이 없어 Collider를 판정 영역으로 써도 된다.
- **Player 부위도 Collider로 바꾸는 방식(B안)은 택하지 않았다.** 부위마다 Trigger Collider를 두고 Tracker가 물리 질의 하나로 Player와 오브젝트를 함께 찾는 방식이다. 목록이 없어지고 박스 모양도 엔진이 계산해 준다. 하지만 부위를 캡슐로 하기로 해(사용자 결정) 직접 계산이 어렵지 않고, 지금 구조(가상 부위, Manager, 목록)를 살릴 수 있어 A안으로 했다. 예전에 부위 Collider를 기각한 이유는 Trigger Enter를 세분화하면 콜백이 흩어져 읽기 어렵다는 것이었다.
- **막혔을 때는 이번 공격의 판정을 끝낸다 (B안, 사용자 결정).** 판정 점 하나라도 막히면 무기 전체가 그 시점에서 막힌다. 막힌 판정 점만 그 뒤를 못 치게 하는 방식(A안)은 끝은 벽에 막히고 손잡이는 상대에 닿는 경우가 생겨 택하지 않았다. 나중에 "벽에 튕기는 반응"을 붙일 자리이기도 하다.
- **벽과 Player의 t가 같으면 막힘이 먼저이다.** "벽 뒤는 못 때린다"를 지키는 쪽이다(사용자 승인).
- **로직 검수 (에디터, 2026-12-24):** 임시 오브젝트로 계산을 검수했다. 길이 0 캡슐과 이전 구 판정의 맞음/빗나감 일치(무작위 20,000건, 불일치 0), 캡슐 진입 t와 촘촘한 표본 비교(3,000건, 최대 오차 0.00005), 목록 순서와 다르게 먼저 닿은 부위 선택, 캡슐 몸통이 먼저 닿는 경우, 시작부터 두 부위 안에 있을 때 깊은 부위 선택, 보간 전에는 빠지던 점 사이의 작은 부위가 보간 후 맞음, 벽 앞·뒤 순서, `Ground` 레이어 무시, 시작부터 벽 안일 때 t = 0을 확인했다. Play 모드 확인은 아래 "미검증 항목"이다.

## 맞았을 때만 처리함으로 표시

한 공격에서 같은 대상에 피해를 한 번만 주되, 부위가 실제로 맞았을 때만 처리함 목록에 넣는다. 이전에는 후보에 들어온 순간 목록에 넣어, 첫 접촉 프레임에 부위를 놓치면 그 공격 전체가 판정되지 않았다. 중복 처리는 '한 번의 공격'(추적 구간)을 아는 `AttackTracker`가 맡는다.

## 피해 처리 주체는 피격 대상

공격 받은 주체가 피해 처리를 한다. 공격 측은 피해에 필요한 정보를 `DamageTax`로 전달하고, 피격 대상(`PlayerHurtBox.ApplyDamage` → `Player.SetHealth`)이 HP를 변경한다. 피격 반응(경직 판정, 경직, 무적, 넉백)도 피격 대상인 `Player`가 시작한다.

## 매치 상태 검사는 공격 가능 여부 검사 단계에서 한다

매치가 진행 중이 아닐 때(대기 중, 종료 후) 공격을 막는 검사는 서버의 `AttackEvent`(와 `SpecialAttackEvent`) 검사 단계에 둔다. 공격 조건(매치 상태, 이후의 Animator 조건)이 한곳에 모이고, 서버 권위 원칙과도 맞는다. Combat은 `GameMatchRuler`의 상태를 읽기만 한다. 공격만 막고 이동과 점프는 막지 않는다. 설계 이유는 `GameMatchRuler.md`에 기록되어 있다.

## 무기는 Prefab, 장착은 무기 ID로 동기화

- 무기는 모델, 데이터(DataSet), 판정 모양을 가진 하나의 Prefab이다(사용자 결정).
- SO DataSet을 만들어 Prefab에 넣고, 그 값으로 공격 클립 교체와 공격 준비를 하는 구조이다. 아래 "무기 DataSet은 생성 시 읽고, 동기화하지 않는다"를 참고한다.
- NGO는 NetworkObject를 본(Bone) 아래에 Parent로 둘 수 없다. 그래서 무기를 네트워크 오브젝트로 만들지 않고, 각 머신이 같은 목록에서 일반 오브젝트로 생성한다. 동기화하는 것은 무기 ID 하나이다. 이는 `InteractionSystem.md`에 처음 기록한 "무기 ID로 동기화" 방향과 같다. 필드의 Pickup만 `NetworkObject`이다.
- 타격 판정은 서버의 `AttackTracker`만 하고, 클라이언트의 무기 인스턴스는 보이기용이다.
- 상대 화면에서도 무기에 맞는 공격 모션이 보여야 하므로, 공격 클립 교체는 모든 머신에서 한다.

## 무기 DataSet은 생성 시 읽고, 동기화하지 않는다

- 무기는 Scene에 등장할 때(생성 시) DataSet으로 초기화한다(사용자 의도). Holder의 `ApplyWeapon`이 그 시점이다.
- DataSet은 빌드에 포함된 에셋이라 모든 머신에서 같다. Holder는 무기 ID 하나만 동기화하고, 각 머신은 같은 Prefab을 생성하며, 그 Prefab의 같은 DataSet을 읽는다. 그래서 DataSet 값은 네트워크로 보내지 않아도 된다.
- 실행 중 바뀌는 값(이후의 내구도 등)은 DataSet이나 무기에 두지 않고 Holder(`NetworkBehaviour`)에 둔다. 무기는 네트워크 오브젝트가 아니기 때문이다.
- 판정 점과 depth는 무기 Prefab의 `AttackTrackPoint`에 두고, 사용자가 Gizmo로 무기마다 설정한다(사용자 결정).

## 무기 Prefab의 루트 회전은 0으로 둔다

- 무기는 `RWeaponSlot` 아래에 Prefab의 로컬 위치와 회전을 그대로 유지한 채 생성된다(`Instantiate(prefab, weaponSlot, false)`).
- 처음에는 무기 Prefab 루트의 회전이 (0, 0, 270)이라, 교체 구조로 바꾼 뒤 무기가 땅을 향했다(사용자 확인). 그 전에는 Player Prefab 안의 무기 인스턴스가 회전을 (0, 0, 0)으로 덮어쓰고 있어 문제가 드러나지 않았다.
- 무기 Prefab의 루트 회전을 (0, 0, 0)으로 저장해 해결했고, 이전과 같은 방향으로 나오는 것을 사용자가 확인했다. 새 무기 Prefab 3개도 루트가 (0, 0, 0)이다.
- Holder가 생성 후 위치와 회전을 강제로 0으로 맞추는 방식도 검토했으나, 무기마다 쥐는 각도를 Prefab에서 다르게 줄 수 없게 되어 택하지 않았다.

## 테스트 키는 별도 컴포넌트로 둔다

- 교체 입력(Q)은 테스트용이라 `PlayerWeaponHolder`에 넣지 않고 `WeaponSwapTest`로 분리했다. RPC(`SwapWeaponRpc`)도 Bridge가 아니라 이 컴포넌트 안에 두었다.
- 무기 줍기를 Play 모드에서 확인한 뒤 `WeaponSwapTest` 컴포넌트, 스크립트, `SwapWeaponTest` Input Action을 삭제했다. 분리해 두었기 때문에 Holder와 Bridge는 바꾸지 않았다.
- 피격 테스트 키(`PlayerHitTest`, H)도 같은 방식으로 분리했다. 무기 피격 수치를 시험하려고 남겨 두었고(사용자 결정), 지울 때 컴포넌트, 스크립트, `TestHit` Action, `Player.TestHit`만 지우면 된다.

## 맨손은 무기로 둔다 (Null Object)

맨손은 "무기 없음"이 아니라 모델과 판정 모양이 없는 무기 Prefab(`UnarmedWeapon`, ID 0)이다. 매치는 맨손으로 시작하고, Player는 필드에서 무기를 줍는다(사용자 결정).

- **이유:** 코드를 바꾸지 않아도 된다. Holder는 항상 무기 하나를 들고 있으므로, Combat과 Animator에 "맨손이면" 분기가 생기지 않는다. 줍기는 `Equip(무기)`, 재시작과 내구도 소진은 `Equip(맨손)`(`ResetToDefault()`)으로 같은 경로를 쓴다.
- **택하지 않은 방식:** ID -1을 "무기 없음"으로 두고 맨손 공격을 따로 처리하는 방식. 공격, 판정, 클립 교체 로직이 두 갈래로 중복된다.
- **판정:** 맨손의 모든 공격은 몸 부위(`RightHand`, `LeftHand`, `RightFoot`, `LeftFoot`) 슬롯의 판정 모양을 쓴다. 발차기는 전신 역할(점프 공격, 지상 특수)로 재생한다.
- 맨손은 버릴 수 없다.

## 공격 중 행동 제한

공격 중에는 다른 행동을 막는다(사용자 결정). 이동은 허용하고(A안), 이후 무기별로 "공격 중 이동 가능" 여부를 두는 방향(C안)으로 확장하기로 했다. C안은 공격 항목별 `canMove`로 들어갔다(2026-12-23, 지금 콤보와 점프 공격은 켬, 지상 특수는 끔). 공격 중에는 몸의 방향을 고정한다.

- **판단 위치:** 행동 가능 여부는 `PlayerActionGate`가 판단한다(아래 "행동 가능 여부는 `PlayerActionGate` 한곳에서 판단한다").
- **공격 중 판단:** `PlayerAnimator.IsAttacking`(서버에서 읽는 속성). `PlayerActionGate`가 이 값을 읽는다. 공격 Trigger(`Attack`, `Attack2`, `Attack3`, `SpecialAttack`, `JumpAttack`, `JumpSpecial`)가 아직 소비되지 않았거나, `Base Layer` 또는 `UpperAction`의 현재 State에 Tag `"Attack"`이 있거나, Tag `"Attack"`인 State로 전환 중이면 true이다. 매번 Animator에서 읽으며, 풀리지 않고 남을 수 있는 플래그를 두지 않는다. `Attack` → `Empty` 전환(Exit Time 0.9, 0.1초)이 끝나면 false가 된다. Animator 쪽 내용은 `PlayerBlendTree.md`에 있다.
- **서버에서 막는 것:** 공격 중에 온 입력은 버리며, 공격이 끝난 뒤 실행하도록 보관하지 않는다.

| 행동 | 막는 곳 | Gate 검사 |
|---|---|---|
| 재공격 | `PlayerCombat.AttackEvent` (매치 상태 검사 다음) | `CanAttack`. 예외: 콤보 입력 구간의 다음 타(`CanComboAttack`) |
| 특수 공격 | `PlayerCombat.SpecialAttackEvent` | `CanAttack`. 예외: 콤보 입력 구간의 마무리 특수(`CanComboAttack`) |
| 점프 공격 | `PlayerCombat.AttackEvent`, `SpecialAttackEvent` (공중) | `CanAttack` |
| 점프 | `PlayerMovement.JumpEvent` | `CanJump` |
| 회전 | `PlayerMovement.ApplyRotation`, 이동 방향 변환(`moveYaw`) | `CanRotate` |
| 상호작용 (줍기 포함) | `PlayerInteraction.ServerTryInteract` | `CanInteract` |

- **`Holder.Equip`에는 검사를 넣지 않았다:** 재시작 초기화 같은 강제 변경은 공격 중에도 되어야 한다.
- **방향 고정:** `CanRotate`가 false면(공격 중, 피격 경직 중, 사망) `PlayerMovement.ApplyRotation`이 회전을 건너뛰고, 이동 방향 변환(`moveYaw`)은 카메라 yaw 대신 몸의 현재 yaw를 쓴다. 그래서 이동 방향이 Animator의 `MoveX`/`MoveY`와 맞는다. 카메라는 계속 자유롭게 돈다. 고정이 풀리면 몸이 초당 720°(`recoverTurnSpeed`)로 카메라 yaw를 향해 부드럽게 돌아간다(사용자 요청, 2026-12-22). 이전에는 한 번에 돌아갔고, 사용자가 그 동작을 확인한 뒤 이질감이 있어 바꿨다. 상세는 `ClientCamera.md`의 "회전 고정 후 복귀만 부드럽게, 평소 회전은 즉시"를 참고한다.
- **Animator Transition으로 막지 않은 이유:** 콤보 공격은 `UpperAction` Layer, 점프와 이동은 `Base Layer`에 있어 Transition 조건으로 다른 Layer를 막을 수 없다. 점프 힘과 무기 교체는 Animator 밖에서 일어난다. `PlayerBlendTree.md`의 "State 간 배타 관계는 코드에서 Trigger를 보내기 전에 막는다" 규칙과 맞다.
- **Play 모드 확인(사용자):** 공격 연타 시 한 번만 나가고, 공격 중 점프와 E가 무시되며, 몸 방향이 고정되고, 공격하며 걸을 수 있다. Gate 도입 후에도 공격 중 제한은 그대로이다. 공격이 끝나면 몸이 카메라 방향으로 돌아간다(즉시 방식일 때 확인).

## 행동 가능 여부는 `PlayerActionGate` 한곳에서 판단한다

`ClaudeScript.PlayerActionGate`(`Assets/Scripts/Player/Claude/PlayerActionGate.cs`, `MonoBehaviour`, GamePlay에 있음)가 서버에서 Player가 행동할 수 있는지 답한다.

- **필드:** `player`(Root의 `Player`), `blendAnimator`(`Y Bot (1)`의 `PlayerAnimator`), `weaponHolder`(GamePlay의 `PlayerWeaponHolder`, 현재 공격의 `canMove`).
- **`IsDead`:** HP가 0 이하이면 true이다. HP는 기존 데이터로 읽는다.
- **`IsHitReacting`:** 피격 경직 중이면 true이다. `Player.IsHitStunned`(경직 시간만, 피격 무적의 0.1초 연장은 포함하지 않음)와 `Player.IsStunned`를 읽는다(위 "피격 반응").
- **규칙:** 사망 중이거나 피격 경직 중이면 공격, 점프, 회전, 상호작용, 이동을 모두 막는다(사용자 결정: HP 0이면 모든 행동 불가, 피격 중 이동 불가). 공격 중이면 이동만 그 공격의 `canMove`에 따라 허용한다.

| 속성 | 사망 중 | 피격 경직 중 | 공격 중 | 사용하는 곳 |
|---|---|---|---|---|
| `CanAttack` | 불가 | 불가 | 불가 | `PlayerCombat.AttackEvent` (콤보 1타, 점프 일반), `SpecialAttackEvent` (지상 특수, 점프 특수) |
| `CanComboAttack` | 불가 | 불가 | 콤보 입력 구간에서만 가능 | `PlayerCombat.AttackEvent` (콤보 다음 타), `SpecialAttackEvent` (마무리 특수) |
| `CanJump` | 불가 | 불가 | 불가 | `PlayerMovement.JumpEvent` |
| `CanInteract` | 불가 | 불가 | 불가 | `PlayerInteraction.ServerTryInteract` |
| `CanRotate` | 불가 | 불가 | 불가 | `PlayerMovement.ApplyRotation`, 이동 방향 변환(`moveYaw`) |
| `CanMove` | 불가 | 불가 | 그 공격의 `canMove` | `PlayerMovement.FixedUpdate` |

- **이동을 막을 때:** `CanMove`가 false면 `FixedUpdate`가 `StopHorizontal()`을 호출하고 이동을 건너뛴다. 속도를 0으로 만들어 Animator가 Idle이 되고, Rigidbody의 수평 속도를 0으로 한다. 수직 속도는 유지한다. 피격 경직 중이면 그 뒤에 넉백 속도를 적용한다.
- **재시작:** Ruler가 HP를 되돌리면 `IsDead`는 자동으로 false가 된다. Ruler가 없는 SampleScene에서는 HP가 0이 되면 되돌릴 방법이 없어, 그 Player는 다시 접속할 때까지 행동할 수 없다.
- **이유:** 사망, 공격 중, 피격 경직처럼 조건이 늘어나면 각 행동의 검사 위치마다 조건이 늘어난다. 조건을 Gate 한곳에 모으고 각 위치는 Gate에 묻기만 한다(사용자 결정: 각 위치에 검사를 추가하는 방식 대신 Gate 방식). 피격 경직을 추가할 때 Combat, Movement, PlayerInteraction은 바꾸지 않았다.
- **Play 모드 확인(사용자):** 사망한 Player는 이동, 회전, 점프, 공격, 줍기를 할 수 없다. 재시작 후에는 정상으로 행동한다. 공격 중 제한은 바뀌지 않았다.

---

# 확정/미확정 사항

| 항목 | 상태 |
|---|---|
| 공격 RPC 및 서버 권위 처리 | 설계 방향 결정 |
| 공격 궤적 Sweep 판정 | 구현 및 테스트 완료 (설계 문서 기준). 리팩토링 2단계에서 `AttackTracker`로 옮김 |
| Player/무기 리팩토링 (3단계) | 완료(2026-12-23 ~ 24, 컴파일 오류 0건). SampleScene Play 모드에서 원본과 같은 동작 확인(사용자, 2026-12-24). Title → ProtoField 흐름은 다시 확인하지 않음 |
| 단일 HurtBox와 부위별 가상 영역 | 부위별 가상 캡슐로 구현(2026-12-24, 부위 15개). 에디터 검수 완료, Play 모드에서 확인(사용자, 2026-12-24, 다각도 테스트) |
| 부위 선택 기준 | 궤적을 따라 가장 먼저 닿은 부위(t) 구현(2026-12-24). Play 모드에서 확인(사용자, 2026-12-24). 무기 애니메이션에 따른 궤적 표시(`drawDebug`)도 확인 |
| 막는 오브젝트 | `Wall` 레이어 Collider에 막히면 이번 공격 판정 종료(B안) 구현(2026-12-24). Blocked를 Play 모드에서 확인(사용자, 2026-12-24). 부서지는 오브젝트(`IDamageable`)는 아직 없다 |
| 투척 무기 (돌멩이) | 구현(2026-12-25). 포물선 투사체, 조준 pitch 동기화, 탄창·자동 재장전·R 재장전, 다 쓰면 버리기, 같은 무기 다시 줍기. 에디터 로직 검수 완료, Play 모드 미확인. 모델과 클립은 임시 |
| 양손 망치 | 구현(2026-12-25). 감속, 공격별 넉백, 돌진과 벽 경직(무적 없음), 착지 충격파(범위 판정). 에디터 로직 검수 완료, Play 모드 미확인. 모델과 일반 공격 외 클립은 임시 |
| 피격 부위 반환 | 구현 및 테스트 완료 (설계 문서 기준) |
| 공격 가능 여부 검사 | 매치 상태 검사와 행동 가능 여부 검사(`PlayerActionGate.CanAttack`: 사망, 피격 경직, 공격 중) 구현. 공격 중 차단, 사망 중 차단, 매치 대기 중·종료 후 차단 모두 Play 모드에서 확인(사용자, 리팩토링 전. 매치 상태 검사는 Ruler가 있던 시점의 SampleScene에서 확인). 피격 경직 중 차단은 미확인 |
| 공격 중 행동 제한 | 재공격, 점프, 상호작용 차단과 방향 고정 구현, Play 모드에서 확인(사용자). 이동은 공격 항목별 `canMove`(C안 방향)로 정한다 |
| 회전 고정 후 복귀 | 즉시 복귀를 Play 모드에서 확인(사용자). 이후 부드러운 복귀(720°/s)로 변경, 따로 확인하지 않음 |
| 사망 중 행동 제한 | `PlayerActionGate`로 공격, 점프, 회전, 상호작용, 이동 차단 구현, Play 모드에서 확인(사용자). 재시작 후 정상 행동 확인 |
| 무기 교체 구조 | 구현. 공격 모션 교체, 무기 방향, Client에서 교체한 무기가 Host 화면에도 보이는 것을 Play 모드에서 확인(사용자). 재시작 시 맨손으로 돌아가는 것도 확인(사용자, 리팩토링 전). Prefab 방식. 교체 경로는 줍기와 재시작(`ResetToDefault`)뿐이다(테스트 교체 키 삭제) |
| 무기 DataSet | 구현(콤보 공격 목록, 지상 특수, 점프 일반·특수, 공격 항목별 부위·`canMove`, 경직 값, 표시 이름, 아이콘). 세 무기 모두 에셋 연결. 대체 경로 없음(DataSet 필수). 맨손 데미지 10 확인(사용자, 리팩토링 전) |
| 콤보 공격과 특수 공격 | 구현(2026-12-23). 좌클릭 최대 3타, 우클릭 특수 공격, 맨손 오른손 → 왼손 콤보. Animator 쪽은 Animator 담당이 적용. 맨손 2타 연결과 배트 1타 제한은 Play 모드에서 확인(사용자, 리팩토링 전·후). 콤보 입력 시간은 공통 값 `comboInputTime`(0.2초) |
| 점프 공격과 전신 지상 특수 | 구현(2026-12-23). 맨손 점프 발차기 2종 Play 모드에서 확인(사용자, 2026-12-24). 지상 특수는 클립이 없어 미확인 |
| 무기 정보 표시 (UI) | 무기 쪽 구현(`PlayerWeaponHolder`의 표시 데이터). UI 연결은 UI 담당에게 요청(아직 연결 없음) |
| 맨손 (ID 0) | 구현. 모델과 판정 모양이 없는 무기, 몸 부위로만 친다(1타 `RightHand`, 2타 `LeftHand`, 점프 `RightFoot`/`LeftFoot`). 재시작 시 맨손으로 돌아가는 것, 맨손 타격 데미지 10을 확인(사용자, 리팩토링 전) |
| 오른손 판정 위치 | `RWeaponSlot`의 `AttackTrackPoint`(사용자 결정: A안, 이후 양손 무기 대비) |
| 무기 줍기 | 구현. 주운 무기가 장착되고 Pickup이 사라지는 것, 재시작 후 다시 줍는 것을 Play 모드에서 확인(사용자). 리팩토링 후 SampleScene에서 줍기 확인. 같은 무기 다시 줍기를 허용하도록 바꿈(2026-12-25, Play 모드 미확인). `InteractionSystem.md` |
| 데미지 적용 흐름 | 결정. 피격 대상이 처리하고, `DamageTax`로 정보를 전달한다 |
| `DamageTax`에 담을 정보 | 데미지, 넉백, 경직치, 공격 종류, 투사체 방향, 공격자, 무기 ID와 칸 (2026-12-26) |
| 데미지 계산 방식 | 현재 구현은 `기본 대미지 × 부위 계수`(부위 15개 모두 계수 1.0). 확정 여부 미확인 |
| HitReaction 처리 | 구현(2026-12-22). 2026-12-26 경직 규칙으로 바꿈: 경직치 ≥ 저항치이면 경직(0.5 ~ 1.5초), 피격 무적(경직 + 0.1초), `Hit` Trigger(`HitSpeed`로 길이 맞춤)와 공격 취소, 넉백. 아니면 데미지와 넉백만. 사망 시 Animator `IsDead`. 새 규칙은 Play 모드 미확인 |
| 넉백 및 피격 경직 동기화 | 서버에서 처리. 넉백 위치는 `NetworkTransform`, 모션은 `NetworkAnimator`(`Hit`, `HitSpeed`)로 동기화된다. 경직과 무적은 서버만 알면 된다(판정과 행동 제한이 모두 서버). 원격 화면은 미확인 |

---

# 임시 구현과 알려진 약점

아래는 임시로 둔 구현과 알려진 약점이다. 정식 구현 때 다시 판단한다.

- **후보를 거르는 단계 없음:** 등록된 모든 Player에 부위 판정을 질의한다. 1:1이라 비용은 미미하다. 대상이 많아지면 Manager가 부위 전체를 감싸는 영역을 계산해 궤적이 닿지 않으면 바로 빗나감으로 처리하는 단계를 넣는다(Collider를 쓰지 않으므로 모션이 바뀌어도 몸 전체를 담는다).
- **관절의 부위 겹침:** 부위 15개는 T자 자세에서 맞닿게만 배치했지만(겹침 최대 2mm), 팔꿈치·무릎을 굽히면 관절의 끝 구가 몇 cm 파고든다. 그 자리에서는 겉이 넓은 부위가 먼저 닿는다. 영향은 관절 주변에 그친다.
- **한 프레임의 움직임을 직선·등속으로 본다:** 부위 선택과 막힘 순서의 t는 "프레임 안 순서의 근사"이다. 실제 휘두르기는 호를 그리고 속도가 변한다. 두 부위나 벽과 부위가 같은 프레임 안에 아주 가까운 시점에 걸렸을 때만 순서가 틀릴 수 있다. 프레임이 낮고 휘두르기가 빠르면 호의 안쪽을 가로질러 바깥쪽 끝에 걸친 부위를 놓칠 수도 있다(한 프레임을 여러 단계로 나눠 보는 것은 실제로 놓치는 게 보일 때 다룬다).
- **맞는 쪽의 움직임은 계산하지 않는다:** 부위는 현재 프레임 위치에 멈춰 있는 것으로 계산한다. 맞는 사람이 그 프레임 동안 움직인 양(숙이기, 돌기)은 반영되지 않는다. 필요해지면 부위의 이전 프레임 위치를 기억해 상대 이동으로 같은 식을 쓴다(이전 위치를 모든 판정 뒤에 기록해야 하는 실행 순서 문제가 있다).
- **움직이는 막는 오브젝트:** 막는 오브젝트는 정적이라고 보고 `Physics.SyncTransforms`를 부르지 않는다. 판정 중에 코드나 애니메이션으로 움직이는 오브젝트를 막는 레이어에 두면, 물리 질의가 이전 위치를 볼 수 있다.
- **조준점과 카메라 당김:** 서버는 카메라 기본 오프셋으로 조준점을 계산한다. 카메라가 벽에 당겨진 상태에서는 화면의 조준점과 몇 cm 어긋날 수 있다. 또 yaw/pitch는 계속 동기화되는 값이라, 발사 순간의 값이 오너 화면보다 왕복 지연만큼 늦다. 조준 거리 Ray(2026-12-27)도 이 기본 위치에서 쏘므로, 벽에 등을 대면 그 벽에 먼저 맞아 보정이 적용되지 않는다(위 "조준 거리: 카메라 정중앙 Ray").
- **투사체 화면 표시의 어긋남:** 각 화면은 같은 포물선을 그리지만, 끝 RPC가 도착할 때까지 조금 더 날아가거나(맞는 순간 몇 cm 앞에서 사라짐), RPC 지연만큼 늦게 나타날 수 있다(B 방식의 알려진 비용).
- **한 무기 = 탄창 하나:** 한 무기 안에 투척 공격이 여럿이면 탄창 하나를 같이 쓰고, 칸 순서로 처음 찾은 투척 DataSet의 탄창 값을 쓴다. 공격마다 탄창이 따로 필요해지면 다시 정한다.
- **Combat의 Ruler 참조:** `AttackEvent`, `SpecialAttackEvent`가 Scene 싱글톤 `GameMatchRuler.Instance`로 상태를 읽는다. 임시 참조이며, Player 참조 구조를 정리할 때 함께 바꾼다.
- **스폰 직후 사망 판정:** 스폰 직후 서버가 HP를 초기화하기 전에는 HP가 0이라, `PlayerActionGate`가 잠깐 사망으로 판단한다. 체감되지 않는다. Animator의 `IsDead`는 HP 변화로만 바뀌므로 이때 사망 State로 들어가지 않는다. 필요하면 Gate도 "데이터 초기화 후에만 사망 판단"으로 바꿀 수 있다.
- **몸 부위 판정은 무기 scale을 따르지 않는다:** `RightHand`, `LeftHand`, 발 부위는 슬롯의 `AttackTrackPoint`를 쓰므로 무기 Prefab의 모양과 scale이 반영되지 않는다. 배트 같은 무기에서 부위를 `RightHand`로 두면 배트가 아니라 손 위치로 판정된다. 무기로 치는 공격은 부위를 `Weapon`으로 둔다.
- **판정 모양이 없는 공격:** 부위에 맞는 `AttackTrackPoint`가 없으면(예: `Weapon` 부위인데 무기 Prefab에 `AttackTrackPoint`가 없음) Holder와 Tracker가 경고만 남기고 그 공격은 맞지 않는다. 공격 모션은 그대로 나온다.
- **`HeavyBatWeapon`의 값:** 프로젝트에 있는 무기 모델이 배트 하나뿐이고 기본 무기가 이미 쓰고 있어, 두 번째 무기는 크기(scale 1.5)로 구분했다. 손 위치와 판정 점은 대략적인 값이며, 사용자가 Play 모드에서 조정할 예정이다.
- **두 배트의 데미지가 같음:** 테스트를 위해 배트(`BatWeapon`, 원본 `DummyDefaultWeapon`)의 데미지도 50으로 바꿨다(사용자 결정). 지금은 두 배트가 크기와 공격 모션으로만 구분된다.
- **피격 모션 속도:** 경직 시간이 공격마다 달라져 `HitSpeed`로 `Hit` 모션 길이를 맞춘다(2026-12-26). 0.5초 경직은 2.25배속이라 짧은 움찔로 보인다. 거슬리면 Animator 담당 요청서의 "다음에 넓힐 때"(짧은 경직은 원래 속도로 재생하다 끊는 방식)를 검토한다. `Hit` 클립을 바꾸면(길이가 1초가 아니면) 1.0일 때의 시간이 달라진다(`claude/HitStunMotionRequest.md`). `HitSpeed`는 `Hit` Trigger와 따로 동기화되어, 다른 화면에서는 첫 한 틱 정도 이전 속도로 재생될 수 있다.
- **경직 저항은 마지막으로 준비한 공격 기준:** 공격 중인지는 Animator(`IsAttacking`)로 보고, 배율은 Holder가 마지막으로 준비한 칸의 값이다. 공격 모션이 끝나 `Empty`로 빠지는 전환(0.1초) 중에도 공격 중으로 친다.
- **피격 테스트 키:** `PlayerHitTest`(H)와 `Player.TestHit`은 테스트 전용이다. 무기 피격 수치 시험용으로 남겨 두었다(사용자 결정). 경직 판정 없이 항상 1초 경직이다. 출시 전에 지운다(위 "피격 반응").

---

# 확인된 사항

아래는 사용자가 Play 모드에서 확인한 내용이다.

- **리팩토링 후 동작 (2026-12-24):** 리팩토링 1~3단계 후 SampleScene에서 새 Player가 원본과 같이 동작한다. 맨손 2타 콤보, 배트·헤비배트 공격, 맨손 점프 발차기, 테스트 키 H 피격, 무기 줍기를 확인했다.
- **양손 망치 (2026-12-25):** 감속, 돌진, 벽 경직, 착지 충격파 동작을 사용자가 Play 모드에서 확인했다(임시 클립일 때). 내려찍기 클립을 넣은 뒤, 늦게 누르면 망치가 내려오기 전에 충격파가 터지는 것과 본타·충격파를 두 번 맞지 않는 것을 확인했다(앞의 것은 이후 판정 끝 순간으로 고침).
- **레이저 헬멧 (2026-12-25):** 머리 장착, 직선 레이저, 광선(카메라 감속, 몸 회전, 뒤로 밀림, 반응 없는 피해), 점프 특수 반동과 쿨타임, 에너지 소진 후 맨손이 모두 동작하는 것을 사용자가 Play 모드에서 확인했다(임시 클립). 이후 일반 공격 소모량 단위를 실제 양으로 바꿨다(동작은 같음). "반응 없는 피해"는 2026-12-26 경직 규칙으로 바뀌었다.
- **피격 판정 재설계 (2026-12-24):** 부위 15개의 피격 부위가 맞은 곳과 같고, `Wall` 레이어 벽에 막혀(Blocked) 벽 너머의 상대가 맞지 않는다. 다각도에서 테스트해 만족스럽다(사용자). 무기 애니메이션에 따라 궤적이 그려지는 것(`drawDebug`)도 확인했다.
- **공격 중 행동 제한:** 공격 버튼을 연타해도 공격 한 번에 한 번만 나간다. 공격 중에 점프와 E가 무시된다. 공격 중에 몸의 방향이 고정된다. 공격하면서 걸을 수 있다.
- **공격 후 정면 복귀:** 공격이 끝나면 몸이 카메라 방향으로 돌아간다(즉시 방식일 때). 이후 부드러운 복귀로 바꿨다.
- **무기 줍기:** 주운 무기가 장착되고, Pickup이 사라진다(`InteractionSystem.md`).
- **맨손 데미지:** 맨손 공격에 데미지 10이 들어간다(리팩토링 전).
- **콤보:** 맨손 1타 → 2타가 이어지고, 배트는 1타만 나간다(입력 시간을 공통 값으로 바꾸기 전, 리팩토링 후에도 맨손 2타 확인).
- **사망 중 행동 제한:** 사망한 Player는 이동, 회전, 점프, 공격, 줍기를 할 수 없다. 재시작 후에는 정상으로 행동한다.
- **피격 모션 (테스트 키):** SampleScene에서 H를 누르면 혼자서 피격 모션이 재생된다. 계속 맞아 사망하면 Ruler가 없는 SampleScene에서는 되살아나지 않는다.
- **매치 상태에 따른 공격 차단:** 매치 대기 중(1/2)과 매치 종료 후 재시작 전까지 공격이 나가지 않는다(`Attack ignored. Match state: ...`). 당시 Ruler가 있던 SampleScene에서 확인했다(`GameMatchRuler.md`, 리팩토링 전).
- **재시작 시 무기 초기화:** 재시작 후 양쪽 Player가 맨손으로 돌아가고, 다시 Pickup을 주울 수 있다(`GameMatchRuler.md`, 리팩토링 전).
- **Ruler 제거 후 SampleScene:** `GameMatchRuler`를 제거한 SampleScene에서 혼자 접속해도 공격이 나간다. Player 기능 확인용 Scene으로 쓸 수 있다(사용자 결정).

---

# 미검증 항목

아래는 코드와 에셋을 읽어서 확인한 내용이며, Play 모드에서 동작을 확인한 것은 아니다. 확인되면 이 섹션에서 지우거나 설계 결정으로 옮긴다.

- **경직 규칙 (2026-12-26):** 컴파일과 에셋 값(공격별 저항치/경직치가 `WeaponDesign.md` 표와 같음)만 확인했다. 아래는 Play 모드에서 확인할 것이다. `[Player] ... stagger power ... vs resistance ...` 로그로 판정 결과를 볼 수 있다.
  - 약한 공격(맨손 1, 돌멩이 2 등)에 맞으면 데미지와 넉백만 들어가고, 하던 공격이 끊기지 않는지 (맨손 저항치를 1로 바꿔(2026-12-27) 맨손을 든 쪽은 이 공격들에도 경직된다. 확인은 맨손이 아닌 무기를 든 쪽에서 한다)
  - 맨손 대 맨손에서 잽이 경직(0.5초)을 걸고, 콤보 2타가 1타의 피격 무적(0.6초)에 막히지 않는지 (2026-12-27)
  - 맨손 콤보 1·2타 동안 몸이 카메라를 따라 돌고(`followCamera`, 2026-12-27, 글러브와 같음), 끝난 뒤 복귀 회전 없이 바로 카메라 방향인지
  - 경직이 걸리면 경직 시간(0.5 ~ 1.5초) 동안 행동이 막히고, 그보다 0.1초 더 무적인지
  - `Hit` 모션이 경직 시간에 맞춰 끝나는지(짧은 경직의 빠른 움찔이 거슬리지 않는지)
  - 기술 중 저항치(망치 점프 특수 18, 레이저 특수 6.5 등, 2026-12-30)가 적용되는지
  - 광선(지상 특수 경직치 18)이 첫 피해에 경직시키고, 무적 동안 다음 피해가 막히는지
  - 벽 경직(망치 돌진)이 이전과 같이 1초인지
- **배트 야구공 치기·내구도 (2026-12-26):** 컴파일과 에셋 값만 확인했다. 아래는 Play 모드에서 확인할 것이다.
  - 우클릭하면 몸 오른쪽 앞에 흰 공이 뜨고, 배트가 치는 순간 조준점 방향으로 날아가는지. 공 자리가 배트와 맞는지(`Baseball_Projectile.strikeBallOffset`에서 조정)
  - 휘두르기(20)와 공(15)이 따로 맞는지, 공은 경직치 5로 맨손·돌멩이·레이저 헬멧만 경직시키는지
  - AMMO 칸 `1/5 [100%]`, 6발을 다 쓰면 배트는 남고 우클릭만 막히는지
  - 치기 전에 맞으면 공이 사라지는지
  - 망치·배트 내구도가 줄고 0이면 맨손으로 돌아가는지
  - 상대 화면에서도 떠 있는 공과 날아가는 공이 보이는지
  - 휘두른 뒤(1.50초) 배트가 왼손으로 넘어가 왼손을 따라가고, 공격이 끝나거나 맞아서 끊기면 오른손으로 돌아오는지(상대 화면 포함)
  - 차지 이펙트가 누른 순간부터 휘두르기 전까지 배트 끝에 나오는지, 휘두를 때 베기, 맞으면 `FX_Hit_Heavy`(휘두르기·야구공 모두)가 나오는지. 지름 0.15 m로 키운 공 크기가 괜찮은지
- **리팩토링 후 Title → ProtoField 흐름:** 리팩토링 후에는 SampleScene에서만 확인했다. ProtoField에서의 입장, 매치 시작, 줍기, HP Bar, 재시작(HP, 맨손, 위치)과 원격 Client 화면은 다시 확인하지 않았다(`claude/PlayerRefactor.md`의 확인 목록).
- **공격 클립 애니메이션 이벤트:** 세 무기와 맨손 점프 클립의 판정 시점(위 표)이 모션과 맞는지, 짧아진 판정 구간으로도 맞히기가 괜찮은지 따로 확인하지 않았다. 사용자가 플레이하며 조정한다. 공격이 맞지 않는다는 보고가 있으면 먼저 FBX Import 설정의 이벤트와 `[AttackTracker]`, `[PlayerWeaponHolder]` 경고 로그를 확인한다.
- **지상 특수 공격:** 세 무기 모두 클립이 없어 확인하지 않았다. 확인 목록은 `claude/JumpAndSpecialAttackRequest.md`의 "확인 목록"이다. 발차기 판정 점(정강이~발끝)이 적당한지도 본다.
- **콤보 공격과 특수 공격 세부:** 아래는 따로 확인하지 않았다.
  - 2타가 끝나면 `Empty`로 돌아가 상체가 걷기를 따라가는지(Weight 0 복귀)
  - 맨손 2타(왼손 잽)가 왼손 판정으로 맞는지
  - 특수 공격이 없는 무기에서 우클릭이 무시되는지(지금은 모든 무기)
  - 콤보 도중 피격되면 공격이 끊기고, 다음 좌클릭이 1타부터 시작하는지
  - 무기를 바꾼 뒤 이전 무기의 2·3타가 나오지 않는지
  - 원격 Client 화면에서도 같은 타가 재생되는지
  - 콤보 입력 시간(`comboInputTime`, 처음 0.2초)이 적당한지. 사용자가 조절한다
- **배트 데미지:** 배트 14(2026-12-26), 헤비배트 50이 실제로 들어가는지 수치로 확인하지 않았다. (맨손 10은 확인됨) 테스트 키 H(`testDamage`)와 함께 피격 수치를 시험할 때 확인한다.
- **부드러운 복귀 회전:** 공격, 피격 경직이 끝난 뒤 몸이 초당 720°로 카메라 방향으로 돌아가는지, 속도가 적절한지 따로 확인하지 않았다(`ClientCamera.md`).
- **피격 반응 세부:** 테스트 키로 피격 모션이 나오는 것만 확인되었다. 아래는 따로 확인하지 않았다.
  - 경직 동안 이동, 회전, 점프, 공격, 줍기가 막히는지
  - 피격 무적 중에 다시 맞으면(H 연타, 실제 무기 연속 공격) 무시되고, 무적이 끝난 뒤 다시 맞는지
  - 넉백(약 0.4m)이 적절한지, 실제 공격에 맞았을 때 판정 기준점 반대 방향으로 밀리는지
  - 공격 중 피격 시 공격과 판정이 끊기는지. 같은 `Hit` Trigger를 두 Layer가 쓰는 부분이다(`PlayerBlendTree.md`의 "피격·사망 주의사항" 1번)
  - 재시작 후 `IsDead`가 false로 돌아와 `Death`에서 빠져나오고, 남은 Trigger 때문에 바로 피격·점프가 나가지 않는지. 실제 플레이 흐름(Title → ProtoField)에서 확인할 예정이다(사용자)
  - 원격 클라이언트 화면에서 피격 모션과 넉백이 보이는지(Virtual Player)
- **런타임 Override Controller와 `NetworkAnimator`:** Spawn 시 `runtimeAnimatorController`를 `AnimatorOverrideController`로 바꾼다. 교체 테스트(당시 Q 교체)에서 공격 모션 교체와 다른 화면으로의 동기화에 문제는 보이지 않았다. 늦게 접속한 Client 같은 경우는 확인하지 않았다. 공격 도중의 줍기는 서버에서 막는다(`CanInteract`).
- **ProtoField에서의 매치 상태 검사:** Title → ProtoField 입장 후에도 대기 중과 종료 후에 공격이 막히는지 확인하지 않았다(`EntrySystem.md`). 매치 종료 직전에 시작한 공격은 추적이 끝까지 진행되어 종료 후에도 피해가 들어갈 수 있다(결과에는 영향 없음).
- **피격 대상 목록 방식 세부:** 대상 등록/해제, 자기 자신 제외, 맞았을 때만 처리함 표시는 따로 확인하지 않았다. 리팩토링 후 공격이 원본과 같이 동작하는 것만 확인되었다.
- **무기 교체 직후, 공격 중 피격 시 판정 취소:** `AttackTracker.StopTracking`이 무기 교체, 피격, 사망 때 호출되는 것은 코드로만 확인했다.
- **권투 글러브 (2026-12-25):** 에디터 로직 검수만 했다. 아래는 Play 모드에서 확인할 것이다. Pickup은 SampleScene의 레이저 헬멧 Pickup 오른쪽 (13.5, 1, 2.7)에 있다.
  - 장착하면 양손에 글러브(빨간 구)가 보이는지
  - 좌클릭 3타(15, 16, 18)가 오른손 → 왼손 → 오른손으로 맞는지, 치는 동안 걷지 못하고 한 타마다 앞으로 조금 나가는지
  - 우클릭 스텝이 카메라 정면으로 바로 나가는지, 콤보 도중(치는 중 포함) 눌러도 바로 빠져나가는지, 1.5초 동안 다시 안 나가는지
  - 스텝 시작 직후(0.05초) 공격이 통과하는지
  - 내구도가 콤보 2, 스텝 10씩 줄고, 0이면 공격이 끝난 뒤 맨손으로 돌아가는지
- **AMMO 칸 (2026-12-25):** UI 연결 전이라 화면에서 확인하지 않았다. 돌멩이 `1/2`, 레이저 `100%` → `99%`, 글러브 `100%` → `98%`, 그 외 `-`로 바뀌는지 UI 연결 뒤 확인한다.
- **양손 망치 내려찍기 (2026-12-25):** 아래는 Play 모드에서 확인하지 않았다. 돌진은 아직 임시 클립이다.
  - 판정 구간(0.70 ~ 0.95초)이 내려찍는 모션과 맞는지, 누운 상대가 맞는지
  - 모션이 끝날 때까지 이동 입력이 무시되고, 공중에서는 날던 방향으로 떨어지며, 착지 후 웅크림 동안 미끄러지지 않는지
  - 늦게 눌러 먼저 착지하면 망치가 바닥을 찍은 뒤에 충격파가 일어나는지
- **투척 무기 (돌멩이, 2026-12-25):** 에디터 로직 검수만 했다. 아래는 Play 모드에서 확인할 것이다.
  - SampleScene의 돌멩이 Pickup을 줍고 좌클릭으로 던지면, 조준점 방향으로 포물선을 그리며 날아가는지(유효 거리 15 m에서 조준점을 지남)
  - 상대에게 맞으면 데미지 15와 피격 반응이 들어가고 돌이 사라지는지, 벽이나 바닥에 닿으면 사라지는지
  - 상대(Client) 화면에서도 같은 궤적으로 날아가는 돌이 보이는지
  - 탄창 1이 비면 자동 재장전(0.5초) 뒤 다시 던질 수 있는지, 3번 던진 뒤 맨손으로 돌아가는지(던지는 모션이 끝난 뒤)
  - 재장전 중 좌클릭이 무시되는지, R이 탄창이 가득일 때 무시되는지
  - 공중에서 좌클릭으로도 던져지는지(같은 탄)
  - 던진 사람이 맞아도 돌이 계속 날아가고, 죽으면 날아가던 돌이 사라지는지
  - 같은 무기(돌멩이)를 들고 돌멩이 Pickup을 주우면 남은 수가 처음 값으로 돌아가는지
- **빌드 오류 가능성 (빌드 미확인):** 에디터·테스트 전용 using(`NUnit`, `UnityEditor`, `Unity.InferenceEngine`)을 런타임 스크립트에서 지웠다(사용자 요청, 2026-12-22, 리팩토링 3단계에서 새 스크립트도 정리). `Assets/Scripts/Player/Claude/`, `DetectSystem.cs`, `WeaponPickup.cs`에 이런 using이 남아 있지 않다. 실제 빌드는 하지 않았다. RPC 이름이 바뀌어(`RequestAttack` 등), 이전에 만든 빌드와는 접속되지 않는다(빌드는 아직 없음).

---

# 확장 시 고려사항

아래는 현재 구현에 포함되지 않으며, 필요해질 때 별도 작업으로 검토한다.

- **공격 가능 여부 조건:** 매치 상태 검사 다음에 `PlayerActionGate.CanAttack` 검사(사망, 피격 경직, 공격 중)가 있다. 그 외 조건이 필요해지면 `PlayerActionGate`에 추가한다.
- **공격 중 이동 (C안):** 공격 항목별 `canMove`로 들어갔다. 무기마다 콤보 중 이동을 막으려면 그 DataSet의 콤보 칸 `canMove`를 끈다. Animator 쪽 방향은 `PlayerBlendTree.md`의 "무기별 이동 중 공격 여부"에 있다.
- **피격 수치에 따른 공격 취소 (슈퍼아머):** 2026-12-26 경직 규칙(저항치·경직치 비교)으로 구현했다. 기획서 결정으로 경직치는 쌓지 않는다. 누적 방식이 필요해지면 `Player.ApplyHit`의 경직 판정 자리에 넣는다.
- **야구공 고정 경직치:** 구현함(2026-12-26, `ProjectileData.staggerPowerOverride`).
- **내구도:** Holder에 서버 쪽 내구도 값을 둔다. 실행 중 바뀌는 값이고 무기는 네트워크 오브젝트가 아니므로 무기나 DataSet이 아니라 Holder(`NetworkBehaviour`)에 둔다. 최대 내구도는 DataSet 필드 후보이다(아래). 0이 되면 `ResetToDefault()`로 맨손으로 돌아가고, Player는 다시 무기를 주우러 간다. Pickup 쪽은 바꾸지 않아도 된다. 같은 무기를 주우면 "내구도 보충"으로 바꿀 수 있다(`InteractionSystem.md`).
- **양손 무기:** 오른손 판정을 `RWeaponSlot`에 둔 것(A안)은 양손 무기를 대비한 것이다. `LWeaponSlot`은 이후 양손 무기의 왼손 장착 위치 후보이다. 지금 무기 오브젝트는 `RWeaponSlot` 하나에만 생성된다.
- **콤보와 특수 공격 확장:** 콤보 4타 이상, 공중 콤보, 공격 중 점프 같은 입력 허용, 특수 공격의 쿨타임이나 MP 소모는 이후 작업이다(`claude/WeaponAttackExtensionRequest.md`의 "나중에 검토할 것"). 콤보 4타 이상은 Animator 쪽 작업이 필요하다.
- **`DamageTax` 정보 확장:** 피격 대상에 전달할 정보를 `DamageTax`에 추가한다. 공격자 위치 등이 후보이다(지금 넉백 방향은 판정 기준점으로 정한다).
- **무기별 충돌 데이터:** 충돌 형상과 크기 등을 무기 데이터 또는 무기별 설정으로 제공하는 방향으로 논의했다. 현재는 무기 Prefab마다 `AttackTrackPoint`(`trackPoints`, `depth`, `center`)에 값이 있다. 판정 점과 depth는 DataSet으로 옮기지 않고 Prefab에 두며, 사용자가 Gizmo로 무기마다 설정한다(사용자 결정).
- **재시작 시 무기 초기화 (완료, Ruler 담당):** `PlayerWeaponHolder.ResetToDefault()`(서버 전용, 맨손 ID 0으로 되돌림)를 `GameMatchRuler`가 재시작 단계에서 참가 Player마다 호출한다(`IMatchPlayer`를 통해). Play 모드에서 확인되었다(사용자, 리팩토링 전). 재시작 후 필드의 Pickup 복구는 `FieldItemSpawner`가 맡는다(`FieldItemSpawner.md`).
- **무기 DataSet 필드 추가 후보:** 지금은 `comboAttacks`, `specialAttack`, `jumpAttack`, `jumpSpecialAttack`, 경직 값, `displayName`, `icon`이 있고, 공격 항목에 `clip`, `damage`, `part`, `canMove`, 효과·경직 칸이 있다(구현됨). 아래는 구현하지 않은 후보이다. 무기를 추가할 때 다시 정한다(사용자 결정).
  - 무기 이름: 표시 이름(`displayName`)은 UI 요청으로 추가되었다. 줍기 안내 문구의 `WeaponPickup.weaponName`도 이 값을 쓰도록 합칠지 다음 무기를 추가할 때 정한다.
  - 공격 속도 배율
- **피격 이펙트:** 없다. 이전 무기에 있던 빈 `HitEffectRpc`(MonoBehaviour라 RPC로 동작하지 않을 가능성이 있었음)는 리팩토링 2단계에서 지웠다. 필요해지면 피격 대상 쪽(`Player`, `NetworkBehaviour`)에서 이펙트를 동기화하는 방향을 검토한다.
