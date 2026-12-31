# PlayerBlendTree

> `PlayerAnimatorController` Animator Controller(이전 이름 `DummyPlayerBlendVer1`)의 구조와 설계 결정을 기록한 문서.
> 이 Animator를 확장하거나 수정할 때 현재 구조와 판단 근거를 확인하는 용도로 사용한다.

---

# 개요

- **Asset 경로:** `Assets/Animator/Claude/PlayerAnimatorController.controller` (2026-12-24 Player 리팩토링으로 이름 변경, GUID 유지. 아래 "Player 리팩토링 반영")
- **목적:** 플레이어(더미)의 Idle, 이동, 점프, 공격, 피격, 사망 동작을 하나의 Animator로 제어하고, 상체와 하체 애니메이션을 Layer로 분리해 독립적으로 교체할 수 있게 한다.
- **핵심 요구사항:**
  - 정면을 바라본 채 전후좌우로 이동하는 동작(Strafe)을 지원하고, 이동 방향에 따라 여러 모션을 블렌드한다.
  - 특정 이벤트에 따라 각 State의 상체 또는 하체 클립이 달라진다.
  - 클립 교체는 Animator Override Controller로 수행한다.
  - 걸으면서 상체만 공격할 수 있다.
- **현재 범위:**
  - `Base Layer`(하체·전신): `Idle`, `Movement`, 점프 3단계(`JumpStart`, `JumpAir`, `JumpLand`), 낙하(`Falling`), 피격(`Hit`), 사망(`Death`), **전신 공격** 지상 특수(`Special`), 점프 일반(`JumpAttack`), 점프 특수(`JumpSpecial`) (전신 공격은 2026-12-23 추가, `claude/JumpAndSpecialAttackRequest.md`)
  - `UpperBody`(상체 Sync Layer): `Base Layer`의 State와 짝
  - `UpperAction`(상체 전용 동작 Layer): 콤보 `Attack`(1타), `Attack2`, `Attack3` (2026-12-23 추가, `claude/WeaponAttackExtensionRequest.md`). 특수 공격 `Special`은 같은 날 `Base Layer`로 옮겼다
  - 2026-12-23에 이동, 점프, 낙하, 피격, 사망 클립을 Kevin Iglesias 팩(Humanoid) 클립으로 바꿨다. 임시 값과 빈 State가 없어졌다. 공격 클립은 무기 DataSet이 정하므로 바꾸지 않았다(아래 "다른 담당에게 요청").
  - 돌진 State와 Override Controller는 아직 없다.
  - 좌우 걷기 중 상체 공격이 옆으로 나가는 문제는 `UpperBodyFacingCorrector` 컴포넌트로 보정한다(2026-12-23, 아래 "상체 공격 방향 보정"). Controller는 바꾸지 않았다.
  - State별로 어떤 클립이 들어 있는지는 "State별 Animation Clip 현황" 표에 모아 두었다.
  - **이어서 작업할 때는 바로 아래 "인계 사항"부터 읽는다.**
- **대상 캐릭터:** Humanoid (Y Bot)
- **사용 환경:** Unity Multiplayer Play Mode, NGO(Netcode for GameObjects). 프로젝트 스크립트는 C# 9 기준이다.

---

# 인계 사항 (2026-12-23 기준)

> 이 Animator를 이어서 작업하는 사람(다른 대화의 Animator 담당 포함)과 연계 담당이 먼저 읽는 절이다. 진행 중인 연계 작업, 남은 확인, 작업할 때 지킬 규칙을 모았다.

## 진행 중인 연계 작업

| 작업 | 다음 담당 | 상태 | 볼 문서 |
|---|---|---|---|
| 콤보(좌클릭 3타)와 특수 공격(우클릭) 코드 구현 | 무기/Player 담당 | Animator 쪽 완료. 코드 구현 차례 | `claude/WeaponAttackExtensionRequest.md`의 "인계 사항" |
| 새 공격 클립(1H, 2H, 오른손 주먹)의 DataSet 등록과 판정 이벤트 | 무기/Player 담당 | 처리됨 | `claude/AnimationClipWeaponRequest.md`의 "처리 결과" |
| 콤보·특수 공격용 추가 클립(배트 2타 등) | 사용자가 정한 뒤 무기/Player 담당이 DataSet에 등록 | 지금 계획된 것은 맨손 2타 왼손 잽(`hp_straight_left_A`, 가져와 있음)뿐이다 | 아래 "새 클립 적용 절차", 요청서의 "새 공격 클립을 추가하는 방법" |
| `UpperBodyFacingCorrector`를 Player Prefab에 부착 | Player 담당 | **완료.** 부착(1차), `Max Correction Angle` 180과 골반 데이터 지정(2차) 모두 Prefab에서 확인함(2026-12-24) | `claude/UpperBodyFacingCorrectorRequest.md` |
| 골반 데이터 에셋 만들기와 공격 클립 굽기 | 사용자 | **완료 (2026-12-23).** 에셋 생성, 상체 콤보 클립 4개 굽기, Player Prefab 연결(`Max Correction Angle` 180) 모두 끝났다. 새 상체 콤보 클립을 추가할 때마다 굽는다 | 아래 "상체 공격 방향 보정"의 "골반 데이터 Tool 사용법" |
| 점프 공격(`JumpAttack`, `JumpSpecial`)과 지상 특수 전신화(`Special`을 `Base Layer`로) | 사용자 / 무기/Player 담당 | **Animator 쪽과 코드 적용 모두 완료(2026-12-23).** 맨손 점프 일반 `JumpKick`, 점프 특수 `Flying Kick`을 Animator 담당이 가공했다. 무기/Player 담당의 DataSet 등록과 판정 이벤트를 기다린다. 그 뒤 사용자가 Play 모드로 확인한다. 클립 관리 표는 `claude/AttackClipSelectionRequest.md` | `claude/FullBodyAttackRequest.md`(결정 과정), `claude/JumpAndSpecialAttackRequest.md`(작업 요청, 적용 순서) |
| 무기별 대기·이동·점프 클립 (첫 대상 양손 망치, 2026-12-26) | 무기/Player 담당 | **Animator 쪽 완료.** 망치 전사 팩 클립 가져오기·확인, `UpperBodyFacingCorrector` 수정. DataSet 칸과 슬롯 교체 코드 차례 | `claude/WeaponLocomotionClipRequest.md`, 아래 "무기별 대기·이동 클립" |
| Play 모드 확인 | 사용자 | 아래 "미검증 항목" | - |

## Animator 쪽 남은 일 (요청이 오면 진행)

| 항목 | 내용 | 위치 |
|---|---|---|
| `VerticalSpeed` Parameter | 작은 단차와 실제 낙하 구분. 문제가 확인되면 추가 | "보류 중인 필요 항목" |
| 돌진 State | `Base Layer` 전신 State. 클립 후보 있음 | "확장 시 고려사항" |
| 점프 공격, 눕는 피격, 원거리 공격 | 방식이 정해지면 State 추가 | "확장 시 고려사항" |
| 콤보 Exit Time·전환 시간 조정 | 모션을 보고 무기/Player 담당이나 사용자가 요청하면 | "콤보와 특수 공격 구성" |

## 작업할 때 지킬 규칙

- **공격 State의 클립(`UpperAction`의 `Sword And Shield Attack`, `AttackSlot_Combo2`, `AttackSlot_Combo3`, `Base Layer`의 `AttackSlot_Special`, `AttackSlot_JumpAttack`, `AttackSlot_JumpSpecial`)은 바꾸지 않는다.** 무기 쪽 Holder가 Override 슬롯을 찾는 기준 클립이다. 실제 공격 모션은 무기 DataSet이 정한다.
- **`UpperAction`의 새 공격 State에는 Tag `"Attack"`, Write Defaults 끔, `LayerWeightOnExitBehaviour`를 붙인다.** 코드의 공격 중 판단과 Weight 복귀가 이 세 가지에 기대고 있다.
- **`Base Layer`의 전신 공격 State에는 Tag `"Attack"`만 붙이고 `LayerWeightOnExitBehaviour`는 붙이지 않는다.** 이 Behaviour는 자기 Layer의 Weight를 0으로 만들어, `Base Layer`에서 동작하면 하체 전체가 꺼진다. 상체 콤보에서 넘어오는 State(지상 특수)에는 `LayerWeightFadeOnEnterBehaviour`를 붙인다.
- **`UpperAction`의 모든 State는 Write Defaults를 끈다.** `Base Layer`는 켜 둔다.
- **하체 클립을 바꾸면 상체 복사본(`Assets/Animation/Claude/UpperBody/`)에 내용을 덮어쓴다.** 새로 만들면 `UpperBody`의 연결을 다시 해야 한다.
- **같은 클립을 두 State가 쓰면서 따로 교체해야 하면 복사본을 만든다**(`FallingLoop`처럼). Override는 클립 에셋 단위로 슬롯을 합친다.
- **FBX Import 설정의 Avatar를 Y Bot으로 바꾸지 않는다**(위 "클립과 Avatar").
- **새 공격 클립을 쓰면 골반 데이터 Tool로 굽는다**(`Tools/Claude/Attack Pelvis Yaw Baker`). 굽지 않은 클립은 목표 0°로 보정된다. 등록할 클립 목록은 "State별 Animation Clip 현황"의 "무기별 상체 공격 클립" 표이고, 클립을 추가하면 그 표도 고친다.
- **걷기 클립이 골반을 돌려도 상체 공격 방향은 `UpperBodyFacingCorrector`가 맞춘다.** 걷기 클립을 고를 때 골반 방향은 따지지 않아도 된다. 이 보정은 `UpperAction`의 Weight를 기준으로 하므로, `UpperAction`의 Weight 규칙(공격 중에만 1)을 바꾸면 보정 동작도 함께 확인한다.
- **Trigger는 서버에서 `NetworkAnimator.SetTrigger`로 보내는 전제이다.** 몇 번째 동작인지 같은 정보는 Int 대신 Trigger로 나눈다(Trigger와 Parameter의 도착 순서가 다를 수 있다, "콤보와 특수 공격 구성").
- **다른 담당의 파일(코드, DataSet, Prefab, 그 담당의 문서)은 직접 고치지 않는다.** 필요한 변경은 요청서(`claude/*Request.md`)로 넘긴다.

## 작업 환경 메모 (Claude가 Unity MCP로 작업할 때)

- Unity 인스턴스가 두 개일 수 있다. 본 프로젝트는 `My project@34e794e2`(별도 폴더), 클립 선정용은 `AssetPublisher@646df72c`(별도 폴더)이다. 작업 전에 `Application.dataPath`로 어느 쪽인지 확인한다.
- AssetPublisher는 읽기와 Export만 한다. Export 파일은 그 프로젝트의 Assets 밖 `Export/Claude/`에 만든다.
- 프로젝트 스크립트는 C# 9이다. 파일 범위 namespace(`namespace X;`)가 컴파일되지 않아 `namespace ClaudeScript { }` 블록을 쓴다.
- `execute_code`는 C# 6(codedom)으로 컴파일될 수 있다. 로컬 함수, 튜플, `out var`, 보간 문자열을 쓰지 않는다.
- 컨트롤러를 수정한 뒤에는 다시 읽어 State, Transition, Override 슬롯 수를 확인하고, 이 문서의 표를 갱신한다.
- Weight나 전환 동작은 Y Bot 모델로 저장되지 않는 임시 오브젝트(`HideFlags.HideAndDontSave`)를 만들어 `Animator.Update`를 직접 돌려 확인할 수 있다. 끝나면 지운다.

---

# Player 리팩토링 반영 (2026-12-24)

Player 리팩토링(`claude/PlayerRefactor.md`, Player 담당)으로 프로토타입 `DummyPlayerBlendVer1`이 새 `Player`로 바뀌었다. 이 문서의 이름과 경로는 모두 새 것으로 고쳤다. 이전 이름을 다른 문서에서 만나면 아래 표로 바꿔 읽는다.

**Animator 담당이 옮기고 이름을 바꾼 것 (모두 `AssetDatabase.MoveAsset`, GUID 유지)**

| 이전 | 새 위치·이름 |
|---|---|
| `Assets/Animator/Claude/DummyPlayerBlendVer1.controller` | `Assets/Animator/Claude/PlayerAnimatorController.controller` |
| `Assets/Animator/Claude/DummyUpperBodyMask.mask` | `Assets/Animator/Claude/PlayerUpperBodyMask.mask` |
| `Assets/Scripts/Player/Test/Animation/Claude/` (`UpperBodyFacingCorrector`, `AttackPelvisYawData`) | `Assets/Scripts/Player/Claude/Animation/` |
| `Assets/Scripts/Player/Test/Animation/StateScript/Claude/` (`LayerWeightFadeOnEnterBehaviour`, `LayerWeightOnExitBehaviour`) | `Assets/Scripts/Player/Claude/Animation/StateScript/` |
| `Assets/Animation/Test/DummyPlayer/` (`Y Bot@*.fbx` 10개: JumpKick, Flying Kick, Kicking, Sword And Shield Attack, Idle, Walking, Left/Right Strafe Walking, Running Backward, Standing Melee Attack Downward) | `Assets/Animation/Mixamo/` (파일 이름 그대로) |
| `Assets/Model/Test/Y Bot (1).fbx` | `Assets/Model/Player/Y Bot (1).fbx` (파일 이름 그대로) |

- **지운 것:** 어디서도 쓰지 않던 원본 Controller `Assets/Animator/DummyPlayer/DummyPlayerAnimator.controller`, `DummyPlayerBlendAnimator.controller`(사용자 결정). 백업은 프로젝트 폴더의 백업 폴더(Assets 밖, `.meta` 포함). 비게 된 Test 폴더도 지웠다.
- **남긴 것:** `Assets/Model/Test/Y Bot Pov.fbx`(어디서도 쓰지 않음, 이번 범위 밖).
- **다시 지운 것 (2026-12-26):** 다른 담당이 백업에서 되돌리면서 `Assets/Animation/Test/DummyPlayer/`에 옛 Generic FBX 10개가 새 GUID로 다시 생겼다. 참조가 없는 것을 확인하고(에셋 150개 검사) 지웠다(사용자 승인).
- **고친 텍스트:** `UpperBodyFacingCorrector` 주석의 `DummyPlayerDefaultWeapon` → `AttackTracker`. 골반 데이터 Tool의 기본 모델 경로 → `Assets/Model/Player/Y Bot (1).fbx`.
- **Controller 이름을 `PlayerAnimator`로 하지 않은 이유:** 스크립트 `PlayerAnimator.cs`와 Project 검색 결과가 겹친다(사용자 결정).

**Player 쪽 이름 (Player 담당이 바꿈)**

| 이전 | 새 이름 |
|---|---|
| Prefab `DummyPlayerBlendVer1` (`Assets/Prefabs/Test/`) | `Player` (`Assets/Prefabs/Claude/Player.prefab`). Animator가 있는 오브젝트는 그대로 `Y Bot (1)` |
| `DummyPlayerBlendAnimator` (애니메이션 이벤트를 받는 컴포넌트) | `PlayerAnimator` |
| `DummyOwnerNetworkAnimator` | `PlayerNetworkAnimator` |
| `DummyPlayerDefaultWeapon` (공격 판정) | `AttackTracker` (판정), `PlayerWeapon` (DataSet만) |
| 무기 DataSet `Assets/GameData/Claude/Test/Weapon/` | `Assets/GameData/Claude/Weapon/` |

**확인 (2026-12-24):** 컴파일 오류 0건. `Player.prefab`의 Missing Script 0건, Animator가 새 Controller와 `Y Bot (1)` Avatar를 그대로 참조, `UpperBodyFacingCorrector`와 골반 데이터 연결 유지. Controller의 Behaviour 4개와 마스크 연결 유지, Override 슬롯 22개. 무기 DataSet의 `JumpKick`, `Flying Kick` 연결과 판정 이벤트 유지. Mixamo 클립 10개 모두 새 위치의 `Y Bot (1)` Avatar를 그대로 복사해 쓴다.

---

# 구조

## Layer

Layer 순서가 위로 갈수록 우선순위가 높다.

