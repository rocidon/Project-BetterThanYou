# PlayerRefactor

> 이 문서는 ProtoPlayer(`DummyPlayerBlendVer1`)를 실제 플레이용 Player 구조로 옮기는 리팩토링(3단계)을 기록한 문서이다.
> 각 담당은 자기 문서와 코드에서 이전 이름을 만나면 이 문서의 대응표를 기준으로 바꾼다.
> 단계가 끝날 때마다 이 문서를 갱신한다.

---

# 개요

- **목표:** 원본 프로토타입은 그대로 두고, 같은 동작의 새 Player를 만든 뒤 구조를 정리한다(사용자 결정).
- **단계 (사용자 승인 순서):**

| 단계 | 내용 | 상태 |
|---|---|---|
| 1. 옮기기 | Player 스크립트 전체를 새 이름·namespace로 옮기고, 같은 동작의 새 Player·무기 Prefab과 DataSet을 만든다. 다른 담당의 연결도 새 Player로 바꾼다 | **완료 (2026-12-23, 컴파일 오류 0건, Play 미확인)** |
| 2. 공격 판정 분리 | 무기에 붙어 있는 공격 추적(Tracking)을 Player 시스템(`AttackTracker`)으로 분리한다. 무기 Prefab은 판정 코드 없이 데이터만 갖고, 맨손은 몸 부위 공격(오른손 부위 추가)이 된다 | **완료 (2026-12-24, 컴파일 오류 0건, Play 미확인)** |
| 3. 정리 | Test namespace의 공용 타입을 `ClaudeScript`로 옮기고 원본 참조도 새 타입으로 바꾼다. 오타, 쓰지 않는 필드·코드·로그 정리. 점프 힘을 DataSet으로 | **완료 (2026-12-24, 컴파일 오류 0건, Play 미확인)** |

- **이름 규칙 (사용자 결정):** Player 본체는 `Player`, 기능은 `Player~`이다. 이전 `Dummy` 이름은 ProtoPlayer가 DummyPlayer였기 때문에 붙은 것이다.
- **위치:** 스크립트 `Assets/Scripts/Player/Claude/`, Prefab `Assets/Prefabs/Claude/`, 무기 Prefab `Assets/Prefabs/Claude/Weapon/`, 무기 DataSet `Assets/GameData/Claude/Weapon/`. namespace는 모두 `ClaudeScript`, 인코딩은 UTF-8(BOM), CRLF이다.
- **원본 (2026-12-24 삭제):** 리팩토링 중에는 원본을 그대로 두었다. Play 확인이 끝난 뒤 지웠다(아래 "원본 프로토타입 삭제").
- **(리팩토링 중) 원본은 그대로였다:** `SettingTest`/`ClaudeTest`의 Player 스크립트, `DummyPlayerBlendVer1.prefab`, 원본 무기 Prefab과 DataSet은 동작을 바꾸지 않았다. 고친 곳은 1단계의 "원본에서 바꾼 것"과 3단계의 "원본과 다른 담당 파일에서 바꾼 참조"(옮긴 공용 타입의 참조 교체)뿐이다.

---

# 특수 조건: 다른 담당의 연결을 다시 등록하는 경우 (사용자 결정)

- 다른 담당의 파일 수정은 원래 그 담당에게 요청으로 넘긴다.
- **예외:** 리팩토링으로 대상이 바뀌어, 다른 담당이 등록해 둔 연결(참조 타입, Prefab 참조, Scene 참조, Prefab 목록 등록)을 다시 해야 하는 경우에는 **교체하는 담당(이번에는 Player 담당)이 직접 고친다.** 고친 내용은 이 문서의 "다시 등록한 연결"에 적는다.
- 그 외의 변경(기능 추가, 동작 변경)은 이전처럼 요청으로 넘긴다.

---

# 1단계: 옮기기

## 스크립트 대응표

동작은 바꾸지 않았다. 클래스 이름과 namespace만 바뀌었다.

| 이전 (namespace) | 새 이름 (`ClaudeScript`) | 파일 |
|---|---|---|
| `DummyPlayer` (`SettingTest`) | `Player` | `Player.cs` |
| `DummyPlayerVer2Movement` | `PlayerMovement` | `PlayerMovement.cs` |
| `DummyPlayerVer2MovementNetworkBridge` | `PlayerMovementNetworkBridge` | `PlayerMovementNetworkBridge.cs` |
| `DummyPlayerVer2Combat` | `PlayerCombat` | `PlayerCombat.cs` |
| `DummyPlayerCombatNetworkBridge` | `PlayerCombatNetworkBridge` | `PlayerCombatNetworkBridge.cs` |
| `DummyInputAbstract` | `PlayerInputBase` | `PlayerInputBase.cs` |
| `DummyPlayerHurtBoxManager` | `PlayerHurtBoxManager` | `PlayerHurtBoxManager.cs` |
| `DummyPlayerHurtBox` | `PlayerHurtBox` | `PlayerHurtBox.cs` |
| `DummyPlayerDefaultWeapon` | `PlayerWeapon` | `PlayerWeapon.cs` |
| `IDummyWeapon` | `IPlayerWeapon` (2단계에서 삭제) | `IPlayerWeapon.cs` |
| `DummyPlayerBlendAnimator` | `PlayerAnimator` | `PlayerAnimator.cs` |
| `DummyOwnerNetworkAnimator` | `PlayerNetworkAnimator` | `PlayerNetworkAnimator.cs` |
| `PlayerInteraction` (`ClaudeTest`) | `PlayerInteraction` | `PlayerInteraction.cs` |
| `InteractionNetworkBridge` (`ClaudeTest`) | `InteractionNetworkBridge` | `InteractionNetworkBridge.cs` |
| `PlayerHitTest` (`ClaudeTest`, 테스트) | `PlayerHitTest` | `PlayerHitTest.cs` |
| `PlayerMenuInputBlocker` (`ClaudeTest`) | `PlayerMenuInputBlocker` | `PlayerMenuInputBlocker.cs` |
| `PlayerWeaponHolder` (`ClaudeTest`) | `PlayerWeaponHolder` | `PlayerWeaponHolder.cs` |
| `PlayerActionGate` (`ClaudeTest`) | `PlayerActionGate` | `PlayerActionGate.cs` |
| `BodyAttackPoint` (`ClaudeTest`) | `BodyAttackPoint` → 2단계에서 `AttackTrackPoint` | `AttackTrackPoint.cs` |
| `PlayerCameraController` (`ClaudeTest`) | `PlayerCameraController` | `PlayerCameraController.cs` |
| `WeaponDataSet`, `AttackEntry`, `AttackPart` (`ClaudeTest`) | 같은 이름 | `WeaponDataSet.cs` |
| (새로 만듦) | `IMatchPlayer` | `Assets/Scripts/GameSystem/Claude/IMatchPlayer.cs` |

