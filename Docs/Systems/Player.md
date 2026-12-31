# Player

> 이 문서는 Player의 구조와 현재 상태를 기록한 문서이다.
> 리팩토링(1~3단계)을 마친 실제 플레이용 Player(`Assets/Prefabs/Claude/Player.prefab`)를 기준으로 한다.
> 구조를 확장하거나 수정할 때 현재 구조와 확인 상태를 확인하는 용도로 사용한다.

---

# 개요

- **Prefab 경로:** `Assets/Prefabs/Claude/Player.prefab`
- **리팩토링 완료 (2026-12-23~24):** ProtoPlayer를 실제 Player 구조로 옮기는 리팩토링 3단계(1. 옮기기, 2. 공격 판정 분리, 3. 정리)가 끝났다. 원본 프로토타입(`DummyPlayerBlendVer1.prefab`, namespace `SettingTest`/`ClaudeTest`)은 리팩토링 중 참고용으로 두었다가, Play 확인(SampleScene, Title → ProtoField)이 끝난 뒤 2026-12-24에 지웠다. 이전 이름과 새 이름의 대응표, 단계별 변경 내용은 `claude/PlayerRefactor.md`에 있다.
- **목적:** 실제 플레이용 Player. 이동, 점프, 콤보·특수·점프 공격, 공격 판정, 피격 판정, 피격 반응, 무기 교체, 상호작용의 기본 흐름이 연결된 상태이다.
- **현재 단계:** 리팩토링된 Player 구조이다. 이 문서의 "참조 관계"는 이 구조의 기록이며, 참조 방식이 바뀌면 표를 먼저 갱신한다.
- **사용 환경:** Unity, NGO(Netcode for GameObjects), Input System. 코드 namespace는 모두 `ClaudeScript`이고, 스크립트는 `Assets/Scripts/Player/Claude/`에 있다(UTF-8). 이름 규칙은 본체 `Player`, 기능 `Player~`이다(사용자 결정).
- **권한 구조:** 서버 권한. 오너 클라이언트는 입력만 보내고, 이동, 판정, 애니메이션 값은 서버가 결정한다. `NetworkTransform`도 서버 권한이다.
- **테스트 씬:**
  - `SampleScene`(`Assets/Scenes/TestScene/SampleScene.unity`): Player 자체의 기능(점프, 새 State 추가 등)을 확인하는 공간이다. 매치 제약(`GameMatchRuler`)을 없앴고 Connection Approval도 껐다(사용자 결정). Player는 NetworkManager의 Player Prefab(`Player`)으로 생성되며, HOST/CLIENT 버튼으로 접속한다. 혼자 접속해도 공격할 수 있고, 테스트 키 H로 혼자서 피격 반응을 확인할 수 있다. 재시작이 없어 사망한 Player는 되살아나지 않는다.
  - `ProtoField`(`Assets/Scenes/Claude/ProtoField.unity`): Play 기능과 매치를 자세히 테스트하는 공간이다. Title에서 방을 만들거나 방 코드로 참가해 입장하며, Player는 `PlayerSpawner`가 스폰 위치에 생성한다(`EntrySystem.md`). Play는 Title에서 시작해야 한다. 2층 단상(`Platform_N`, `Platform_S`)과 14° 오르막(`Ramp_N`, `Ramp_S`, `Ground` 레이어)이 있다.
- **관련 문서:** 리팩토링 단계와 이름 대응표는 `claude/PlayerRefactor.md`, Animator 구조와 설계 결정은 `PlayerBlendTree.md`, 공격 요청부터 판정, 피해 처리, 피격 반응까지의 흐름은 `WeaponSystem.md`, Client 카메라와 캐릭터 정면 회전은 `ClientCamera.md`, 데이터 초기화 후의 Client/UI 초기화는 `UISystem.md`, 필드 상호작용은 `InteractionSystem.md`, 매치 참가와 승패 판정은 `GameMatchRuler.md`, 입장과 Player 생성은 `EntrySystem.md`에 기록되어 있다.

---

# 구조

## Hierarchy

```
Player (Root)
├─ GamePlay            : PlayerMovement, PlayerCombat, PlayerWeaponHolder, PlayerActionGate, AttackTracker, PlayerProjectileLauncher, PlayerBeamCaster
├─ NetworkBridge       : PlayerMovementNetworkBridge, PlayerCombatNetworkBridge, InteractionNetworkBridge
├─ Y Bot (1)           : Animator, PlayerNetworkAnimator, PlayerAnimator, UpperBodyFacingCorrector, PlayerFootstepSound (FBX 중첩 Prefab)
│   ├─ …/RightHand/RWeaponSlot : 무기 장착 위치(무기는 실행 중 PlayerWeaponHolder가 생성), 오른손 공격 판정 모양 AttackTrackPoint
│   ├─ …/Head/HeadSlot         : 머리에 쓰는 무기(레이저 헬멧)의 장착 위치이자 투사체·광선이 나가는 위치 (얼굴 앞 눈높이, 2026-12-25)
│   ├─ …/LeftHand/LWeaponSlot  : 왼손 공격 판정 모양 AttackTrackPoint (RWeaponSlot과 좌우 대칭)
│   ├─ …/RightFoot/RFootSlot   : 오른발 공격 판정 모양 AttackTrackPoint
│   └─ …/LeftFoot/LFootSlot    : 왼발 공격 판정 모양 AttackTrackPoint
├─ HurtBox             : PlayerHurtBoxManager
│   ├─ HeadHurt, ChestHurt, AbdomenHurt          : PlayerHurtBox (몸통)
│   ├─ UpperArm/ForeArm/Hand _R·_L Hurt         : PlayerHurtBox (팔, 6개)
│   └─ Thigh/Shin/Foot _R·_L Hurt               : PlayerHurtBox (다리, 6개)
└─ CameraRig           : PlayerCameraController
    └─ CameraTarget (궤도 중심, pitch)
        └─ CameraPivot (카메라 위치, Main Camera가 따라가는 지점)
```

CameraRig 관련 상세는 `ClientCamera.md`를 참고한다.

## Root 컴포넌트

| 컴포넌트 | 설정 | 역할 |
|---|---|---|
| `CapsuleCollider` | 반지름 0.35, 높이 1.8, 중심 (0, 0.9, 0), Y축, Trigger 아님 | 몸체 충돌(바닥, 벽, 다른 플레이어). Player에는 Collider가 이것 하나만 있다. 공격 판정 후보 탐색에는 쓰지 않는다(`WeaponSystem.md` 참고). 공격을 막는 `Wall` 레이어에 두지 않는다(두면 무기가 Player Capsule에 막힌다) |
| `NetworkObject` | 기본 설정 | 네트워크 오브젝트 |
| `NetworkTransform` | AuthorityMode `Server`, Interpolate 켜짐 | Transform 동기화 |
| `Rigidbody` | 중력 사용, Interpolate, Continuous | 물리 이동 |
| `NetworkRigidbody` | `UseRigidBodyForMotion` 꺼짐 | Rigidbody 네트워크 연동 |
| `PlayerInput` | Actions `PlayerInputAction`, 기본 맵 `Player`, `InvokeCSharpEvents` | 입력 |
| `Player` | `NetworkBehaviour`, `IRuntimeData`, `IHurtTarget`, `IMatchPlayer` | Player 본체. 피격 반응 값(경직 시간 계산 `baseStunTime` 0.5 / `stunPerDiff` 0.1 / `maxStunTime` 1.5, 무적 +`invincibleExtraTime` 0.1, `knockbackSpeed` 4. 2026-12-26 경직 규칙) |
| `PlayerInteraction` | `interactAngle` 30 | 상호작용 주체. 대상 트리거 진입/이탈로 후보 관리, 오너에서 활성화·입력, 서버에서 검증(행동할 수 없으면 무시, `PlayerActionGate`) (`InteractionSystem.md`) |
| `PlayerMenuInputBlocker` | - | 오너 전용. 게임 내 메뉴가 열려 있는 동안 게임 입력을 끄고(이동 멈춤, 공격·점프·상호작용·시점 차단), 커서는 카메라가 푼다. 메뉴가 없는 Scene에서는 동작하지 않는다(아래 "게임 내 메뉴") |
| `PlayerItemEffects` | - | 필드 아이템 효과(회복, 공격력 증가, 보호막). 매치/필드 담당 스크립트(`Assets/Scripts/GameSystem/Claude/Item/`). 2026-12-27 부착(`claude/ItemEffectPlayerRequest.md`). 아래 "아이템 효과" |
| `PlayerHitTest` | `testDamage` 10 | **테스트 전용.** 오너의 H 입력으로 서버가 내 Player에게 피격을 적용한다(항상 1초 경직). 무기 쪽 피격 수치를 시험하려고 남겨 둔다(사용자 결정, `WeaponSystem.md`의 "피격 반응") |

## 컴포넌트별 책임