| 순서 | Layer | 종류 | 설정 |
|---|---|---|---|
| 0 | `Base Layer` | 일반 Layer (하체) | Avatar Mask 없음 |
| 1 | `UpperBody` | Sync Layer (소스: `Base Layer`) | Timing 끔, Blending `Override`, Weight 1, Avatar Mask `PlayerUpperBodyMask` |
| 2 | `UpperAction` | 일반 Layer (상체 전용 동작) | Blending `Override`, 기본 Weight **0**, Avatar Mask `PlayerUpperBodyMask` |

- `UpperBody`는 `Base Layer`와 같은 State 구조와 Transition을 공유하고, State별 Motion만 다르게 지정한다. `Base Layer`에 State를 추가하면 여기에도 짝이 자동으로 생기며, Motion을 따로 지정하지 않으면 하체 Motion을 그대로 쓴다.
- `UpperAction`은 평소에 Weight 0으로 두고, 공격 중에만 코드에서 1로 올린다.

## State

### `Base Layer` (하체) — `UpperBody`가 같은 구조를 공유

| State | 종류 | Tag | 설명 |
|---|---|---|---|
| `Idle` | 일반 State (Default) | - | 정지 상태 |
| `Movement` | Blend Tree State | - | 이동 방향에 따라 모션을 블렌드 |
| `JumpStart` | 일반 State | - | 점프 이륙 |
| `JumpAir` | 일반 State | - | 공중 |
| `JumpLand` | 일반 State | - | 착지. 점프 후 착지와 낙하 후 착지가 함께 사용한다 |
| `Falling` | 일반 State | - | 점프가 아닌 낙하(높은 곳에서 떨어질 때) |
| `Hit` | 일반 State | `"Hit"` | 피격 반응(전신) |
| `Death` | 일반 State | `"Dead"` | 사망(전신) |
| `Special` | 일반 State | `"Attack"` | 지상 특수 공격(전신, 우클릭). `LayerWeightFadeOnEnterBehaviour` 부착. 2026-12-23 `UpperAction`에서 옮김 |
| `JumpAttack` | 일반 State | `"Attack"` | 점프 일반 공격(전신, 공중 좌클릭). 2026-12-23 추가 |
| `JumpSpecial` | 일반 State | `"Attack"` | 점프 특수 공격(전신, 공중 우클릭). 2026-12-23 추가 |

`Base Layer`의 State는 Write Defaults가 켜져 있다.

### `UpperAction` (상체 전용 동작)

| State | 설명 |
|---|---|
| `Empty` | 기본 State. 모션 없음. Write Defaults 꺼짐 |
| `Attack` | 콤보 1타. Write Defaults 꺼짐. `LayerWeightOnExitBehaviour` 부착. Tag `"Attack"` |
| `Attack2` | 콤보 2타. 설정은 `Attack`과 같다 |
| `Attack3` | 콤보 3타. 설정은 `Attack`과 같다 |

- `Special`은 2026-12-23에 `Base Layer`로 옮겨 이 Layer에는 없다(아래 "전신 공격 구성").

새 공격 State를 추가하면 같은 Tag `"Attack"`과 `LayerWeightOnExitBehaviour`를 붙인다. 코드가 공격 중인지를 이 Tag로 판단하고, Behaviour는 이 Tag로 "다음도 공격이면 Weight 유지"를 판단한다(아래 "공격 중 상태 판단 (Tag)", "콤보와 특수 공격 구성" 참고).

## Parameter

| 이름 | 타입 | 기본값 | 역할 |
|---|---|---|---|
| `Speed` | Float | 0 | 이동 여부 판단. Idle ↔ Movement 전환, 착지와 피격 후 복귀에 사용 |
| `MoveX` | Float | 0 | 좌우 이동 입력 (-1 ~ 1). Blend Tree X축 |
| `MoveY` | Float | 0 | 전후 이동 입력 (-1 ~ 1). Blend Tree Y축 |
| `Attack` | Trigger | - | 상체 공격 발동 (콤보 1타) |
| `Attack2` | Trigger | - | 콤보 2타 |
| `Attack3` | Trigger | - | 콤보 3타 |
| `SpecialAttack` | Trigger | - | 지상 특수 공격(`Base Layer`의 `Special`). 상체 콤보 중이면 `UpperAction`도 `Empty`로 나간다 |
| `JumpAttack` | Trigger | - | 점프 일반 공격 (2026-12-23 추가) |
| `JumpSpecial` | Trigger | - | 점프 특수 공격 (2026-12-23 추가) |
| `Jump` | Trigger | - | 점프 발동 |
| `IsGrounded` | Bool | true | 지면에 닿아 있는지. 공중 → 착지 전환 조건 |
| `Hit` | Trigger | - | 피격 발동. 공격 중이면 상체 공격도 취소한다 |
| `IsDead` | Bool | false | HP가 0인 동안 true. 매치 재시작으로 HP가 돌아오면 false |
| `IsBeaming` | Bool | false | 광선 공격(레이저 헬멧)을 쏘는 동안 true. 켜져 있으면 `Special`/`JumpSpecial`에서 빠져나가지 않는다 (2026-12-26 추가, `claude/LaserHelmetRequest.md`) |
| `IsStepping` | Bool | false | 글러브 스텝 돌진 동안 true. 켜져 있으면 `Special`에서 빠져나가지 않는다 (2026-12-26 추가, `claude/AttackClipSelectionRequest.md`의 "글러브 스텝 자세") |
| `ParryRelease` | Trigger | - | 맨손 흘리기(`Special`)에서 근접 공격을 흘리면 서버가 보낸다. 남은 흘리기 모션을 끊고 바로 `Idle`/`Movement`로 나간다 (2026-12-27 추가, `claude/ParryReleaseRequest.md`) |
| `HitSpeed` | Float | 1 | `Hit` State의 재생 속도 배율. 코드가 경직 시간 T로 `0.9 ÷ (T − 0.1)`을 넣어 모션이 경직 시간에 끝나게 한다 (2026-12-26 추가, `claude/HitStunMotionRequest.md`) |

`IsGrounded`, `IsDead`의 값 설정은 코드에서 한다. `Falling` 진입 조건도 `IsGrounded` 하나만 사용하며, 낙하 판단용 새 Parameter는 아직 추가하지 않았다(아래 "보류 중인 필요 항목" 참고).

## Transition

### `Base Layer` (`UpperBody`는 이를 그대로 따른다)

| 방향 | 조건 | Has Exit Time | Duration |
|---|---|---|---|
| Idle → Movement | `Speed > 0.1` | 사용 안 함 | 0.1 |
| Movement → Idle | `Speed < 0.1` | 사용 안 함 | 0.1 |
| Any State → JumpStart | `Jump` Trigger + `IsDead == false` (자기 자신으로 전환 끔) | 사용 안 함 | 0.1 |
| JumpStart → JumpAir | 없음 (이륙 클립이 끝나면) | 사용 (0.9) | 0.1 |
| JumpAir → JumpLand | `IsGrounded == true` | 사용 안 함 | 0.1 |
| JumpLand → Movement | `Speed > 0.1` | 사용 (0.9) | 0.1 |
| JumpLand → Idle | `Speed < 0.1` | 사용 (0.9) | 0.1 |
| Idle → Falling | `IsGrounded == false` | 사용 안 함 | 0.1 |
| Movement → Falling | `IsGrounded == false` | 사용 안 함 | 0.1 |
| Falling → JumpLand | `IsGrounded == true` | 사용 안 함 | 0.1 |
| Any State → Death | `IsDead == true` (자기 자신으로 전환 끔) | 사용 안 함 | 0.1 |
| Any State → Hit | `Hit` Trigger + `IsDead == false` (자기 자신으로 전환 끔) | 사용 안 함 | 0.1 |
| Hit → Movement | `Speed > 0.1` | 사용 (0.9) | 0.1 |
| Hit → Idle | `Speed < 0.1` | 사용 (0.9) | 0.1 |
| Death → Idle | `IsDead == false` | 사용 안 함 | 0.1 |
| Idle → Special, Movement → Special | `SpecialAttack` Trigger | 사용 안 함 | 0.1 |
| Special → Movement | `ParryRelease` Trigger + `Speed > 0.1` (2026-12-27) | 사용 안 함 | 0.1 |
| Special → Idle | `ParryRelease` Trigger + `Speed < 0.1` (2026-12-27) | 사용 안 함 | 0.1 |
| Special → Movement | `Speed > 0.1` + `IsBeaming == false` + `IsStepping == false` | 사용 (0.9) | 0.1 |
| Special → Idle | `Speed < 0.1` + `IsBeaming == false` + `IsStepping == false` | 사용 (0.9) | 0.1 |
| JumpStart → JumpAttack, JumpAir → JumpAttack, Falling → JumpAttack | `JumpAttack` Trigger | 사용 안 함 | 0.1 |
| JumpStart → JumpSpecial, JumpAir → JumpSpecial, Falling → JumpSpecial | `JumpSpecial` Trigger | 사용 안 함 | 0.1 |
| JumpAttack / JumpSpecial → JumpAir | `IsGrounded == false` (`JumpSpecial`은 + `IsBeaming == false`) | 사용 (0.9) | 0.1 |
| JumpAttack / JumpSpecial → Movement | `IsGrounded == true` + `Speed > 0.1` (`JumpSpecial`은 + `IsBeaming == false`) | 사용 (0.9) | 0.1 |
| JumpAttack / JumpSpecial → Idle | `IsGrounded == true` + `Speed < 0.1` (`JumpSpecial`은 + `IsBeaming == false`) | 사용 (0.9) | 0.1 |

- **광선 자세 유지 (2026-12-26):** 레이저 헬멧의 광선 자세 클립은 1프레임이다. 광선 시간은 코드가 정하므로, `Special`/`JumpSpecial`의 나가는 전환에 `IsBeaming == false`를 더해 쏘는 동안 머물게 했다. 다른 무기는 `IsBeaming`이 늘 false라 동작이 같다. 클립이 1프레임이라 끈 뒤 바로(다음 확인 시점) 빠져나간다. `Any State` → `Hit`/`Death`에는 조건이 없다(광선 중 피격되면 바로 `Hit`). 에디터 확인: 지상 2.0초, 공중 0.5초 유지 후 끄면 0.2초 안에 `Idle`/`JumpAir`.
- **피격 모션 길이 = 경직 시간 (2026-12-26):** 경직 시간이 공격마다 달라져(`WeaponDesign.md`의 "경직") `Hit` State의 Speed를 `HitSpeed` 파라미터에 연결했다. 전환 조건과 Exit Time(0.9)은 그대로이다. 걸리는 시간은 `0.9 ÷ HitSpeed + 0.1`이다. 에디터 확인: 경직 0.4 / 1.0 / 1.4 / 1.5초 → 0.42 / 1.02 / 1.41 / 1.51초에 `Idle` 도착.
- **흘리기 반격 (2026-12-27, `claude/ParryReleaseRequest.md`):** `ParryRelease` 전환 두 개를 `Special`의 나가는 전환 맨 앞에 두었다(Exit Time 없음, 0.1초, Interruption Source None). `IsBeaming`/`IsStepping` 조건은 붙이지 않았다(흘리기에서만 보낸다). 에디터 확인(`Blocking` 클립): 0.3초에 보내면 0.42초에 Tag `Attack`을 벗어나 `Idle`(Speed 0) 또는 `Movement`(Speed 1)로, 보내지 않으면 1.20초.
- **글러브 스텝 자세 유지 (2026-12-26):** 같은 방식으로 `IsStepping`을 더했다(`Special`의 나가는 전환 2개). 스텝 자세 클립(`Illegal Headbutt` 26프레임 한 장)이 1프레임이라서이다. Loop를 켜도 Exit Time 전환은 첫 바퀴 90%에서 나가므로 해결되지 않는다. `IsBeaming`은 이미 무기 쪽 코드에 연결되어 이름을 바꾸지 않고 따로 두었다.

- 점프 공격은 `JumpStart`(이륙), `JumpAir`, `Falling`에서 들어간다. **`JumpStart`에서도 받도록 2026-12-23에 바꿨다(사용자 결정).** 처음에는 `JumpAir`/`Falling`에서만 받고 이륙 중 Trigger를 대기시켰는데, 두 점프 공격 클립(`JumpKick`, `Flying Kick`)이 도약 동작부터 시작해 이륙 중 바로 들어가는 쪽이 자연스럽다. 에디터 확인: 이륙 중 입력하면 그 프레임에 전환, 점프 직후(`Idle` → `JumpStart` 전환 중) 입력하면 전환이 끝난 다음 프레임에 들어간다.
- 점프 공격은 착지해도 끝까지 재생하고(사용자 결정), 끝나면 `JumpLand`를 건너뛰고 `Idle`/`Movement`로 간다.
- `Falling`으로 가는 Transition은 `Idle`과 `Movement`에서만 나간다. `Any State`에서는 연결하지 않았다.
- `Any State` → `Death`는 모든 State(점프 State 포함)에서 걸린다. 점프 중에 죽어도 사망 State로 바뀐다(사용자 요구).
- `Any State` → `JumpStart`의 `IsDead == false` 조건은 2026-12-22에 추가했다. 사망 중에 `Jump`가 와도 `Death`에서 빠져나가지 않게 막는 안전장치다. `IsDead`의 기본값이 false라 평소 점프에는 영향이 없다.
- `Any State` Transition의 평가 순서(배열 순서)는 `JumpStart`, `Death`, `Hit`이다. 두 조건이 같은 프레임에 참이 되는 경우는 아래 "피격·사망 주의사항"을 참고한다.
- 컨트롤러에서 읽은 `exitTime` 값(0.75, 0.9)은 Has Exit Time이 꺼진 Transition에서는 쓰이지 않는다.
- **새 클립 기준 Exit Time(0.9) 시점:** `JumpStart` 약 0.60초(클립 0.67초), `JumpLand` 약 0.54초(0.60초), `Hit` 약 0.90초(1.00초). 여기에 Duration 0.1초가 더해진다. 클립 교체 후에도 Exit Time 값은 바꾸지 않았다.

### `UpperAction`

| 방향 | 조건 | Has Exit Time | Duration |
|---|---|---|---|
| Empty → Attack | `Attack` Trigger | 사용 안 함 | 0.1 |
| Attack → Empty | 없음 | 사용 (0.9) | 0.1 |
| Empty → Attack2 | `Attack2` Trigger (느린 Client 경로) | 사용 안 함 | 0.1 |
| Empty → Attack3 | `Attack3` Trigger (느린 Client 경로) | 사용 안 함 | 0.1 |
| Attack → Attack2 | `Attack2` Trigger | 사용 안 함 | 0.1 |
| Attack2 → Attack3 | `Attack3` Trigger | 사용 안 함 | 0.1 |
| Attack2 → Empty, Attack3 → Empty | 없음 | 사용 (0.9) | 0.1 |
| Attack / Attack2 / Attack3 → Empty | `SpecialAttack` Trigger (콤보 → 지상 특수 마무리) | 사용 안 함 | 0.1 |
| Any State → Empty | `IsDead == true` (자기 자신으로 전환 끔) | 사용 안 함 | 0.1 |
| Any State → Empty | `Hit` Trigger (자기 자신으로 전환 끔) | 사용 안 함 | 0.1 |

- 공격 취소는 `Attack` → `Empty`가 아니라 `Any State` → `Empty`로 만들었다. 공격 State가 늘어나도 Transition을 다시 만들 필요가 없다. 이미 `Empty`에 있으면 자기 자신으로의 전환이 꺼져 있어 아무 일도 일어나지 않는다.
- 취소되어 공격 State에서 나가면 `LayerWeightOnExitBehaviour`가 Weight를 0으로 되돌린다.
- 콤보 사이 전환(`Attack` → `Attack2` 등)에서는 Weight를 유지한다(아래 "콤보와 특수 공격 구성").
- 공격 State → `Empty`의 Exit Time 0.9는 클립 길이 기준이라, 무기 클립으로 바뀌면 그 클립의 90%에서 넘어간다.

## Motion