- **(1단계 당시) 옮기지 않고 함께 쓰는 것 (`SettingTest`) → 3단계에서 `ClaudeScript`로 옮김:** 데이터 인터페이스(`IRuntimeData`, `IReadOnlyRuntimeData`, `ISetSpeedData`, `IReadOnlyRunTimeSpeedDummyPlayer` 등), 피격 인터페이스(`IDummyDamageable`, `IDummyPlayerHurtBoxable`), 판정 데이터(`WeaponPose`, `WeaponSweepData`, `DamageTax`), `IReceivableInput`, `IDummyMovementInterface`, `DummyPlayerDataSet`과 에셋, `ColliderDetectorTest`. 원본 Player와 새 Player가 같은 Scene에서 서로 때릴 수 있고, UI·HP Bar 같은 다른 담당 코드가 이미 이 인터페이스를 쓰기 때문이다. 이름 정리는 3단계에서 했다(아래 "3단계").
- **쓰지 않는 이전 참조도 그대로 옮겼다:** `Player.playerAnimator`, `PlayerCombat.playerAnimator`(`SettingTest.DummyPlayerAnimator`, 비어 있음). 3단계에서 지운다.
- 원본 cp949 파일은 내용을 읽어 UTF-8로 새로 썼다. 한글 주석이 그대로 읽힌다. 이제 Player 스크립트는 바이트 단위 수정이 필요 없다.
- `PlayerWeapon.cs`에는 원본 파일 끝의 `WeaponPose`, `WeaponSweepData`, `DamageTax` 정의를 넣지 않았다(원본 것을 함께 쓴다).

## Prefab과 에셋

| 새 에셋 | 원본 | 비고 |
|---|---|---|
| `Assets/Prefabs/Claude/Player.prefab` | `DummyPlayerBlendVer1.prefab` | 계층, 값, 참조가 같다. 컴포넌트만 새 클래스이다. `GlobalObjectIdHash` 3968898619 |
| `Assets/Prefabs/Claude/Weapon/UnarmedWeapon.prefab` | `Assets/Prefabs/Claude/Test/UnarmedWeapon.prefab` | `PlayerWeapon`, DataSet `UnarmedWeapon_Data`(새 위치) |
| `Assets/Prefabs/Claude/Weapon/BatWeapon.prefab` | `Assets/Prefabs/Test/DummyDefaultWeapon.prefab` | 이름을 `BatWeapon`으로 바꿨다. DataSet `Bat_Data`(새 위치) |
| `Assets/Prefabs/Claude/Weapon/HeavyBatWeapon.prefab` | `Assets/Prefabs/Claude/Test/HeavyBatWeapon.prefab` | DataSet `HeavyBat_Data`(새 위치) |
| `Assets/GameData/Claude/Weapon/UnarmedWeapon_Data.asset`, `Bat_Data.asset`, `HeavyBat_Data.asset` | `Assets/GameData/Claude/Test/Weapon/` 같은 이름 | 클래스 `ClaudeScript.WeaponDataSet`. 값은 복사 시점 그대로. **이제 값은 새 에셋에서 바꾼다** |

- 새 Player의 Holder `weaponPrefabs`는 [0] `UnarmedWeapon`, [1] `BatWeapon`, [2] `HeavyBatWeapon`(새 Prefab)이다. ID는 그대로이다.
- 방법: 원본을 복사한 뒤 YAML의 스크립트 GUID와 에셋 GUID만 새 것으로 바꿨다. 필드 이름이 같아 값과 참조가 모두 유지된다. 복사 후 Prefab을 한 번 저장해 `GlobalObjectIdHash`를 새로 받았다.
- 애니메이션 이벤트(`OnStartAttackTracking`, `OnStopAttackTracking`)는 메서드 이름이 같아 그대로 동작한다.

## 다시 등록한 연결 (특수 조건으로 직접 고침)

| 담당 / 문서 | 파일 | 바꾼 것 |
|---|---|---|
| Ruler (`GameMatchRuler.md`) | `GameMatchRuler.cs` | `DummyPlayer` 구체 타입 → `IMatchPlayer`(`readyPlayers`, `pendingPlayers`, `RegisterReadyPlayer`, `ResetWeapon`). Holder 찾기 `ClaudeTest.PlayerWeaponHolder` → `PlayerWeaponHolder`(`player.gameObject.GetComponentInChildren`). 로직은 그대로이다 |
| Ruler | `IMatchPlayer.cs` (새 파일, `GameSystem/Claude/`) | Ruler가 Player에게 쓰는 것만 모은 인터페이스: `OwnerClientId`, `IsSpawned`, `gameObject`, `RegisterHealthChanged`, `ResetRuntimeData`. Player를 다시 바꿔도 Ruler를 고치지 않게 하려고 만들었다 |
| 상호작용 (`InteractionSystem.md`) | `WeaponPickup.cs` | Holder 찾기 2곳을 `ClaudeScript.PlayerWeaponHolder`로 바꿨다 |
| 상호작용·필드 아이템 (`InteractionSystem.md`, `FieldItemSpawner.md`) | `BatPickup.prefab`, `HeavyBatPickup.prefab` | `weaponPrefab`을 새 `BatWeapon`, `HeavyBatWeapon`으로 바꿨다 |
| UI (`UISystem.md`) | `GameClient.cs`, `UIManager.cs`, `InteractionPromptUI.cs` | **코드는 고치지 않았다.** 세 파일이 namespace `ClaudeScript` 안에 있어, `PlayerInteraction`이 자동으로 새 `ClaudeScript.PlayerInteraction`을 가리킨다(컴파일러 이름 탐색 순서). 새 Player에서 그대로 동작한다 |
| 입장 (`EntrySystem.md`) | `ProtoField.unity`의 `PlayerSpawner.playerPrefab` | `DummyPlayerBlendVer1` → `Player` |
| Scene (`SceneBuild.md`) | `SampleScene.unity`의 NetworkManager `PlayerPrefab` | `DummyPlayerBlendVer1` → `Player` |
| NGO 설정 | `Assets/DefaultNetworkPrefabs.asset` | 새 `Player`를 **추가**했다. 원본 `DummyPlayerBlendVer1`은 목록에 남겼다 |