| 컴포넌트 | 위치 | 책임 |
|---|---|---|
| `Player` | Root | HP/MP(`NetworkVariable`, 서버 쓰기), 최대 HP(`MaxHealthPoint`, DataSet 값, UI용), 점프 힘(`JumpForce`, DataSet 값), 속도와 방향 런타임 값, 하위 컴포넌트 초기화(`OnNetworkSpawn` → `InitializeComponents`), 피격 판정과 적용(`IHurtTarget`: `TryGetContact`는 판정만 하고 무적이면 접촉 없음, `ApplyHit`는 피해, 경직 판정, 반응), 경직 판정(공격의 경직치 ≥ 지금 저항치 `PlayerWeaponHolder.CurrentStaggerResistance`, 2026-12-26), 피격 반응 시작(`OnHitApplied`: 경직이면 경직·피격 무적·`Hit` Trigger, 경직이 아니어도 넉백), 서버에서 HP 변화로 Animator `IsDead` 갱신(`OnHealthChangedServer`), 경직 상태(`IsHitStunned`)와 피격 무적(`IsHitInvincible`, 경직 + 0.1초) (서버), 공격 시작 무적(`ApplyInvincible`, `IsInvincible`, 광선도 통과, 글러브 스텝 2026-12-25), 서버에서 피격 대상 목록 등록/해제, 서버에서 데이터 초기화 완료 후 `GameMatchRuler`에 매치 참가 등록, 오너에서 데이터 초기화 완료 후 `GameClient`에 로컬 Player 등록, 매치 재시작 시 HP/MP 초기화(`ResetRuntimeData`, Ruler가 호출). 범위 판정(`TryGetAreaContact`, 충격파), 공격별 넉백 세기(`DamageTax.KnockbackSpeed`), 무적 없는 경직(`ApplyStun`, `IsStunned`, 돌진이 벽에 닿았을 때) (2026-12-25) |
| `PlayerMovement` | GamePlay | Move/Jump 입력 수신(`OnMove`, `OnMoveCanceled`, `OnJump`), 서버에서 Rigidbody 속도 설정, 서버에서 카메라 yaw로 캐릭터 회전, 점프(`JumpEvent`), 접지 판정. `PlayerActionGate`에 물어 회전할 수 없으면(공격 중, 피격 경직, 사망) 회전하지 않고 풀린 뒤 부드럽게 복귀하며, 점프할 수 없으면 점프를 무시하고, 이동할 수 없으면(피격 경직, 사망, 이동 불가 공격 중) 수평으로 멈춘다. 피격 경직 중 넉백(`ApplyKnockback`). 공격 중 이동 속도 배율(`PlayerActionGate.MoveSpeedMultiplier`), 돌진(`StartAttackMove`: 이동이 막힌 공격 중에도 몸을 밀고, `Wall`에 닿으면 멈춰 알림) (2026-12-25) |
| `PlayerMovementNetworkBridge` | NetworkBridge | 이동 입력(`SendMoveInput` → `MoveInputRpc`), 이동 끝(`SendMoveCancel` → `StopMoveRpc`), 점프(`RequestJump` → `JumpRpc`)를 서버로 전달, 카메라 yaw(`lookYaw` NetworkVariable, `SubmitLookYaw`)와 pitch(`lookPitch`, `SubmitLookPitch`, 투척 조준점용, 2026-12-25) 전달 |
| `PlayerCombat` | GamePlay | Attack(좌클릭)과 SpecialAttack(우클릭) 입력 수신, 서버에서 공격 가능 여부 검사(매치 상태, `PlayerActionGate.CanAttack`, 콤보 입력 구간 `CanComboAttack`, 공중 여부) 후 콤보 몇 타째인지 정하고 공격 준비(`PlayerWeaponHolder.Prepare...`)와 공격 애니메이션 재생 요청(`AttackEvent`, `SpecialAttackEvent`). 특수·점프 공격은 무기에 있을 때만 (`WeaponSystem.md`의 "콤보 공격과 특수 공격"). Reload(R) 입력 수신, 서버에서 Gate 검사 후 재장전 요청(`ReloadEvent` → `PlayerWeaponHolder.StartReload`). 투척 공격은 탄창이 남아 있을 때만(`PlayerWeaponHolder.CanUse`) |
| `PlayerCombatNetworkBridge` | NetworkBridge | 공격 입력을 서버 RPC로 전달 (`RequestAttack` → `AttackRpc`, `RequestSpecialAttack` → `SpecialAttackRpc`) |
| `PlayerWeaponHolder` | GamePlay | 장착 무기 관리(`equippedWeaponId` NetworkVariable), 서버에서 `Equip(id)`, `Equip(weaponPrefab)`, `ResetToDefault()`(맨손으로), 조회 `HasWeapon`, `IsEquipped`, 모든 인스턴스에서 무기 오브젝트 생성/교체와 공격 클립 교체(Override 슬롯 6개를 모두 다시 씀), 서버에서 공격 직전 준비(`PrepareComboAttack`, `PrepareSpecialAttack`, `PrepareJumpAttack`, `PrepareJumpSpecialAttack`: 그 공격의 판정 모양 `AttackTrackPoint`와 데미지·경직치를 `AttackTracker`에 넘기고 `canMove`와 공격 칸을 기억), 조회 `ComboCount`, `HasSpecialAttack`, `HasJumpAttack`, `HasJumpSpecialAttack`, `CurrentAttackCanMove`, `CurrentStaggerResistance`(2026-12-26), `IsAttackInProgress`(2026-12-26), 무기 정보 UI용 표시 데이터(`IReadOnlyWeaponDisplayData`: `WeaponName`, `WeaponIcon`, `WeaponChanged`, `AmmoText`) (`WeaponSystem.md`). 투척 무기(2026-12-25): 투척 공격은 판정 모양 대신 `PlayerProjectileLauncher`에 맡기고(`SetPending`), 남은 수(`magazineAmmo`, `reserveAmmo` NetworkVariable)와 재장전(`StartReload`, 자동 재장전), 다 쓰면 버리기(`Discard` → 맨손), 같은 무기를 다시 장착하면 남은 수를 처음 값으로. 치는 공(배트 야구공, 2026-12-26)은 투사체와 휘두르기 판정을 함께 준비한다. 공격 효과(2026-12-25): 판정 시작 순간 돌진(`OnAttackActiveStart`), 착지 순간 충격파(`OnLanded`, 범위 판정), 돌진이 벽에 닿으면 `Player.ApplyStun`. 내구도(글러브·배트·망치) |
| `PlayerActionGate` | GamePlay | 서버에서 Player가 행동할 수 있는지 판단하는 한곳. `IsDead`(HP 0 이하), `IsHitReacting`(피격 경직), `CanAttack`, `CanComboAttack`(콤보 입력 구간의 다음 타, 콤보 마무리 특수), `CanJump`, `CanInteract`, `CanRotate`, `CanMove`. 사망 중이거나 피격 경직 중이면 모든 행동 불가, 공격 중이면 이동만 그 공격의 `canMove`(DataSet)에 따른다(콤보 입력 구간의 다음 타는 예외) (`WeaponSystem.md`). 재장전 중이면 공격(`CanAttack`, `CanComboAttack`)과 재장전이 막힌다. 경직(`Player.IsStunned`, 돌진이 벽에 닿음)도 피격 경직처럼 모든 행동을 막는다. 공격 중 이동 속도 배율(`MoveSpeedMultiplier`) `canMove`가 꺼진 공격 중이면 이동 입력을 무시하고, 공중이면 점프 관성은 둔다(`IsAttackInputLocked`, 2026-12-25). 광선을 쏘는 동안도 공격 중(회전만 허용), 지상 콤보 중 콤보 취소 공격 허용(`CanCancelCombo`, 글러브 스텝), 공격 항목의 `followCamera`가 켜진 공격 중 회전 허용(글러브 콤보·스텝). **매치 카운트다운 중**(`GameMatchRuler.IsActionLocked`)이면 이동, 점프, 회전, 상호작용 불가(카메라 둘러보기만 됨, 2026-12-26, `claude/MatchActionLockRequest.md`) |
| `AttackTracker` | GamePlay | 서버. 공격 판정 추적. `SetAttack(shape, damage, …, 경직치)`로 이번 공격의 판정 모양과 데미지를 받고 판정 점 사이를 간격 `depth` 이하로 채운다(보간). `StartTracking`/`StopTracking` 사이 `LateUpdate`에서 스윕 데이터(`AttackSweepData`)를 만들어, 막는 레이어(`blockLayerMask` = `Wall`)를 물리 질의로 찾고 피격 대상 목록의 각 Player(자기 자신 제외)에 `IHurtTarget.TryGetContact`로 판정만 질의한 뒤, 막힘보다 먼저 닿은 Player만 t 순서로 `ApplyHit`한다. 막히면 이번 공격 판정을 끝낸다. 한 공격에 대상당 한 번만 맞는다. `drawDebug`로 Scene 뷰에 판정 점 이동선을 그린다 (리팩토링 2단계, 피격 판정 재설계 2026-12-24, `WeaponSystem.md`) |
| `PlayerProjectileLauncher` | GamePlay | 서버. 투척 공격 발사(애니메이션 이벤트 `OnThrowProjectile`), 조준점 방향의 포물선 계산(카메라 yaw/pitch), 투사체 비행과 판정(`AttackResolver`, 막는 레이어 `Wall` + `Ground`), 모든 화면에 발사·끝 RPC(각 화면이 같은 포물선으로 모델을 그림). 치는 공(2026-12-26): 공격 시작에 떠 있는 공(`SpawnStrikeBall`, `HeldBallRpc`), 치는 순간 발사, 치기 전에 공격이 끝나면 삭제. 던진 Player가 죽거나 재시작하면 투사체를 지운다(`ClearAll`). 조준 거리(2026-12-27): 공격을 누른 순간 카메라 정중앙 Ray로 상대까지의 거리를 재서 영점으로 쓴다(`MeasureAimDistance`, 광선도 사용), `lockAimOnStart` 투사체는 누른 순간의 조준점으로 쏜다, `drawAimRayDebug`로 Ray 표시 (`WeaponSystem.md`의 "투척 무기", "배트 야구공 치기", "조준 거리") |
| `AttackResolver` | (static) | 서버. 궤적 하나의 판정(막는 오브젝트, Player 접촉, t 순서 적용)을 `AttackTracker`와 `PlayerProjectileLauncher`가 같이 쓴다 |
| `PlayerBeamCaster` | GamePlay | 서버. 광선 공격(레이저 헬멧, 2026-12-25). `StartBeam`/`StopBeam`, 시간은 광선 DataSet(`BeamData.duration`), 간격마다 머리 슬롯에서 조준점 방향으로 `AttackResolver` 판정(2026-12-26부터 다른 공격과 같은 경직·무적 규칙), 에너지 소모(`Holder.DrainEnergy`), 조준 반대 방향 밀려남·반동(`PlayerMovement.StartAttackMove`), 사망·경직이면 멈춤. 조준 거리를 판정 간격마다 다시 재서 `aimDistance`(NetworkVariable)로 알림(2026-12-27). 모든 화면: 광선 선 표시, 오너 카메라 감속 배율(`LookSpeedMultiplier`) (`WeaponSystem.md`의 "레이저 헬멧") |
| `AttackTrackPoint` | 몸 슬롯 4개, 무기 Prefab 루트 | 공격 판정 모양: 판정 점(로컬 좌표, 첫 점 = 시작, 마지막 점 = 끝), 두께(`depth`, 월드 값), 기준점(`center`, 넉백 방향 계산용) |
| `PlayerAnimator` | Y Bot (1) | Animator 파라미터 갱신, 공격 Trigger(타마다 `Attack`/`Attack2`/`Attack3`, 특수 `SpecialAttack`, 점프 `JumpAttack`/`JumpSpecial`)와 Jump/Hit Trigger 발송, 콤보 입력 구간 판단(`IsInComboWindow`, 서버), 공중 여부(`IsAirborne`), `IsDead` 설정(`SetDead`, 죽을 때 판정 취소, 되살아날 때 남은 Trigger 정리), 피격 시 공격 취소(`PlayHit(경직 시간)`: `HitSpeed` 설정, `AttackTracker.StopTracking`, 남은 Attack Trigger 정리), 애니메이션 이벤트(`OnStartAttackTracking`, `OnStopAttackTracking`)를 `AttackTracker`에 전달, 공격 중인지 판단(`IsAttacking`, 서버), 투척 클립의 애니메이션 이벤트 `OnThrowProjectile`을 `PlayerProjectileLauncher`에 전달, 자세 유지 Bool(`IsBeaming`, `IsStepping`) |
| `UpperBodyFacingCorrector` | Y Bot (1) | Animator 담당 스크립트(`ClaudeScript`). `UpperAction` Weight가 켜진 동안만 척추를 정면으로 되돌려, 좌우로 걸으며 공격해도 공격이 정면으로 나가게 한다. `[DefaultExecutionOrder(-100)]`로 공격 판정(`AttackTracker.LateUpdate`)보다 먼저 실행된다(2026-12-23 부착, `claude/UpperBodyFacingCorrectorRequest.md`, 설정은 `PlayerBlendTree.md`) |
| `PlayerNetworkAnimator` | Y Bot (1) | `NetworkAnimator` 확장. `OnIsServerAuthoritative`가 true를 반환한다 |
| `PlayerWeapon` | 무기 Prefab 루트 (실행 중 RWeaponSlot 하위에 생성) | 무기의 DataSet(`WeaponDataSet`)을 Holder에 알려 주는 것만 한다(`DataSet`). 양손 무기는 왼손 모델(`leftHandModel`)을 알려 주고, Holder가 왼손 슬롯으로 옮긴다(2026-12-25). 판정 코드는 없다. DataSet은 반드시 넣는다 |
| `PlayerHurtBoxManager` | HurtBox | 부위별 `PlayerHurtBox` 판정을 모아, 궤적을 따라 가장 먼저 닿은 부위(t가 가장 작은 것, 같으면 더 깊은 것)를 고른다(`TryGetContact`) |
| `PlayerHurtBox` | HurtBox 아래 부위 15개 | 본 기준 가상 캡슐(두 점 + 반지름, 두 점이 같으면 구) 판정: 판정 점의 이동선이 캡슐 겉면에 처음 닿는 비율 t(`TryGetEntry`), 이 부위의 최종 피해 계산(`GetDamage` = 기본 데미지 × 부위 계수, 2026-12-27. HP는 `Player`가 깎는다) |
| `PlayerCameraController` | CameraRig | 오너 클라이언트에서 마우스로 카메라 yaw/pitch를 돌리고 yaw를 서버로 보낸다. 감도 = `lookSensitivity` × 설정 창 배율 `GameSettings.MouseSensitivity` × 광선 배율(2026-12-27). 카메라가 파괴되면 다시 가져온다. 메뉴가 열리면 커서를 풀고 시점 회전을 멈춘다(`SetMenuOpen`). 서버가 yaw를 되돌릴 수 있다(`ServerResetYaw`, 재시작용) (`ClientCamera.md`) |
| `PlayerInteraction` | Root | 상호작용 후보 관리(트리거), 오너: 카메라 정면 기준 활성화 대상 선택과 E 입력 요청, 서버: 후보 목록 기반 검증과 행동 가능 여부 검사(`PlayerActionGate.CanInteract`) 후 `Interact`(`ServerTryInteract`) |
| `InteractionNetworkBridge` | NetworkBridge | 상호작용 요청을 서버 RPC로 전달 (`RequestInteract` → `RequestInteractRpc`) |
| `PlayerMenuInputBlocker` | Root | 오너: `MenuUI.OpenStateChanged`를 구독해 메뉴가 열리면 `PlayerInput.DeactivateInput()`, 닫히면 `ActivateInput()`. 커서는 `PlayerCameraController.SetMenuOpen`에 맡긴다. **키 설정 (2026-12-27, `claude/KeyRebindProposal.md` A안):** 스폰할 때와 `GameSettings.Changed`가 올 때 설정 창이 저장한 바뀐 키(`GameSettings.KeyBindingOverrides`, JSON)를 `PlayerInput.actions`에 불러온다(`RemoveAllBindingOverrides` 후 `LoadBindingOverridesFromJson`, 같은 값이면 건너뜀). 메뉴가 열려 입력이 꺼진 동안 바뀌므로 닫으면 새 키로 동작한다 |
| `PlayerHitTest` | Root | **테스트 전용.** 오너가 `TestHit`(H)를 누르면 `TestHitRpc`로 서버가 `Player.TestHit`을 호출한다 |

입력을 받는 컴포넌트(`PlayerMovement`, `PlayerCombat`, `PlayerInteraction`, `PlayerCameraController`, `PlayerHitTest`)는 공통 부모 `PlayerInputBase`(Root의 `PlayerInput`에서 액션 인스턴스를 찾음)를 상속한다.

## 부위별 HurtBox

부위 15개 (2026-12-24, 사용자 요청으로 Claude가 지정, 몸통 2단·영어 이름은 사용자 결정). 점 A, B는 T자 자세의 월드 좌표(m)이다. Prefab에는 각 본 기준 좌표로 바꿔 넣었다. 오른쪽(`_R`) 기준이며 왼쪽(`_L`)은 x 부호만 반대이다. 계수는 모두 1.0이다.

| 이름 (`HurtName`) | 추적 본 | 방향 | 점 A → 점 B (T자, 월드) | 반지름 |
|---|---|---|---|---|
| `Head` | `mixamorig:Head` | 세로 | (0, 1.65, 0.01) → (0, 1.71, 0.02) | 0.10 |
| `Chest` (가슴, 어깨 포함) | `mixamorig:Spine2` | 가로 | (-0.07, 1.42, -0.02) → (0.07, 1.42, -0.02) | 0.13 |
| `Abdomen` (배와 골반) | `mixamorig:Hips` | 세로 | (0, 0.99, 0) → (0, 1.14, 0) | 0.15 |
| `UpperArm_R` | `mixamorig:RightArm` | 팔 | (0.265, 1.436, -0.062) → (0.40, …) | 0.065 |
| `ForeArm_R` | `mixamorig:RightForeArm` | 팔 | x 0.52 → 0.69 | 0.055 |
| `Hand_R` | `mixamorig:RightHand` | 팔 | x 0.795 → 0.90 | 0.05 |
| `Thigh_R` | `mixamorig:RightUpLeg` | 세로 | (0.092, 0.77, -0.003) → (0.092, 0.62, -0.004) | 0.09 |
| `Shin_R` | `mixamorig:RightLeg` | 세로 | (0.093, 0.46, -0.01) → (0.093, 0.19, -0.02) | 0.07 |
| `Foot_R` | `mixamorig:RightFoot` | 앞뒤 | (0.093, 0.055, -0.045) → (0.093, 0.055, 0.145) | 0.055 |

- **정한 방법:** Y Bot의 본 위치와, 각 본에 붙은 표면 정점 범위(몸 두께)로 정했다. 반지름은 두께의 절반 정도이다.
- **겹치지 않게:** 위아래·좌우 부위는 T자 자세에서 끝이 맞닿게만 배치했다(검수: 부위 쌍 사이 겹침 최대 2mm). 팔꿈치·무릎을 굽히면 관절의 끝 구가 조금 파고든다. **부위 영역은 서로 겹치지 않게 배치한다**(`WeaponSystem.md`의 "피격 판정 재설계").
- **몸통은 가로 캡슐(가슴)과 세로 캡슐(아랫배):** 가슴은 폭이 두께보다 넓어 가로로 두었다. 어깨는 가슴에 포함되고, 위팔은 가슴이 끝나는 곳(x 0.20)부터이다. 아랫배는 높이(0.84 ~ 1.29)가 커서 세로로 두었고, 허리가 굽어도 골반(Hips)을 따라간다.
- **손은 아래팔과 나눴다:** 주먹을 쥐거나 손목을 꺾으면 손이 아래팔 방향에서 벗어나기 때문이다.
- **덮는 정도 (T자 자세):** 몸 표면 정점의 67%가 부위 안(5mm 이내), 94%가 3cm 이내이다. 빠지는 곳은 허리 옆, 엄지, 머리 끝 일부이며, 판정 때 무기 두께의 절반(배트 7.5cm)이 더해진다. 이전 몸통 구(반지름 0.33)는 몸 옆 빈 공간도 맞았지만, 지금은 몸에 가까이 닿아야 맞는다. 빡빡하면 반지름을 키운다.
- **확인 (에디터):** 정면 가로 궤적이 높이에 따라 `Head`(1.70, 목 1.55), `Chest`(1.40), `Abdomen`(1.20, 0.95), `Thigh_R`(0.70), `Shin_R`(0.30), `Foot_R`(0.05)로, 위에서 내리친 궤적이 `UpperArm_R`, `ForeArm_R`, `Hand_R`로 나뉜다. 옆에서 휘두르면 가장 먼저 닿는 `Hand_R`이 뽑힌다.

## 몸 슬롯의 공격 판정 모양 (`AttackTrackPoint`)

| 슬롯 | 판정 점 | 두께 | 담당 부위 (`AttackPart`) |
|---|---|---|---|
| `RWeaponSlot` (오른손) | (0, 0.1, 0), (0, 0, 0) | 0.1 | `RightHand` |
| `LWeaponSlot` (왼손) | (0, 0.1, 0), (0, 0, 0) | 0.1 | `LeftHand` |
| `RFootSlot` | (-0.01, -0.09, 0.19), (0, 0, 0), (0, 0.25, 0.04) | 0.15 | `RightFoot` |
| `LFootSlot` | (0.01, -0.09, 0.19), (0, 0, 0), (0, 0.25, 0.04) | 0.15 | `LeftFoot` |

무기로 치는 공격(`AttackPart.Weapon`)은 무기 Prefab 루트의 `AttackTrackPoint`를 쓴다. 맨손(`UnarmedWeapon`)에는 판정 모양이 없고 몸 부위로만 친다. 무기별 값은 `WeaponSystem.md`를 참고한다.

## 참조 관계