| State | 하체 (`Base Layer`) | 상체 (`UpperBody`) |
|---|---|---|
| `Idle` | `HumanM@Idle01` | `UpperIdle` (복사본) |
| `Movement` | Blend Tree `Movement` | Blend Tree `UpperMovement` |
| `JumpStart` | `HumanM@Jump01 - Begin` | 지정 없음 (하체 Motion을 따름) |
| `JumpAir` | `HumanM@Fall01` | 지정 없음 (하체 Motion을 따름) |
| `JumpLand` | `HumanM@Jump01 - Land` | 지정 없음 (하체 Motion을 따름) |
| `Falling` | `FallingLoop` (`Fall01`의 복사본) | 지정 없음 (하체 Motion을 따름) |
| `Hit` | `HumanM@CombatDamage01` | 지정 없음 (하체 Motion을 따름) |
| `Death` | `HumanM@CombatDeath01` | 지정 없음 (하체 Motion을 따름) |
| `Special` | `AttackSlot_Special` (자리표시용) | 지정 없음 (하체 Motion을 따름) |
| `JumpAttack` | `AttackSlot_JumpAttack` (자리표시용) | 지정 없음 (하체 Motion을 따름) |
| `JumpSpecial` | `AttackSlot_JumpSpecial` (자리표시용) | 지정 없음 (하체 Motion을 따름) |

| State (`UpperAction`) | Motion |
|---|---|
| `Empty` | 없음 |
| `Attack` | `Y Bot@Sword And Shield Attack` (Loop 꺼짐). 무기 교체의 기준 클립이라 바꾸지 않는다 |
| `Attack2` | `AttackSlot_Combo2` (자리표시용) |
| `Attack3` | `AttackSlot_Combo3` (자리표시용) |

### Movement Blend Tree (하체) / UpperMovement Blend Tree (상체)

- **타입:** 2D Simple Directional
- **X축:** `MoveX`, **Y축:** `MoveY`
- 두 트리는 같은 파라미터와 같은 배치를 사용한다. `UpperMovement`는 컨트롤러 안에 서브 에셋으로 저장되어 있다.

| 방향 | 위치 | 하체 클립 | 상체 클립 |
|---|---|---|---|
| 전진 | `(0, 1)` | `HumanM@Walk01_Forward` | `UpperWalking` |
| 후진 | `(0, -1)` | `HumanM@Walk01_Backward` | `UpperWalkingBackward` |
| 좌측 | `(-1, 0)` | `HumanM@Walk01_Left` | `UpperLeftStrafeWalking` |
| 우측 | `(1, 0)` | `HumanM@Walk01_Right` | `UpperRightStrafeWalking` |

네 걷기 클립은 모두 0.80초 Loop이다. 같은 팩이라 길이와 동작 박자가 같다.

## State별 Animation Clip 현황

> 확인일: 2026-12-23. 컨트롤러에서 직접 읽은 값이다. 클립을 바꾸면 이 표도 함께 고친다.
> 클립 출처: Kevin Iglesias Human Animations(Male) 팩과 `Assets/Animation/Claude/`의 복사본. 공격만 기존 Y Bot 클립이다.

**구분 기준**

| 구분 | 뜻 |
|---|---|
| 사용 중 | 그 State의 용도에 맞는 클립이 들어 있다 |
| 대체 | 맞는 클립이 없어 비슷한 클립을 대신 쓴다 |
| 임시 | 전환 확인용으로 넣은 값이다. 용도에 맞지 않는다 |
| 비어 있음 (클립 없음) | 쓸 클립이 아직 없어서 비워 두었다 |
| 비어 있음 (설계상) | 구조상 Motion이 없어야 하는 State다. 클립을 넣지 않는다 |
| 지정 안 함 | Sync Layer에서 상체 Motion을 따로 지정하지 않아 하체 Motion을 그대로 따른다 |

### `Base Layer` (하체)

| State | 현재 Clip | 길이 | 구분 | 이유 / 메모 |
|---|---|---|---|---|
| `Idle` | `HumanM@Idle01` | 2.70 (Loop) | 사용 중 | - |
| `Movement` 전진 `(0, 1)` | `HumanM@Walk01_Forward` | 0.80 (Loop) | 사용 중 | - |
| `Movement` 후진 `(0, -1)` | `HumanM@Walk01_Backward` | 0.80 (Loop) | 사용 중 | 이전의 후진 달리기(대체)를 후진 걷기로 바꿨다 |
| `Movement` 좌 `(-1, 0)` | `HumanM@Walk01_Left` | 0.80 (Loop) | 사용 중 | - |
| `Movement` 우 `(1, 0)` | `HumanM@Walk01_Right` | 0.80 (Loop) | 사용 중 | - |
| `JumpStart` | `HumanM@Jump01 - Begin` | 0.67 | 사용 중 | - |
| `JumpAir` | `HumanM@Fall01` | 1.00 (Loop) | 사용 중 | 팩에 공중 전용 루프가 없어 낙하 루프를 쓴다 |
| `JumpLand` | `HumanM@Jump01 - Land` | 0.60 | 사용 중 | 점프 착지와 낙하 착지가 함께 쓴다 |
| `Falling` | `FallingLoop` (복사본) | 1.00 (Loop) | 사용 중 | `Fall01`의 복사본. `JumpAir`와 Override 슬롯을 나누려고 복사했다(사용자 결정) |
| `Hit` | `HumanM@CombatDamage01` | 1.00 | 사용 중 | 재생 속도는 `HitSpeed`(경직 시간에 맞춤, 2026-12-26). 1.0이면 지금과 같다 |
| `Death` | `HumanM@CombatDeath01` | 1.50 | 사용 중 | Loop 꺼짐. 끝난 뒤 마지막 자세를 유지한다 |

### `UpperBody` (상체 Sync Layer)

| State | 현재 Clip | 구분 | 이유 / 메모 |
|---|---|---|---|
| `Idle` | `UpperIdle` (`Idle01` 복사본) | 사용 중 | Override 슬롯을 하체와 분리하려고 복사본을 쓴다 |
| `Movement` 전진 | `UpperWalking` (`Walk01_Forward` 복사본) | 사용 중 | 위와 같음 |
| `Movement` 후진 | `UpperWalkingBackward` (`Walk01_Backward` 복사본) | 사용 중 | 이전 이름 `UpperRunningBackward`. 이름만 바꿔 GUID와 연결은 그대로다 |
| `Movement` 좌 | `UpperLeftStrafeWalking` (`Walk01_Left` 복사본) | 사용 중 | 위와 같음 |
| `Movement` 우 | `UpperRightStrafeWalking` (`Walk01_Right` 복사본) | 사용 중 | 위와 같음 |
| `JumpStart`, `JumpAir`, `JumpLand`, `Falling`, `Hit`, `Death` | 지정 없음 → 하체 클립을 따름 | 지정 안 함 | 전신 State라 상체를 따로 교체할 필요가 아직 없다. 필요해지면 복사본 `.anim`을 만들어 지정한다 |

### `UpperAction` (상체 전용 동작)

| State | 현재 Clip | 구분 | 이유 / 메모 |
|---|---|---|---|
| `Empty` | 없음 | 비어 있음 (설계상) | 공격하지 않을 때 머무는 State. 이 Layer는 평소 Weight 0으로 꺼져 있어 Motion이 필요 없다 |
| `Attack` | `Y Bot@Sword And Shield Attack` | 사용 중 (기준 클립) | `PlayerWeaponHolder.baseAttackClip`과 같은 클립이다. Holder가 이 슬롯을 무기 DataSet의 공격 클립으로 바꿔 끼우므로, 실제 공격 모션은 무기 DataSet이 정한다. 이 State의 클립을 바꾸면 무기 교체가 깨진다 |
| `Attack2`, `Attack3` | `AttackSlot_Combo2`, `AttackSlot_Combo3` | 자리표시용 (설계상) | `Sword And Shield Attack`의 복사본이며 **판정 이벤트를 지웠다.** Holder가 무기의 콤보 2·3타 클립으로 바꿔 끼운다. 무기에 없는 슬롯은 이 클립으로 되돌려지고, 서버가 해당 Trigger를 보내지 않으므로 재생되지 않는다. 실수로 재생되어도 판정은 일어나지 않는다. 클립을 바꾸지 않는다 |

### `Base Layer`의 전신 공격 (2026-12-23 추가)

| State | 현재 Clip | 구분 | 이유 / 메모 |
|---|---|---|---|
| `Special` | `AttackSlot_Special` | 자리표시용 (설계상) | `UpperAction`에 있던 같은 클립을 그대로 옮겼다. Holder의 특수 공격 슬롯은 바뀌지 않는다 |
| `JumpAttack`, `JumpSpecial` | `AttackSlot_JumpAttack`, `AttackSlot_JumpSpecial` | 자리표시용 (설계상) | `AttackSlot_Special`의 복사본(이벤트 없음, 1.73초). Holder가 무기의 점프 공격 클립으로 바꿔 끼운다 |

- 전신으로 재생되므로 다리 동작(발차기)이 있는 클립을 쓸 수 있다. 클립은 제자리(이동 없음)여야 한다.

### 무기별 공격 클립 (무기 DataSet 기준)

> 확인일: 2026-12-23. Unity에서 무기 DataSet 에셋을 직접 읽은 값이다(무기 담당 파일, 읽기만 함).
> **이 표의 `UpperAction`(상체) 행이 골반 데이터 Tool(`Tools/Claude/Attack Pelvis Yaw Baker`)에 등록할 클립 목록이다.** `Base Layer`(전신) 행은 등록하지 않는다(보정이 꺼진 상태로 재생된다). 공격 클립을 DataSet에 추가하거나 바꾸면 이 표도 함께 고치고, 같은 클립을 골반 데이터에 등록해 굽는다.
> 실제 재생 클립은 무기 DataSet이 정한다. `UpperAction` State의 클립(자리표시용)은 바꾸지 않는다.

| 무기 (DataSet) | 슬롯 → State | 클립 | 길이 | 클립 경로 | 골반 데이터 |
|---|---|---|---|---|---|
| BAT (`Bat_Data`) | 콤보 1타 → `Attack` | `HumanM@Attack1H01_R` | 1.10초 | `Assets/Animation/Kevin Iglesias/Human Animations/Animations/Male/Combat/1H/HumanM@Attack1H01_R.fbx` | 등록 (2026-12-23) |
| BAT | 지상 특수 → `Special` (전신) | `Baseball Hit` (**가공됨 2026-12-26, DataSet 등록 대기**. 0~65프레임, 휘두르기 1.30 ~ 1.53초) | 2.167초 | `Assets/Animation/Mixamo/Y Bot@Baseball Hit.fbx` | 등록 안 함 (전신) |
| BAT | 점프 일반 / 점프 특수 → `JumpAttack` / `JumpSpecial` (전신) | 없음 (DataSet 칸 추가 전) | - | - | 등록 안 함 (전신) |
| HEAVY BAT (`HeavyBat_Data`) | 콤보 1타 → `Attack` | `HumanM@Attack2H01` | 1.60초 | `Assets/Animation/Kevin Iglesias/Human Animations/Animations/Male/Combat/2H/HumanM@Attack2H01.fbx` | 등록 (2026-12-23) |
| HEAVY BAT | 지상 특수 → `Special` (전신) | 없음 | - | - | 등록 안 함 (전신) |
| HEAVY BAT | 점프 일반 / 점프 특수 (전신) | 없음 (DataSet 칸 추가 전) | - | - | 등록 안 함 (전신) |
| UNARMED (`UnarmedWeapon_Data`) | 콤보 1타 → `Attack` | `hp_straight_right_A2` (오른손) | 0.40초 | `Assets/Animation/FightingMotionsVolume1/FBX/nomove/hp_straight_right_A2.fbx` | 등록 (2026-12-23) |
| UNARMED | 콤보 2타 → `Attack2` | `hp_straight_A` (왼손 잽, 파일 이름 `hp_straight_left_A`) | 0.20초 | `Assets/Animation/FightingMotionsVolume1/FBX/hp_straight_left_A.fbx` | 등록 (2026-12-23) |
| UNARMED | 지상 특수 → `Special` (전신) | 없음 | - | - | 등록 안 함 (전신) |
| UNARMED | 점프 일반 → `JumpAttack` (전신) | `JumpKick` (오른발, 등록됨) | 0.867초 | `Assets/Animation/Mixamo/Y Bot@JumpKick.fbx` | 등록 안 함 (전신) |
| UNARMED | 점프 특수 → `JumpSpecial` (전신) | `Flying Kick` (왼발, 등록됨) | 1.000초 | `Assets/Animation/Mixamo/Y Bot@Flying Kick.fbx` | 등록 안 함 (전신) |
| STONE (`Stone_Data`, 투척) | 콤보 1타 → `Attack` | `Throw Object` (오른손 투척, 등록됨 2026-12-25, 발사 이벤트 0.63초) | 1.300초 | `Assets/Animation/Mixamo/Y Bot@Throw Object.fbx` | 등록 (2026-12-25, 무기/Player 담당) |
| STONE | 점프 일반 → `JumpAttack` (전신) | `Throw Object` (같은 클립) | 1.300초 | 같음 | 등록 안 함 (전신) |
| BOXING GLOVE (`Glove_Data`) | 지상 특수 → `Special` (전신) | `Illegal Headbutt` (스텝 자세, 26프레임 한 장, 높이 Feet. `IsStepping` 동안 유지) | 0.033초 | `Assets/Animation/Mixamo/Y Bot@Illegal Headbutt.fbx` | 등록 안 함 (전신) |
| LASER HELMET | 지상 특수 → `Special` (전신) | `Male Dynamic Pose Ground` (광선 자세, 1프레임, 높이 Feet. `IsBeaming` 동안 유지) | 0.033초 | `Assets/Animation/Mixamo/Y Bot@Male Dynamic Pose.fbx` | 등록 안 함 (전신) |
| LASER HELMET | 점프 특수 → `JumpSpecial` (전신) | `Male Dynamic Pose` (같은 FBX 원본, 공중 자세) | 0.033초 | 같음 | 등록 안 함 (전신) |
| LASER HELMET (`WeaponDesign.md`) | 콤보 1타 → `Attack` | `Put Back Rifle Behind Shoulder` (손을 머리 뒤로, **가공됨 2026-12-26, DataSet 등록 대기**. 16~50프레임, 발사 제안 0.93초) | 1.133초 | `Assets/Animation/Mixamo/Y Bot@Put Back Rifle Behind Shoulder.fbx` | **굽기 필요** (DataSet 등록 뒤) |
| HAMMER (`Hammer_Data`, `WeaponDesign.md`) | 콤보 1타 → `Attack` | `Heavy Weapon Swing` (몸 전체가 돌며 휘두르기, 등록됨 2026-12-25. 60~100프레임, 회전 Original Bake(15:40), 판정 0.47 ~ 0.80초) | 1.333초 | `Assets/Animation/Mixamo/Y Bot@Heavy Weapon Swing.fbx` | **다시 굽기 필요** (15:40 회전 변경) |
| HAMMER | 지상 특수 → `Special` (전신) | `Mutant Run` (돌진 달리기, 등록됨 2026-12-25. 0~15프레임, 회전·높이 Original Bake) | 0.500초 | `Assets/Animation/Mixamo/Y Bot@Mutant Run.fbx` | 등록 안 함 (전신) |
| HAMMER | 점프 특수 → `JumpSpecial` (전신) | `Standing Melee Run Jump Attack` (양손 내려찍기, 등록됨. **25~70프레임, 높이 기준 Feet**, 2026-12-25) | 1.500초 | `Assets/Animation/Mixamo/Y Bot@Standing Melee Run Jump Attack.fbx` | 등록 안 함 (전신) |