## 원본에서 바꾼 것

| 파일 | 바꾼 것 | 이유 |
|---|---|---|
| `DummyPlayer.cs` (cp949, 바이트 유지) | 선언에 `ClaudeScript.IMatchPlayer` 추가 (한 줄) | 원본 Player도 Ruler에 계속 참가할 수 있게 하려고. 동작은 같다 |
| `BatPickup.prefab`, `HeavyBatPickup.prefab` | 새 무기 Prefab 참조 | 위 "다시 등록한 연결". 이제 원본 Player(`DummyPlayerBlendVer1`)는 Pickup으로 무기를 주울 수 없다(Holder 목록에 새 무기가 없음) |

## 각 담당 문서에서 바꿀 이름 (요청)

각 담당은 자기 문서를 고칠 때 아래처럼 바꾼다. 코드 쪽 연결은 위에서 이미 다시 등록했다.

| 문서 | 바꿀 내용 |
|---|---|
| `GameMatchRuler.md` | `DummyPlayer` → `IMatchPlayer`(Ruler 코드), `Player`(Player 쪽). 파일 경로 `Assets/Scripts/Player/Claude/`. "확장 시 고려사항"의 "Ruler의 Player 참조(구체 클래스 직접 참조)"는 해결됨 |
| `InteractionSystem.md` | `PlayerInteraction`, `InteractionNetworkBridge`의 경로와 namespace(`ClaudeScript`). Pickup의 `weaponPrefab`(`BatWeapon`, `HeavyBatWeapon`). `playerBlendAnimator` 필드 타입은 `PlayerAnimator` |
| `FieldItemSpawner.md` | `PlayerInteraction` 경로 |
| `EntrySystem.md` | `PlayerSpawner.playerPrefab`이 `Player`(`Assets/Prefabs/Claude/Player.prefab`). 요청해 둔 `ServerResetYaw`는 `ClaudeScript.PlayerCameraController`가 되었다(`ClaudeTest.` 접두사 없이) |
| `UISystem.md` | `DummyPlayer.DataInit` → `Player.DataInit`, `PlayerInteraction` namespace(`ClaudeScript`) |
| `SceneBuild.md` | SampleScene의 Player Prefab이 `Player` |
| `ClientCamera.md` | `PlayerCameraController` namespace(`ClaudeScript`), 경로 |
| `PlayerBlendTree.md` (Animator 담당) | 아래 "Animator 담당에게 요청". → **처리함 (2026-12-24, Animator 담당)** |

## Animator 담당에게 요청

- **Controller 이름:** `Assets/Animator/Claude/DummyPlayerBlendVer1.controller`는 Animator 담당 에셋이라 이름을 바꾸지 않았다. 새 Player도 이 Controller를 쓴다. `Player`에 맞는 이름(예: `PlayerAnimator.controller`)으로 바꿀지 정해 주세요. 에셋 이름만 바꾸면 GUID가 같아 참조는 끊기지 않는다.
- **`UpperBodyFacingCorrector.cs` 주석:** 31행 주석의 `DummyPlayerDefaultWeapon`을 `AttackTracker`로 바꿔 주세요(2단계 이후 손 위치를 `LateUpdate`에서 읽는 것은 `AttackTracker`이다). 코드 참조는 없어 동작에는 영향이 없다.
- **`PlayerBlendTree.md`:** `DummyPlayerBlendAnimator` → `PlayerAnimator`, `DummyOwnerNetworkAnimator` → `PlayerNetworkAnimator`, Prefab `DummyPlayerBlendVer1` → `Player`. 애니메이션 이벤트를 받는 컴포넌트는 `PlayerAnimator`(같은 `Y Bot (1)` 오브젝트)이다.

→ **처리함 (2026-12-24, Animator 담당).** Controller는 `PlayerAnimatorController.controller`로 바꿨다(`PlayerAnimator`로 하지 않은 이유: 스크립트 `PlayerAnimator.cs`와 Project 검색 결과가 겹친다, 사용자 결정). 주석은 `AttackTracker`로 고쳤다. `PlayerBlendTree.md`의 이전 이름·경로를 모두 새 것으로 바꾸고 대응표("Player 리팩토링 반영")를 넣었다. 상세는 아래 "다른 담당에게"의 Animator 담당 절.

## 확인

- 컴파일 오류 0건(당시 경고: `PlayerWeapon.isDebug` 미사용. 2단계에서 필드를 지워 없어졌다).
- 새 Player·무기·Pickup Prefab에 Missing Script 0건, 이전 namespace 컴포넌트 0건, 끊어진 참조 0건(원본에서도 비어 있던 `playerAnimator` 2개 제외).
- SampleScene `PlayerPrefab` = `Player`, ProtoField `PlayerSpawner.playerPrefab` = `Player`, `DefaultNetworkPrefabs`에 `Player` 등록 확인.
- **Play 모드 미확인.** 확인 목록: SampleScene에서 이동·점프·콤보·점프 공격·H 피격, ProtoField에서 입장·매치 시작·줍기·HP Bar·재시작(HP, 맨손, 위치), 원격 Client 화면.

---

# 2단계: 공격 판정 분리 (2026-12-24)

## 바뀐 구조

```
GamePlay
 ├─ PlayerCombat        (그대로)
 ├─ PlayerWeaponHolder  공격 직전 이번 공격의 판정 모양(AttackTrackPoint)과 데미지를 AttackTracker에 넘긴다
 ├─ PlayerActionGate    (그대로)
 └─ AttackTracker  ★    판정 모양을 따라가며 스윕, 맞은 대상 목록, Hited 요청 (서버)

Y Bot (1)/PlayerAnimator   애니메이션 이벤트 → AttackTracker.StartTracking / StopTracking (피격·사망 취소도)

무기 Prefab : PlayerWeapon(DataSet만) + AttackTrackPoint(판정 점, 두께, 기준점)   ※ 맨손은 둘 다 없음 → DataSet만
몸 슬롯 RWeaponSlot(오른손) / LWeaponSlot(왼손) / RFootSlot / LFootSlot : AttackTrackPoint
```