| 컴포넌트 | 필드 | 연결 대상 |
|---|---|---|
| `Player` | `playerDataSet` | `Assets/GameData/Claude/Player/PlayerData.asset` |
| | `playerMovement` | GamePlay의 `PlayerMovement` |
| | `playerCombat` | GamePlay의 `PlayerCombat` |
| | `playerBlendAnimator` | Y Bot (1)의 `PlayerAnimator` |
| | `playerHurtBoxManager` | HurtBox의 `PlayerHurtBoxManager` |
| | `playerMovementBridge` | NetworkBridge의 `PlayerMovementNetworkBridge` |
| | `playerCameraController` | CameraRig의 `PlayerCameraController` |
| | `playerInteraction` | Root의 `PlayerInteraction` |
| | `projectileLauncher` | GamePlay의 `PlayerProjectileLauncher` (사망·재시작 때 투사체 지우기) |
| | `weaponHolder` | GamePlay의 `PlayerWeaponHolder` (저항치, 2026-12-26) |
| | `baseStunTime` / `stunPerDiff` / `maxStunTime` / `invincibleExtraTime` / `knockbackSpeed` | 0.5 / 0.1 / 1.5 / 0.1 (초) / 4 (m/s) (2026-12-26, 이전 `hitStunDuration` 1.0은 없앰) |
| `PlayerMovement` | `currentPlayerInput` | Root의 `PlayerInput` |
| | `movementTransform` | Root의 Transform |
| | `Move`, `Jump` | `PlayerInputAction`의 `Player/Move`, `Player/Jump` |
| | `playerRigidBody` | Root의 `Rigidbody` |
| | `playerBlendAnimator` | Y Bot (1)의 `PlayerAnimator` |
| | `groundLayerMask` | `Ground` + `Wall` (값 136, 2026-12-28. 이전 `Ground`만 8). 구조물(`Wall`) 위에서도 접지 |
| | `groundCheckRadius` / `groundCheckOffset` | 0.1 / 0.05 |
| | `actionGate` | GamePlay의 `PlayerActionGate` |
| | `recoverTurnSpeed` / `recoverEndAngle` | 720 (°/s) / 1 (°) (`ClientCamera.md`) |
| | `knockbackDeceleration` | 20 (m/s²) |
| | `attackMoveBlockMask` | `Wall` (값 128). 돌진이 닿으면 멈추고 경직하는 레이어 |
| `PlayerCombat` | `currentPlayerInput` | Root의 `PlayerInput` |
| | `combatBridge` | NetworkBridge의 `PlayerCombatNetworkBridge` |
| | `attackInputAction` | `PlayerInputAction`의 `Player/Attack` |
| | `specialAttackInputAction` | `PlayerInputAction`의 `Player/SpecialAttack` |
| | `reloadInputAction` | `PlayerInputAction`의 `Player/Reload` |
| | `weaponHolder` | GamePlay의 `PlayerWeaponHolder` |
| | `playerBlendAnimator` | Y Bot (1)의 `PlayerAnimator` |
| | `actionGate` | GamePlay의 `PlayerActionGate` |
| `PlayerMovementNetworkBridge` | `move` | GamePlay의 `PlayerMovement` |
| `PlayerAnimator` | `playerAnimator` | Y Bot (1)의 `Animator` |
| | `networkAnimator` | Y Bot (1)의 `PlayerNetworkAnimator` |
| | `weaponHolder` | GamePlay의 `PlayerWeaponHolder` (무기 교체 시 콤보 끊기) |
| | `attackTracker` | GamePlay의 `AttackTracker` |
| | `comboInputTime` | 0.2 (초). 콤보 다음 타 입력을 받는 시간(모든 무기 공통) |
| | `projectileLauncher` | GamePlay의 `PlayerProjectileLauncher` (`OnThrowProjectile`) |
| `PlayerWeaponHolder` | `weaponPrefabs` | [0] `UnarmedWeapon.prefab`(맨손), [1] `BatWeapon.prefab`, [2] `HeavyBatWeapon.prefab`, [3] `StoneWeapon.prefab`(돌멩이, 2026-12-25), [4] `HammerWeapon.prefab`(양손 망치, 2026-12-25), [5] `LaserHelmetWeapon.prefab`(레이저 헬멧, 2026-12-25), [6] `GloveWeapon.prefab`(권투 글러브, 2026-12-25) (`Assets/Prefabs/Claude/Weapon/`, index = 무기 ID) |
| | `headSlot` | `…/Head/HeadSlot` (머리 무기 장착, 2026-12-25) |
| | `beamCaster` | GamePlay의 `PlayerBeamCaster` |
| | `defaultWeaponId` | 0 (맨손) |
| | `weaponSlot` | `…/RightHand/RWeaponSlot` |
| | `leftWeaponSlot` | `…/LeftHand/LWeaponSlot` |
| | `rightFootSlot` / `leftFootSlot` | `…/RightFoot/RFootSlot` / `…/LeftFoot/LFootSlot` |
| | `attackTracker` | GamePlay의 `AttackTracker` |
| | `projectileLauncher` | GamePlay의 `PlayerProjectileLauncher` |
| | `attackAnimator` | Y Bot (1)의 `PlayerAnimator` (다 쓴 투척 무기는 던지는 모션이 끝난 뒤 버린다, 공격 중 저항치) |
| | `playerMovement` | GamePlay의 `PlayerMovement` (돌진) |
| | `shockwaveBlockMask` | `Wall` (값 128). 충격파를 가리는 레이어 |
| | `playerAnimator` | Y Bot (1)의 `Animator` |
| | `baseAttackClip` | `Sword And Shield Attack` (콤보 1타 슬롯) |
| | `combo2SlotClip` / `combo3SlotClip` / `specialSlotClip` | `AttackSlot_Combo2` / `AttackSlot_Combo3` / `AttackSlot_Special` (`Assets/Animation/Claude/UpperAction/`, Animator 담당이 만든 자리표시용 클립) |
| | `jumpAttackSlotClip` / `jumpSpecialSlotClip` | `AttackSlot_JumpAttack` / `AttackSlot_JumpSpecial` (`Assets/Animation/Claude/Base/`) |
| `PlayerActionGate` | `player` | Root의 `Player` |
| | `blendAnimator` | Y Bot (1)의 `PlayerAnimator` |
| | `weaponHolder` | GamePlay의 `PlayerWeaponHolder` (현재 공격의 `canMove`) |
| `AttackTracker` | `blockLayerMask` | `Wall` (값 128). 공격을 막는 오브젝트 레이어. `Ground`는 넣지 않는다(누운 상대를 내려칠 때 바닥에 막힘) |
| | `drawDebug` | false |
| `PlayerProjectileLauncher` | `launchPoint` | `…/RightHand/RWeaponSlot` |
| | `weaponHolder` | GamePlay의 `PlayerWeaponHolder` |
| | `blockLayerMask` | `Wall`, `Ground` (값 136). 투사체를 막는 레이어 |
| | `movementBridge` | NetworkBridge의 `PlayerMovementNetworkBridge` (카메라 yaw/pitch) |
| | `pitchPivot` / `cameraPivot` | `CameraRig/CameraTarget` / `CameraRig/CameraTarget/CameraPivot` (조준점 계산용 카메라 기본 위치) |
| | `drawDebug` | false |
| | `aimRayLayerMask` | `Wall`, `Ground`, `Player` (값 200). 조준 거리 Ray가 맞는 레이어 (2026-12-27) |
| | `drawAimRayDebug` / `aimRayDebugDuration` | false / 2 (초). 조준 Ray 선 표시 (초록 상대, 노랑 벽·바닥, 흰색 없음) |
| 무기 Prefab의 `PlayerWeapon` | `dataSet` | 무기별 `WeaponDataSet` 에셋 (`UnarmedWeapon_Data`, `Bat_Data`, `HeavyBat_Data` 등) |
| `PlayerHurtBoxManager` | `pairHurtBoxPoint` | 위 15개 부위의 `PlayerHurtBox` |
| `PlayerHurtBox` | `targetBone` | 부위별 본 (위 표 참고) |
| `PlayerBeamCaster` | `weaponHolder` / `actionGate` / `playerMovement` | GamePlay의 `PlayerWeaponHolder` / `PlayerActionGate` / `PlayerMovement` |
| | `aimSource` | GamePlay의 `PlayerProjectileLauncher` (조준점 계산) |
| | `blockLayerMask` | `Wall`, `Ground` (값 136). 광선을 막는 레이어 |
| | `drawDebug` | false |
| `PlayerCameraController` | `currentPlayerInput` | Root의 `PlayerInput` |
| | `beamCaster` | GamePlay의 `PlayerBeamCaster` (광선 중 시점 감속) |
| | `lookInputAction` | `PlayerInputAction`의 `Player/Look` |
| | `cameraRig` | `CameraRig` |
| | `pitchPivot` | `CameraRig/CameraTarget` |
| | `cameraPivot` | `CameraRig/CameraTarget/CameraPivot` |
| | `movementBridge` | NetworkBridge의 `PlayerMovementNetworkBridge` |
| `PlayerInteraction` | `currentPlayerInput` | Root의 `PlayerInput` |
| | `interactInputAction` | `PlayerInputAction`의 `Player/Interact` |
| | `interactionBridge` | NetworkBridge의 `InteractionNetworkBridge` |
| | `actionGate` | GamePlay의 `PlayerActionGate` |
| `PlayerMenuInputBlocker` | `playerInput` | Root의 `PlayerInput` |
| | `cameraController` | CameraRig의 `PlayerCameraController` |
| `PlayerHitTest` (테스트) | `currentPlayerInput` | Root의 `PlayerInput` |
| | `testHitInputAction` | `PlayerInputAction`의 `Player/TestHit` |
| | `player` | Root의 `Player` |

Inspector 참조가 없는 연결은 아래와 같다.

- `PlayerMovement`는 Bridge를 Inspector가 아니라 `Player`의 `Initialize(playerMovementBridge, …)` 인자로 받는다.
- `PlayerCombatNetworkBridge`는 `PlayerCombat.Initialize`가, `InteractionNetworkBridge`는 `PlayerInteraction.Initialize`가 직접 초기화한다.
- `AttackTracker`는 자기 자신 제외 기준(`IHurtTarget`)을 `Awake`에서 `GetComponentInParent`로 찾는다(Root의 `Player`).
- `PlayerHitTest`는 `Player.InitializeComponents`를 거치지 않고 자신의 `OnNetworkSpawn`에서 입력을 연결한다(테스트 컴포넌트를 지울 때 `Player`를 고치지 않으려고). `PlayerMenuInputBlocker`도 자신의 `OnNetworkSpawn`(오너)에서 Scene의 `MenuUI`를 찾아 구독한다.

`Player`가 데이터 인터페이스(`IRuntimeData` = `IReadOnlyRuntimeData`(`IReadOnlyRuntimeSpeedData` + `IReadOnlyRuntimeStatsData`) + `ISetStatsData`(`ISetSpeedData` 포함), `Assets/Scripts/Player/Claude/PlayerRuntimeData.cs`)를 구현해 하위 컴포넌트에 `Initialize`/`Init`으로 주입한다(`PlayerMovementNetworkBridge`는 `ISetSpeedData`, `PlayerMovement`는 `ISetSpeedData`와 `IReadOnlyRuntimeSpeedData`, `PlayerAnimator`는 `IReadOnlyRuntimeData`). 그 외 Prefab 안의 컴포넌트 간 참조는 구체 클래스를 직접 참조한다.

## Prefab 밖의 Scene 의존

Player의 컴포넌트는 Inspector 참조가 아니라 Scene 싱글톤(`Instance`)으로 아래 객체에 접근한다.

| 대상 | 접근하는 곳 | 용도 | 없을 때 |
|---|---|---|---|
| `DetectSystem` | `Player.OnNetworkSpawn`, `OnNetworkDespawn` (서버) | 피격 대상 목록 등록/해제(`RegisterHurtTarget`, `UnregisterHurtTarget`) | 경고 로그 후 등록 생략 |
| `DetectSystem` | `AttackTracker.LateUpdate` (서버) | 피격 대상 목록(`HurtTargets`, Player만) 순회 | Player 판정 질의 없음 |
| `Wall` 레이어의 Collider | `AttackTracker.LateUpdate` (서버, 물리 질의) | 공격을 막는 오브젝트. 막히면 이번 공격 판정 끝. 부서지는 것은 `IDamageable` | 막힘 없음 |
| `GameClient` | `Player.DataInit` (오너) | 로컬 Player를 Client에 등록(`RegisterLocalPlayer`) → UI 초기화 | 경고 로그 후 Client 초기화 생략 |
| `GameMatchRuler` | `Player.RequestInitialDataRpc` (서버) | HP/MP 초기화 완료 후 매치 참가 등록(`RegisterReadyPlayer`) | 경고 로그(`GameMatchRuler not found in scene. Skip match registration.`) 후 등록 생략 |
| `GameMatchRuler` | `PlayerCombat.AttackEvent`, `SpecialAttackEvent` (서버) | 매치 상태 확인. `InProgress`가 아니면 공격 무시 | 검사 없이 공격 |
| `MenuUI` | `PlayerMenuInputBlocker.OnNetworkSpawn` (오너, `FindAnyObjectByType`) | 메뉴 열림/닫힘 구독 → 입력 차단, 커서 | 아무것도 하지 않음 (지금 ProtoField에는 메뉴가 없다) |

모두 namespace `ClaudeScript`이다. `DetectSystem`(`Assets/Scripts/GameSystem/Claude/DetectSystem.cs`)는 리팩토링 3단계에서 `ColliderDetectorTest`를 옮긴 것이며, 피격 대상 목록만 남았다. GUID가 같아 Scene 배치는 그대로이다.

`GameMatchRuler`는 Player를 `IMatchPlayer`(`OwnerClientId`, `IsSpawned`, `gameObject`, `RegisterHealthChanged`, `ResetRuntimeData`)로 참조하고, `RegisterHealthChanged`로 HP 변화를 구독해 승패를 판정한다. 재시작 시 `ResetRuntimeData`, `PlayerWeaponHolder.ResetToDefault`(`gameObject.GetComponentInChildren`), `PlayerSpawner.MoveToSpawnPoint`를 호출한다(`GameMatchRuler.md`).

**Scene별 배치:**

| 대상 | SampleScene | ProtoField |
|---|---|---|
| `DetectSystem` | 있음 | 있음 (SampleScene에서 복사) |
| `GameClient` (+ UI) | 있음 | 있음 (SampleScene에서 복사, `UISystem.md`) |
| `GameMatchRuler` | **없음** (사용자 결정으로 제거). Player Spawn마다 위 경고 로그가 남지만 기능 확인에는 문제가 없어 그대로 둔다(사용자 결정) | 있음 |
| Player 생성 | NetworkManager의 Player Prefab `Player` (원점) | `PlayerSpawner`(`playerPrefab` = `Player`)가 `SpawnPoint_1`, `SpawnPoint_2`에 생성 (`EntrySystem.md`) |
| 바닥 레이어 | `Ground` | `Ground` (입장 작업에서 `Default` → `Ground`로 변경. 점프 접지 판정이 `Ground` 레이어를 쓴다). 단상·오르막도 `Ground` |

## 연결된 에셋