- 클립 선정·가공 요청과 결과는 `claude/AttackClipSelectionRequest.md`(공격 클립 관리 표, 무기/Player 담당이 관리)에 있다. 투척 클립은 `claude/ThrowWeaponRequest.md`.
- **2026-12-25 가공 클립:** `Throw Object` 손을 떠나는 순간 약 0.63초(발사 이벤트 `OnThrowProjectile` 처음 값). `Standing Melee Run Jump Attack` 찍는 순간 약 0.87초. 처음 25~54프레임으로 잘랐으나 사용자가 착지 후 웅크림까지 보이게 25~70프레임(1.500초, 90% 전환 1.35초)으로 늘렸다. 웅크리는 동안 발이 0.39 ~ 0.48m 떠 보여 **높이 기준을 Feet로 바꿨다**(사용자 결정, 공중에서 몸이 최대 약 0.55m 낮아지는 것은 받아들임). 클립 길이가 바뀌면 FBX 이벤트가 비율로 따라 밀리므로 무기/Player 담당에게 알렸다(`claude/HammerWeaponRequest.md`의 "Animator 담당 변경 알림"). 골반 데이터 굽기 상태는 `claude/AttackClipSelectionRequest.md`의 "골반 데이터 굽기 현황".
- DataSet 위치: `Assets/GameData/Claude/Weapon/`. 클립은 `comboAttacks`(1~3개, 순서대로 `Attack`, `Attack2`, `Attack3`)와 `specialAttack`에 들어 있다. 점프 공격 칸(`jumpAttack`, `jumpSpecialAttack`)은 무기/Player 담당이 추가할 예정이다.
- 콤보 3타(`Attack3`)를 쓰는 무기는 아직 없다.
- **골반 데이터 에셋:** `Assets/GameData/Claude/Animation/AttackPelvisYawData.asset`. Player Prefab의 `UpperBodyFacingCorrector`에 연결되어 있다. 위 상체 콤보 클립 4개가 등록되어 구워져 있다(2026-12-23 20:29, 사용자. 2026-12-24 확인). 데이터의 `bakedFrom`(구운 모델 경로)은 옛 위치 `Assets/Model/Test/`로 적혀 있지만 참고용 글자이고, 모델은 옮기기만 해서 다시 구울 필요가 없다.
- 같은 클립을 여러 무기가 쓰면 한 번만 등록하면 된다(클립 에셋으로 찾는다).

**새 공격 클립을 추가할 때 순서**
1. 클립을 본 프로젝트로 가져온다(위 "새 클립 적용 절차" 1~4).
2. 무기 DataSet의 `comboAttacks` 또는 `specialAttack`에 넣고, 판정 이벤트(`OnStartAttackTracking`, `OnStopAttackTracking`)를 등록한다(무기 담당).
3. 이 표에 행을 추가한다.
4. 상체 콤보 클립이면 골반 데이터 Tool에 같은 클립을 등록하고 "안 구운 것만 굽기"를 누른다(전신 클립은 하지 않는다). 이 표의 "골반 데이터" 열을 "등록"으로 고친다.

### 임시·대체·빈 State 한눈에 보기

| 구분 | State |
|---|---|
| 임시 | 없음 (2026-12-23 교체로 해소) |
| 대체 | 없음 (후진 달리기 → 후진 걷기로 해소) |
| 비어 있음 (클립 없음) | 없음 |
| 비어 있음 (설계상) | `UpperAction`/`Empty` |
| 자리표시용 (설계상) | `UpperAction`의 `Attack2`, `Attack3`, `Base Layer`의 `Special`, `JumpAttack`, `JumpSpecial` (무기 클립이 Override로 들어온다) |
| 지정 안 함 | `UpperBody`의 `JumpStart`, `JumpAir`, `JumpLand`, `Falling`, `Hit`, `Death`, `Special`, `JumpAttack`, `JumpSpecial` |

### 클립과 Avatar (리타겟)

- 새 클립은 모두 Humanoid로 Import되어 있고, Avatar는 각 팩의 모델에서 복사한다(`Copy From Other`). Kevin 클립은 `HumanM_Model.fbx`, 주먹 클립은 `BlueGuy.fbx`이다.
- Humanoid 클립은 근육값으로 저장되어 Y Bot에서 재생할 때 자동으로 리타겟된다. Y Bot용으로 다시 리깅할 필요가 없다.
- **Import 설정에서 Avatar를 Y Bot Avatar로 바꾸면 안 된다.** `Copy From Other`는 본 이름이 같아야 동작하는데, Y Bot(`mixamorig:Hips`), Kevin(`B-hips`), 주먹(`Hip`)의 본 이름이 모두 다르다. 바꾸면 `Copied Avatar Rig Configuration mis-match ... 'mixamorig:Hips' not found` 오류가 나고 클립을 읽지 못한다.
- 체형 차이로 손 위치가 조금 다를 수 있다. Play 모드에서 Y Bot에 적용한 결과 어색하지 않은 것을 사용자가 확인했다(2026-12-23).

## 새 클립 적용 절차 (2026-12-23에 쓴 방식, 사용자 확인)

다음 애니메이션도 같은 방식으로 적용한다.

1. **고르기 (AssetPublisher 프로젝트, 별도 폴더):** Import된 클립 중에서 State에 맞는 것을 고른다. 읽기만 하고 수정하지 않는다. 아래를 확인한다.
   - Humanoid인지(`isHumanMotion`)
   - 제자리인지(`averageSpeed`가 0). 이동은 서버의 Rigidbody가 처리하므로 클립에 이동이 들어 있으면 안 된다. 들어 있으면 Root Motion이 꺼진 상태로 재생되어 발이 미끄러져 보일 수 있다
   - Loop 여부가 State 용도와 맞는지(루프 State는 켜짐, 한 번 재생 State는 꺼짐)
   - 같은 동작 묶음(이동 4방향 등)은 한 팩에서 고른다. 팩을 섞으면 블렌드할 때 길이와 스타일이 어긋난다
   - 좌우가 중요한 클립(주먹 등)은 클립 곡선(`Left/Right Forearm Stretch` 등)으로 어느 손인지 확인한다
2. **Export:** 고른 FBX와 그 의존 파일(Avatar 원본 모델 등, `Assets/` 안의 것만)을 `unitypackage`로 만든다. 저장 위치는 AssetPublisher의 Assets 밖 `Export/Claude/`이다. Avatar 원본 모델을 빼면 가져간 쪽에서 Humanoid 설정이 깨진다.
3. **Import (사용자):** 본 프로젝트의 `Assets/Animation/` 아래로 가져온다.
4. **Import 설정은 그대로 둔다:** Avatar를 Y Bot으로 바꾸지 않는다(위 "클립과 Avatar").
5. **State 적용 (Animator 담당):** 하체 State의 Motion을 바꾼다. 상체 짝이 있는 State는 `Assets/Animation/Claude/UpperBody/`의 복사본에 내용을 덮어쓴다(새로 만들면 연결을 다시 해야 한다). 같은 클립을 두 State가 쓰면서 따로 교체해야 하면 `Assets/Animation/Claude/Base/`에 복사본을 만든다.
6. **공격 클립은 State가 아니라 무기 DataSet에 넣는다:** `Attack` State의 클립은 무기 교체의 기준이라 바꾸지 않는다. 무기 담당에게 요청 문서로 넘긴다(예: `claude/AnimationClipWeaponRequest.md`).
6-1. **이동(Root Motion)이 들어 있는 전신 클립 (점프 공격 등, 2026-12-23 `JumpKick`, `Flying Kick`에 쓴 방식):**
   - Animator는 루트 모션을 쓰지 않는다(`applyRootMotion` 꺼짐). 좌우·앞뒤 Bake Into Pose가 꺼져 있으면 이동은 루트 모션으로 빠져 버려지므로 그대로 둔다.
   - **높이(Y) Bake Into Pose가 켜져 있으면 끈다.** 켜져 있으면 클립의 도약 높이가 자세에 남아, 공중에서 물리 점프 위에 한 번 더 솟는다.
   - 끌 때 **Based Upon은 Center of Mass**로 한다. Feet로 두면 공중에서 발을 높이 들 때 몸이 바닥으로 꺼진다. Center of Mass는 몸 전체가 기준점 쪽으로 내려가므로 **Offset으로 서 있을 때 높이를 맞춘다**(Y Bot 계열은 -0.97, 골반 약 0.9m).
   - 공중에서 시작하는 클립은 땅에서 준비하는 앞부분과 착지 뒤 긴 마무리를 **구간 자르기**로 뺀다(점프 공격 제안 길이 0.8초 안팎).
   - 바꾼 뒤 임시 모델로 골반 높이, 차는 부위의 최고점 시각, 발이 기준점 아래로 내려가는 정도를 재서 기록한다.
   - **회전 (2026-12-25 `Throw Object`, `Run Jump Attack`에 쓴 방식):** Root Rotation Bake가 꺼져 있으면 켜고 **Based Upon = Original**로 한다. Body Orientation 기준이면 몸통을 비트는 클립이 정면에서 크게 틀어진다(망치 약 40°). Original이면 클립 원래 방향(정면)이 유지되고 비틀림은 자세에 남는다.
   - **Offset은 클립마다 잰다.** Center of Mass 기준 Offset은 클립의 무게중심 높이에 따라 다르다(JumpKick·Flying Kick -0.97, Throw Object -0.91, Run Jump Attack -0.985). 값이 더 음수일수록 몸이 올라간다.
   - **땅에서 웅크리는 동작에 주의한다.** Center of Mass 기준은 웅크릴 때 몸을 내리지 않고 다리만 접어 발이 뜬다. 끝부분이 웅크림이면 구간을 일찍 자른다. 웅크림을 꼭 보여야 하면 **Feet 기준(Offset 0)**으로 바꾼다. 착지 후 발이 바닥에 닿는 대신 공중에서 무릎을 당길 때 몸이 낮아진다(2026-12-25 망치 `Run Jump Attack`, 사용자가 Play에서 보고 Feet를 골랐다). 클립 하나에 높이 기준은 하나라서 둘 다 맞추려면 클립을 나눠 착지 State를 따로 둬야 한다(하지 않기로 함).
   - **점프가 없는 제자리 전신 클립(돌진 달리기 등)은 높이 Bake를 켜고 Original로 둔다** (2026-12-25 `Mutant Run`). 물리 점프와 겹칠 일이 없고, 달리기의 위아래 움직임과 발 접지가 그대로 남는다.
   - **상체 칸 클립의 회전은 "몸 전체가 도는 동작이 모션의 핵심인가"로 정한다** (2026-12-25 `Heavy Weapon Swing`). 회전 Bake를 끄면(Body Orientation) 몸 전체 회전이 빠져 정면을 유지하고, Original로 켜면 회전이 남는 대신 걷는 다리 위에서 상체가 크게 비틀린다. 처음에 끄고 넘겼다가 사용자가 원한 모션(몸 전체가 돌며 휘두르기)이 빠져 Original로 바꿨다. **모션이 몸을 크게 돌리면 끄기 전에 사용자에게 확인한다.** 회전 설정을 바꾸면 골반 데이터를 다시 굽는다.
   - **구간을 바꾸면 이벤트가 밀린다.** FBX Import 설정의 클립 Events는 클립 길이에 대한 비율로 저장된다. 이미 이벤트가 들어간 클립의 구간을 바꾸면 이벤트 시간이 함께 늘거나 줄어든다. 바꾼 뒤 이벤트 시각을 다시 재서 무기/Player 담당에게 알린다.
   - 원래 Import 설정은 바꾸기 전에 `.fbx.meta`를 프로젝트 폴더의 백업 폴더(Assets 밖)에 백업한다.
7. **확인과 기록:** 컨트롤러를 다시 읽어 State별 클립과 Override 슬롯 수를 확인하고, 이 문서의 "State별 Animation Clip 현황" 표를 갱신한다. Play 모드 확인은 사용자가 한다.

## Avatar Mask

- **Asset 경로:** `Assets/Animator/Claude/PlayerUpperBodyMask.mask`
- **활성:** Body, Head, LeftArm, RightArm, LeftFingers, RightFingers, LeftHandIK, RightHandIK
- **비활성:** Root, LeftLeg, RightLeg, LeftFootIK, RightFootIK
- `UpperBody`와 `UpperAction`이 같은 Mask를 사용한다.

## StateMachineBehaviour

- **`LayerWeightOnExitBehaviour`** (`UpperAction`의 `Attack`, `Attack2`, `Attack3` State에 부착)
  - State에서 빠져나갈 때(`OnStateExit`) 그 State가 속한 Layer의 Weight를 `exitWeight`(기본 0)로 설정한다.
  - 단, 들어가는 State의 Tag가 `keepWeightTag`(기본 `"Attack"`)이면 되돌리지 않는다(2026-12-23 추가). `OnStateExit`은 전환이 끝날 때 불려 그 시점의 현재 State가 들어가는 State이다. 에디터 테스트로 확인했다.
  - Layer 인덱스는 Unity가 넘겨주는 값을 쓰므로 코드에 숫자를 박지 않는다.
  - Weight를 1로 올리는 것은 이 스크립트의 책임이 아니다. 공격을 시작하는 코드에서 처리한다.
  - 피격이나 사망으로 공격이 취소되어 `Attack`에서 나갈 때도 같은 방식으로 Weight가 0으로 돌아간다.
  - 경로: `Assets/Scripts/Player/Claude/Animation/StateScript/LayerWeightOnExitBehaviour.cs`
  - namespace는 `ClaudeScript`. C# 9에서는 파일 범위 namespace(`namespace X;`)가 컴파일되지 않아 블록 형태(`namespace X { }`)로 쓴다.
  - **`Base Layer` State에는 붙이지 않는다**(`Base Layer` Weight가 0이 되어 하체가 꺼진다).
- **`LayerWeightFadeOnEnterBehaviour`** (`Base Layer`의 `Special`에 부착, 2026-12-23)
  - 이 State로 들어오는 전환 동안 `targetLayerName`(기본 `UpperAction`) Layer의 Weight를 전환 진행도에 맞춰 `targetWeight`(기본 0)로 줄인다. 전환 없이 바로 들어오면 즉시 설정한다. 전환이 끝난 뒤에도 State에 있는 동안 `targetWeight`를 유지한다.
  - 상체 콤보 중 지상 특수(전신)로 넘어갈 때, 상체가 공격 자세에서 전신 동작으로 0.1초에 걸쳐 넘어가게 한다. 이미 Weight가 0이면 아무 변화가 없다.
  - Animator 안에서 각 Client가 계산하므로 동기화가 필요 없다.
  - 경로: `Assets/Scripts/Player/Claude/Animation/StateScript/LayerWeightFadeOnEnterBehaviour.cs`

## 관련 에셋

| 에셋 | 경로 |
|---|---|
| 하체 클립 (Kevin, FBX) | `Assets/Animation/Kevin Iglesias/Human Animations/Animations/Male/` (`Idles/`, `Movement/Walk/`, `Movement/Jump/`, `Combat/`) |
| Kevin Avatar 원본 모델 | `Assets/Animation/Kevin Iglesias/Human Animations/Models/HumanM_Model.fbx` (클립들이 Avatar를 복사해 쓰므로 지우면 안 된다) |
| 무기 공격 클립 (FBX, 무기 DataSet이 사용) | 위 "무기별 상체 공격 클립" 표 참고. Kevin `Combat/1H/HumanM@Attack1H01_R`, `Combat/2H/HumanM@Attack2H01`, `Assets/Animation/FightingMotionsVolume1/FBX/nomove/hp_straight_right_A2`, `FBX/hp_straight_left_A` |
| 공격 후보 클립 (FBX, 아직 미사용) | `Assets/Animation/FightingMotionsVolume1/FBX/hp_hook_left_A` (왼손 훅, 맨손 2타 대안) |
| 주먹 Avatar 원본 모델 | `Assets/Animation/FightingMotionsVolume1/FBX/BlueGuy.fbx` |
| 기존 Y Bot 클립 | `Assets/Animation/Mixamo/Y Bot@*.fbx` (지금은 `Attack`의 기준 클립 `Sword And Shield Attack`만 컨트롤러가 쓴다. 나머지는 무기 DataSet이 쓴다: `JumpKick`, `Flying Kick`, 2026-12-25 추가 `Throw Object`, `Standing Melee Run Jump Attack`) |
| 상체 클립 복사본 | `Assets/Animation/Claude/UpperBody/` (`UpperIdle`, `UpperWalking`, `UpperWalkingBackward`, `UpperLeftStrafeWalking`, `UpperRightStrafeWalking`) |
| 낙하 클립 복사본 | `Assets/Animation/Claude/Base/FallingLoop.anim` |
| 공격 자리표시용 클립 | `Assets/Animation/Claude/UpperAction/` (`AttackSlot_Combo2`, `AttackSlot_Combo3`, `AttackSlot_Special`), `Assets/Animation/Claude/Base/` (`AttackSlot_JumpAttack`, `AttackSlot_JumpSpecial`). 모두 이벤트 없음. `AttackSlot_Special`은 폴더 이름과 달리 `Base Layer`의 `Special`이 쓴다 |
| Avatar Mask | `Assets/Animator/Claude/PlayerUpperBodyMask.mask` |
| StateMachineBehaviour | `Assets/Scripts/Player/Claude/Animation/StateScript/LayerWeightOnExitBehaviour.cs`, `LayerWeightFadeOnEnterBehaviour.cs` |
| 상체 공격 방향 보정 컴포넌트 | `Assets/Scripts/Player/Claude/Animation/UpperBodyFacingCorrector.cs` (Player Prefab의 `Y Bot (1)`에 부착됨) |
| 골반 데이터 정의 | `Assets/Scripts/Player/Claude/Animation/AttackPelvisYawData.cs` (ScriptableObject) |
| 골반 데이터 굽기 Tool | `Assets/Editor/Claude/AttackPelvisYawBakerWindow.cs` (메뉴 `Tools/Claude/Attack Pelvis Yaw Baker`) |
| 골반 데이터 에셋 | `Assets/GameData/Claude/Animation/AttackPelvisYawData.asset` (사용자가 Tool로 만들었다, 2026-12-23) |