| 구성 | 내용 |
|---|---|
| `AttackTracker` (새로 만듦, GamePlay) | `PlayerWeapon`에 있던 추적 코드를 옮겼다. `SetAttack(AttackTrackPoint shape, float damage)`, `StartTracking()`, `StopTracking()`, `IsTracking`. 판정 계산식, 한 번만 맞기, 자기 자신 제외(`GetComponentInParent<IDummyDamageable>()`)는 그대로이다. `drawDebug`를 켜면 Scene 뷰에 판정 점의 이동선(빨강, 2초)을 그린다 |
| `AttackTrackPoint` (이전 `BodyAttackPoint`) | 파일 이름과 클래스 이름만 바꿨다(GUID 유지, 기존 슬롯 연결 그대로). `center`(판정 기준점, 넉백 방향 계산용)를 추가했다. 몸 슬롯과 무기 Prefab이 같은 컴포넌트를 쓴다 |
| `PlayerWeapon` | `dataSet` 하나만 남겼다. 추적 코드, `weaponDamage`·`attackClip` 대체 필드, 쓰지 않던 박스 디버그 필드(`radius`, `colSize`, `rowSize`, `checkLayerList`), 동작하지 않던 `HitEffectRpc`를 지웠다. **DataSet은 반드시 넣는다** |
| `IPlayerWeapon` | 삭제했다. 구현이 하나뿐이고 추적이 빠져 남는 역할이 없다 |
| `PlayerWeaponHolder` | `Prepare...`가 부위에 맞는 `AttackTrackPoint`를 골라 Tracker에 넘긴다(`Weapon` = 무기 Prefab의 것, `RightHand` = `RWeaponSlot`, `LeftHand` = `LWeaponSlot`, `RightFoot`/`LeftFoot` = 발 슬롯). 무기를 바꿀 때 `StopTracking()`. `CurrentWeapon` 속성과 무기 `Initialize`는 없어졌다. `Initialize()`는 인자가 없어졌다(`PlayerCombat` 호출 한 줄 수정) |
| `PlayerAnimator` | `attackTracker` 필드 추가. 이벤트와 피격·사망 취소가 Tracker를 부른다 |
| `AttackPart` | `RightHand = 4`를 끝에 추가했다. 기존 값은 그대로라 에셋이 그대로 읽힌다 |

## 오른손 판정 위치 (사용자 결정: A안)

- `RWeaponSlot`에 `AttackTrackPoint`(점 (0, 0.1, 0), (0, 0, 0), 두께 0.1)를 붙였다. 이전 맨손 판정(맨손 무기가 `RWeaponSlot` 아래에서 같은 점을 씀)과 위치가 같다.
- `LWeaponSlot`이 이미 왼손 판정을 맡고 있어 좌우가 대칭이다. 이후 양손 무기가 추가될 때 두 손 슬롯을 같은 방식으로 쓸 수 있다(사용자 의견).
- `RWeaponSlot`은 무기 장착 위치이기도 하다. 무기 자신의 판정 모양은 무기 Prefab 루트에 있으므로 겹치지 않는다(Holder는 슬롯 오브젝트 자신의 컴포넌트만 읽는다).

## 에셋 값

| 에셋 | `AttackTrackPoint` | 비고 |
|---|---|---|
| `BatWeapon.prefab` | 점 (0, 0.8, 0), (0, 0.4, 0), (0, 0, 0), 두께 0.15, 기준점 (0, -0.21, 0) | 이전 `PlayerWeapon` 값 그대로 |
| `HeavyBatWeapon.prefab` | 같은 점, 두께 0.22, 같은 기준점 (scale 1.5를 따라 커진다) | 이전 값 그대로 |
| `UnarmedWeapon.prefab` | 없음 | 맨손은 몸 부위로만 친다 |
| `UnarmedWeapon_Data` | 1타 부위 `Weapon` → `RightHand` | 2타 `LeftHand`, 점프 `RightFoot`/`LeftFoot`는 그대로 |

- `Bat_Data`, `HeavyBat_Data`는 바꾸지 않았다(부위 `Weapon`).
- `Player.prefab`의 `GlobalObjectIdHash`는 바뀌지 않았다(3968898619).


## 새 무기를 추가할 때 (바뀐 순서)

1. 무기 Prefab 루트에 모델, `PlayerWeapon`(DataSet 연결), `AttackTrackPoint`(무기로 치는 공격이 있을 때)를 둔다. 루트 위치·회전은 (0, 0, 0)이다.
2. DataSet의 각 공격 칸에 클립, 데미지, 부위(`Weapon` 또는 몸 부위), `canMove`를 넣는다.
3. 클립에 `OnStartAttackTracking`, `OnStopAttackTracking` 이벤트를 등록한다(이름은 그대로).
4. Holder `weaponPrefabs` 끝에 추가하고 Pickup을 만든다(이전과 같다).

## 다른 담당 영향

- 없다. Ruler, Pickup, UI는 Holder와 무기 Prefab만 보며 바뀐 공개 기능(`Equip`, `ResetToDefault`, `HasWeapon`, `IsEquipped`, 표시 데이터)이 그대로이다. Animator 이벤트 이름도 그대로이다.

## 확인

- 컴파일 오류 0건.
- 새 Player의 `AttackTrackPoint` 4개(RWeaponSlot, LWeaponSlot 점 2개·두께 0.1, 발 슬롯 점 3개·두께 0.15), Holder·Animator의 `attackTracker` 연결, 무기 Prefab 3개의 DataSet과 판정 모양, Missing Script 0건을 에디터에서 확인했다.
- **Play 모드 미확인.** 확인 목록: 맨손 1타(오른손)·2타(왼손), 배트·헤비배트 타격과 데미지, 점프 발차기, 공격 중 피격 시 판정 취소, 무기 교체 직후 공격.

---

# 3단계: 정리 (2026-12-24)

## 사용자 결정

- **Test namespace 안의 타입도 리팩토링 대상이다.** 새 Player가 쓰던 `SettingTest`/`ClaudeTest`의 공용 타입을 `ClaudeScript`로 옮기고, **원본 프로토타입의 참조도 새 타입으로 바꾼다**(복사본을 두지 않는다).
- 쓰지 않는 필드는 지운다.
- 피격 테스트 키(H, `PlayerHitTest`)는 남긴다. 무기 쪽 피격 수치를 시험하기 위해서이다.
- 점프 힘을 DataSet으로 옮긴다(원래 의도).
- 외부 코드용 인터페이스는 더 만들지 않는다. 리팩토링 뒤 개발 중 필요해지면 그때 만든다.