| 에셋 | 경로 |
|---|---|
| Animator Controller | `Assets/Animator/Claude/DummyPlayerBlendVer1.controller` (Animator 담당 에셋. 이름 변경 여부는 Animator 담당에게 요청함, `claude/PlayerRefactor.md`) |
| Avatar / 모델 | `Assets/Model/Test/Y Bot (1).fbx` |
| Input Action | `Assets/InputMap/Claude/PlayerInputAction.inputactions` (`Move`, `Attack`, `Jump`, `Look`, `Interact`, `TestHit`, `SpecialAttack`, `Reload`. `SpecialAttack`은 마우스 오른쪽. `TestHit`(H)은 피격 테스트 전용. `Reload`(R)는 투척 무기 재장전(2026-12-25). 이전 테스트용 `SwapWeaponTest`(Q)와 쓰지 않던 `TestTing`은 삭제됨. 2026-12-24에 이전 `Assets/InputMap/DummyPlayer/DummplayerInputAction`(맵 `DummyPlayer`)에서 이름과 위치를 바꿨다) |
| Player 데이터 | `Assets/GameData/Claude/Player/PlayerData.asset` (`PlayerDataSet`: `HealthPoint` 100, `MagicalPoint` 0, `MaxSpeed` **4** (2026-12-29, 이전 5), `JumpForce` 5). **Player 능력치는 이 에셋에서 바꾼다.** |
| 무기 Prefab | `Assets/Prefabs/Claude/Weapon/` (`UnarmedWeapon`, `BatWeapon`, `HeavyBatWeapon`, `StoneWeapon`, `HammerWeapon`, `LaserHelmetWeapon`, `GloveWeapon`). 모델은 `claude/WeaponModel.md` |
| 무기 DataSet | `Assets/GameData/Claude/Weapon/` (`UnarmedWeapon_Data`, `Bat_Data`, `HeavyBat_Data`, `Stone_Data`, `Hammer_Data`, `LaserHelmet_Data`, `Glove_Data`). 콤보 공격 목록(클립, 데미지, 판정 부위, `canMove`), 특수 공격, 점프 공격, 경직 값, 내구도, 표시 이름, 아이콘. 값은 사용자가 이 에셋에서 입력한다 |
| 투척 DataSet | `Assets/GameData/Claude/Projectile/` (`Stone_Projectile`, `LaserBolt_Projectile`, `Baseball_Projectile`(치는 공, 2026-12-26)). 값은 사용자가 이 에셋에서 바꾼다 |
| 충격파 DataSet | `Assets/GameData/Claude/Shockwave/Hammer_Shockwave.asset` (`ShockwaveData`: 반경 3, 데미지 20, 넉백 8 m/s). 값은 사용자가 이 에셋에서 바꾼다 |
| 광선 DataSet | `Assets/GameData/Claude/Beam/LaserBeam_Special.asset`(1.5초, 뒤로 1 m/s), `LaserBeam_Jump.asset`(0.4초, 반동 8 m/s) (`BeamData`: 사거리 30, 0.2초마다 5, 카메라 20%). 값은 사용자가 이 에셋에서 바꾼다 |
| 무기 Pickup Prefab (Player 밖, 필드 배치) | `Assets/Prefabs/Claude/Pickup/` (`BatPickup`, `HeavyBatPickup`, `StonePickup`, `HammerPickup`, `LaserHelmetPickup`, `GlovePickup`. 돌멩이 이후는 SampleScene에만 배치) (`InteractionSystem.md`) |

---

# 흐름

## 생성

- **SampleScene:** `StartHost`/`StartClient` 시 NetworkManager가 Player Prefab으로 Player를 생성한다(원점).
- **ProtoField:** Title의 NetworkManager에는 Player Prefab이 없다. ProtoField가 로드되면 서버의 `PlayerSpawner`가 각 Client(Host 포함)의 Player를 비어 있는 스폰 위치에 `SpawnAsPlayerObject`로 생성한다. Player가 처음부터 ProtoField 안에서 생기므로 아래 초기화 흐름이 그대로 동작한다. 상세는 `EntrySystem.md`를 참고한다.

## 초기화

1. `Player.OnNetworkSpawn`에서 서버는 `DetectSystem`의 피격 대상 목록에 등록하고, HP 변화 구독(`OnHealthChangedServer`, Animator `IsDead`용)을 등록한다. 둘 다 `OnNetworkDespawn`에서 해제한다.
2. 모든 인스턴스에서 `InitializeComponents`가 하위 컴포넌트를 초기화한다. (`PlayerMovementNetworkBridge.Init`, `PlayerMovement.Initialize`, `PlayerAnimator.Init`, `PlayerCombat.Initialize`, `PlayerCameraController.Initialize`, `PlayerInteraction.Initialize`) `PlayerCombat.Initialize`는 `PlayerCombatNetworkBridge.Initialize`와 `PlayerWeaponHolder.Initialize`를 호출하고, Holder가 기본 무기(ID 0, 맨손)를 장착한다(서버가 장착하고, 다른 인스턴스는 현재 ID를 적용한다). 매치는 맨손으로 시작한다.
3. 오너 클라이언트에서만 데이터 초기화(`Initialize`)를 진행한다. `isDataInitialized`를 구독하고, 이미 true면 바로 `DataInit`을, 아니면 서버에 `RequestInitialDataRpc`로 HP/MP 설정을 요청한다.
4. 서버는 `RequestInitialDataRpc`에서 DataSet 값으로 HP/MP를 설정하고 `isDataInitialized`를 true로 바꾼 직후, `GameMatchRuler.Instance.RegisterReadyPlayer(this)`로 매치 참가를 등록한다. 두 Player가 등록되면 매치가 시작된다 (`GameMatchRuler.md` 참고). Ruler가 없는 Scene(SampleScene)에서는 경고 로그를 남기고 건너뛴다.
5. 값이 준비되면 `DataInit`이 `GameClient.Instance.RegisterLocalPlayer(this)`로 로컬 Player를 Client에 등록한다. 이후 UI 초기화는 `GameClient`가 맡는다 (`UISystem.md` 참고). Player는 UI를 직접 알지 않는다.

**입력 연결 해제 (2026-12-28, 빌드 테스트 오류 수정):** 입력 이벤트(`performed`, `canceled`)를 `Initialize`에서 연결한 컴포넌트는 모두 `OnNetworkDespawn`에서 `-=`로 끊는다.

| 컴포넌트 | 끊는 입력 | 비고 |
|---|---|---|
| `PlayerCombat` | `OnAttack`, `OnSpecialAttack`, `OnReload` | 2026-12-28 추가 |
| `PlayerMovement` | `OnMove`, `OnMoveCanceled`, `OnJump` | 2026-12-28 추가 |
| `PlayerInteraction` | `OnInteract` | 이전부터 있음 |
| `PlayerHitTest` (테스트) | `OnTestHit` | 이전부터 있음 |
| `PlayerMenuInputBlocker` | `MenuUI.OpenStateChanged`, `GameSettings.Changed` | 이전부터 있음 |

- **증상:** ProtoField에서 Title로 나간 뒤 다시 방을 만들거나 참가하고 좌클릭이나 Space를 누르면 오류가 났다(빌드, 에디터 모두 재현. 분석 담당 보고).
- **원인:** 입력 액션이 Player보다 오래 남아, 끊지 않으면 파괴된 이전 Player의 처리기까지 불렸다. 같은 PC에 Player가 하나면 `PlayerInput`은 복사본이 아니라 입력 에셋을 그대로 쓰기 때문이다.
- `PlayerCameraController`는 이벤트를 연결하지 않고 매 프레임 값을 읽어 해당 없다.
- **새 입력을 추가할 때:** `+=`로 연결했으면 같은 컴포넌트의 `OnNetworkDespawn`에서 `-=`로 끊는다.
- 컴파일 오류 0건. **Play 모드 미확인** (위 재현 방법으로 확인한다).

## 이동

1. 오너 클라이언트의 `PlayerMovement.OnMove`가 `Move` 입력을 받는다.
2. `PlayerMovementNetworkBridge.SendMoveInput`이 입력을 서버로 보낸다(`MoveInputRpc`). 오너가 서버(Host)이면 RPC 없이 직접 적용한다. **입력 값(누르고 있는 키를 합성한 방향 전체)으로 방향을 바꾼다(`Player.SetDirection`, 2026-12-27).** 이전에는 `AddDirection`으로 기존 방향에 더해 정규화해서, 앞을 누르다 옆을 누르고 앞을 떼면 뗀 앞 방향이 섞인 대각선으로 갔다(사용자 보고). 입력 방향은 정면 기준 로컬 축(x 좌우, z 앞뒤)으로 저장된다.
3. 서버의 `PlayerMovement.FixedUpdate`에서 접지 판정(`UpdateGrounded`) 뒤 캐릭터를 카메라 yaw로 회전(`ApplyRotation`)하고, 방향이 있으면 속도를 가속하고 입력 방향을 yaw 기준 월드 방향으로 변환해 Rigidbody의 수평 속도를 설정한다(`ApplyMovement`, Y축 속도는 유지). 상세는 `ClientCamera.md`를 참고한다.
4. 입력이 끝나면(`canceled`) `OnMoveCanceled` → `SendMoveCancel`(`StopMoveRpc`)로 방향과 속도를 0으로 만든다.
5. 서버의 `PlayerAnimator.Update`가 `Speed`, `MoveX`(방향 x), `MoveY`(방향 z)를 Animator에 설정하고, `PlayerNetworkAnimator`가 동기화한다. `MoveX`/`MoveY`는 로컬 입력을 그대로 쓴다.

**고정 속도 이동 (2026-12-28, 사용자 결정, 지금 동작):** 이동 키를 누르는 순간 최대 속도(`PlayerData.MaxSpeed` 4 + 무기 `moveSpeedBonus`, 글러브 6.5)로 움직이고, 방향을 바꿔도 속도는 그대로이다. 키를 모두 떼면 멈춘다. `SimulateMovement`가 이동 입력이 있으면 `ISetSpeedData.SetSpeedToMax()`(Player 구현)를 부른다. **이전 가속 방식(아래 "속도 유지"와 방향 전환 초기화)은 지우지 않고 `#if PLAYER_ACCEL_MOVE`로 남겼다.** `PlayerMovement.cs` 맨 위 `//#define PLAYER_ACCEL_MOVE`의 주석을 풀면 이전 방식으로 돌아간다. Animator `Speed`가 0에서 최대로 바로 바뀐다. 컴파일 오류 0건, Play 모드 미확인.

**몸 색 (2026-12-29, Room 캐릭터 색 선택 `claude/RoomColorRequest.md`):** Player Prefab 루트의 `PlayerBodyColor`(`NetworkBehaviour`)가 색 번호(`NetworkVariable<int>`, 서버만 씀)를 동기화하고, 각 화면이 몸통 `Y Bot (1)/Alpha_Surface`의 `_BaseColor`만 `MaterialPropertyBlock`으로 바꾼다(재질 파일·관절 그대로). 색 표는 `PlayerColorPalette`(에셋 `Assets/GameData/Claude/Player/PlayerColorPalette.asset`, 0 청록, 1 주황, 2 연두, 3 보라, UI와 같은 표). 서버는 Spawn 때 `PlayerColorSelection.TryGet(주인 clientId)`(Room에서 입장 담당이 `Set`으로 넣는 정적 값)을 읽고, 없으면 Host 0, Client 1. 같은 색 허용(사용자 결정). 입장 담당의 색 기능은 보류 중이라 지금은 기본값이다. 컴파일 오류 0건, `GlobalObjectIdHash` 그대로, Play 모드 미확인.

**기본 이동 속도 5 → 4 m/s (2026-12-29):** 사용자 보고(5는 너무 빠름) 후 Claude가 정한 값(사용자 위임). 20% 줄여 1:1 근접 거리 조절이 쉽게 했다. 걷기 클립(`HumanM@Walk01_*`, 제자리)의 원래 걸음 속도는 약 1.4 m/s라 4에서도 발이 미끄러져 보인다(5보다는 덜함). 바꾼 곳은 `PlayerData.asset`의 `MaxSpeed`뿐이다. 영향: 망치 일반 공격 중 2 m/s(50%), 글러브 6.5(+2.5). Play 모드 미확인.

**속도 유지 (2026-12-27, 사용자 요청, `PLAYER_ACCEL_MOVE`일 때만):** 이전에는 공격 등으로 이동이 막히면 속도가 0이 되어, 끝난 뒤 같은 방향으로 가도 처음부터 다시 가속했다(0.05씩, 최대 5까지 약 2초). 이제 이동이 막히는 순간(공격의 `canMove` 끔, 돌진, 경직, 사망, 카운트다운 잠금) 속도와 입력 방향을 기억하고(`heldSpeed`, `heldDirection`), 풀릴 때 **같은 방향**(입력 방향 차이 `directionChangeAngle` 10° 이하)을 누르고 있으면 그 속도로 바로 이어 간다. 반대로 **입력 방향이 90°보다 크게 바뀌면**(뒤쪽으로 꺾음, 예: 앞 → 뒤) 속도를 0부터 다시 가속하고, 90° 이하(앞 → 옆, 앞 → 대각선)는 속도를 유지한다(2026-12-27 사용자 결정, 처음 10°에서 변경. `directionChangeAngle` 90, 정확히 90°는 유지 쪽). 키를 모두 떼면 0이 되는 것은 그대로이다. 입력 방향은 카메라 기준 로컬이라, 키를 그대로 두고 마우스로 도는 것은 방향 전환이 아니다. Play 모드 미확인.

이동은 매치 상태와 관계없이 된다. 공격 중에도 이동할 수 있다(사용자 결정, 단 지상 특수 같은 `canMove`가 꺼진 공격은 제외). 회전할 수 없을 때(`PlayerActionGate.CanRotate`가 false, 공격 중, 피격 경직 중 또는 사망)는 `ApplyRotation`이 회전을 건너뛰고, 이동 방향 변환(`moveYaw`)이 카메라 yaw 대신 몸의 현재 yaw(고정된 방향)를 쓴다. 그래서 이동 방향이 `MoveX`/`MoveY`와 맞는다. 카메라는 계속 자유롭게 돌고, 고정이 풀리면 몸이 초당 720°로 카메라 yaw를 향해 부드럽게 돌아간다. 돌아가는 동안에도 이동 방향은 몸 정면 기준이다(`ClientCamera.md`의 "회전 고정 후 복귀만 부드럽게, 평소 회전은 즉시").

이동할 수 없을 때(`CanMove`가 false: 사망 중, 피격 경직 중, 이동 불가 공격 중)는 `FixedUpdate`가 `StopHorizontal()`을 호출해 속도를 0으로(Animator Idle), Rigidbody의 수평 속도를 0으로 만들고(수직 속도 유지) 이동을 건너뛴다. 피격 경직 중이면 그 뒤에 넉백 속도를 적용하고 줄여 간다(`ApplyKnockbackVelocity`). **넉백이 남아 있으면 이동할 수 있는 상태(경직이 아닌 피격)에서도 이동 입력보다 먼저 넉백을 적용한다(2026-12-28).** 이전에는 이동할 수 있으면 넉백을 지워, 경직이 아닌 피격에 넉백이 없었다(`WeaponSystem.md`의 "배트 특수 넉백과 경직 없는 넉백").

## 점프