클립 복사본은 원본 FBX 클립을 그대로 복사한 `.anim`이다. Humanoid이며 Loop Time이 켜져 있다.

---

# 설계 결정

## 2D Blend Tree를 선택한 이유

정면을 바라본 채 옆으로 이동하려면 이동 방향(좌우/전후)이 Animator 입력에 필요하다. `MoveX`, `MoveY` 두 축을 가진 2D Blend Tree가 이를 가장 단순하게 표현한다.

## Simple Directional을 선택한 이유

- 현재는 방향당 클립이 하나인 구성을 가정한다.
- Freeform Directional은 대각선 블렌딩이 더 자연스럽지만 설정이 복잡하다. 현재 요구사항에는 과하다.
- 필요해지면 Blend Type 변경만으로 전환할 수 있어 되돌리기 비용이 낮다. 단, 하체/상체 두 트리 모두 바꿔야 한다.

## Speed 파라미터를 분리한 이유

`MoveX`, `MoveY`는 방향을 나타내고, 이동 여부는 `Speed`가 담당한다. Blend Tree 입력값(0, 0)이 Idle과 겹치는 문제를 피하고, 전환 조건을 한 곳에서 관리하기 위해서다.

## 걷기/달리기를 구분하지 않은 이유

현재 요구사항은 이동 방향에 따른 동작 변경이다. 걷기/달리기 같은 속도 단계는 요구되지 않았으므로 Speed 축 블렌딩은 넣지 않았다.

## 상체와 하체를 Sync Layer로 Pair 구성한 이유

이벤트에 따라 각 State의 상체 또는 하체 클립이 바뀐다. 그러므로 상체 Layer에도 하체와 같은 State(`Idle`, `Movement` 등)가 짝으로 있어야 하고, Override Controller로 State별 클립을 교체할 수 있어야 한다.

- Sync Layer는 State 구조와 Transition을 하체와 공유하므로 Transition을 한 곳에서만 관리한다.
- Override Controller는 클립만 교체할 수 있고 State나 Transition은 바꿀 수 없다. 구조가 고정된 Sync Layer 방식이 이 제약과 맞는다.

## 상체 Layer에 Empty State만 두는 방식을 쓰지 않은 이유

상체 Layer에 `Empty` State를 두고 필요할 때만 상체 State로 전환하는 방식으로는 "각 State의 상체 클립을 교체한다"는 요구사항을 만족하지 못한다. `Empty`에는 교체할 클립 슬롯이 없기 때문이다. 그래서 상체 쪽 Pair는 Sync Layer로 구성했다.

## Timing 옵션을 끈 이유

이벤트로 교체된 상체 클립과 하체 클립의 길이가 다를 수 있다. Timing을 켜면 상체 클립이 하체 길이에 맞춰 늘어나거나 줄어들어 재생 속도가 달라진다. 끄면 같은 클립끼리는 같이 움직이고, 다른 클립은 각자의 길이로 재생된다.

## 상체 클립을 복사본으로 둔 이유

Override Controller는 같은 원본 클립을 슬롯 하나로 합쳐서 교체한다. 상체와 하체에 같은 클립 에셋을 쓰면 둘이 함께 바뀌어 상체만 따로 교체할 수 없다. 상체에 복사본을 쓰면 슬롯이 분리된다.

## 클립을 한 팩(Kevin Iglesias)으로 통일한 이유 (2026-12-23)

- 별도 프로젝트(AssetPublisher)에 Import된 클립 중에서 필요한 State를 모두 채울 수 있는 팩을 골랐다. 걷기 4방향, Idle, 점프 이륙·착지, 낙하 루프, 피격, 사망이 한 팩에 있다.
- 걷기 한 방향만 다른 팩으로 바꾸면 블렌드할 때 길이와 동작 스타일이 어긋난다. 그래서 이동 세트를 통째로 바꿨다.
- 고른 클립은 모두 Humanoid이고 제자리(In Place, `averageSpeed` 0)이다. 이동은 서버의 Rigidbody가 처리하므로 클립에 이동이 들어 있으면 안 된다.
- 상체 복사본은 새로 만들지 않고 기존 `.anim`에 내용을 덮어썼다. GUID가 유지되어 `UpperBody`의 연결을 다시 하지 않아도 된다.

## Falling에 복사본을 쓴 이유 (2026-12-23)

`JumpAir`와 `Falling`이 같은 `Fall01`을 쓰면 Override Controller에서 한 슬롯으로 합쳐져, 점프 공중과 낙하를 따로 교체할 수 없다. 그래서 `Falling`에는 복사본 `FallingLoop`을 넣어 슬롯을 나눴다(사용자 결정).

## 공격 State의 클립을 바꾸지 않은 이유

`PlayerWeaponHolder`는 Override 슬롯 `baseAttackClip`(`Sword And Shield Attack`)을 무기 DataSet의 `attackClip`으로 바꿔 끼운다. 컨트롤러의 `Attack` 클립을 다른 클립으로 바꾸면 Holder의 기준 클립과 달라져 무기 교체가 동작하지 않는다. 그래서 새 공격 클립은 무기 DataSet에 넣어야 하며, 무기 담당에게 요청했다(아래 "다른 담당에게 요청").

## 공격을 별도 Layer(`UpperAction`)로 분리한 이유

걸으면서 상체만 공격해야 한다. `UpperBody`는 Sync Layer라 `Base Layer`와 State 구조를 공유하므로 상체에만 `Attack` State를 둘 수 없다. 그래서 상체 전용 State를 가질 수 있는 일반 Layer를 추가했다.

- 대안으로 `Base Layer`에 전신 `Attack` State를 두는 방식은 공격 중 이동이 멈춘다.
- 대안으로 `UpperBody`를 일반 Layer로 바꿔 `Attack`을 추가하는 방식은 `Idle ↔ Movement`를 양쪽에 똑같이 관리해야 하고, 공격 후 걷기 주기가 하체와 어긋날 수 있다.

## `UpperAction`을 Weight 0과 코드 전환으로 운영하는 이유

`UpperAction`이 `Empty` State에 머물 때 하체 걷기가 비쳐 보이도록 의도했으나, 실제로는 상체가 굳었다. `Empty`와 `Attack`의 Write Defaults를 꺼도 해결되지 않았다. `UpperAction`의 Weight를 0으로 하면 걷기가 정상이었으므로, Weight를 공격 중에만 1로 올리는 방식을 택했다.

- Weight를 1로 올리는 시점: 공격을 시작하는 쪽(권한이 있는 쪽)이 Trigger를 보내기 직전에 설정한다.
- Weight를 0으로 되돌리는 시점: `Attack` State에서 나갈 때 `LayerWeightOnExitBehaviour`가 처리한다.
- `Attack` → `Empty` 전환(0.1초) 동안은 Weight가 아직 1이라 상체가 굳는 모습이 잠깐 보일 수 있다. 거슬리면 전환 중에 Weight를 부드럽게 줄이는 방식을 검토한다.

## 공격 중 상태 판단 (Tag)

공격 중에 다른 행동(재공격, 점프, 무기 교체, 상호작용)을 막기 위해, 서버가 공격 중인지를 Animator에서 읽는다(사용자 결정).

- **`PlayerAnimator.IsAttacking`(서버에서 읽는 속성):** 아래 중 하나면 true이다.
  - `Attack` Trigger가 아직 남아 있다(요청했지만 아직 소비되지 않음).
  - `UpperAction`의 현재 State에 Tag `"Attack"`이 있다.
  - Tag `"Attack"`인 State로 전환 중이다.
- 매번 Animator에서 읽으며, 따로 플래그를 두지 않는다. 플래그가 풀리지 않고 남는 문제가 생기지 않는다.
- `Attack` → `Empty` 전환(Exit Time 0.9, 0.1초)이 끝나면 false가 된다.
- **Tag를 쓰는 이유:** State 이름이 아니라 Tag로 판단하므로, 공격 State가 늘어나도 Tag만 붙이면 코드를 바꾸지 않아도 된다.
- **Animator Transition으로 막지 않는 이유:** 공격은 `UpperAction` Layer에 있고 점프와 이동은 `Base Layer`에 있다. Transition 조건으로는 다른 Layer의 State를 막을 수 없다. 점프 힘과 무기 교체는 Animator 밖에서 일어난다. 그래서 아래 "코드에서 해야 하는 것"의 "State 간 배타 관계는 코드에서 Trigger를 보내기 전에 막는다" 규칙을 따른다.
- 이 작업에서 Animator 쪽 변경은 `UpperAction/Attack` State의 Tag 추가 하나뿐이다.

## 콤보와 특수 공격 구성 (2026-12-23)

무기/Player 담당의 요청(`claude/WeaponAttackExtensionRequest.md`)으로 좌클릭 콤보(최대 3타)와 우클릭 특수 공격을 `UpperAction`에 추가했다. 무기 교체는 Override Controller를 유지한다(사용자 결정).

- **몇 타째인지는 Trigger로 구분한다(`Attack`, `Attack2`, `Attack3`).** 요청안은 `AttackStep`(Int) + `Attack` Trigger였다. NGO의 `NetworkAnimator`는 Trigger를 호출 즉시 보내고 Int 같은 Parameter는 바뀐 것을 모아 나중에 보내므로, Client에 Trigger가 먼저 도착하면 이전 `AttackStep` 값으로 다른 타가 재생될 수 있다. Trigger 하나에 몇 타째인지를 담으면 순서 문제가 없다(Animator 담당 제안, 무기/Player 담당 동의, 사용자 결정).
- **`Empty`에서 바로 2·3타로 가는 Transition을 둔다.** 콤보 입력이 끝 무렵에 들어오면 느린 Client는 이미 `Empty`에 있을 수 있다. 그때도 맞는 타가 재생된다.
- **Weight 복귀:** 콤보 사이에는 Weight를 유지하고 `Empty`로 갈 때만 0으로 되돌린다. `LayerWeightOnExitBehaviour`가 들어가는 State의 Tag로 판단한다. `Empty` 진입 시점에 0으로 하는 방식은 전환 시작 시점이라 공격 자세가 한 번에 사라져 보여 택하지 않았다.
- **에디터 테스트(2026-12-23):** 임시 Animator로 `Attack` → `Attack2` → `Empty`, `Attack` → `Attack2` → `Attack3` → `Empty`, `Special` → `Empty`(이때는 `UpperAction`에 있었다), `Attack2` 도중 `Hit`, `Empty` → `Attack2` 직행을 돌려, 콤보 중 Weight 1 유지와 `Empty` 도착 시 0을 모두 확인했다.
- **자리표시용 클립:** State마다 다른 에셋이어야 Override 슬롯이 나뉜다. 원본의 판정 이벤트를 지워, 무기에 없는 슬롯이 실수로 재생되어도 판정이 나가지 않게 했다.
- **구조 재검토 기준(아래 "확장 시 고려사항")에 대한 판단:** `UpperAction` State가 `Empty` 포함 5개가 되었지만, 콤보와 특수 공격은 같은 Mask, 같은 시작·취소·Weight 규칙을 공유하는 한 묶음이라 Layer를 나누지 않았다.
- **코드 쪽(무기/Player 담당):** 다음 타 Trigger 선택, `IsAttacking`의 남은 Trigger 검사, `PlayHit`·`SetDead`의 Trigger 정리에 `Attack2`, `Attack3`, `SpecialAttack`을 넣는다.

## 상체 공격 방향 보정 (2026-12-23)

**문제:** 좌우로 걸으면서 잽을 하면 주먹이 정면이 아니라 옆으로 나갔다.

**원인 (에디터 측정):** Kevin 좌우 걷기 클립(`Walk01_Left`, `Walk01_Right`)은 골반을 진행 방향으로 약 90° 돌리고 고개만 정면으로 되돌린다. `UpperAction`의 상체 공격은 척추, 팔, 머리를 골반 기준으로 덮어쓰므로, 골반이 옆을 보면 공격도 옆으로 나간다. 이전 Y Bot 좌우 걷기 클립도 골반이 약 65° 돌아가 클립 교체만으로는 해결되지 않았고, 골반이 정면을 유지하는 옆걸음 클립은 지금 없다.

**원인 2 (2026-12-23 추가 측정):** 공격 클립도 스스로 골반을 돌린다(잽 0~30°, 배트 1타 `Attack1H01_R` 12~38°). 상체 Layer는 골반을 `Base Layer`(걷기)에 맡기므로 이 회전이 빠진다. 처음 구현(목표 골반 0°)은 클립 단독 재생과 비교해 매 프레임 그 클립의 골반 각도만큼 어긋났다(잽 평균 10°·최대 24°, 배트 평균 28°·최대 37°, 배트는 판정 구간에서도 15~30°). 걷기와 상관없이 Idle에서도 같았다. 사용자 지적으로 보정 목표를 클립 본래의 골반 각도로 바꿨다.

**해결: `UpperBodyFacingCorrector` + 골반 데이터 (사용자 결정)**
- `Animator`와 같은 오브젝트에 붙는 컴포넌트이다. 경로는 `Assets/Scripts/Player/Claude/Animation/UpperBodyFacingCorrector.cs`이다.
- 매 프레임 `LateUpdate`에서, Animator가 자세를 계산한 뒤 실행된다.
  1. `UpperAction`의 Weight가 0이면 아무것도 하지 않는다.
  2. 양쪽 허벅지 위치로 골반이 캐릭터 정면에서 몇 도 돌아갔는지 잰다. 뼈 축 방향은 모델마다 달라 위치로 잰다.
  3. **목표 각도**를 구한다. 지금 `UpperAction`에서 재생 중인 클립(Override된 무기 클립)과 재생 위치로 골반 데이터(`AttackPelvisYawData`)에서 "그 클립을 단독으로 재생했을 때의 골반 각도"를 읽는다. 콤보 사이 전환 중에는 두 클립 값을 전환 진행도로 섞는다. 한쪽에만 클립이 있으면(`Empty`와의 전환) 그 값을 쓴다. 데이터가 없거나 등록되지 않은 클립이면 0°이다.
  4. (목표 각도 − 지금 골반 각도)에 Weight를 곱하고 최대 각도(기본 180°, 처음 90°에서 변경)로 제한한다.
  5. Spine, Chest, UpperChest에 0.3 / 0.3 / 0.4로 나눠 캐릭터 위쪽 축 기준으로 돌린다. 머리와 팔은 가슴을 따라 함께 돌아온다.