## 옮긴 공용 타입

| 이전 (namespace, 파일) | 새 이름 (`ClaudeScript`) | 새 파일 |
|---|---|---|
| `IReadOnlyRunTimeSpeedDummyPlayer` (`SettingTest`) | `IReadOnlyRuntimeSpeedData` (+ `JumpForce` 추가) | `Player/Claude/PlayerRuntimeData.cs` |
| `IReadOnlyRunTimeStatsDataDummyPlayer` | `IReadOnlyRuntimeStatsData` | 같은 파일 |
| `IReadOnlyRuntimeData`, `ISetSpeedData`, `ISetStatsData`, `IRuntimeData` | 같은 이름 | 같은 파일 |
| `WeaponPose` (필드 `WeaponTrackList`, `WeaponTrackCount`, `WeaponDept`) | `AttackPose` (`TrackPoints`, `TrackCount`, `Depth`) | `Player/Claude/AttackData.cs` |
| `WeaponSweepData` (필드 `WeaponDept`) | `AttackSweepData` (`Depth`) | 같은 파일 |
| `DamageTax` | 같은 이름 | 같은 파일 |
| `IDummyDamageable.Hited` | `IDamageable.Hit` | 같은 파일 |
| `DummyPlayerDataSet` (`GameData/Test/`) | `PlayerDataSet` (메뉴 `ClaudeScript/Player DataSet`) | `GameData/Claude/PlayerDataSet.cs` (GUID 유지) |
| `ColliderDetectorTest` (`GameSystem/Test/`) | `ColliderDetector` (피격 대상 목록만 남김) | `GameSystem/Claude/ColliderDetector.cs` (GUID 유지, Scene 배치 그대로) |
| `IInteractable`, `WeaponPickup` (`ClaudeTest`, `GameSystem/Claude/Test/Interaction/`) | 같은 이름 | `GameSystem/Claude/Interaction/` (GUID 유지, Pickup Prefab 그대로) |

- `Weapon~` 이름을 `Attack~`으로 바꾼 이유: 2단계부터 몸 부위 공격도 같은 데이터를 쓴다.
- `PlayerHurtBoxManager.Hited`도 `Hit`로 바꿨다(원본 `DummyPlayerHurtBoxManager`도 같은 이름 변경이 적용됨).
- **지운 것:** `RunTimeDataNotUse`(쓰지 않는 빈 구현), `HitedTax`(쓰는 곳 없음), `ColliderDetector`의 쓰지 않던 물리 질의(`AttackDectect`, `DetectTargets`, `CheckDouble`, `HitResult`).
- **원본 전용으로 남긴 것 (`SettingTest`, 새 Player는 쓰지 않음):** `IReceivableInput`, `IDummyMovementInterface`, `IDummyPlayerHurtBoxable`, `IDummyWeapon`. 원본만 쓰므로 원본과 함께 둔다.
- `TestInteractable`(테스트용 대상)은 `GameSystem/Claude/Test/`에 그대로 두고 `using ClaudeScript`만 추가했다.

## 원본과 다른 담당 파일에서 바꾼 참조 (특수 조건)

| 파일 | 담당 | 바꾼 것 |
|---|---|---|
| `DummyPlayer.cs`, `DummyPlayerVer2Movement.cs`, `DummyPlayerHurtBox.cs`, `DummyPlayerDefaultWeapon.cs` (cp949, 바이트 유지) | 원본 프로토타입 | 위 타입 이름 교체, `using ClaudeScript;`. `DummyPlayer`에 `JumpForce` 속성 한 줄(원본 이동은 여전히 상수 사용). `DummyPlayerDefaultWeapon` 끝의 구조체 정의 삭제 |
| `DummyPlayerHurtBoxManager.cs`, `DummyPlayerVer2MovementNetworkBridge.cs`, `DummyPlayerAnimator.cs`, `DummyPlayerBlendAnimator.cs` | 원본 프로토타입 | 타입 이름 교체 또는 `using ClaudeScript;` |
| `Player/Test/DummyPlayerVer.2/Claude/PlayerInteraction.cs`, `PlayerWeaponHolder.cs` (`ClaudeTest`) | 원본 프로토타입 | `using ClaudeScript;` (`IInteractable`, `WeaponPickup`) |
| `UI/Test/HealthBarTest.cs`, `GameSystem/Test/UIManagerTest.cs` | UI | `using ClaudeScript;` 한 줄 (`IReadOnlyRuntimeData`가 옮겨짐). 코드는 그대로 |
| `GameSystem/Claude/Test/TestInteractable.cs` | 상호작용 (테스트) | `using ClaudeScript;` 한 줄 |

- `GameClient.cs`, `UIManager.cs`, `InteractionPromptUI.cs`, `GameMatchRuler.cs`는 이미 `ClaudeScript` 안이라 고치지 않았다. 이제 쓰지 않는 `using SettingTest;` / `using ClaudeTest;`가 남아 있다. 동작에는 영향이 없으며, 각 담당이 파일을 고칠 때 지우면 된다.
- 원본 `DummyPlayerBlendVer1` Prefab은 Missing Script 0건으로 그대로 열린다.

## 정리한 것 (새 Player)

**이름:**

| 이전 | 새 이름 | 위치 |
|---|---|---|
| `Initalize`, `InitalizeComponent`, `RequireSetNetVairableRpc` | `Initialize`, `InitializeComponents`, `RequestInitialDataRpc` | `Player` |
| `RequsetAttack` | `RequestAttack` | `PlayerCombatNetworkBridge` |
| `RRPc`, `CanceldPRC`, `JumpRpc`(RPC가 아니었음), `SubmitMoveInputRpc`, `StoppableRpc`, `JumppableRpc` | `SendMoveInput`, `SendMoveCancel`, `RequestJump`, `MoveInputRpc`, `StopMoveRpc`, `JumpRpc` | `PlayerMovementNetworkBridge` |
| `Moving`, `MovingCanceld`, `Jumpping` | `OnMove`, `OnMoveCanceled`, `OnJump` | `PlayerMovement` |
| `raidus` | `radius` (`FormerlySerializedAs`, 값 유지: 머리 0.14, 몸 0.33, 다리 0.39) | `PlayerHurtBox` |
| `HitCalculateFixed` | `HitCalculate` (이전 범위 제한 없는 판정식은 삭제) | `PlayerHurtBox` |