1. 오너의 `PlayerMovement.OnJump`가 `Jump` 입력을 받으면 `PlayerMovementNetworkBridge.RequestJump`가 `JumpRpc`로 서버에 점프를 요청한다. 점프 입력은 이동 방향에 섞이지 않는다.
2. 서버의 `PlayerMovement.JumpEvent`는 접지 상태이고 `PlayerActionGate.CanJump`가 true일 때(공격 중, 피격 경직 중, 사망 중이 아닐 때)만 동작한다(그 외의 점프 입력은 버린다). Rigidbody의 Y 속도를 `IReadOnlyRuntimeSpeedData.JumpForce`로 설정한다. 이 값은 `Player`가 DataSet(`PlayerData.asset`, 값 5)에서 돌려준다(리팩토링 3단계에서 이전 상수 5.0을 DataSet으로 옮김).
3. 이어서 `IsGrounded`를 먼저 false로 바꾸고(`PlayerAnimator.SetGrounded`), 그 뒤 `PlayerAnimator.PlayJump`로 `Jump` Trigger를 발송한다. 순서가 바뀌면 `JumpAir`에 들어가자마자 `JumpLand`로 넘어간다.
4. 접지 판정은 서버의 `PlayerMovement.FixedUpdate`에서 `UpdateGrounded`가 한다. 발밑(`groundCheckOffset` 0.05)에서 `Physics.CheckSphere`(반지름 `groundCheckRadius` 0.1, `groundLayerMask` = `Ground`)로 검사하고, **점프 직후 0.2초(`JumpGroundIgnoreTime`) 동안은** 바닥에 닿아 있어도 접지로 보지 않는다(점프 직후 바로 착지로 판정되는 것을 막는다). 값이 바뀔 때만 `PlayerAnimator.SetGrounded`로 `IsGrounded`를 갱신한다. 착지하면 남아 있는 점프 공격 Trigger를 지운다. 바닥 오브젝트는 `Ground` 레이어여야 한다(ProtoField의 `Ground`도 입장 작업에서 `Ground` 레이어로 바꿨다).
   - **오르막 수정 (2026-12-26, 사용자 승인 A안):** 이전에는 "상승 중(Y 속도 0.1 m/s 초과)이면 접지 아님"으로 점프 직후를 막았다. ProtoField의 14° 오르막을 걸어 오르면 몸이 위로 약 1.25 m/s(5 m/s × tan 14°)씩 올라가 상승 중으로 판정되고, `IsGrounded`가 false가 되어 `Movement` → `Falling`으로 넘어갔다(사용자 보고). 속도 대신 점프 직후 시간으로 바꿔 경사와 이동 속도에 관계없이 오르막에서 접지가 유지된다. 발밑 구가 경사에 닿는 것은 약 33°까지이다(캡슐 반지름 0.35, 판정 구 0.1 기준 계산).

   - **돌진은 바닥 기울기를 따라간다 (2026-12-27, 사용자 승인):** 경사로를 오르는 도중 글러브 스텝·망치 돌진을 쓰면 끝난 뒤 `Falling`이 나왔다(사용자 보고). 돌진은 수평으로만 밀어, 오르막에서는 경사를 파고들며 위쪽 속도(14°에서 글러브 12 m/s × tan 14° ≈ 3 m/s)가 생기고 돌진이 끝나도 남아 튀어 올랐다. 내리막에서는 바닥보다 빨리 나가 떴다. 그래서 **땅에서 시작한 돌진**(`attackMoveFromGround`)은 발밑 바닥 법선(`TryGetGroundNormal`: 발 위 0.3 m에서 아래로 `slopeProbeDistance` 0.6 m, `Ground` 레이어)을 재서, 수평 속도는 그대로 두고 그 이동이 바닥 면에 머무는 만큼의 위아래 속도를 준다. 돌진이 끝날 때 땅이면 남은 위쪽 속도를 0으로 한다. 공중에서 시작한 돌진과 위아래를 직접 정하는 이동(레이저 반동)은 그대로이다. 경사각을 낮추는 방법(5° 이하, 3 m 단상에 경사로 약 34 m)은 맵에 맞지 않아 택하지 않았다(사용자 결정: 14° 유지, 필드 담당 알림 `claude/RampSlopeNotice.md`).
   - **접지 유예 0.1초 (2026-12-27):** 땅에서 떨어진 직후 0.1초(`GroundGraceTime`)는 접지로 본다. 경사 꼭대기·경계에서 한두 프레임 뜨는 것을 덮는다. 점프는 유예를 쓰지 않는다(점프 순간 기록을 지움, 점프 직후 0.2초 규칙은 그대로).
   - **벽 매달림 (2026-12-27):** 점프 중 벽에 부딪히면 벽에 붙어 멈췄다(사용자 보고). 공중에서도 이동 입력이 매 물리 프레임 수평 속도를 다시 넣어 벽을 누르고, 몸 Collider의 기본 마찰(0.6)이 떨어지는 힘을 막았다. Root 캡슐에 마찰 없는 물리 재질 `Assets/GameData/Claude/Physics/PlayerNoFriction.physicMaterial`(마찰 0, Friction Combine Minimum, 반발 0)을 넣었다. 걷기는 속도를 직접 넣으므로 영향이 없다. Prefab `GlobalObjectIdHash` 그대로.
   - **구조물 위 접지 (2026-12-28):** ProtoField의 상자·기둥·벽·난간(`Wall` 레이어) 위에 올라가면 `Falling`이었다(사용자 보고). `groundLayerMask`에 `Wall`을 더했다(`WeaponSystem.md`의 "글러브 이동 속도, 스텝 후 딜레이, 흘리기 구간, 구조물 착지"). 무기별 최대 이동 속도(`moveSpeedBonus`, 글러브 7.5)도 같은 작업에서 더했다.
   - **Play 모드 미확인** (경사에 가만히 서 있을 때 미끄러지지 않는지도 본다).

**날리기 `Launch` (2026-12-30, 점프대용, `claude/JumpPadPlayerSync.md`):** 서버 `PlayerMovement.Launch(속도)`가 Rigidbody 속도를 넣고(중력은 물리) 접지를 false로 만든 뒤, 착지할 때까지 이동 입력만 무시한다(Animator는 `Falling` → `JumpLand`). 공중 공격의 몸 이동, 넉백, 경직·사망이 오면 끝난다(사용자 결정). 움직일 수 없는 상태면 날리지 않고 false. `StopLaunch()`로 끈다(낙사). 무기용 공격 이동(`StartAttackMove`)과 따로 둔 것은 무기 규칙이 바뀌어도 점프대가 영향받지 않게 하려는 것이다. Play 모드 미확인.

점프와 접지 판정은 Play 모드(SampleScene, ProtoField)에서 사용자가 정상 동작을 확인했다. 리팩토링 후에도 SampleScene에서 확인했다. 오르막 수정 후는 아직 확인하지 않았다(아래 "미검증 항목").

점프 State에는 Animator 담당이 새 클립을 연결했다(2026-12-23): `JumpStart` `HumanM@Jump01 - Begin`(0.67초), `JumpAir` `HumanM@Fall01`(1.00초, Loop), `JumpLand` `HumanM@Jump01 - Land`(0.60초). `JumpStart`는 약 0.6초 뒤 `JumpAir`로 넘어간다. 상세는 `PlayerBlendTree.md`를 참고한다.

## 공격

상세 흐름과 구성요소 대응은 `WeaponSystem.md`에 기록되어 있다.

1. 오너가 `Attack` 입력을 받으면 `PlayerCombat.OnAttack` → `PlayerCombatNetworkBridge.RequestAttack`이 `AttackRpc`로 서버에 공격을 요청한다. 우클릭은 `RequestSpecialAttack` → `SpecialAttackRpc`이다.
2. 서버의 `PlayerCombat.AttackEvent`가 공격 가능 여부를 검사한다. Scene에 `GameMatchRuler`가 있고 매치가 진행 중(`InProgress`)이 아니면 공격을 무시한다(대기 중, 종료 후). Ruler가 없는 SampleScene에서는 이 검사를 건너뛴다. 이어서 콤보 입력 구간(`PlayerActionGate.CanComboAttack`)이면 다음 타, `CanAttack`이면 1타이고, 그 외(사망, 피격 경직, 이미 공격 중, 마지막 타)는 무시한다. 공격 중의 입력은 보관하지 않으므로, 연타해도 공격이 끝나기 전에는 다음 공격이 나가지 않는다.
3. 검사를 통과하면 `PlayerWeaponHolder.PrepareComboAttack(step)`이 그 타의 판정 모양(`AttackTrackPoint`)과 데미지·경직치를 `AttackTracker.SetAttack`에 넘기고 `canMove`를 기억한다. 판정 모양은 DataSet의 부위(`AttackPart`)로 고른다: `Weapon` = 무기 Prefab 루트, `RightHand` = `RWeaponSlot`, `LeftHand` = `LWeaponSlot`, `RightFoot`/`LeftFoot` = 발 슬롯.
4. 이어서 `PlayerAnimator.PlayAttack(step)`이 `UpperAction` Layer Weight를 1로 올리고 `NetworkAnimator.SetTrigger`로 그 타의 Trigger(`Attack`/`Attack2`/`Attack3`)를 발송한다. (Weight를 0으로 되돌리는 것은 Animator의 `LayerWeightOnExitBehaviour`이다. 자세한 내용은 `PlayerBlendTree.md` 참고)
5. 공격 클립의 애니메이션 이벤트 `OnStartAttackTracking`, `OnStopAttackTracking`을 `PlayerAnimator`가 받아 `AttackTracker.StartTracking`, `StopTracking`을 호출한다. 서버에서만 동작한다. 판정 시점은 `WeaponSystem.md`의 "공격 클립과 판정 이벤트"에 있다. `OnStopAttackTracking`이 오면 콤보 입력 구간이 열린다. Attack State의 기준 클립 `Sword And Shield Attack`은 Override 슬롯을 찾는 기준으로만 남아 있다.
6. 공격 중(`PlayerAnimator.IsAttacking`이 true인 동안)에는 서버가 재공격, 점프, 상호작용(E, 줍기 포함)을 무시하고, 몸의 방향을 고정한다. 이동은 그 공격의 `canMove`에 따른다. 공격 State를 빠져나오면 풀린다. 판단은 `PlayerActionGate`가 한다. 상세는 `WeaponSystem.md`의 "공격 중 행동 제한"과 `PlayerBlendTree.md`를 참고한다.
7. 사망 중(HP 0 이하)이거나 피격 경직 중에는 `PlayerActionGate`가 공격, 점프, 회전, 상호작용, 이동을 모두 막는다. 매치 카운트다운 중(3초, `GameMatchRuler.IsActionLocked`)에도 이동, 점프, 회전, 상호작용을 막는다(공격은 위 2번의 매치 상태 검사가 막는다, 2026-12-26). 경직은 경직 시간(0.5 ~ 1.5초) 뒤, 사망은 재시작으로 HP가 돌아오면 풀린다. Ruler가 없는 SampleScene에서는 재시작이 없으므로, HP가 0이 된 Player는 다시 접속할 때까지 행동할 수 없다.
8. 공격 중에 맞아 경직되면 공격이 취소된다. 경직이 걸리지 않는 약한 공격에 맞으면 공격은 이어진다(아래 "피격").
9. **콤보와 특수 공격 (2026-12-23):** 좌클릭은 무기마다 최대 3타 콤보이다. 현재 타의 판정이 끝난 뒤 `comboInputTime`초(공통 값, 처음 0.2초, `Y Bot (1)`의 `PlayerAnimator`에서 조정) 안에 누른 좌클릭만 다음 타가 되고, 그 외의 입력은 버린다. 우클릭은 특수 공격이며 콤보와 독립이다. 특수 공격이 없는 무기는 우클릭을 무시한다. 맨손은 오른손 잽(`RightHand`) → 왼손 잽(`LeftHand`) 2타이다. 상세는 `WeaponSystem.md`의 "콤보 공격과 특수 공격"을 참고한다.
10. **점프 공격과 전신 지상 특수 (2026-12-23):** 공중(`PlayerAnimator.IsAirborne`)에서 좌클릭은 점프 일반(`PrepareJumpAttack`, `PlayJumpAttack`), 우클릭은 점프 특수(`PrepareJumpSpecialAttack`, `PlayJumpSpecial`)이다(한 번만, 착지해도 끝까지). 지상 특수는 전신으로 재생되고 그동안 이동할 수 없다. 콤보 중 우클릭은 지상 특수로 마무리된다. 지상 ↔ 공중은 연계하지 않는다. 맨손의 점프 공격은 발차기로, 발 슬롯(`RFootSlot`, `LFootSlot`)의 판정 모양으로 맞는다. 상세는 `WeaponSystem.md`의 "점프 공격과 전신 지상 특수"를 참고한다.
11. **투척 공격 (2026-12-25):** 공격 항목에 투척 DataSet(`projectile`)이 있으면 판정 모양 대신 `PlayerProjectileLauncher`가 맡는다. 투척 클립의 이벤트 `OnThrowProjectile`(손을 떠나는 순간)에 탄창에서 하나를 쓰고, 오른손에서 조준점 방향의 포물선으로 투사체를 날린다. 탄창이 비면 예비가 있을 때 자동 재장전, R은 미리 채우기이고, 다 쓰면 던지는 모션이 끝난 뒤 맨손으로 돌아간다. 배트의 치는 공은 누른 순간 공이 떠 있고 휘두르기 판정도 함께 한다(2026-12-26). 상세는 `WeaponSystem.md`의 "투척 무기", "배트 야구공 치기"를 참고한다.
12. **공격 효과 (2026-12-25, 양손 망치):** 공격 항목의 칸으로 공격 중 이동 속도 배율, 맞은 상대의 넉백 세기, 돌진(판정 시작 순간 몸 정면으로 밀고, `Wall`에 닿으면 멈춰 무적 없는 경직), 착지 충격파(점프 공격이 착지하는 순간 망치 머리 아래 범위 판정, 본타에 맞은 상대는 제외)를 쓴다. 상세는 `WeaponSystem.md`의 "양손 망치"를 참고한다.

## 무기 교체

상세 내용은 `WeaponSystem.md`에 기록되어 있다.

1. 서버의 `PlayerWeaponHolder.Equip`이 `equippedWeaponId`(NetworkVariable)를 바꾼다.
2. ID가 바뀌면 서버와 모든 클라이언트의 각 인스턴스가 진행 중인 판정을 끝내고(`AttackTracker.StopTracking`), `RWeaponSlot` 하위의 무기 오브젝트를 교체하고, 새 무기 Prefab의 `PlayerWeapon.DataSet`을 읽어 공격 클립(Override 슬롯 6개)을 교체한다. 무기에 없는 슬롯은 자리표시용 클립으로 되돌린다. DataSet은 모든 머신에 같은 에셋이므로 동기화하지 않는다. 이어서 `WeaponChanged`를 발행한다(`PlayerAnimator`는 이때 콤보를 끊는다).
3. 필드의 무기 Pickup을 E로 주우면 서버가 `Equip(weaponPrefab)`을 호출한다. 들고 있던 무기는 사라지고, Pickup은 디스폰된다(`InteractionSystem.md`). 사용자가 Play 모드에서 확인했다(리팩토링 후에도 확인).
4. 무기는 줍기, 다 쓴 무기 버리기(`Discard`), 재시작(`ResetToDefault()`)으로 바뀐다. 이전의 테스트 교체 키(`WeaponSwapTest`, Q)는 무기 줍기를 확인한 뒤 삭제했다.
5. `ResetToDefault()`는 맨손(ID 0)으로 되돌린다. 매치 재시작 때 `GameMatchRuler`가 호출한다(`GameMatchRuler.md`). 재시작 후 맨손으로 돌아가는 것을 사용자가 확인했다(리팩토링 전).

무기 Prefab 루트의 위치와 회전은 (0, 0, 0)이라 무기는 `RWeaponSlot`을 그대로 따라간다(`HeavyBatWeapon`은 scale 1.5). 공격 모션 교체와 무기 방향, 그리고 Client에서 교체한 무기가 Host 화면에도 보이는 것을 사용자가 Play 모드에서 확인했다(리팩토링 전, 당시 Q 교체로 확인). 새 무기를 추가하는 순서는 `WeaponSystem.md`의 "무기 추가 방법"을 따른다.

## 피격

상세 내용은 `WeaponSystem.md`의 "피격 반응"에 기록되어 있다.