- **걷기 클립이 무엇이든 동작한다.** `MoveX`가 아니라 골반을 직접 재므로 대각선 블렌드와 나중에 바뀔 클립에도 맞는다. 공격 클립은 골반 데이터에 구워 두면 원래 몸통 비틀림까지 재현된다.
- **골반 데이터를 미리 굽는 이유:** 클립 원본 곡선은 에디터에서만 읽을 수 있다. 클립에 곡선을 넣어 Animator Parameter로 받는 방법은 다른 담당의 FBX Import 설정을 바꾸고 Parameter가 늘며 `NetworkAnimator`가 매 프레임 동기화할 수 있어 택하지 않았다. 실행 중 계산(숨긴 복제 모델 재생)은 무겁고 불안정하다.
- **네트워크 동기화가 필요 없다.** 서버와 모든 Client가 같은 Animator 값으로 같은 자세를 계산하고 각자 보정한다.
- **실행 순서 `[DefaultExecutionOrder(-100)]`:** 공격 판정(`AttackTracker`, 리팩토링 전에는 `DummyPlayerDefaultWeapon`)이 `LateUpdate`에서 손·무기 위치를 읽으므로, 보정이 먼저 끝나게 앞당겼다. 서버 판정도 보정된 자세를 쓴다.
- **보정 전환 시간(부드럽게 줄이기)은 넣지 않았다.** 공격이 끝나 Weight가 0이 되는 순간 상체는 이미 고개가 정면인 걷기 자세로 돌아간다. 이때 보정만 천천히 줄이면 걷기 자세에 보정이 더해져 상체가 반대로 돌아간다. 그래서 보정량은 Weight를 그대로 따른다.
- **Controller와 기존 코드는 바꾸지 않았다.** IK 방식(`OnAnimatorIK`)은 Controller의 IK Pass를 켜야 하고 뼈 회전을 덮어써서 택하지 않았다.

**에디터 측정 1 (2026-12-23, 목표 0° 버전, 잽 `hp_straight_right_A2`, 주먹을 가장 뻗은 프레임, 0° = 정면)**

| 하체 | 보정 전 주먹 방향 | 보정 후 주먹 방향 |
|---|---|---|
| Idle | 3.1° | -3.5° |
| 앞으로 걷기 | -3.4° | -3.5° |
| 뒤로 걷기 | -4.2° | -3.9° |
| 오른쪽 걷기 | **86.2°** | **-2.6°** |
| 왼쪽 걷기 | **-92.8°** | **-4.3°** |
| 대각선 (오른쪽 앞) | 41.3° | -3.0° |

- 보정 후 어깨선은 모든 경우 약 -60°로, 잽을 가장 뻗은 프레임의 단독 재생 자세와 같다. 고개도 정면(3~5°)을 본다. **단, 이것은 한 프레임만 본 결과이다.** 클립 전체로는 위 "원인 2"만큼 어긋나 있었다.
- 공격하지 않을 때(Weight 0)는 손 위치가 보정 전과 완전히 같았다.

**에디터 측정 2 (2026-12-23, 골반 데이터 버전, 클립 단독 재생 대비 어깨선 차이, 공격 State 안의 모든 프레임)**

| 클립 | 하체 | 목표 0° 최대 / 평균 | 골반 데이터 최대 / 평균 |
|---|---|---|---|
| 잽 | Idle / 오른쪽 / 왼쪽 걷기 | 24° / 10° | 1° 이하 / 0.4° 이하 |
| 배트 1타 | Idle / 오른쪽 / 왼쪽 걷기 | 37° / 28° | 1.6° 이하 / 0.7° 이하 |

- Tool로 구운 곡선은 직접 측정값과 0.5° 안으로 같다.
- `UpperAction`의 현재 클립 정보는 Override된 무기 클립을 돌려준다(슬롯 기준 클립이 아니다). 그래서 클립으로 데이터를 찾을 수 있다.
- 콤보 전환(잽 → 배트) 중 목표 각도의 프레임 사이 변화는 최대 6.8°이다.
- Weight 0일 때는 자세가 바뀌지 않는다.

**골반 데이터 Tool 사용법 (사용자)**
1. 메뉴 `Tools/Claude/Attack Pelvis Yaw Baker`를 연다.
2. 처음에는 "새 데이터 에셋 만들기"(기본 위치 `Assets/GameData/Claude/Animation/`). 이후에는 그 에셋을 "데이터 에셋"에 지정한다.
3. "기준 모델"은 `Assets/Model/Player/Y Bot (1).fbx`(Player 모델과 같아야 한다).
4. 무기 DataSet의 공격 클립(또는 FBX)을 끌어다 놓거나 선택 후 "선택한 클립 추가". 자리표시용 클립은 넣지 않아도 된다.
5. "안 구운 것만 굽기" 또는 "모두 굽기". 클립별 골반 각도 범위가 표시된다.
6. 만든 에셋을 Player Prefab의 `UpperBodyFacingCorrector` → `Pelvis Yaw Data`에 지정한다(Player 담당 요청서).
- 기준 모델을 체형이 크게 다른 모델로 바꾸면 다시 굽는다.

**남은 확인 (Play 모드):** 좌우 걷기 중에는 90°가 넘는 회전을 척추로만 되돌리므로 상체가 비틀려 보일 수 있다. 공격이 끝날 때(`Attack` → `Empty` 전환) 목표가 마지막 클립 값으로 유지되는 것도 눈으로 확인한다. 하체는 옆을 향한 채 그대로이다. 거슬리면 Inspector의 최대 보정 각도(예: 60°)와 분배 비율로 조정한다.

**무기별 상체 대기·이동 클립 보정 (2026-12-26 추가):** 아래 "무기별 대기·이동 클립" 참고. `UpperBody` 레이어의 `Idle`/`Movement`에서 이름이 `Upper`로 시작하지 않는 클립(무기 Override)이 재생되는 비율만큼 목표 0°(정면)로 보정한다. 공격 중에는 `UpperAction` Weight w만큼 공격 목표, 나머지 (1 - w)에서 무기 클립 비율만큼 정면 목표로 나눠 더한다. 새 칸(`upperBodyLayerName`, `defaultUpperClipPrefix`, `overrideCorrectionStates`)은 기본값으로 동작해 Prefab을 바꾸지 않았다. 수정 전 파일

**나중에:** 원거리 조준을 만들 때 같은 위치(공격 Layer가 켜진 동안 척추 보정)에 위아래 조준 보정을 더할 수 있다.

## 전신 공격 구성: 점프 공격과 지상 특수 (2026-12-23)

발차기처럼 하체도 공격하는 동작이 필요해, 무기/Player 담당과 조율해 정했다(`claude/FullBodyAttackRequest.md`). 작업 요청과 연결 안내는 `claude/JumpAndSpecialAttackRequest.md`에 있다.

- **연계가 있는 공격끼리 같은 Layer에 둔다.** 지상 콤보는 `UpperAction`(상체, 걸으며 공격), 지상 특수·점프 일반·점프 특수는 `Base Layer`(전신)이다. 지상 ↔ 공중은 연계하지 않는다(사용자 결정).
- **지상 특수는 항상 전신이다(사용자 결정).** 상체 Layer에서는 다리가 움직이지 않아 발차기 특수를 할 수 없다. 같은 자리표시용 클립(`AttackSlot_Special`)을 옮겨 써서 슬롯이 늘지 않았고, DataSet에 "전신인지" 값이 필요 없다. 대신 특수 공격 중에는 걸을 수 없다(코드의 `canMove`).
- **연계:** 지상 콤보 N타 → 지상 특수(마무리)만 있다. 특수 → 일반, 공중 연계는 없다(무한 연계 방지, "공중 공격은 한 번만"). 콤보 → 특수는 같은 `SpecialAttack` Trigger로 `UpperAction`은 `Empty`로 나가고 `Base Layer`는 `Special`로 들어간다. 상체 넘겨주기는 `LayerWeightFadeOnEnterBehaviour`가 Weight를 줄여서 한다.
- **같은 Trigger를 두 Layer가 함께 받는다(에디터 확인).** `SpecialAttack` 한 번으로 두 Layer가 같은 프레임에 전환했다. 기존 `Hit`도 같은 결과였다(`Base Layer` → `Hit`, `UpperAction` → `Empty`).
- **점프 공격:** `JumpStart`, `JumpAir`, `Falling`에서 들어간다(`JumpStart`는 같은 날 사용자 결정으로 추가. 처음에는 이륙 중 Trigger를 `JumpAir`까지 대기시켰다). 착지해도 끝까지 재생하고, 공중이면 `JumpAir`, 착지했으면 `Idle`/`Movement`로 간다.
- **상체 보정과의 관계:** 전신 공격 중에는 `UpperAction` Weight가 0이라 `UpperBodyFacingCorrector`가 동작하지 않는다. 골반은 공격 클립을 그대로 따른다. 전신 클립은 골반 데이터에 등록하지 않는다.
- **에디터 테스트(2026-12-23, 모두 통과):**
  - 콤보 → 특수: Weight가 1 → 0.83 → … → 0으로 전환 진행에 맞춰 줄었다.
  - 특수 단독 시작: Weight 0을 유지했다.
  - 이륙 중 받은 점프 공격: 대기했다가 발동했다.
  - 공중/착지 종료 경로: 공중이면 `JumpAir`, 착지했으면 `Idle`/`Movement`로 갔다. `JumpLand`로는 가지 않았다.
  - `Falling` → `JumpSpecial`: 정상.
  - 특수·점프 공격 중 피격: `Hit`로 넘어갔다.
  - 기존 콤보 Weight 동작: 그대로였다.
- **코드 적용 전 기간의 주의 (무기/Player 담당 차례):**
  - 지금 코드의 `IsAttacking`은 `UpperAction`만 본다. 그래서 `Base Layer`의 `Special` 중에는 공격 중으로 판단되지 않아, 재공격과 점프가 막히지 않는다. 특수 공격이 끊길 수 있다.
  - 지금 코드는 특수 공격을 보낼 때 `UpperAction` Weight를 1로 올린다. 이 상태로도 `Special`의 Behaviour가 진입 전환 동안 Weight를 0으로 줄여 특수 공격은 보인다. 다만 Trigger를 보내고 전환이 시작되기까지 한두 프레임은 상체가 굳어 보일 수 있으니, 이 줄도 지우는 것이 맞다.
  - 공중에서 `SpecialAttack`이 보내지면, 받을 지상 State가 없어 Trigger가 남는다. 코드가 공중에서는 점프 쪽 Trigger를 보내도록 바꾸면 생기지 않는다.

## 무기별 대기·이동 클립 (2026-12-26)

무기마다 대기·이동 자세를 다르게 하려고, **Controller는 그대로 두고 기존 상체 Override 슬롯을 무기 클립으로 바꿔 끼운다**(무기/Player 담당이 DataSet과 Holder에 추가, `claude/WeaponLocomotionClipRequest.md`). 첫 대상은 양손 망치이다.

| 슬롯 | State | 망치 (`Assets/Animation/Mixamo/`) |
|---|---|---|
| `UpperIdle` | `Idle` (상체) | `2hand Idle` (4.77초) |
| `UpperWalking` / `UpperWalkingBackward` | `Movement` 전진 / 후진 | `Great Sword Forward Walk` (1.37초) / `Great Sword Back Walk` (1.30초) |
| `UpperRightStrafeWalking` / `UpperLeftStrafeWalking` | `Movement` 우 / 좌 | `Great Sword Strafe` / `Great Sword Strafe Mirror` (같은 FBX의 좌우 반전본, 1.17초) |

- **상체만 바뀐다.** 다리는 기본 4방향 걷기. 공중·낙하·점프는 바꾸지 않는다.
- **가공:** 4개 FBX를 Generic → Humanoid(`Y Bot (1)`에서 Copy From Other)로 바꾸고 Loop를 켰다. 오른쪽 옆걸음만 있어 Mirror 클립을 하나 더 만들었다. 구간·회전·높이는 그대로.
- **두 손 위치:** 왼손이 오른손 슬롯 기준 -0.09 ~ -0.13(망치 공격 클립과 같은 쪽). 왼쪽 옆걸음(반전본)만 +0.13.
- **옆걸음 상체 방향:** 무기 클립에는 걷기 클립의 척추 역회전이 없어, 좌우 걷기(골반 약 90°)에서 상체가 옆을 봤다(어깨 63° ~ 64°). `UpperBodyFacingCorrector`가 무기 클립 비율만큼 정면으로 맞춰 25°가 됐다(남은 각도는 옆걸음 클립 자체의 몸통 비틀림). 기본 클립은 보정이 걸리지 않아 다른 무기는 그대로이다.
- **이름 규칙:** 기본 상체 클립은 `Upper`로 시작하고, 무기 클립은 `Upper`로 시작하면 안 된다(보정 판단 기준).
- **지난 시도 (되돌림):** ExplosiveLLC 망치 전사 클립(대기 + 공중·낙하·점프)을 썼다가 사용자 결정으로 되돌렸다(2026-12-26 03:45). 파일은 `Assets/Animation/ExplosiveLLC/`에 남아 있다(쓰지 않음).

## 점프를 이륙/공중/착지로 분리한 이유

점프는 체공 시간이 실제 상황에 따라 달라진다. 단일 클립으로 만들면 클립 길이와 체공 시간이 어긋나므로, 공중 State는 `IsGrounded`가 true가 될 때까지 유지하고 착지 State로 넘어가는 구조로 했다.

- `JumpStart` → `JumpAir`는 이륙 클립이 끝나면 넘어가는 Exit Time 전환이다.
- `JumpAir` → `JumpLand`는 `IsGrounded == true` 조건이다.

## Falling을 점프와 분리한 이유

점프는 점프를 시작하는 동작이고, 낙하는 점프 없이 높은 곳에서 떨어질 때의 동작이다. 두 경우는 동작이 다르므로 State를 분리했다.

- **진입 조건:** "점프 상태가 아니고 `IsGrounded`가 false일 때"를 `Idle`과 `Movement`에서 `Falling`으로 가는 Transition으로 표현했다. Animator에서는 "점프 상태가 아니다"를 조건식으로 쓸 수 없으므로, 점프 State(`JumpStart`, `JumpAir`, `JumpLand`)를 `Falling`으로 가는 출발점에서 뺐다.
- **`Any State`를 쓰지 않은 이유:** `Any State` → `Falling`(`IsGrounded == false`)으로 만들면 점프 중에도 `IsGrounded`가 false라서 `JumpStart`와 `JumpAir`가 `Falling`으로 끊긴다.
- **착지는 `JumpLand`를 재사용한다:** 이후 `Speed` 조건으로 `Movement`나 `Idle`로 돌아간다. 낙하 후 다른 착지 모션이 필요하면 `FallLand`를 따로 만드는 방식을 검토한다.
- **새 Parameter를 추가하지 않은 이유:** 낙하 판단에 `IsGrounded`만 쓰기로 했다. 필요한 보완은 아래 "보류 중인 필요 항목"에 적었다.

## 피격과 사망 구성 (2026-12-22)

아래 "다른 작업에서의 요청 — 피격 반응과 사망"의 Animator 쪽 요청을 반영했다.

- **전신 State로 `Base Layer`에 둔다(사용자 결정).** "하체도 그 동작을 해야 하는가?" 기준에 따른다. `UpperBody`에 짝이 자동으로 생긴다.
- **`Death`가 `Hit`보다 우선이다.** `Any State` → `Death`를 `Any State` → `Hit`보다 앞에 두었고, `Hit` 진입에 `IsDead == false` 조건을 붙였다. 죽는 순간 함께 들어온 피격이 사망을 덮지 않고, 죽은 뒤에 `Hit`이 와도 `Death`에서 빠져나가지 않는다.
- **점프 중에도 사망한다(사용자 요구).** `Any State` → `Death`는 점프 State에서도 걸린다. 반대로 사망 중에 `Jump`로 빠져나가지 않도록 `Any State` → `JumpStart`에 `IsDead == false` 조건을 추가했다(사용자 승인: 다른 작업에 영향이 없으면 막아 둔다).
- **복귀:** `Hit`은 Exit Time(0.9) 뒤에 `Speed`에 따라 `Movement`나 `Idle`로 돌아간다. `Death`는 `IsDead == false`가 되면 `Idle`로 돌아간다(매치 재시작).
- **공격 취소:** `UpperAction`에 `Any State` → `Empty`를 `IsDead`와 `Hit`으로 하나씩 두었다. 지금은 피격되면 항상 취소한다(사용자 결정). 나중에 피격 수치(슈퍼아머 등)로 취소 여부를 정할 때도, 코드가 `Hit` Trigger를 보낼지를 정하므로 Animator 구조는 그대로 둔다.
- **클립:** 2026-12-23에 `HumanM@CombatDamage01`(1.00초), `HumanM@CombatDeath01`(1.50초)을 연결했다. 피격 클립 길이가 코드의 경직 시간(1.0초)과 같다.