- RPC 이름이 바뀌어, 이전에 만든 빌드와는 접속되지 않는다(빌드는 아직 없음).

**지운 필드와 코드:**
- `Player.playerAnimator`, `PlayerCombat.playerAnimator`(이전 `DummyPlayerAnimator`), `PlayerCombat.playerColl`, `PlayerMovement.networkRigidBody`, `PlayerMovement.direction`/`speed`/`AddDirection`, `PlayerInteraction.playerBlendAnimator`, `PlayerHurtBoxManager.hurtBoxPoint`, `Player`의 쓰지 않는 `UnityAction` 두 개.
- `PlayerMovementNetworkBridge`의 `direction`/`speed`/`Acc`, `RequestFunction`(시험용 앞으로 이동), `IReceivableInput` 구현. `PlayerMovement`의 `IDummyMovementInterface` 구현.
- `WeaponDataSet.Damage`, `WeaponDataSet.AttackClip`(2단계 이후 읽는 곳 없음). 메뉴는 `ClaudeScript/Weapon DataSet`으로 바꿨다(원본과 겹치지 않게).
- 반복 로그: `Counting!!`, `서버라서 방향을 설정 했습니다.`, `서버에서 방향을 설정 했습니다.`, 트래킹 시작/끝 로그. 접속·피격·상호작용 거부·공격 무시 로그는 남겼다.
- 주석 처리된 이전 코드와 쓰지 않는 `using`.
- `Player.prefab`을 다시 저장해 지운 필드의 직렬화 값을 정리했다(`GlobalObjectIdHash` 3968898619 그대로).

## 점프 힘 DataSet

- `IReadOnlyRuntimeSpeedData.JumpForce`를 추가했다. `Player`가 DataSet 값을 돌려주고, `PlayerMovement.JumpEvent`가 이 값을 쓴다(이전 상수 `JumpForce = 5.0f` 삭제).
- 새 Player 데이터 에셋: `Assets/GameData/Claude/Player/PlayerData.asset`(원본 `DummyPlayerData`를 복사, `JumpForce` 5). 새 Player Prefab의 `playerDataSet`을 이 에셋으로 바꿨다. **이제 Player 능력치는 이 에셋에서 바꾼다.**
- 원본 `DummyPlayerData.asset`(JumpForce 0)과 원본 이동(상수 5.0)은 그대로이다.

## 확인

- 컴파일 오류 0건(남은 경고: 원본 `DummyPlayerDefaultWeapon.isDebug`).
- Missing Script 0건: 새 Player, 무기 3개, Pickup 2개, `TestInteractable`, 원본 `DummyPlayerBlendVer1`. SampleScene과 ProtoField의 `ColliderDetector` 배치 유지(GUID).
- HurtBox 반지름 값 유지, HurtBox 목록 3개 유지.
- 새 `ClaudeScript` Player 스크립트에 Test namespace 참조 0건.

- **Play 모드 미확인.** 확인 목록: 이동·점프(점프 높이가 이전과 같은지), 공격·피격(H 포함), 줍기, HP Bar, 원본 Player Prefab도 SampleScene에서 그대로 동작하는지(선택).

---

# 추가 정리 (2026-12-24)

- **`ColliderDetector` → `DetectSystem` (사용자 결정):** `Assets/Scripts/GameSystem/Claude/DetectSystem.cs`(GUID 유지, SampleScene·ProtoField 배치 그대로). 참조를 바꾼 파일: `Player.cs`, `AttackTracker.cs`, `AttackData.cs`(주석), 원본 `DummyPlayer.cs`, `DummyPlayerDefaultWeapon.cs`(cp949, 바이트 유지). 컴파일 오류 0건. 이 문서 위쪽의 `ColliderDetector`는 모두 `DetectSystem`으로 읽는다.
- 사용자가 Title → ProtoField 흐름에서 새 Player가 정상 동작하는 것을 확인했다(2026-12-24). 리팩토링 1~3단계의 Play 확인이 모두 끝났다.

## 원본 프로토타입 삭제 (2026-12-24, 사용자 결정: Player 담당 판단에 맡김)

- **지운 것 (43개):**
  - Prefab: `Assets/Prefabs/Test/DummyPlayerBlendVer1`, `DummyPlayerVer2`, `DummyPlayer`, `DummyDefaultWeapon`, `Assets/Prefabs/Claude/Test/UnarmedWeapon`, `HeavyBatWeapon`, `TestInteractable`
  - 데이터: `Assets/GameData/Claude/Test/Weapon/`(이전 무기 DataSet 3개), `Assets/GameData/Test/DummyPlayerData/DummyPlayerData.asset`
  - 스크립트: `Assets/Scripts/Player/Test/DummyPlayerVer.2/` 전체(`SettingTest` 원본 Player와 `ClaudeTest` 원본 Claude 스크립트), `Player/Test/DummyPlayerMovement`, `DummyPlayerStats`, `Player/Test/Animation/DummyOwnerNetworkAnimator`, `DummyPlayerAnimator`, `DummyPlayerBlendAnimator`, 쓰지 않던 `GameSystem/Test/UIManagerTest`, `CustomCollider/HurtBox/Test/HurtBox`, `GameSystem/Claude/Test/Interaction/TestInteractable`
  - Controller: `Assets/Animator/DummyPlayer/DummyPlayerVer2Animator.controller`(원본 `DummyPlayerVer2` 전용)
  - 비게 된 Test·Dummy 폴더
- **같이 고친 것:**
  - `DefaultNetworkPrefabs.asset`에서 `DummyPlayerBlendVer1`, `DummyPlayerVer2`, `TestInteractable`을 뺐다. 원본 Prefab과 이전 무기·DataSet이 더 이상 빌드에 들어가지 않는다.
  - `ClaudeTest` namespace가 없어져, `GameClient.cs`, `UIManager.cs`, `InteractionPromptUI.cs`(UI 담당)의 `using ClaudeTest;` 한 줄을 지웠다(특수 조건: 지우지 않으면 컴파일 오류).
  - 스크립트 주석의 "원본도 구현한다" 문구를 정리했다(`IMatchPlayer`, `PlayerRuntimeData`, `PlayerDataSet`).