1. 추적 중인 `AttackTracker`가 `LateUpdate`에서 판정 모양의 이전 포즈와 현재 포즈(`AttackPose`, 판정 점은 간격 `depth` 이하로 보간됨)로 스윕 데이터(`AttackSweepData`, `Assets/Scripts/Player/Claude/AttackData.cs`)를 만든다.
2. 막는 오브젝트(`Wall` 레이어의 Collider)를 판정 점마다 물리 질의로 찾는다. 가장 먼저 닿은 시점이 막힘 시점이다.
3. `DetectSystem`의 피격 대상 목록에 있는 각 Player(자기 자신, 이번 공격에서 이미 맞은 대상 제외)에 `IHurtTarget.TryGetContact(sweepData)`로 **판정만** 질의한다. `Player.TryGetContact`는 피격 무적(경직 시간 + 0.1초)이나 시작 무적 중이면 접촉 없음을 돌려준다(공격이 통과). 아니면 `PlayerHurtBoxManager.TryGetContact`가 **궤적을 따라 가장 먼저 닿은 부위**와 그 비율 t를 고른다(같으면 더 깊이 들어간 부위).
4. 막힘 시점보다 먼저 닿은 Player만 t 순서로 `Player.ApplyHit`을 호출한다(같으면 막힘이 먼저). 맞은 대상은 이번 공격의 처리함 목록에 넣어, 같은 공격 중에는 한 번만 처리한다. 막혔으면 이번 공격의 판정을 끝낸다(벽 뒤의 상대는 맞지 않는다).
5. `Player.ApplyHit`에서 선택된 `PlayerHurtBox.GetDamage`가 최종 피해(`기본 대미지 × 부위 계수`)를 돌려주고, `Player.TakeDamage`가 **보호막(아이템)이 먼저 흡수한 뒤 남은 값만** `SetHealth`로 HP에서 깎는다(2026-12-27). 피해 처리는 피격 대상이 하며, 관련 정보는 `DamageTax`로 전달한다.
6. **경직 판정 (2026-12-26):** 공격의 경직치(`DamageTax.StaggerPower`)가 맞는 쪽의 지금 저항치(`PlayerWeaponHolder.CurrentStaggerResistance`, 기술 중이면 그 기술의 배율) 이상이면 경직이다. 그 뒤 `OnHitApplied`가 피격 반응을 시작한다. HP가 남아 있고 경직이면 경직(0.5초 + 차이 1당 0.1초, 최대 1.5초)과 피격 무적(경직 + 0.1초)을 시작하고, `PlayerAnimator.PlayHit(경직 시간)`이 `HitSpeed`를 맞춘 뒤 판정을 끝내고(`AttackTracker.StopTracking`) 남은 공격 Trigger를 지우고 `Hit` Trigger로 공격을 취소한다. 경직이 아니면 하던 행동이 그대로 이어진다. 두 경우 모두 `PlayerMovement.ApplyKnockback`이 판정 기준점(`AttackTrackPoint.center`) 반대 방향으로 밀어낸다(기본 약 0.4m).
7. HP가 바뀌면 서버의 `OnHealthChangedServer`가 `PlayerAnimator.SetDead(HP <= 0)`로 Animator `IsDead`를 맞춘다. 죽는 순간 판정을 끝내고, 되살아날 때(재시작) 남은 Trigger를 지운다.
8. 매치 중 HP가 0이 되면 `GameMatchRuler`가 그 Player의 패배로 판정한다. HP가 0 이하인 동안은 `PlayerActionGate`가 모든 행동을 막고, Animator는 `Death` State로 간다.
9. **테스트:** 오너가 H(`TestHit`)를 누르면 `PlayerHitTest`가 서버에 요청해 `Player.TestHit(10)`이 정면에서 맞은 것처럼 피해와 피격 반응을 적용한다(부위 판정과 경직 판정은 건너뛰고 항상 1초 경직). 혼자서 피격 모션이 재생되는 것을 사용자가 확인했다.

## 아이템 효과 (2026-12-27)

매치/필드 담당의 필드 아이템(`claude/ItemSystem.md`) 효과를 Player에 연결했다(`claude/ItemEffectPlayerRequest.md`, 협의 `claude/MatchPlayerSync.md`, 사용자 승인).

| 효과 | Player 쪽 처리 |
|---|---|
| 줍기 | Root에 `PlayerItemEffects`를 붙였다. 없으면 아이템을 주울 수 없다. Player Prefab `GlobalObjectIdHash`는 바뀌지 않았다(3968898619) |
| 회복 | `PlayerItemEffects`가 `SetHealth(+)`로 한다. Player 코드 변경 없음 |
| 공격력 증가 (데미지 × 1.5, 경직치 + 1, 10초) | **공격을 시작한 순간 기준.** 서버 `PlayerWeaponHolder.PrepareAttack`이 공격자 `PlayerItemEffects`의 `DamageMultiplier`, `StaggerBonus`를 한 번 읽어(`ReadItemEffects`) 그 공격의 근접(`AttackTracker.SetAttack`), 투척(`Launcher.SetPending` → 날아가는 투사체에 저장), 광선(`BeamCaster.StartBeam`, 끝날 때까지 같은 값), 충격파(공격 시작 때 값을 기억)에 넘긴다. 투척의 고정 데미지·경직치(야구공 15, 5)에도 적용한다. 콤보는 타마다 그 순간 값이다 |
| 보호막 (40, 10초) | 맞은 쪽 `Player.TakeDamage`가 부위 계수를 곱한 최종 피해를 `PlayerItemEffects.AbsorbDamage`에 먼저 넣고 남은 값만 HP에서 깎는다. 경직·넉백·타격 이펙트는 흡수와 관계없이 그대로이다. 테스트 키 H(`TestHit`)도 같은 함수를 지나 보호막을 시험할 수 있다 |

- **기준 시점의 의미:** 돌멩이는 클릭 ~ 손을 떠나는 순간 0.63초, 야구공은 클릭 ~ 치는 순간 1.42초 차이가 있다. 클릭할 때 버프 중이었으면 날아가는 동안 버프가 끝나도 1.5배이다(사용자 결정 "던진 순간"을 "공격을 낸 순간"으로 맞춤).
- **구조:** 보호막 흡수를 `PlayerHurtBox`가 아니라 `Player`에서 하는 이유는, 부위 판정 부품이 아이템 시스템을 알지 않게 하고 HP를 깎는 곳을 `TakeDamage` 한 곳으로 모으기 위해서이다(`claude/MatchPlayerSync.md` 질문 4).
- 값은 서버 판정에서만 쓴다. **Play 모드 미확인** (ProtoField에서 아이템이 나온다).
- **버프 이펙트 (2026-12-27, 사용자 승인):** 이펙트는 아이템 데이터(`ItemData`의 `activeEffect`, `blockEffect`)에 등록한다. `PlayerEffectSpawner`가 모든 화면에서 공격력 증가·보호막이 남아 있는 동안 그 아이템의 `activeEffect`를 몸(BodySlot)에 붙이고, 끝나면 꼬리 소멸로 지운다. 보호막이 피해를 막을 때마다(`PlayerItemEffects.ShieldBlocked`, 서버 RPC) `blockEffect`를 몸에 한 번 낸다. 화면이 어떤 아이템인지 알도록 `PlayerItemEffects`에 아이템 목록(`itemCatalog`, Prefab에 3개 등록)과 목록 번호 동기화를 더했다(매치/필드 담당 파일, 알림 `claude/ItemBuffEffectNotice.md`). Play 모드 미확인.
- **버프 이펙트 등록과 회복 이펙트 (2026-12-28, `claude/BuffEffectDeliveryRequest.md`):** `Power_ItemData.activeEffect` = `FX_Buff_Power`, `Shield_ItemData` = `FX_Buff_ShieldActive` / `FX_Buff_ShieldBlock`. 회복은 즉시 효과라 새 칸 `ItemData.applyEffect`(효과가 적용되는 순간 몸에 한 번, 2초 뒤 지움)를 더했다. 서버 `PlayerItemEffects.ServerApply` 끝에서 `ItemAppliedRpc(아이템 번호)` → 모든 화면 `ItemApplied` → `PlayerEffectSpawner`가 낸다(죽은 상태의 회복은 알리지 않음). `Heal_ItemData.applyEffect` = `FX_Buff_Heal_Green`(사용자 결정 초록). 매치/필드 담당 파일 변경 알림은 `claude/ItemBuffEffectNotice.md`. Play 모드 미확인.
- **무기 효과음 (2026-12-28):** `WeaponSystem.md`의 "무기 효과음".

## 발소리 (2026-12-30)

설계안 `claude/FootstepSoundPlan.md`(A안), 소리 `SoundEffect/FootstepSoundDelivery.md`. 사용자 지시로 진행했다.

- **`PlayerFootstepSound`** (`Assets/Scripts/Player/Claude/PlayerFootstepSound.cs`, `Y Bot (1)`에 부착, 모든 화면에서 돈다). `Base Layer`가 `Movement` State(전환 중 아님)이고 `IsGrounded`가 true, `Speed` > 0이면, 그 State 재생 위치(한 바퀴 0~1)가 발이 닿는 지점을 지나는 순간 그 발 본 위치에서 `SoundManager.PlaySfxAt`. 네트워크를 쓰지 않는다(Animator 값이 이미 동기화된다). 재생 위치를 보므로 Animator가 화면 밖에서 뼈 갱신을 멈춰도(`CullUpdateTransforms`) 발소리는 난다.
- **발 닿는 지점 (에디터 측정, 발 높이가 최저 + 4 cm 아래로 내려가는 순간):** 앞·옆 걸음 왼발 0.89 / 오른발 0.35, 뒤 걸음(`MoveY` < -0.5) 왼발 0.57 / 오른발 0.13. 4방향 Kevin `Walk01` 클립(0.8초) 기준이다. 무기별 이동 클립으로 바꾸면 박자가 다를 수 있어 다시 잰다.
- **바닥 재질:** 발 위 0.3 m에서 아래로 0.6 m Raycast(`surfaceLayerMask` 136 = `Ground` + `Wall`). 맞은 Collider(또는 부모)에 **`FootstepSurface`**(`Assets/Scripts/Player/Claude/FootstepSurface.cs`, 칸 `footstep` = Cue 하나)가 있으면 그 Cue, 없으면 `defaultFootstep` = `SC_Footstep_Rock`. **필드의 바닥에 `FootstepSurface`를 붙이는 Scene 작업은 필드(Scene) 담당이 한다**(사용자 결정, 요청서 `claude/FootstepSurfaceRequest.md`). 그 전에는 모든 바닥이 돌 소리이다.
- Cue: `SC_Footstep_Rock`, `SC_Footstep_Dirt`, `SC_Footstep_Metal` (`Assets/GameData/Claude/Sound/`, 공간음, 15 m, 동시 2개).
- 컴파일 오류 0건, `GlobalObjectIdHash` 그대로(3968898619). **Play 모드 미확인.**

## 게임 내 메뉴 (입력 차단과 커서)

UI 담당이 만든 게임 내 메뉴(`MenuUI`, ESC로 열고 닫음, 지금은 SampleScene에만 있음, `UISystem.md`)가 열려 있는 동안 Player 입력을 막는다(Player 담당 결정: 모든 게임 입력 차단, 이후 바꿀 수 있음).

1. 오너의 `PlayerMenuInputBlocker.OnNetworkSpawn`이 Scene에서 `MenuUI`를 찾아 `OpenStateChanged`를 구독한다. 메뉴가 없으면 아무것도 하지 않는다. 이미 열려 있으면 바로 차단한다.
2. **열림:** `PlayerInput.DeactivateInput()`으로 Player의 입력 맵을 끈다. 누르고 있던 이동은 취소(`canceled`)되어 서버에 정지가 전달되고 캐릭터가 멈춘다. 공격, 점프, 상호작용, 시점(`Look`), 테스트 키도 들어오지 않는다. 이어서 `PlayerCameraController.SetMenuOpen(true)`가 커서를 풀고 보이게 하며 시점 회전을 멈춘다.
3. **닫힘:** `ActivateInput()`으로 입력을 다시 켜고, `SetMenuOpen(false)`가 커서를 다시 잠근다. 이동 키를 누르고 있으면 다시 이동한다.
4. ESC는 `MenuUI`가 키보드에서 직접 읽으므로 Player 입력을 꺼도 메뉴를 닫을 수 있다.
5. 메뉴는 로컬 화면에만 있어 서버는 메뉴 상태를 모른다. 그래서 서버 Gate가 아니라 오너의 입력 쪽에서 막는다. 메뉴가 열려 있어도 서버에서는 맞을 수 있다(1:1 실시간 대전이라 게임은 멈추지 않는다).
6. **메뉴를 찾는 방법:** UI 문서는 `GameClient` → `UIManager.Menu`로 찾도록 안내하지만, `GameClient`에는 `UIManager`나 메뉴를 꺼내는 공개 속성이 없다. UI 담당 파일을 고치지 않으려고 Scene에서 `FindAnyObjectByType<MenuUI>()`로 찾는다. `GameClient`에 메뉴 속성이 생기면 그쪽으로 바꿀 수 있다(아래 "다른 담당에게 요청").

## 상호작용

상세 내용은 `InteractionSystem.md`에 기록되어 있다.

1. 대상의 트리거 범위에 Player가 들어오면 `PlayerInteraction`의 후보에 들어간다.
2. 오너에서 후보 중 카메라 정면 기준 조건을 충족하는 대상 하나에 활성화(Focus)를 전달한다. 활성화된 대상의 안내 문구(`Pick Bat` 등)는 UI가 대상 위에 표시한다(`UISystem.md`).
3. 오너가 E를 누르면 `InteractionNetworkBridge.RequestInteract`가 `RequestInteractRpc`로 서버에 요청하고, 서버의 `PlayerInteraction.ServerTryInteract`가 후보 목록, `PlayerActionGate.CanInteract`(사망, 피격 경직, 공격 중), 대상의 `CanInteract`로 검증한 뒤 `Interact`를 실행한다. 행동할 수 없을 때 온 요청은 버린다.
4. 현재 상호작용 대상은 무기 Pickup(`WeaponPickup`, `ClaudeScript`, `Assets/Scripts/GameSystem/Claude/Interaction/`)이다.

---

# 설계 결정

## 서버 권한 구조

오너 클라이언트는 입력만 보내고, 이동, 점프, 공격 판정, Animator 값 설정은 서버가 한다. `NetworkTransform`의 권한(Server)과 맞춘다. Trigger(`Attack`, `Jump`, `Hit` 등)는 `NetworkAnimator.SetTrigger`로 보내 비소유 클라이언트에도 동기화한다. Animator 관련 NGO 규칙은 `PlayerBlendTree.md`에 기록되어 있다.

## 원본을 남기고 새 Player로 옮긴다 (리팩토링)

원본 프로토타입은 그대로 두고, 같은 동작의 새 Player를 만든 뒤 구조를 정리했다(사용자 결정). 단계 순서(옮기기 → 공격 판정 분리 → 정리)도 사용자가 승인했다. Test namespace의 공용 타입도 리팩토링 대상으로 보고 `ClaudeScript`로 옮겼으며, 원본의 참조도 새 타입으로 바꿨다(복사본을 두지 않음, 사용자 결정). 쓰지 않는 필드는 지웠다(사용자 결정). 외부 코드용 인터페이스는 더 만들지 않고, 개발 중 필요해지면 그때 만든다(사용자 결정). 상세는 `claude/PlayerRefactor.md`를 참고한다.

## 공격 판정 추적은 Player 시스템(AttackTracker)이 한다

무기에 붙어 있던 공격 추적을 GamePlay의 `AttackTracker`로 분리했다(리팩토링 2단계). 무기 Prefab은 판정 코드 없이 데이터(`PlayerWeapon.DataSet`)와 판정 모양(`AttackTrackPoint`)만 갖고, 맨손은 몸 부위 공격이 된다. 몸 슬롯과 무기 Prefab이 같은 `AttackTrackPoint`를 쓰므로, 공격마다 Holder가 부위에 맞는 모양 하나를 골라 Tracker에 넘기기만 하면 된다. 오른손 판정은 `RWeaponSlot`에 `AttackTrackPoint`를 붙이는 방식으로 정했다(사용자 결정: A안). `LWeaponSlot`과 좌우 대칭이며, 이후 양손 무기가 추가될 때 두 손 슬롯을 같은 방식으로 쓸 수 있다(사용자 의견). 상세는 `WeaponSystem.md`를 참고한다.

## 피해 처리 주체는 피격 대상

공격 받은 주체가 피해 처리를 한다. 공격 판정(`AttackTracker`)은 피해에 필요한 정보를 `DamageTax`로 전달하고, 피격 대상이 HP를 변경한다(`PlayerHurtBox.GetDamage`로 부위 계수를 곱한 최종 피해 → `Player.TakeDamage`가 보호막 흡수 → `SetHealth`. HP를 깎는 곳은 `TakeDamage` 한 곳이다, 2026-12-27). 피격 반응(경직 판정, 경직, 무적, 넉백)도 피격 대상인 `Player`가 시작한다.

## 피격 경직은 Runtime Data에 두고 코드가 판단한다