## Write Defaults 규칙

- `Base Layer`의 State는 켜져 있다.
- `UpperAction`의 모든 State는 끈다. 켜져 있으면 해당 Layer가 쓰지 않는 뼈대를 기본 포즈로 덮어써서 몸이 굳는 문제가 생길 수 있다.

---

# Override Controller 사용 계획

현재 Override Controller 에셋은 만들지 않았다. 두 번째 모션 세트가 필요해질 때 별도 작업으로 만든다.

- 생성: `Create > Animator Override Controller`에서 `PlayerAnimatorController`를 원본으로 지정한다.
- 현재 클립 슬롯은 **22개**다(확인 시점 2026-12-23, 점프 공격 추가 후).
  - 하체 11개: `HumanM@Idle01`, `HumanM@Walk01_Forward`, `HumanM@Walk01_Backward`, `HumanM@Walk01_Left`, `HumanM@Walk01_Right`, `HumanM@Jump01 - Begin`, `HumanM@Fall01`(점프 공중), `HumanM@Jump01 - Land`, `FallingLoop`(낙하), `HumanM@CombatDamage01`, `HumanM@CombatDeath01`
  - 상체 5개: `UpperIdle`, `UpperWalking`, `UpperWalkingBackward`, `UpperLeftStrafeWalking`, `UpperRightStrafeWalking`
  - 공격 6개: `Sword And Shield Attack`(1타), `AttackSlot_Combo2`(2타), `AttackSlot_Combo3`(3타), `AttackSlot_Special`(지상 특수, `Base Layer`), `AttackSlot_JumpAttack`(점프 일반), `AttackSlot_JumpSpecial`(점프 특수)
- `JumpAir`(`HumanM@Fall01`)와 `Falling`(`FallingLoop`)은 서로 다른 슬롯이다.
- **하체만 교체:** `HumanM@*`, `FallingLoop` 슬롯의 클립을 교체한다.
- **상체만 교체:** `Upper*` 슬롯의 클립을 교체한다.
- **동시에 교체:** 두 슬롯에 같은 클립을 지정한다.
- **공격 클립 교체:** 런타임에서는 `PlayerWeaponHolder`가 공격 슬롯(지금 4개, 점프 공격 적용 후 6개)을 무기 클립으로 바꾼다. 같은 슬롯을 Override Controller 에셋에서도 바꾸면 Holder의 런타임 교체와 겹치므로, 공격 클립은 무기 DataSet으로 관리한다.
- Override로 할 수 없는 것: State, Transition, Layer 추가와 변경은 원본 컨트롤러에서 직접 수정한다.

---

# NGO 사용 시 규칙

- **권한이 있는 쪽에서만 값을 설정한다.** 서버 권한이면 서버가, 오너 권한이면 오너가 Animator 값을 설정한다. 권한 모드는 `NetworkTransform`의 권한과 맞추는 것을 권장한다.
- **Trigger(`Attack`, `Attack2`, `Attack3`, `SpecialAttack`, `JumpAttack`, `JumpSpecial`, `Jump`, `Hit`, `ParryRelease`)는 반드시 `NetworkAnimator.SetTrigger`로 보낸다.** `Animator.SetTrigger`는 비소유 클라이언트에 동기화되지 않는다.
- **Trigger가 아닌 파라미터**(`Speed`, `MoveX`, `MoveY`, `IsGrounded`, `IsDead`, `IsBeaming`, `IsStepping`, `HitSpeed`)는 권한 쪽 `Animator`에 직접 설정한다.
- Layer Weight 동기화는 NGO 변경 이력상 `NetworkAnimator`가 추적하지만 매뉴얼 본문에는 명시되어 있지 않다. 사용 중인 버전에서 Virtual Player로 확인해야 한다.
- 늦게 접속한 클라이언트에는 현재 상태는 동기화되지만 Trigger는 동기화되지 않는다.
- Layer 인덱스는 하드코딩하지 않고 `GetLayerIndex("UpperAction")`로 이름으로 찾아 캐시한다.

## 코드에서 해야 하는 것

- 공격 시작: `UpperAction` Weight를 1로 올린 뒤 `Attack` Trigger를 보낸다. (Weight 0으로의 복귀는 Behaviour가 한다.)
- 콤보 다음 타: 마찬가지로 Weight를 1로 올린 뒤 `Attack2`, `Attack3`을 보낸다.
- 지상 특수·점프 공격(전신): **Weight를 올리지 않고** `SpecialAttack`, `JumpAttack`, `JumpSpecial`을 보낸다. 공중이면 점프 쪽 Trigger를 고른다. 착지할 때 남은 `JumpAttack`/`JumpSpecial`을 지운다. 상세는 `claude/JumpAndSpecialAttackRequest.md`.
- 다음 타 선택 규칙: 몇 타째인지는 서버가 Trigger로 고른다. 무기의 콤보 수를 넘는 Trigger와, 특수 공격이 없는 무기의 `SpecialAttack`은 보내지 않는다.
- 점프 시작: `Jump` Trigger를 보내고, `JumpAir`에 들어가기 전에 `IsGrounded`를 false로 바꾼다. 아직 true이면 바로 `JumpLand`로 넘어간다.
- 점프 착지: `IsGrounded`를 true로 바꾼다.
- 낙하: 점프가 아닌 상황에서 `IsGrounded`가 false가 되면 `Idle`/`Movement`에서 `Falling`으로 들어간다. 지면에 닿으면 `IsGrounded`를 true로 바꿔 `JumpLand`로 넘긴다.
- 점프를 발동할 때는 `IsGrounded`를 false로 바꾸는 시점을 `JumpStart`에 들어간 뒤(최소 한 프레임 뒤)로 미룬다. 아래 "Falling 주의사항" 1번 참고.
- 피격: 서버가 `Hit` Trigger를 보낸다. 사망 중이거나 무적 중이면 보내지 않는다(아래 "피격·사망 주의사항" 4번).
- 사망: HP가 0이면 `IsDead`를 true로, 재시작으로 HP가 돌아오면 false로 설정한다. false로 되돌릴 때 남아 있을 수 있는 Trigger(`Hit`, `Jump`, `Attack`, `Attack2`, `Attack3`, `SpecialAttack`, `JumpAttack`, `JumpSpecial`)를 `NetworkAnimator.ResetTrigger`로 지우는 것을 권장한다(아래 "피격·사망 주의사항" 4번).
- 이중 점프 방지와 State 간 배타 관계(점프 중 공격, 피격 중 공격 등)는 Animator가 아니라 코드에서 Trigger를 보내기 전에 막는다.
- 공격 중 행동 제한: 서버의 검사는 `PlayerActionGate`를 거친다. Gate가 `PlayerAnimator.IsAttacking`(`UpperAction`과 `Base Layer`의 Tag `"Attack"`을 봐야 한다, 점프 공격 적용 후)을 읽어, 공격 중이면 재공격, 점프, 회전, 상호작용 요청을 막는다. 이동은 막지 않는다. 사망 중(HP 0 이하)이면 이동을 포함한 모든 행동을 막는다. 상세는 `WeaponSystem.md`를 참고한다.
- 이동 불가 무기의 공격: 공격 중 `Speed`, `MoveX`, `MoveY`를 0으로 설정해 하체를 Idle로 만든다.

---

# 보류 중인 필요 항목

## VerticalSpeed (Float) Parameter — 나중에 추가가 필요하다

현재 `Falling`은 `IsGrounded == false` 하나로만 진입한다. 이 방식은 동작하지만, 지면에서 잠깐 떨어지는 상황(계단, 작은 단차, 점프 직후 판정 등)과 실제 낙하를 구분하지 못한다. 이 구분을 Animator 안에서 하려면 수직 속도 값이 필요하다.

- **추가할 것:** `VerticalSpeed` (Float). 코드에서 권한 쪽 Animator에 설정한다.
- **쓰임새:** `Idle`/`Movement` → `Falling` Transition에 `VerticalSpeed < (음수 기준값)` 조건을 더해 "아래로 떨어지는 중일 때만" 진입하게 한다. 기준값은 Play 모드에서 조정한다.
- **보류한 이유:** 지금은 새 Parameter를 추가하지 않기로 했다. 문제가 확인되기 전에는 `IsGrounded`만으로 시작한다.
- **추가하기 전의 대안:** 코드에서 `IsGrounded`가 일정 시간 이상 false일 때만 false로 전달한다. Animator는 바꾸지 않아도 된다.
- **영향 범위(추가할 때):** Parameter 1개와 `Falling` 진입 Transition 2개(`Idle`, `Movement`)의 조건 추가. NGO에서는 이 값도 권한 쪽에서 설정한다.

## 맨손 좌우 번갈아 공격 — 콤보 구조로 대체됨 (2026-12-23)

> 이 항목은 위 "콤보와 특수 공격 구성"으로 대체되었다. 맨손은 콤보 1타(오른손) → 2타(왼손 잽)로 쓴다(무기/Player 담당 계획). Animator 쪽 구조는 `Attack`, `Attack2` State와 Trigger로 해결되었고, 슬롯 교체와 왼손 판정은 무기/Player 담당이 구현한다. 아래는 처음 검토한 내용이다.

맨손 공격을 클릭마다 왼손과 오른손으로 번갈아 내는 기능이다. 처음 검토한 결과는 아래와 같다.

- **Animator만으로 되는 부분:** `UpperAction`에 `AttackR`, `AttackL`과 돌아가는 대기 State 두 개(`EmptyR`, `EmptyL`)를 두면, Animator가 "다음은 어느 손"을 기억한다. 코드는 지금처럼 `Attack` Trigger만 보내면 된다. 두 공격 State에 Tag `"Attack"`과 `LayerWeightOnExitBehaviour`를 붙이면 `IsAttacking`, `PlayerActionGate`, Weight 처리는 그대로 동작한다. 피격이나 사망으로 취소되면 오른손부터 다시 시작한다.
- **코드가 필요한 부분(무기 담당):**
  1. `PlayerWeaponHolder`는 Override 슬롯 하나만 무기 클립으로 바꾼다. 공격 State가 둘이 되면 두 번째 슬롯이 교체되지 않아, 배트를 들어도 두 번에 한 번 맨손 클립이 나간다. DataSet에 두 번째 클립 필드와 Holder의 슬롯 2개 교체가 필요하다. 번갈지 않는 무기는 같은 클립을 넣는다.
  2. 맨손 판정은 오른손 슬롯(`RWeaponSlot`)만 따라간다. 왼손 판정 위치가 따로 필요하다.
  3. 새 주먹 클립 두 개에 판정 이벤트를 등록해야 한다.
- **후보 클립(가져와 있음):** 오른손 `hp_straight_right_A2`(0.40초), 왼손 `hp_straight_left_A`(0.20초, 클립 이름 `hp_straight_A`), `hp_hook_left_A`(0.50초, 클립 이름 `ho_hook_left_A`). 클립 곡선으로 어느 손을 뻗는지 확인했다.

# Falling 주의사항 (문제가 생겼을 때 확인할 것)

1. **점프 발동과 `Falling` 전환이 겹칠 수 있다.** `Jump` Trigger를 보낸 프레임에 `IsGrounded`도 false로 바꾸면 `Idle`/`Movement`의 `Falling` 전환과 `Any State`의 `JumpStart` 전환이 동시에 참이 된다. Unity가 어느 쪽을 먼저 평가하는지는 확인하지 않았다. 점프할 때 캐릭터가 점프 대신 낙하로 들어가면 이 부분을 먼저 확인한다. `IsGrounded`를 false로 바꾸는 시점을 `JumpStart` 진입 뒤로 미루면 피할 수 있다.
2. **작은 단차와 계단에서 `Falling`이 잠깐 나올 수 있다.** `IsGrounded`가 한 프레임만 false가 되어도 전환이 걸린다. 그다음 `JumpLand`로 넘어가므로 걷다가 착지 모션이 재생될 수 있다. 위 "VerticalSpeed" 항목이 이 문제의 보완책이다.
3. **착지 후 멈칫하는 느낌이 날 수 있다.** `Falling` → `JumpLand`는 `JumpLand`의 Exit Time(0.9, 약 0.54초) 후에 `Movement`/`Idle`로 넘어가므로, 잠깐 스친 낙하에서도 착지 모션이 끝까지 재생되어 이동 복귀가 늦어질 수 있다.
4. **점프 State에서는 `Falling`으로 가지 않는다.** `JumpStart`, `JumpAir`, `JumpLand`에서 `IsGrounded`가 false가 되어도 `Falling`으로 전환되지 않는다. 예를 들어 `JumpLand`에서 이동 중 절벽 밖으로 걸어 나가면, `JumpLand`의 Exit Time이 끝날 때까지 낙하 State로 가지 못한다.
5. **`Falling` 중에도 `Jump` Trigger는 받는다.** `Any State` → `JumpStart` 전환은 `Falling`에서도 동작하므로, 공중 점프와 이중 점프가 가능하다. 막으려면 코드에서 Trigger를 보내기 전에 걸러야 한다.
6. **상체 클립을 독립 교체하려면 복사본이 필요하다.** `Falling`의 상체(`UpperBody`)는 하체 클립(`FallingLoop`)을 그대로 따른다. 상체만 바꾸려면 복사본을 만들어 지정한다.
7. **`JumpAir`와 `Falling`은 슬롯이 분리되어 있다.** `Falling`은 `Fall01`의 복사본(`FallingLoop`)을 쓴다. 원본 `Fall01` FBX의 Import 설정을 바꿔도 복사본에는 반영되지 않는다.
8. **NGO에서의 동기화는 확인하지 않았다.** `IsGrounded`는 권한 쪽 Animator에서 설정해야 하고, 비권한 클라이언트에서 값이 늦게 도착하면 `Falling`과 `Idle`/`Movement` 사이를 오갈 수 있다.
9. **공중 공격은 영향이 없다.** `UpperAction` Layer가 위에 덮어서 동작하므로 `Falling` 중에도 공격이 나간다. 이 동작이 의도와 다르면 코드에서 막는다.

# 피격·사망 주의사항 (문제가 생겼을 때 확인할 것)

1. **같은 `Hit` Trigger를 두 Layer가 쓴다.** `Base Layer`의 `Any State` → `Hit`과 `UpperAction`의 `Any State` → `Empty`가 같은 `Hit` Trigger로 전환된다. 한 Layer가 Trigger를 먼저 소비하면 다른 Layer가 받지 못할 가능성이 있는데, 확인하지 않았다. **공격 중 피격 시 상체 공격이 끊기지 않거나, 반대로 하체가 `Hit`에 들어가지 않으면 이 부분을 먼저 확인한다.** 문제가 있으면 `UpperAction` 쪽은 별도 Bool(예: 피격 중 여부)로 취소하는 방식으로 바꾼다.
2. **피격 모션과 경직 시간 (2026-12-26 갱신).** 경직 시간이 0.4 ~ 1.5초로 달라져 `HitSpeed`로 맞춘다. 코드가 `Hit` Trigger 전에 `HitSpeed = 0.9 ÷ (경직 − 0.1)`을 넣어야 한다. 넣지 않으면 1.0(지금과 같은 1초)으로 재생된다. 짧은 경직(0.4초 → 3배속)이 Play에서 거슬리면, 짧은 경직은 Bool로 중간에 끊는 방식을 더한다(`claude/HitStunMotionRequest.md`의 "다음에 넓힐 때").
3. **공중에서 맞으면** `Hit`이 끝난 뒤 `Idle`로 갔다가, `IsGrounded`가 false면 다시 `Falling`으로 들어간다. `Death`에서 살아날 때 공중이면 같은 경로로 `Falling`에 들어간다.
4. **사용되지 않은 Trigger가 남아 살아난 직후에 발동할 수 있다.** 사망 중에는 `Hit`과 `Jump` 전환이 `IsDead == false` 조건으로 막혀 있어 Trigger가 소비되지 않는다. 그 사이에 `Hit`이나 `Jump`가 보내지면 남아 있다가, `IsDead`가 false가 되는 순간 피격이나 점프가 바로 나간다. 사망 중에는 Trigger를 보내지 않고, 살아날 때 `ResetTrigger`로 지우는 것을 권장한다.
5. **`Jump`와 `Hit`이 같은 프레임에 오면 점프가 먼저 선택된다.** `Any State` Transition의 배열 순서가 `JumpStart`, `Death`, `Hit`이기 때문이다. `Hit` Trigger는 소비되지 않고 남아 다음 평가에서 `Hit`으로 들어갈 수 있다. `PlayerActionGate`가 피격 중 점프를 막으므로 보통은 문제가 되지 않는다. 문제가 확인되면 배열 순서를 `Death`, `Hit`, `JumpStart`로 바꾼다.
6. **사망 중 공격 취소:** `IsDead`가 true면 `UpperAction`이 `Empty`로 빠지고 `LayerWeightOnExitBehaviour`가 Weight를 0으로 되돌린다. 공격 클립의 `OnStopAttackTracking` 이벤트는 오지 않으므로 무기 판정 종료는 코드에서 처리해야 한다(아래 "다른 작업에서의 요청" 참고).
7. **NGO 동기화는 확인하지 않았다.** `IsDead`는 권한 쪽에서 설정하고, `Hit`은 `NetworkAnimator.SetTrigger`로 보내야 한다. 늦게 접속한 클라이언트는 `IsDead`(Bool)는 받지만 `Hit` Trigger는 받지 않는다.