- **백업:** 프로젝트 폴더의 백업 폴더(Assets 밖이라 Unity가 읽지 않는다, `.meta` 포함). 되살리려면 같은 경로로 `Assets` 아래에 복사한다.
- **확인:** 컴파일 오류 0건, Title·ProtoField·SampleScene의 Missing Script 0건.

## 입력 에셋과 Pickup 정리 (Player 담당)

- **입력 에셋:** `Assets/InputMap/DummyPlayer/DummplayerInputAction.inputactions` → `Assets/InputMap/Claude/PlayerInputAction.inputactions`(GUID 유지). 액션 맵 `DummyPlayer` → `Player`. 쓰지 않던 `TestTing` 액션과 바인딩(`` ` `` 키)을 지웠다. 남은 액션: `Move`, `Attack`, `Jump`, `Look`, `Interact`, `TestHit`, `SpecialAttack`.
  - `Player.prefab`의 `PlayerInput` 기본 맵을 `Player`로 바꿨다.
  - 맵 이름이 바뀌면서 `Interact`, `TestHit`, `SpecialAttack`의 `InputActionReference` 연결 3개가 풀려(이 셋의 참조 ID가 맵 이름에 따라 정해진다) 새 참조로 다시 연결했다. 7개 액션 참조가 모두 연결된 것을 확인했다.
- **Pickup Prefab:** `Assets/Prefabs/Claude/Test/BatPickup`, `HeavyBatPickup` → `Assets/Prefabs/Claude/Pickup/`(GUID 유지. `FieldItemSpawner`, `DefaultNetworkPrefabs` 연결 그대로).
- 백업: 백업 폴더.

## SampleScene (사용자 결정)

- Player 기능 테스트용으로 계속 쓴다. 다 완성되면 쓰지 않을 기능이라 `ConnectionUIforTest`(HOST/CLIENT 버튼) 등 SampleScene 전용 테스트 코드는 정식 이름으로 옮기지 않는다.

## 다른 담당에게: 남은 Dummy 이름과 Test 폴더·namespace (사용자 결정: 이 문서에 적고 각 담당이 확인)

아래는 실제 게임(Title → ProtoField, 새 Player)이 쓰고 있어 리팩토링이 필요한 것이다. 모두 폴더 이동과 이름 변경이라, Unity의 Project 창이나 `AssetDatabase.MoveAsset`으로 옮기면 GUID가 유지되어 연결이 끊기지 않는다. **스크립트는 파일 이름과 클래스 이름을 함께 바꾼다**(다르면 컴포넌트가 Missing이 된다). 연계 작업이 있을 수 있으니 바꾸기 전에 관련 담당과 맞춘다.

### UI 담당 (`UISystem.md`)

| 대상 | 지금 | 할 일 |
|---|---|---|
| `GameClient`, `UIManager`, `CrosshairUI`, `InteractionPromptUI`, `MenuUI`, `WeaponInfoUI`, `IReadOnlyWeaponDisplayData` | `Assets/Scripts/GameSystem/Claude/Test/` (namespace는 `ClaudeScript`) | Test가 아닌 폴더로 옮긴다(예: `GameSystem/Claude/Client/`, `UI/Claude/`). `GameClient`는 입장·Ruler 담당도 고치는 파일이라 옮기는 시점을 맞춘다 |
| `HealthBarTest` | `Assets/Scripts/UI/Test/`, namespace `SettingTest`. `ClientUI.prefab`이 쓴다 | `ClaudeScript`로 옮기고 이름을 정리한다(예: `HealthBarUI`). `UIManager.healthBar` 필드 타입도 함께 바뀐다. 요청해 둔 `MaxHealthPoint` 읽기를 이때 함께 반영할 수 있다 |
| `GameOverUITest` | `Assets/Scripts/UI/Test/GameOverUI Test.cs`(파일 이름에 공백), `SettingTest`. ProtoField·SampleScene의 `Canvas/Result`에 붙어 있고 쓰지 않는다 | 결과 UI를 만들 때 정식 UI로 바꾸거나, 쓰지 않으면 지운다 |
| HP Bar 이미지 `Hp bar.png`, `Hp Bar Fill.png`, `StatFrame.png` 등 | `Assets/UIAssets/Test/` (5개). `ClientUI`가 쓴다 | Test가 아닌 폴더로 옮긴다 |
| 쓰지 않는 `using SettingTest;` | `UIManager.cs`(`HealthBarTest`를 옮기면 필요 없어진다), `GameClient.cs` | 지운다 |

→ **처리함 (2026-12-24, UI 담당, 컴파일 오류 0건).** 모두 GUID를 유지해 옮겼다.
- UI 스크립트 6개(`UIManager`, `CrosshairUI`, `InteractionPromptUI`, `MenuUI`, `WeaponInfoUI`, `IReadOnlyWeaponDisplayData`) → `Assets/Scripts/UI/Claude/`. `GameClient` → `Assets/Scripts/GameSystem/Claude/Client/`(코드 변경 없음, 경로만 바뀜).
- `HealthBarTest` → `HealthBarUI`(`Assets/Scripts/UI/Claude/HealthBarUI.cs`, `ClaudeScript`). 최대값을 `MaxHealthPoint`에서 읽는다. `UIManager.healthBar` 타입도 바꿨다.
- `GameOverUITest`: 지웠다(사용자 결정 A안). SampleScene·ProtoField의 `Canvas/Result`도 지웠다. 결과 UI는 나중에 `ClientUI` 안에 새로 만든다.
- `UIManager.cs`, `GameClient.cs`의 `using SettingTest;`를 지웠다.
- 비게 된 `Assets/Scripts/GameSystem/Claude/Test/`, `Assets/Scripts/UI/Test/`를 지웠다.
- `ClientUI.prefab`, SampleScene, ProtoField의 Missing Script와 끊어진 참조 0건, `UIManager.healthBar` 연결 유지를 확인했다. Play 모드는 미확인.
- **HP Bar 이미지(`Assets/UIAssets/Test/` 5개)는 사용자가 직접 옮긴다**(사용자 결정). 남은 항목이다.
- 남은 `SettingTest` 사용처는 SampleScene 전용 `ConnectionUIforTest`뿐이다(위 "SampleScene").

### Animator 담당 (`PlayerBlendTree.md`)

| 대상 | 지금 | 할 일 |
|---|---|---|
| `UpperBodyFacingCorrector`, `AttackPelvisYawData` | `Assets/Scripts/Player/Test/Animation/Claude/` | Test가 아닌 폴더로 옮긴다. `UpperBodyFacingCorrector` 주석의 `DummyPlayerDefaultWeapon` → `AttackTracker` |
| `LayerWeightFadeOnEnterBehaviour`, `LayerWeightOnExitBehaviour` | `Assets/Scripts/Player/Test/Animation/StateScript/Claude/` | Test가 아닌 폴더로 옮긴다 |
| Controller `DummyPlayerBlendVer1.controller`, 마스크 `DummyUpperBodyMask.mask` | `Assets/Animator/Claude/` | 이름을 정리한다(예: `PlayerAnimator.controller`, `PlayerUpperBodyMask.mask`). 새 Player가 이 Controller를 쓴다 |
| 클립 `Y Bot@JumpKick`, `Y Bot@Flying Kick`, `Y Bot@Sword And Shield Attack`(1타 슬롯 기준 클립), `Y Bot@Idle`, `Y Bot@Walking`, `Y Bot@Standing Melee Attack Downward` 등 | `Assets/Animation/Test/DummyPlayer/` (10개) | 새 Player가 쓴다. Test가 아닌 폴더로 옮긴다. FBX 안의 판정 이벤트는 이동해도 유지된다 |
| 모델 `Y Bot (1).fbx` | `Assets/Model/Test/` | 새 Player의 몸이다. Test가 아닌 폴더로 옮긴다 |
| 쓰지 않는 원본 Controller `DummyPlayerAnimator.controller`, `DummyPlayerBlendAnimator.controller` | `Assets/Animator/DummyPlayer/` | 어느 에셋에서도 쓰지 않는다(원본 프로토타입용). 지울지 정한다 |

→ **처리함 (2026-12-24, Animator 담당, 컴파일 오류 0건).** 모두 `AssetDatabase.MoveAsset`으로 옮겨 GUID를 유지했다.

| 대상 | 새 위치·이름 |
|---|---|
| Controller | `Assets/Animator/Claude/PlayerAnimatorController.controller` (`PlayerAnimator`로 하지 않은 이유: 스크립트 `PlayerAnimator.cs`와 Project 검색 결과가 겹친다, 사용자 결정) |
| 마스크 | `Assets/Animator/Claude/PlayerUpperBodyMask.mask` |
| `UpperBodyFacingCorrector`, `AttackPelvisYawData` | `Assets/Scripts/Player/Claude/Animation/` |
| `LayerWeightFadeOnEnterBehaviour`, `LayerWeightOnExitBehaviour` | `Assets/Scripts/Player/Claude/Animation/StateScript/` |
| 클립 10개 | `Assets/Animation/Mixamo/` (파일 이름 그대로, 사용자 결정) |
| 모델 `Y Bot (1).fbx` | `Assets/Model/Player/` (파일 이름 그대로) |

- 원본 Controller 2개: 지웠다(사용자 결정). 백업은 프로젝트 폴더의 백업 폴더(Assets 밖, `.meta` 포함). 비게 된 `Assets/Animator/DummyPlayer/`, `Assets/Animation/Test/`, `Assets/Scripts/Player/Test/` 폴더도 지웠다.
- 주석: `UpperBodyFacingCorrector`의 `DummyPlayerDefaultWeapon` → `AttackTracker`. 골반 데이터 굽기 Tool(`Assets/Editor/Claude/AttackPelvisYawBakerWindow.cs`)의 기본 모델 경로도 `Assets/Model/Player/Y Bot (1).fbx`로 바꿨다.
- 확인: `Player.prefab` Missing Script 0건, Animator가 새 Controller와 `Y Bot (1)` Avatar를 그대로 참조, `UpperBodyFacingCorrector`와 골반 데이터 연결 유지, Controller의 Behaviour 4개와 마스크 연결 유지, Override 슬롯 22개, `UnarmedWeapon_Data`의 `JumpKick`·`Flying Kick`과 판정 이벤트 유지, Mixamo 클립 10개의 Avatar 연결 유지.
- `PlayerBlendTree.md`의 이전 이름·경로를 모두 새 것으로 바꾸고 대응표("Player 리팩토링 반영")를 넣었다.
- **남긴 것:** `Assets/Model/Test/Y Bot Pov.fbx`(어디서도 쓰지 않음, 이 표에 없던 항목. 사용자 결정 대기). 이미 처리된 이전 요청서(`claude/WeaponAttackExtensionRequest.md` 등)의 옛 이름은 당시 기록이라 그대로 두었다. 대응표는 `PlayerBlendTree.md`를 본다.

### Ruler 담당 (`GameMatchRuler.md`)

- `GameMatchRuler.cs`의 쓰지 않는 `using SettingTest;` 한 줄을 지운다. → **처리함 (2026-12-24, Ruler 담당, 컴파일 오류 0건).** `GameMatchRuler.md`도 새 이름으로 갱신했다.

### 입장 담당 (`EntrySystem.md`)

- `PlayerSpawner.cs` 112행 주석 "원본 프로토타입 Player(`DummyPlayerBlendVer1`)에는 이 컴포넌트가 없어 위치만 되돌린다"는 원본이 지워져 더는 해당하지 않는다. 주석과 그 분기를 정리할지 정한다. → **처리함 (2026-12-24, 입장 담당).** 주석을 지우고, null 분기는 남겨 `PlayerCameraController`를 찾지 못하면 경고 로그를 남기게 바꿨다(Player 구성이 바뀌어도 조용히 넘어가지 않게). 컴파일 오류 0건. `EntrySystem.md`, `FieldItemSpawner.md`도 새 경로·이름으로 갱신했다.

### Scene·네트워크 설정 (`SceneBuild.md`)

- `Assets/Prefabs/Test/`에 `CustomeNetWork.asset`, `New Material.mat`이 남아 있다. 어느 에셋에서도 쓰지 않는다. 지울지 정한다. → **확인함 (2026-12-24):** 참조 0건을 다시 확인했다. **지우지 않고 남긴다(사용자 결정, 2026-12-24).** `SceneBuild.md`는 원본 삭제, `DetectSystem`, Pickup 경로, NGO 목록을 반영해 갱신했다.
- `Assets/Scenes/TestScene/SampleScene.unity`, `Assets/Scripts/Network/Test/ConnectionUIforTest.cs`는 SampleScene 전용 테스트라 그대로 둔다(위 "SampleScene").