- 경직 종료 시각과 피격 무적 종료 시각을 `Player`(Runtime Data)에 둔다(사용자 의견).
- 경직 시간은 코드가 정하고(2026-12-26부터 경직치와 저항치 차이로 0.5 ~ 1.5초), Animator의 `Hit` State 길이로 판단하지 않는다. Animator는 `Hit`을 받아 모션만 재생하고, 코드가 `HitSpeed`로 모션 길이를 경직 시간에 맞춘다. Animator가 판정 기준이 되면 행동 제한 시간이 Exit Time에 따라 달라진다.
- 피격 무적은 경직 시간보다 0.1초 길다(무기 기획서 결정, 2026-12-26). 이전에는 무적 = 경직 전체(1초)였다.
- 경직이 걸리는지는 맞는 순간의 저항치와 공격의 경직치로 정한다(쌓지 않음, 기획서 결정).
- 상세와 다른 선택지는 `WeaponSystem.md`의 "피격 반응"을 참고한다.

## Bridge 분리

네트워크 전달(RPC)을 맡는 Bridge(`PlayerMovementNetworkBridge`, `PlayerCombatNetworkBridge`, `InteractionNetworkBridge`)를 `PlayerMovement`, `PlayerCombat`, `PlayerInteraction`과 분리한 것은 책임 분리 때문이다. 테스트용 RPC(`PlayerHitTest.TestHitRpc`)는 지우기 쉽게 Bridge가 아니라 테스트 컴포넌트 안에 두었다.

## HurtBox 판정 구조

공격 판정 모양의 궤적이 지나가면, 피격 대상의 판정 질의(`IHurtTarget.TryGetContact`)를 거쳐 연산 책임이 `PlayerHurtBoxManager`로 인계되고, 궤적을 따라 가장 먼저 닿은 부위를 고른 뒤 `ApplyHit`으로 데미지를 계산하는 형태로 의도된 구조이다. 판정과 적용을 나눈 것은 막는 오브젝트와의 순서를 정하기 전에 데미지가 들어가면 안 되기 때문이다. 부위별 HurtBox는 Collider 없이 본을 따라가는 가상 영역(캡슐)이다. Player 후보 탐색은 Root Collider가 아니라 피격 대상 목록(`DetectSystem`)으로 하고, 막는 오브젝트는 등록 없이 물리 질의로 찾는다(Root Collider는 몸 충돌만 맡는다). 설계 과정과 택하지 않은 방식은 `WeaponSystem.md`의 "피격 판정 재설계"에 있다(2026-12-24).

## Root Collider는 캡슐 하나

- Player(한 Object)에는 Collider가 하나만 있어야 의도대로 동작한다.
- 처음에는 눕는 피격 모션을 고려해 연산이 쉬운 구(반지름 1)를 썼으나, 플레이어끼리 중심 간 2m 안으로 접근하지 못하는 문제가 있어 캡슐 하나로 바꿨다.
- 플레이어는 서로 겹치면 안 되지만, 마주 보고 가까이 붙는 것은 허용한다. 캡슐 반지름 0.35 기준으로 중심 간 약 0.7m까지 붙는다.
- 실제 부위 판정은 HurtBox가 본 위치로 계산하고, 공격 판정 후보 탐색은 피격 대상 목록으로 한다. 따라서 Root Collider는 몸 충돌만 맡으며, 크기를 몸에 맞게 정할 수 있다. (부위가 Collider 밖으로 나와 판정에서 빠지는 문제 때문에 후보 탐색을 Collider에서 분리했다)

## 점프 직후 접지 판정은 시간으로 막는다 (2026-12-26)

- 점프 직후 바닥에서 떨어지기 전 몇 프레임 동안 바닥에 닿아 있어 바로 착지로 판정되는 문제를, 점프한 순간부터 0.2초 동안 접지로 보지 않는 것으로 막는다.
- 이전 방식(Y 속도 0.1 m/s 초과면 접지 아님)은 오르막을 걸어 오를 때도 상승 속도가 생겨 `Falling`으로 넘어갔다(ProtoField 14° 오르막, 사용자 보고).
- 택하지 않은 방식(B안): 바닥 기울기를 재서 경사로 생기는 상승 속도만큼 기준을 올린다. 바닥 법선을 구하는 레이캐스트가 더 필요해 복잡하다.

## Player는 UI 대신 GameClient에 알린다

로컬 Player의 데이터가 준비되었다는 사실만 `GameClient`에 알리고, 그 데이터를 어디에 쓸지는 `GameClient`가 정한다(프로토타입 초기에는 UI를 직접 호출했다). Client 측 시스템이 늘어나도 Player 코드는 바뀌지 않는다. UI 초기화 시점은 HP/MP 값이 확정되는 시점(`isDataInitialized`)과 같아야 하므로, 기존 대기 흐름의 끝에서 Player가 한 번 알리는 방식(Push)을 택했다. 상세는 `UISystem.md`를 참고한다.

## Player는 매치 참가만 알리고, 승패는 Ruler가 정한다

매치의 "접속 완료" 기준은 두 Player의 HP 초기화가 끝난 시점이고, 그 시점은 Player의 서버 RPC(`RequestInitialDataRpc`)만 안다. 그래서 서버 RPC 끝에서 Player가 `GameMatchRuler`에 한 번 알린다(Push, `GameClient` 등록과 같은 방식). "HP 0 = 패배"는 매치 룰이므로 Player가 아니라 Ruler가 HP 변화를 보고 판정한다. 공격 가능 여부는 `PlayerCombat`이 서버 검사 단계에서 Ruler의 상태를 읽어 판단한다. Ruler는 Player를 `IMatchPlayer`로만 알아, Player를 다시 바꿔도 Ruler를 고치지 않는다(리팩토링 1단계). 상세는 `GameMatchRuler.md`를 참고한다.

## Player는 입장 Scene(ProtoField) 안에서 생성된다

Title에서는 Player를 만들지 않고, ProtoField의 `PlayerSpawner`가 만든다(사용자 결정). Player가 Scene 전환을 넘어 살아남지 않으므로 Ruler 재등록, UI 초기화 문제가 생기지 않고, 위 초기화 흐름을 Player 코드 변경 없이 그대로 쓴다. 카메라 참조 문제(`ClientCamera.md`의 "알려진 문제")는 이후 카메라 컨트롤러가 스스로 카메라를 다시 가져오게 해 해결했다. 상세는 `EntrySystem.md`를 참고한다.

## 행동 가능 여부는 PlayerActionGate 한곳에서 판단한다

사망, 공격 중, 피격 경직처럼 행동을 막는 조건이 늘어나면, 각 행동의 검사 위치(`PlayerCombat`, `PlayerMovement`, `PlayerInteraction`)마다 조건이 늘어난다. 그래서 조건을 서버의 `PlayerActionGate` 한곳에 모으고, 각 위치는 Gate에 묻기만 한다(사용자 결정: 각 위치에 검사를 추가하는 방식 대신 Gate 방식). HP 0이면 모든 행동을 막는다(사용자 결정). 피격 경직 중에도 모든 행동을 막는다(사용자 결정). 피격 경직을 추가할 때 검사 위치는 바꾸지 않고 Gate만 고쳤다. Gate는 HP와 `Player.IsHitStunned`(경직 시간만, 무적 연장 0.1초는 포함하지 않음)를 읽는다. 상세는 `WeaponSystem.md`를 참고한다.

**매치 카운트다운 잠금 (2026-12-26, `claude/MatchActionLockRequest.md`, 사용자 결정):** 매치 시작 전 카운트다운 3초 동안 `GameMatchRuler.IsActionLocked`가 true이면 Gate가 `CanMove`, `CanJump`, `CanRotate`, `CanInteract`를 false로 돌려준다(`IsMatchLocked`). 카메라 둘러보기는 막지 않는다(카메라는 오너 화면에서 돈다). 몸 방향은 Ruler가 카운트다운 시작 때 맞춘 스폰 방향 그대로이다. 공격은 `PlayerCombat`의 매치 상태 검사(`InProgress`가 아니면 무시)가 이미 막아 Gate의 `CanAttack`에는 넣지 않았다(같은 조건을 두 곳에서 막지 않으려고). 재장전(R)도 매치 상태 검사를 거치지 않지만, 카운트다운 시작 때 무기가 맨손으로 돌아가므로 영향이 없다. "언제 막는가"는 Ruler가 정하고 Gate는 값만 읽는다. Ruler가 없는 SampleScene에서는 false이다.
- **잠금이 풀릴 때:** 카운트다운 중 카메라를 돌려 두면, 풀리는 순간 몸이 기존 복귀 회전(초당 720°)으로 카메라 방향을 향해 돈다. 키를 누른 채 기다리면 풀리는 순간 바로 움직인다(시작 신호와 함께 달려 나감). 둘 다 요청서의 의도대로 그대로 두었다.
- Play 모드 미확인.

> 그 외 현재 구조(Movement/Combat 분리)의 설계 이유는 확인된 바가 없어 기록하지 않았다. 이유가 정리되면 이 섹션에 추가한다.

---

# 확인된 사항

아래는 사용자가 Play 모드에서 확인한 내용이다. 리팩토링 전 항목은 원본 프로토타입에서 확인한 것이다.

- **리팩토링 후 동작 (SampleScene, 2026-12-24):** 리팩토링 1~3단계를 마친 새 Player의 이동, 점프, 콤보, 점프 공격, H 피격 테스트, 무기 줍기, HP Bar가 원본과 같게 동작하는 것을 사용자가 확인했다.
- **레이저 헬멧 (2026-12-25):** 모든 기능이 동작하는 것을 사용자가 Play 모드에서 확인했다(임시 클립, `WeaponSystem.md`).
- **피격 판정 재설계 (2026-12-24):** 부위 15개의 피격 부위와 `Wall` 레이어 벽 막힘(Blocked)을 다각도에서 확인했고 만족스럽다(사용자). 무기 애니메이션에 따른 궤적 표시(`AttackTracker.drawDebug`)도 확인했다.
- **공격 중 행동 제한:** 공격 연타 시 한 번만 나가고, 공격 중 점프와 E가 무시되며, 몸 방향이 고정되고, 공격하며 걸을 수 있다.
- **공격 후 정면 복귀:** 공격이 끝나면 몸이 카메라 방향으로 돌아간다(즉시 방식일 때). 이질감이 있어 이후 부드러운 복귀로 바꿨다.
- **무기 줍기:** 주운 무기가 장착되고, Pickup이 사라진다(`InteractionSystem.md`).
- **맨손 데미지:** 맨손 공격에 데미지 10이 들어간다.
- **사망 중 행동 제한:** 사망한 Player는 이동, 회전, 점프, 공격, 줍기를 할 수 없다. 재시작 후에는 정상으로 행동한다. Gate 도입 후에도 공격 중 제한은 그대로이다.
- **피격 모션 (테스트 키 H):** SampleScene에서 혼자 H를 누르면 피격 모션이 재생된다. 계속 맞아 사망하면 Ruler가 없는 SampleScene에서는 되살아나지 않는다. 재시작 시 되살아나는지는 실제 플레이 흐름(Title → ProtoField)에서 확인할 예정이다(사용자).
- **매치 참가와 공격 차단 (Ruler가 있던 SampleScene):** HP 초기화 후 `RegisterReadyPlayer`로 두 Player가 등록되어 매치가 시작되고, 대기 중과 종료 후에는 공격이 무시된다(`GameMatchRuler.md`).
- **GameClient 등록과 HP Bar:** 로컬 Player 등록 후 HP Bar가 표시되고, 매치 재시작 후 최대값으로 돌아온다(`UISystem.md`, `GameMatchRuler.md`).
- **재시작 시 맨손:** 매치 재시작 후 양쪽 Player가 맨손으로 돌아가고, 다시 무기를 주울 수 있다.
- **ProtoField 입장 후 Player 생성과 매치 참가:** `PlayerSpawner`가 Host와 Client의 Player를 생성하고, 두 Player가 `GameMatchRuler`에 등록되어 매치가 시작된다(함께 입장, 늦게 참가 모두). Client 화면에도 Host의 Player가 보인다(`EntrySystem.md`).
- **ProtoField에서 점프:** ProtoField에서도 점프가 정상 동작한다. 바닥 레이어 변경(`Default` → `Ground`)이 확인되었다.
- **Ruler 제거 후 SampleScene:** 혼자 접속해도 공격이 나간다. Player Spawn마다 `GameMatchRuler not found` 경고 로그가 남는 것은 의도한 동작이다(사용자 결정).
- **Scene 재로드 시 Player 유지:** 접속 중 Scene을 다시 로드하면 Player는 유지되고 Scene의 Main Camera만 새로 생겨 카메라 오류가 났다(당시 임시 재로드에서 확인). 지금은 재로드를 쓰지 않고, 입장도 Player를 ProtoField에서 만드는 방식이라 이 문제를 피한다. 카메라 컨트롤러도 파괴된 카메라를 다시 가져오도록 고쳤다(`ClientCamera.md`).

---

# 미검증 항목

아래는 Prefab과 코드를 읽어서 확인한 내용이며, Play 모드에서 동작을 확인한 것은 아니다. 확인되면 이 섹션에서 지우거나 설계 결정으로 옮긴다.