---

# 다른 담당에게 요청

## 콤보·특수 공격 추가 (무기/Player 담당 요청, 2026-12-23, Animator 쪽 완료)

요청과 답변, 최종 이름은 `claude/WeaponAttackExtensionRequest.md`에 있다. Animator 쪽 적용은 끝났고, 코드는 무기/Player 담당이 구현한다.

## 새 공격 클립 적용 (무기 담당, 2026-12-23, 처리됨)

요청 내용과 연결 안내는 `claude/AnimationClipWeaponRequest.md`에 따로 적었다. 요약은 아래와 같다.

- 새 공격 클립(1H, 2H, 오른손 주먹)은 `Attack` State가 아니라 무기 DataSet의 `attackClip`에 넣어야 한다.
- 세 클립 모두 애니메이션 이벤트(`OnStartAttackTracking`, `OnStopAttackTracking`)가 없다.
- `Player.md`, `WeaponSystem.md`에 이전 클립 기준으로 적힌 문장(점프 State의 임시 `Walking` 클립, 비어 있는 피격 클립 등)이 남아 있다.

# 다른 작업에서의 요청

## 피격 반응과 사망 (무기/Player 작업 요청)

> **Animator 쪽 작업 상태: 완료 (2026-12-22, 클립 연결 2026-12-23).** 아래 "Animator 쪽에서 해 줄 것" 1~5를 반영했다. 구현 내용과 요청과 다르게 정한 부분은 "설계 결정 — 피격과 사망 구성"과 "피격·사망 주의사항"을 참고한다.
> - 공격 취소는 `Attack` → `Empty`가 아니라 `UpperAction`의 `Any State` → `Empty`(`Hit`, `IsDead` 각각)로 만들었다.
> - 요청에 없던 변경: `Any State` → `JumpStart`에 `IsDead == false` 조건을 추가했다(사망 중 점프로 `Death`에서 빠져나가는 것 방지, 사용자 승인).
> - `Any State` → `Hit`에 `IsDead == false` 조건을 붙였다. 사망 중에는 피격 State로 들어가지 않는다.
> - 클립: `Hit`은 `HumanM@CombatDamage01`(1.00초), `Death`는 `HumanM@CombatDeath01`(1.50초)이다.
> - Player 코드 쪽 참고: 사망 중 보낸 Trigger가 살아날 때 발동할 수 있다("피격·사망 주의사항" 4번).

사용자가 피격 반응을 Animator 담당이 맡도록 정했다. Animator 쪽 작업과 Player 코드 쪽 작업의 경계, 서로 맞춰야 할 이름을 아래에 적는다.

### Animator 쪽에서 해 줄 것 (Animator 담당)

1. **Parameter 추가**
   - `Hit` (Trigger): 피격 발동. 서버 코드가 `NetworkAnimator.SetTrigger`로 보낸다.
   - `IsDead` (Bool): HP가 0인 동안 true. 서버 코드가 설정한다. 매치 재시작으로 HP가 돌아오면 false가 된다.
2. **피격 State**
   - **전신 State로 `Base Layer`에 둔다(사용자 결정).** 이 문서의 기준("하체도 같이 움직이는 전신 상태(피격 등)는 `Base Layer`")과 같다. `UpperBody`에 짝이 자동으로 생긴다.
   - `Any State` → 피격 State(`Hit` Trigger). 피격 중에 다시 맞는 경우는 아래 무적 시간 때문에 Trigger가 오지 않는다.
   - 피격 State에 Tag `"Hit"`을 붙인다. 코드가 `IsAttacking`과 같은 방식으로 "피격 중"을 이 Tag로 판단한다.
3. **공격 중 피격 시 공격 취소**
   - 위 "확장 시 고려사항"의 피격 항목과 같은 내용이다. `UpperAction`이 상체를 계속 덮어쓰므로, `Hit` Trigger로 `Attack` → `Empty`(또는 `Any State` → `Empty`)로 빠지는 취소 Transition이 필요하다.
   - **지금은 피격되면 항상 취소한다(사용자 결정).** 나중에 피격 수치에 따라 취소 여부를 정할 예정이다(슈퍼아머 등). 그때는 코드가 조건을 보고 Trigger를 보낼지 정하므로, Animator 쪽은 "Trigger가 오면 취소" 구조 그대로 두면 된다.
   - 취소되어 `Attack` State에서 나가면 `LayerWeightOnExitBehaviour`가 Weight를 0으로 되돌리므로 Weight 처리는 추가하지 않아도 된다.
   - 공격 클립의 `OnStopAttackTracking` 이벤트는 취소되면 오지 않는다. 무기 판정 종료는 코드 쪽에서 처리한다(아래).
4. **사망 State**
   - `IsDead == true`면 `Any State` → `Death`(전신, `Base Layer`). Tag `"Dead"`. 자기 자신으로의 전환은 끈다.
   - `UpperAction`도 `IsDead == true`면 `Empty`로 빠지게 한다(공격 중 사망).
   - `IsDead == false`가 되면 `Death` → `Idle`로 돌아온다(매치 재시작).
5. **클립:** 피격, 사망 클립은 사용자가 준비한다. 2026-12-23에 연결했다(위 인용 참고).

### Player 코드 쪽에서 할 것 (무기/Player 담당)

- 서버의 `Player.Hit`가 true(부위 적중)일 때 `BlendAnimator`가 `Hit` Trigger를 보낸다.
- 피격으로 공격이 취소되면 현재 무기의 `StopTracking()`을 직접 호출한다(이벤트가 오지 않으므로).
- `IsHitReacting`(Tag `"Hit"`)을 `IsAttacking`과 같은 방식으로 추가하고, `PlayerActionGate`에 조건을 넣는다. 피격 중에는 이동, 회전, 점프, 공격, 상호작용을 모두 막는다(사용자 결정: 피격 중 이동 불가).
- 공격 중 피격이면 지금은 항상 공격을 취소한다(사용자 결정). 피격 수치에 따른 취소 판정은 나중에 이 단계에 추가한다.
- HP가 0이면 서버에서 `IsDead`를 true로 설정하고, 이동, 회전, 점프, 공격, 상호작용을 모두 막는다(사용자 결정). 재시작으로 HP가 돌아오면 false로 되돌린다.
- **넉백(사용자 결정: 약간):** Animator가 아니라 서버의 Rigidbody 처리로 한다. 공격자에게서 멀어지는 방향으로 짧게 밀어낸다.
- **무적 시간(사용자 결정):** 넉백 중에는 추가 피해를 무시한다. 연속으로 맞아 빠져나올 수 없는 상황을 막아 공정한 대전이 되게 하려는 것이다. 무적 중에는 `Hit` Trigger도 보내지 않는다.

### 정해진 것 (사용자 결정)

| 항목 | 결정 |
|---|---|
| 피격 State 위치 | 전신 (`Base Layer`) |
| 공격 중 피격 | 지금은 항상 공격 취소. 이후 피격 수치에 따라 취소 여부를 판별할 예정 |
| 피격 중 이동 | 불가 |
| 넉백 | 약간 있음 (서버 Rigidbody) |
| 무적 판정 | 넉백 중에는 추가 피해 무시 |
| 피격·사망 클립 | `HumanM@CombatDamage01`, `HumanM@CombatDeath01` 연결 (2026-12-23) |
| 점프 중 사망 | 사망 모션으로 전환되어야 함. 사망 중 점프는 막음 (2026-12-22) |

### 아직 정할 것

- **경직 시간:** 2026-12-26에 공격마다 달라지게 정해졌다(`WeaponDesign.md`). Animator는 `HitSpeed`로 맞춘다(`claude/HitStunMotionRequest.md`).
- **이름:** `Hit`, `IsDead`, Tag `"Hit"`, `"Dead"`를 바꾸려면 코드 쪽에도 알려 준다.

---

# 미검증 항목

- Play 모드에서 상체 공격은 정상 동작하는 것으로 확인했으나, 완벽하다고 보지는 않는다. 문제가 생기면 다시 확인한다.
- **새 클립(2026-12-23):** Y Bot에서 어색하지 않게 재생되는 것은 사용자가 확인했다. 아래는 따로 확인하지 않았다.
  - 걷기 4방향 블렌드와 상체(`UpperBody`) 걷기가 어긋나지 않는지
  - 점프 이륙 → 공중 → 착지, 낙하 → 착지 흐름이 자연스러운지
  - 피격 1.0초와 사망 후 자세 유지
- NGO 환경에서의 `UpperAction` Weight 동기화와, Weight 0인 Layer에서 원격 클라이언트가 `Attack` State로 정상 진입하는지는 Virtual Player로 확인해야 한다.
- 전신 공격 클립을 상체 Mask로 쓰므로 몸통과 골반 쪽 움직임이 걷는 하체와 어긋나 보일 수 있다.
- 무기별 대기·이동 클립(2026-12-26, 망치)은 슬롯 교체 코드가 생긴 뒤 Play 모드에서 확인한다. 왼쪽 옆걸음(반전본)에서 왼손이 오른손 위쪽을 쥐는 것과 옆걸음 몸통 비틀림(25°)을 본다.
- `UpperBodyFacingCorrector`(2026-12-23)와 골반 데이터는 에디터 측정으로만 확인했다. Play 모드에서 좌우 걷기 중 공격이 비틀려 보이는 정도, 공격이 끝날 때와 콤보 사이의 자세, 판정 위치, 원격 Client 화면을 확인한다.
- 클립 복사본(`Upper*`, `FallingLoop`)은 FBX 원본과 연결되어 있지 않다. FBX를 다시 Import하거나 Import 설정을 바꿔도 복사본에는 반영되지 않는다.
- 점프와 `Falling` 전환의 평가 순서(Falling 주의사항 1번)는 확인하지 않았다.
- 같은 `Hit` Trigger로 두 Layer가 함께 전환되는지(피격·사망 주의사항 1번)를 확인해야 한다.
- 콤보·특수 공격(2026-12-23)은 에디터 테스트로 State 전환과 Weight만 확인했다. 실제 무기 클립, 콤보 입력 구간, NGO 원격 화면은 코드 구현 뒤 Play 모드에서 확인한다.
- 클립 적용 작업 중 Unity 콘솔에 `Copied Avatar Rig Configuration mis-match ... 'mixamorig:Hips' not found` 오류가 하나 남아 있었다. 컨트롤러 작업은 Import를 다시 하지 않았고, 가져온 FBX 15개 모두 자기 팩의 Avatar로 Humanoid가 정상 인식된 상태였다. 어느 FBX에서 나온 오류인지는 확인하지 못했다(위 "클립과 Avatar" 참고).

---

# 확장 시 고려사항

아래는 현재 구현에 포함되지 않으며, 필요해질 때 별도 작업으로 검토한다.

- **돌진 State:** 하체가 함께 움직이는 전신 동작이라 `Base Layer`에 둔다. 한 방향 클립 하나인지, 입력 방향별 Blend Tree인지에 따라 구조가 달라진다. 방향별이면 상체 쪽에도 짝 Blend Tree가 필요하다. 클립 후보(AssetPublisher): `Brawler Animations Sample/Animations/Quickstep_F`(0.73초, 클립 안에 약 0.5m 이동 포함), Kevin `Movement/Sprint/HumanM@Sprint01_Forward`(0.53초 Loop, 제자리).
- **원거리 공격/스킬:** 클립 후보(AssetPublisher): Kevin `Combat/Thrown/Weapon/HumanM@ThrowWeapon01_R`(1.57초), `Combat/Thrown/Ball/HumanM@ThrowBall01_R`(1.50초), DoubleL `Bow/Attack A/Bow_Attack_A_1_All`(2.33초).
- **눕는 피격 모션:** 클립 후보(AssetPublisher): `FightingMotionsVolume1/FBX/nomove/knockdown_A2`, `FBX/knockdown_loop_A`, `FBX/getup_A`. Collider 모양 설계가 먼저 필요하다(`Player.md`).
- **줍기(상호작용) 모션:** AssetPublisher에 줍기 클립이 없다. 필요해지면 따로 찾는다.
- **맨손 좌우 번갈아 공격:** 위 "보류 중인 필요 항목" 참고.
- **낙하(`Falling`):** 구현되어 있다. 보완은 위 "보류 중인 필요 항목"(`VerticalSpeed`), 낙하 후 다른 착지 모션이 필요하면 `FallLand` State를 따로 만든다.
- **속도 단계 추가:** `Movement` 앞에 Speed 기준 1D Blend Tree를 두고 각 자식을 현재의 2D Blend Tree로 구성하는 방식. `Movement`와 `UpperMovement` 두 트리를 모두 바꿔야 하고, 클립 슬롯도 늘어난다. Kevin 팩에 Sprint 클립이 있다.
- **대각선 블렌딩 개선:** Blend Type을 Freeform Directional로 변경. 두 트리 모두 변경한다. Kevin 팩에 대각선 걷기(`Walk01_ForwardLeft` 등)가 있어 8방향으로 늘릴 수 있다.
- **새 State 추가 기준:** "하체도 그 동작을 해야 하는가?"로 분류한다.
  - 하체도 같이 움직이는 전신 상태(점프, 돌진, 피격 등)는 `Base Layer`에 추가한다. `UpperBody`에 짝이 자동으로 생긴다.
  - 하체가 걷거나 서 있어도 되는 상체 동작(공격, 상호작용 등)은 `UpperAction`에 추가한다. 이때 Write Defaults를 끄고, Weight 전환 방식을 따른다.
- **무기별 이동 중 공격 여부:** 현재는 모든 무기에서 공격 중 이동을 허용한다(사용자 결정). 이후 무기별로 "공격 중 이동 가능" 여부를 두는 방향이다. 이동 불가 무기는 우선 코드 정책(이동 입력 차단)으로 처리한다. 이동 불가 무기의 공격에서 하체 동작이 필요해지면, `MoveAttack`(Bool) 파라미터를 추가하고 `Base Layer`에 전신 `Attack` State를 두는 방식을 검토한다.
- **구조 재검토 기준:** `UpperAction`에 State가 3~4개를 넘거나, 부위가 다른 Avatar Mask가 둘 이상 필요해지면 Layer 구조를 다시 검토한다. 2026-12-23 콤보·특수 공격 추가로 5개가 되었고, 검토 결과 유지했다(위 "콤보와 특수 공격 구성"). 다른 Mask나 다른 Weight 규칙이 필요한 동작이 생기면 그때 Layer를 나눈다.
- **점프 공격:** 상체만 공격하는 방식이면 `UpperAction`에 State 하나(예: `JumpAttack`)와 Trigger, 자리표시용 클립 하나를 더하면 된다. 전신 동작이면 `Base Layer`의 점프·착지와 얽혀 변경이 커진다(`claude/WeaponAttackExtensionRequest.md`의 "나중에 검토할 것").