- **오르막 접지 (2026-12-26):** ProtoField 오르막(`Ramp_N`, `Ramp_S`)을 걸어 오를 때 `Falling`으로 넘어가지 않는지, 점프 직후 바로 착지로 판정되지 않는지(점프가 이전처럼 `JumpStart` → `JumpAir`로 가는지) 확인하지 않았다. 오르막 꼭대기를 넘거나 내리막을 빠르게 내려갈 때 몸이 잠깐 떠 `Falling`이 짧게 나올 수 있다(보고되지 않음. 생기면 땅에서 떨어진 직후 짧은 유예 시간을 둔다).
- **경직 규칙 (2026-12-26):** 경직치·저항치 비교, 0.5 ~ 1.5초 경직과 +0.1초 무적, 경직이 아닐 때 공격이 이어지는지는 확인하지 않았다(`WeaponSystem.md`의 "미검증 항목").
- **리팩토링 후 Title → ProtoField 흐름:** 리팩토링 후 입장, 매치 시작, 재시작(HP, 맨손, 위치), 원격 Client 화면은 아직 확인하지 않았다. 사용자가 작업이 모두 끝난 뒤 확인하기로 했다.
- **`PlayerNetworkAnimator` 권한:** Inspector의 `AuthorityMode`는 `Owner`이고 `OnIsServerAuthoritative`는 true를 반환한다. 실제 적용되는 권한을 확인해야 한다.
- **빌드 (빌드 미확인):** 실제 빌드는 하지 않았다. 리팩토링 3단계에서 새 Player 스크립트의 쓰지 않는 `using`과 주석 처리된 코드를 지웠고, 에디터 컴파일 오류는 0건이다. RPC 이름이 바뀌어 이전에 만든 빌드와는 접속되지 않는다(빌드는 아직 없음).
- **NGO 환경:** 오너가 서버가 아닌 클라이언트일 때(Multiplayer Play Mode)의 이동, 점프, 공격, 피격 흐름은 따로 확인하지 않았다.
- **캡슐 크기:** 캡슐(반지름 0.35, 높이 1.8)이 Y Bot 몸에 맞는지, 마주 봤을 때의 접근 거리와 머리 높이 공격 판정이 적절한지 Play 모드에서 확인하지 않았다.
- **ProtoField 입장 후 Player:** 생성, 매치 참가, 점프는 확인되었다(위 "확인된 사항", 리팩토링 전). 스폰 위치와 방향(`SpawnPoint_1` Y 90, `SpawnPoint_2` Y 270), HP Bar가 SampleScene과 같이 동작하는지는 따로 확인하지 않았다(`EntrySystem.md`).
- **게임 내 메뉴 입력 차단:** 메뉴를 열면 이동이 멈추고 공격·점프·줍기·시점 회전이 막히며 커서가 보이는지, 닫으면 다시 잠기고 입력이 돌아오는지 Play 모드에서 확인하지 않았다. 에디터에서는 ESC가 에디터의 커서 해제에도 쓰여 커서가 먼저 풀려 보일 수 있다(`UISystem.md`).
- **`MaxHealthPoint`:** HP Bar(`HealthBarUI`)가 이 값을 읽도록 바뀌었다(2026-12-24, UI 담당). Play 모드에서 처음 표시가 DataSet 값(100)으로 나오는지는 확인하지 않았다.
- **`isDataInitialized.OnValueChanged` 구독 해제 없음:** `Player.Initialize`에서 구독하고 해제하지 않는다. Despawn이나 라운드 재시작 시 구독이 남을 수 있다. (서버의 HP 구독 `OnHealthChangedServer`는 `OnNetworkDespawn`에서 해제한다.)
- **배트 데미지:** 두 배트의 데미지 50이 실제로 들어가는지 수치로 확인하지 않았다. (맨손 10은 확인됨, 무기 교체와 다른 화면으로의 동기화는 리팩토링 전에 확인됨) Spawn 시 `runtimeAnimatorController`를 `AnimatorOverrideController`로 바꾸는 것이 `NetworkAnimator` 동기화에 영향을 주는지도 확인하지 않았다.
- **투척 무기 (돌멩이, 2026-12-25), 배트 야구공 치기 (2026-12-26):** 에디터 로직 검수만 했다. 확인 목록은 `WeaponSystem.md`의 "미검증 항목"에 있다.
- **양손 망치 (2026-12-25):** 감속, 돌진, 벽 경직, 착지 충격파 동작은 사용자가 Play 모드에서 확인했다(임시 클립일 때). 이후 바꾼 내려찍기 클립, 점프 특수 중 이동 입력 차단(공중 관성 유지), 늦게 착지했을 때의 충격파 시점, 내구도(2026-12-26)는 미확인이다(`WeaponSystem.md`의 "미검증 항목").
- **권투 글러브와 AMMO 칸 (2026-12-25):** 에디터 로직 검수만 했다. 확인 목록은 `WeaponSystem.md`의 "미검증 항목"에 있다.
- **부드러운 복귀 회전:** 공격, 피격 경직이 끝난 뒤 몸이 초당 720°로 카메라 방향으로 돌아가는지 따로 확인하지 않았다(`ClientCamera.md`).
- **피격 반응 세부:** 테스트 키로 피격 모션이 나오는 것만 확인되었다. 경직 동안 행동 차단, 피격 무적 중 재피격 무시, 넉백 거리와 방향, 공격 중 피격 시 공격 취소, 재시작 후 `IsDead` 해제와 남은 Trigger 정리, 원격 화면 동기화는 확인하지 않았다(`WeaponSystem.md`의 "미검증 항목").
- **같은 무기 다시 줍기 (2026-12-25 허용으로 바꿈):** 들던 무기를 버리고 새로 장착하는 것으로 보고 같은 무기도 주울 수 있게 했다(사용자 결정). Play 모드 미확인.
- **콤보 공격과 특수 공격:** 맨손 2타 연결과 배트 1타 제한은 사용자가 확인했다. 그 외(피격 중 콤보 끊김, 원격 화면 등)는 확인하지 않았다. 확인 목록은 `WeaponSystem.md`의 "미검증 항목"에 있다.
- **무기 DataSet과 공격 클립의 판정 시점:** 판정 시점은 손의 속도로 정한 처음 값이며, 사용자가 플레이하며 조정한다(`WeaponSystem.md`의 "공격 클립과 판정 이벤트").
- **스폰 직후 사망 판정(알려진 동작):** 스폰 직후 서버가 HP를 초기화하기 전에는 HP가 0이라, `PlayerActionGate`가 잠깐 사망으로 판단한다. 체감되지 않는다. Animator의 `IsDead`는 HP 변화로만 바뀌어 이때 `Death`로 들어가지 않는다. 필요하면 Gate도 "데이터 초기화 후에만 사망 판단"으로 바꿀 수 있다.

---

# 다른 담당에게 요청 (무기/Player/카메라 작업에서)

UI 담당이 요청한 기능 중 무기/Player/카메라 쪽은 구현했다(2026-12-22). 남은 연결은 다른 담당의 파일이라, 같은 파일을 동시에 고치는 충돌을 피하려고 직접 고치지 않고 요청으로 남긴다(사용자 결정). 사용자가 각 담당에게 전달한다. (리팩토링으로 대상이 바뀌어 다시 등록해야 하는 연결은 예외로 Player 담당이 직접 고쳤다. `claude/PlayerRefactor.md`의 "특수 조건")

## UI 담당에게

1. **무기 정보 UI 연결 (`GameClient.cs`, `UIManager.cs`) → 처리함 (2026-12-24, UI 담당, 컴파일 오류 0건, Play 미확인):** 아래 안내대로 `GetComponentInChildren<IReadOnlyWeaponDisplayData>()`로 찾아 `UIManager.Initialize`에 넘기고 `weaponInfo.Initialize`를 호출한다(`UISystem.md`). 이하는 처음 요청 내용이다. 무기 쪽 준비는 끝났다. `PlayerWeaponHolder`(Player의 GamePlay 오브젝트)가 `ClaudeScript.IReadOnlyWeaponDisplayData`를 구현한다(`WeaponSystem.md`의 "무기 정보 표시"). 2026-12-24 코드 기준으로 아직 연결되지 않았다(`UIManager.Initialize`가 `weaponInfo`를 초기화하지 않음).
   - `GameClient.RegisterLocalPlayer`에서 Player 오브젝트의 구현체를 찾는다. Holder는 Root가 아니라 자식(GamePlay)에 있으므로 `GetComponent`가 아니라 `GetComponentInChildren<IReadOnlyWeaponDisplayData>()`로 찾아야 한다.
   - 찾은 값을 `UIManager.Initialize`에 넘기고, `UIManager.Initialize`에서 `weaponInfo.Initialize(data)`를 호출한다.
   - `WeaponChanged`는 서버와 모든 클라이언트에서 무기가 바뀔 때마다 발행된다(줍기, 재시작의 맨손 복귀 포함). `WeaponName`은 DataSet의 표시 이름(`UNARMED`, `BAT`, `HEAVY BAT`), `WeaponIcon`은 아이콘(지금은 모두 비어 있음, null)이다.
   - `RegisterLocalPlayer` 시점에는 Holder의 초기화(`PlayerCombat.Initialize`)가 이미 끝나 있다. Client에서 첫 무기 ID가 늦게 도착해도 `WeaponChanged`가 발행되므로 순서 문제는 없다.
2. **HP Bar 최대값 → 처리함 (2026-12-24, UI 담당):** UI 리팩토링에서 `HealthBarTest`를 `ClaudeScript.HealthBarUI`(`Assets/Scripts/UI/Claude/HealthBarUI.cs`)로 옮기면서, 최대값을 `MaxHealthPoint`에서 읽도록 바꿨다. 컴파일 확인만 했고 Play 모드는 미확인이다(`UISystem.md`).
3. **(선택) 메뉴 접근 경로 (`GameClient.cs`):** `UIManager`에는 `Menu` 속성이 있고 `GameClient`도 내부에서 이것을 쓰지만, `GameClient`에는 `UIManager`나 메뉴를 꺼내는 공개 속성이 없다. 그래서 `PlayerMenuInputBlocker`는 Scene에서 `FindAnyObjectByType<MenuUI>()`로 찾는다. `GameClient`에 `public MenuUI Menu`(또는 `UIManager`) 속성을 두면 그 경로로 바꿀 수 있다. 지금 동작에는 필요 없다.
4. **(참고) ProtoField:** 메뉴와 무기 정보 UI가 ProtoField에 적용되면, Player 쪽은 따로 바꿀 것이 없다(메뉴는 Scene에서 찾고, 무기 정보는 위 1번 연결로 동작한다).

## 입장 담당에게

1. **(완료) 재시작 시 몸 방향 되돌리기 (`PlayerSpawner.cs`):** `PlayerSpawner.MoveToSpawnPoint`가 위치를 옮긴 직후 `ClaudeScript.PlayerCameraController.ServerResetYaw(point.eulerAngles.y)`를 호출하고, 주석도 고쳐져 있다(2026-12-24 코드 확인). 오너 카메라의 yaw가 스폰 방향으로 바뀌고 몸도 따라 돌아간다. 오너에게 RPC가 도착하기 전 짧은 시간(왕복 지연) 동안은 몸이 이전 카메라 방향을 유지한다. Play 모드 확인은 아래 "재시작 시 위치 초기화"를 참고한다.

---

# 확장 시 고려사항

아래는 현재 구현에 포함되지 않으며, 필요해질 때 별도 작업으로 검토한다.

- **카메라:** 카메라 관련 확장(카메라 충돌, 어깨 전환, 커서 해제 키, 상체 조준)은 `ClientCamera.md`를 따른다.
- **피격 반응:** 경직, 무적, 넉백, `Hit` 모션, 공격 취소, 경직 판정(경직치·저항치, 2026-12-26)은 구현되었다(`WeaponSystem.md`). 피격·사망 클립은 Animator 담당이 연결했다(`Hit` 1.00초, `Death` `HumanM@CombatDeath01` 1.50초, 2026-12-23). 타격 이펙트는 이펙트 담당 칸(`claude/WeaponEffect.md`)으로 들어갔다.
- **사망 처리:** `SetHealth`에 0 이하 처리가 주석으로만 있다. 승패 판정은 `GameMatchRuler`가 하고, 사망 중 행동 차단은 `PlayerActionGate`가 하며, Animator `IsDead`는 `Player`가 HP 변화로 설정한다. Ruler의 HP 구독을 Player의 사망 이벤트로 바꾸는 것은 필요해지면 검토한다.
- **피격 테스트 키:** 무기 쪽 피격 수치를 시험하려고 남겨 둔다(사용자 결정, 리팩토링 3단계). 지울 때는 `PlayerHitTest` 컴포넌트, 스크립트, `Player.TestHit`, 입력 에셋의 `TestHit` 액션을 함께 지운다.
- **MP:** `SetMagical`이 비어 있다.
- **최대 HP 노출 (Player 쪽 구현됨, 2026-12-22):** UI 요청으로 `IReadOnlyRuntimeStatsData`(`IReadOnlyRuntimeData`에 포함)에 `MaxHealthPoint`를 두었다. `Player`는 DataSet의 `HealthPoint`를 돌려준다(모든 머신에 같은 에셋이라 동기화하지 않는다). HP Bar는 이 값을 읽는다(`HealthBarUI`, 2026-12-24). `MaxMagicalPoint`는 쓰는 UI가 없어 넣지 않았다.
- **재시작 시 위치 초기화 (구현됨, Play 모드 미확인):** 매치 재시작 때 `GameMatchRuler`가 `PlayerSpawner.MoveToSpawnPoint(clientId)`를 호출해 Player를 배정된 스폰 위치로 되돌린다. Rigidbody 속도를 0으로 만들고 `NetworkTransform.Teleport`로 옮긴 뒤, `PlayerCameraController.ServerResetYaw`로 카메라 yaw를 스폰 방향으로 바꿔 몸도 따라 돌게 한다(서버의 `PlayerMovement.ApplyRotation`이 몸 방향을 카메라 yaw로 덮어쓰기 때문) (`GameMatchRuler.md`, `EntrySystem.md`, `ClientCamera.md`).
- **메뉴가 열려 있을 때 입력 차단 (구현됨, 2026-12-22):** 메뉴가 열려 있는 동안 모든 게임 입력을 막는다(위 "게임 내 메뉴"). 이동만 허용하는 방식으로 바꾸려면 `PlayerMenuInputBlocker`에서 입력 맵 전체가 아니라 막을 액션만 끄면 된다.
- **무기 교체:** `PlayerWeaponHolder`가 무기 ID로 장착을 동기화하고, 무기 줍기(상호작용 2단계, `InteractionSystem.md`)로 교체한다. 매치 재시작 시 맨손으로 되돌리는 `ResetToDefault()`는 `GameMatchRuler`의 재시작 단계에서 호출된다. 무기의 공격 값(클립, 데미지, 판정 부위, 공격 중 이동 여부 `canMove`)은 SO DataSet(`WeaponDataSet`)에서 읽는다. 내구도(0이 되면 맨손)는 글러브·배트·망치가 쓴다(`WeaponSystem.md`).
- **오르막 꼭대기·빠른 내리막에서 잠깐 `Falling` (가능성, 2026-12-26):** 오르막 꼭대기를 넘거나 내리막을 빠르게 내려갈 때 몸이 바닥에서 잠깐 떠, `IsGrounded`가 한두 프레임 false가 되어 `Falling`(→ `JumpLand`)이 짧게 나올 수 있다. 아직 보고되지 않았다. 생기면 **땅에서 떨어진 직후 짧은 유예 시간(예: 0.1초) 동안은 접지로 유지**하는 방식으로 고친다(`PlayerMovement.UpdateGrounded`, Animator는 바꾸지 않음). `PlayerBlendTree.md`의 "Falling 주의사항" 2번, "VerticalSpeed" 보류 항목과 같은 문제이다.
- **쿨타임 UI (구현, 2026-12-27):** 칸별 쿨타임을 서버 시각으로 모든 화면에 동기화하고 `IReadOnlyWeaponDisplayData`(`GetCooldownRemaining`, `GetCooldownDuration`, `CooldownChanged`)로 UI에 넘긴다(`WeaponSystem.md`의 "공격 쿨타임 동기화와 흘리기 반격", UI 요청 `claude/CooldownUIRequest.md`). 맨손 흘리기의 반격 효과(근접을 흘리면 바로 빠져나옴)와 쿨타임 2초도 같이 구현했다. 반격은 Animator 담당 작업(`claude/ParryReleaseRequest.md`) 후 동작한다. Play 모드 미확인.
- **맨손 공격:** 오른손 잽(`RightHand`, `RWeaponSlot`) → 왼손 잽(`LeftHand`, `LWeaponSlot`) 콤보이고, 점프 일반/특수는 발차기(`RightFoot`/`LeftFoot`)이다. 지상 특수는 공격 흘리기이다. 콤보 4타 이상은 이후 작업이다(`WeaponSystem.md`).
- **참조 구조 (리팩토링 후 남은 것):** 리팩토링으로 Ruler의 Player 참조는 `IMatchPlayer`로 바뀌었고, 공용 타입은 `ClaudeScript`로 옮겨졌으며, 쓰지 않는 참조 필드는 지워졌다. 남은 것은 Scene 싱글톤(`DetectSystem`, `GameClient`, `GameMatchRuler`) 접근과 Prefab 안의 구체 클래스 직접 참조이다. 외부 코드용 인터페이스는 필요해질 때 만든다(사용자 결정). `DetectSystem`는 이름과 책임(Collider를 쓰지 않는 피격 대상 목록)이 맞지 않으며, Scene 배치를 유지하려고 이름을 그대로 두었다(`WeaponSystem.md`). 변경 시 "참조 관계"와 "Prefab 밖의 Scene 의존" 표를 갱신한다.
- **Animator 관련:** 돌진 State, Override Controller, Controller 이름(`DummyPlayerBlendVer1.controller`) 변경 등은 `PlayerBlendTree.md`의 확장 시 고려사항과 `claude/PlayerRefactor.md`의 "Animator 담당에게 요청"을 따른다.
- **눕는 피격 모션의 Collider:** 눕는 모션에서는 캡슐 모양(축, 중심, 높이)을 자세에 맞게 바꿔야 한다. State마다 Collider 값을 설정하는 방식은 무기에 따라 AnimationClip이 바뀔 예정이라 확장성이 없어 기각했다. 본 위치 기반 계산 등 구체적인 방식은 피격 모션을 추가할 때 다시 검토한다. 부위 판정은 HurtBox로 하므로, 이 항목은 몸 충돌(Collider) 모양에만 해당한다.
