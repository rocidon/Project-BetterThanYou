# InteractionSystem

> 이 문서는 필드의 상호작용(무기 줍기 등)을 위한 공용 상호작용 시스템을 기록한 문서이다.
> 현재는 ProtoPlayer 단계이며, 1단계(공용 시스템)와 2단계(무기 줍기)가 구현되어 있다.
> 상호작용 대상을 추가하거나 무기 줍기를 확장(내구도 등)할 때 현재 구조와 확인 상태를 확인하는 용도로 사용한다.
>
> **변경 (2026-12-25):** SampleScene의 Pickup은 이제 `FieldItemSpawner`가 아니라 Scene에 직접 놓은 **테스트 Pickup 줄**(`TestWeaponRack`, 주워도 남음)이다. `WeaponPickup`에 `stayAfterPickup` 칸을 추가했다. 아래 "WeaponPickup"과 "Scene 배치".
>
> **변경 (2026-12-26, 씬 담당):** ProtoField의 Pickup은 **처음부터 놓이지 않는다.** 매치가 `InProgress`가 되면 `FieldItemSpawnScheduler`가 일정 간격으로 후보 중 랜덤 무기를 낸다(`FieldItemSpawner.md`의 "주기 생성"). 후보는 5종이다(헤비배트는 쓰지 않는 무기라 2026-12-26에 뺐다). 모든 Pickup Prefab의 `Visual`에 회전 연출 `PickupSpinner`를 붙였다. `WeaponPickup`과 상호작용 코드는 바뀌지 않았다. 아래 "Pickup Prefab"과 "Scene 배치".
>
> **변경 (2026-12-27, 무기·Player 담당):** (1) Pickup Prefab 6종의 모델을 손에 드는 무기 모델로 바꾸고, 회전 중심을 모델 가운데로 옮겼다(`Visual` 아래 `ModelOffset`). (2) 등장 연출(`FieldItemAppear`)이 끝나기 전에는 **보이지만 주울 수 없다**(`claude/FieldItemAppearPickupRequest.md`). 아래 "WeaponPickup"과 "Pickup Prefab".

---

# 개요

- **목적:** 상호작용이 필요한 대상마다 알맞은 상호작용을 할 수 있는 공용 시스템이다. 첫 용도는 필드에서 무기를 줍는 상호작용이다.
- **권한 구조:** 서버 권위. 오너 클라이언트는 상호작용을 요청하고, 서버가 검증한 뒤 실행한다.
- **진행 단계:**
  - 1단계(공용 시스템): 구현 완료.
  - 2단계(무기 줍기): 구현 완료. 사용자가 Play 모드에서 정상 동작을 확인했다. 구조는 아래 "WeaponPickup"에, 남은 작업은 "확장 시 고려사항"에 기록한다.
- **namespace:** `ClaudeTest`. 사용자가 지정한 ProtoPlayer 한정 예외이다.
- **관련 문서:** Player 구조는 `Player.md`, 무기와 공격은 `WeaponSystem.md`, UI(안내 문구 표시)는 `UISystem.md`, 카메라는 `ClientCamera.md`, 필드 아이템 생성(Pickup 배치와 재시작 복구)은 `FieldItemSpawner.md`, ProtoField 입장은 `EntrySystem.md`에 기록되어 있다.

---

# 구조

## 구성요소

| 구성 | 위치/파일 | 역할 |
|---|---|---|
| `IInteractable` | `Assets/Scripts/GameSystem/Claude/Test/Interaction/IInteractable.cs` | 상호작용 대상이 구현하는 인터페이스. `InteractionText`, `InteractionPoint`, `CanInteract(interactor)`, `Interact(interactor)`(서버 전용), `OnFocusEnter`/`OnFocusExit`(오너 화면 전용) |
| 대상의 Trigger Collider | 대상 Root | 상호작용 범위 그 자체이다. 대상마다 크기를 정한다 |
| `PlayerInteraction` | Player Root, `Assets/Scripts/Player/Test/DummyPlayerVer.2/Claude/PlayerInteraction.cs` | 후보 관리(트리거), 활성화 대상 선택, 입력 처리, 서버 검증 |
| `InteractionNetworkBridge` | Player `NetworkBridge`, `Assets/Scripts/Player/Test/DummyPlayerVer.2/Claude/InteractionNetworkBridge.cs` | 상호작용 요청 RPC(`RequestInteractRpc(NetworkObjectReference)`, `SendTo.Server`, 호출 권한 Owner, Reliable) 전달. 이미 디스폰된 대상이면 무시한다 |
| `TestInteractable` | `Assets/Scripts/GameSystem/Claude/Test/Interaction/TestInteractable.cs`, Prefab `Assets/Prefabs/Claude/Test/TestInteractable.prefab` | 테스트용 대상. SampleScene의 인스턴스는 제거했고, Prefab은 참고용으로 남아 있다 |
| `WeaponPickup` | `Assets/Scripts/GameSystem/Claude/Test/Interaction/WeaponPickup.cs` (`NetworkBehaviour`, `IInteractable`, `IFieldItem`) | 필드에 놓인 무기. 주우면 줍는 Player에게 무기를 장착시키고, `FieldItemSpawner`로 생성된 경우 Spawner에 반납한다(아니면 디스폰). `stayAfterPickup`이 켜져 있으면 남는다 |
| `BatPickup`, `HeavyBatPickup` | `Assets/Prefabs/Claude/Test/BatPickup.prefab`, `Assets/Prefabs/Claude/Test/HeavyBatPickup.prefab` | `WeaponPickup` Prefab. `DummyDefaultWeapon`, `HeavyBatWeapon`을 줍는 대상. ProtoField에서는 `FieldItemSpawner`가 생성하고, SampleScene에서는 Scene에 직접 놓았다(테스트 Pickup) |
| `PickupSpinner` (2026-12-26) | `Assets/Scripts/GameSystem/Claude/PickupSpinner.cs` (`ClaudeScript`), Pickup Prefab의 `Visual` | 기울어진 채 수직축으로 계속 도는 시각 연출. 상호작용과 무관하다(아래 "Pickup Prefab") |
| `FieldItemAppear` (2026-12-27 연결) | `Assets/Scripts/GameSystem/Claude/FieldItemAppear.cs` (`ClaudeScript`, 매치/필드 담당), Pickup Prefab 루트 | 등장 연출이 끝나는 서버 시각을 동기화한다. `IsReady`가 false인 동안 `WeaponPickup.CanInteract`가 false이다 |

## 입력

`DummplayerInputAction`의 `DummyPlayer` 맵에 `Interact` 액션(Button, `<Keyboard>/e`)을 추가했다.

## PlayerInteraction 필드

| 필드 | 연결 대상 / 값 |
|---|---|
| `currentPlayerInput` | Root의 `PlayerInput` |
| `interactInputAction` | `DummplayerInputAction`의 `DummyPlayer/Interact` |
| `interactionBridge` | NetworkBridge의 `InteractionNetworkBridge` |
| `actionGate` | GamePlay의 `PlayerActionGate` (서버에서 사망, 공격 중인지 확인) |
| `playerBlendAnimator` | Y Bot (1)의 `DummyPlayerBlendAnimator`. **이전 필드이며 지금은 쓰지 않는다**("(이전)" 주석). 판단은 `actionGate`가 한다 |
| `interactAngle` | 30 (카메라 정면 기준 허용 각) |

- **이벤트:** `FocusChanged`는 활성화 대상이 바뀔 때 발행된다(오너에서만, 활성화된 `IInteractable` 또는 null). UI 담당이 `InteractionPromptUI`로 연결했다. 활성화된 대상 위(월드 공간)에 그 대상의 `InteractionText`를 띄운다(`UISystem.md`).
- **초기화:** `DummyPlayer.InitalizeComponent`에서 `playerInteraction?.Initialize()`를 호출한다.
- **살아 있는 대상 판단 (`IsAlive`):** 대상이 파괴되지 않았고, 오브젝트가 켜져 있고(`activeInHierarchy`), NetworkObject가 있으면 Spawn 상태(`IsSpawned`)일 때만 살아 있는 것으로 본다. 꺼진 대상과 Spawn 상태가 아닌 대상은 후보 정리(`RemoveDeadCandidates`)에서 빠진다. Pool로 반납된 Pickup 때문에 추가했다(아래 "설계 결정").

## TestInteractable Prefab (참고용)

```
TestInteractable (Root) : NetworkObject, TestInteractable, SphereCollider (Trigger, 반지름 2), scale 1
└─ Visual               : Cube MeshRenderer, scale 0.5, Collider 없음
```

- 상호작용하면 흰색과 초록색이 번갈아 바뀐다. 상태는 `NetworkVariable<bool>`(서버 쓰기)이라 모든 클라이언트에 동기화된다.
- 활성화 중에는 `Visual`만 1.1배로 커지며, 내 화면에서만 보인다.
- SampleScene의 인스턴스(위치 (0.012, 1.0, 2.687))는 무기 줍기 작업에서 제거했다. Prefab은 참고용으로 남아 있다.

## WeaponPickup

`ClaudeTest.WeaponPickup`(`NetworkBehaviour`, `IInteractable`, `ClaudeScript.IFieldItem`)이다.

| 필드 | 값 / 내용 |
|---|---|
| `weaponPrefab` | Holder 목록(`weaponPrefabs`)에 있는 무기 Prefab을 직접 참조한다. ID 숫자를 쓰지 않는다 |
| `weaponName` | 안내 문구에 쓰는 이름 |
| `stayAfterPickup` | 켜면 주워도 사라지지 않는다(반납·Despawn 안 함). 기본값 꺼짐. SampleScene 테스트 Pickup에서만 켠다 (2026-12-25) |
| `visual` | 활성화 표시와 `InteractionPoint`에 쓰는 시각 오브젝트 |
| `focusScale` | 1.1 |

- **`InteractionText`:** `"Pick " + weaponName` (`Pick Bat`, `Pick HeavyBat`). 처음에는 `"줍기: " + weaponName`이었으나, TMP 기본 폰트에 한글이 없어 `□□: Bat`로 보였다. 한글 폰트를 넣기 전까지 영어로 쓴다(사용자 결정, UI 담당 요청).
- **`InteractionPoint`:** `visual`
- **`CanInteract(interactor)`:** **등장 연출이 끝났고**(같은 오브젝트의 `FieldItemAppear.IsReady`, 컴포넌트가 없으면 검사하지 않음, 2026-12-27), 아직 주워지지 않았고, 주체에 `PlayerWeaponHolder`가 있고, 그 Holder 목록에 이 무기가 있을 때 true이다. 같은 무기를 들고 있어도 주울 수 있다(2026-12-25 사용자 결정, 아래 "같은 무기도 주울 수 있다").
- **등장 연출 중에는 주울 수 없다 (2026-12-27, 사용자 결정, `claude/FieldItemAppearPickupRequest.md`):** 스케줄러가 낸 Pickup은 Dissolve 등장 연출(`appearDuration`, 기본 1초) 동안 **보이지만 주울 수 없다.** `FieldItemAppear`는 `Awake`에서 한 번 찾아 둔다(`GetComponent`). 서버 `Interact`가 `CanInteract`를 다시 확인하므로 서버 기준으로 막히고, 오너 화면의 활성화 표시와 안내 문구도 `CanInteract`를 보므로 연출 중에는 뜨지 않다가 끝나면 뜬다. 스케줄러를 거치지 않은 Pickup(SampleScene 테스트 Pickup 등)은 등장을 시작하지 않아 처음부터 주울 수 있다.
- **`Interact(interactor)`(서버):** `Holder.Equip(weaponPrefab)`을 호출한다. 로그 `[WeaponPickup] Client N picked up X`를 남긴다.
  - `stayAfterPickup`이 켜져 있으면 여기서 끝난다. 필드에 남고 다시 주울 수 있다.
  - 꺼져 있으면 `isPicked`로 중복 처리를 막고 필드에서 없앤다.
  - `FieldItemSpawner`가 넘긴 반납 함수가 있으면 그 함수로 Spawner의 Pool에 반납한다(파괴하지 않고 `Despawn(false)` 후 꺼짐).
  - 반납 함수가 없으면(Spawner 없이 Scene에 직접 놓은 경우) 이전처럼 `NetworkObject.Despawn(true)`로 파괴한다.
- **`SetReleaseHandler(handler)`(서버, `IFieldItem`):** Spawner가 꺼낼 때 반납 함수를 넘긴다. Pickup은 Spawner 타입을 모른다.
- **`OnNetworkSpawn`:** Pool에서 다시 꺼내 쓸 때를 위해 `isPicked`를 false로, `visual` 크기를 원래대로 되돌린다.
- **활성화:** `visual`만 1.1배로 커지며, 오너 화면에서만 보인다.
- **파일 인코딩:** UTF-8(BOM 포함). 수정할 때 BOM을 유지했다.

### Pickup Prefab

**지금 구조 (2026-12-27, 무기·Player 담당):**

```
XxxPickup (Root) : NetworkObject, WeaponPickup, FieldItemAppear, SphereCollider (Trigger, 반지름 1.5, 중심 (0, 0.5, 0))
└─ Visual        : PickupSpinner. 크기 1. 회전 중심 = 모델 가운데
   └─ ModelOffset : 모델 가운데가 Visual 원점에 오도록 옮긴 묶음
      └─ 모델 (손에 드는 무기와 같은 메시), Collider 없음
```

- **모델 (2026-12-27):** 6종 모두 손에 드는 무기 모델이다(배트 메시, 배트 메시 × 1.5, `PM_Stone`, `PM_Hammer`, `PM_LaserHelmet`, `PM_Glove_R` + `PM_Glove_L`). 회전 연출이 `Visual` 원점을 축으로 돌리는데 배트 메시 원점이 손잡이라 아래쪽을 축으로 돌던 것을, `ModelOffset`으로 모델 가운데를 원점에 맞춰 고쳤다. `Visual` 높이는 모델 크기에 따라 0.15 ~ 0.89이다(돌아도 루트 높이 아래로 내려가지 않게). 값과 이유는 `claude/WeaponModel.md`의 "줍기 모델".
- **`FieldItemAppear` (2026-12-27):** 6종 모두 루트에 붙였다(헤비배트는 스케줄러 후보가 아니지만 같은 구성으로 맞췄다). `appearDuration`은 기본 1초이다. 이펙트가 나오면 Dissolve 길이에 맞춘다(이펙트 담당, `claude/FieldItemAppearEffectRequest.md`).

| Prefab | `weaponPrefab` | `Visual` |
|---|---|---|
| `BatPickup` | `DummyDefaultWeapon` | 위 구조 그대로 |
| `HeavyBatPickup` | `HeavyBatWeapon` | 모델 scale 1.5 |

- 두 Prefab은 `Assets/DefaultNetworkPrefabs.asset`에 자동으로 추가되었다(NGO 자동 생성). Spawner로 동적으로 생성하므로 이 등록이 필요하다.
- 두 Prefab 안에는 `NetworkObject`가 루트에 하나씩만 있다. 동적 Spawn에서 중첩 NetworkObject는 동기화되지 않으므로 추가하지 않는다.
- 같은 작업에서 `NetworkObject`가 없는 `DummyDefaultWeapon`을 `DefaultNetworkPrefabs.asset`에서 뺐다. NGO 경고가 나고 있었고, 무기는 네트워크 오브젝트가 아니다. 지금은 `NetworkObject`가 있는 Prefab만 남아 있다.
- **이후 추가된 Pickup (2026-12-25):** `StonePickup`, `HammerPickup`, `LaserHelmetPickup`, `GlovePickup`(`Assets/Prefabs/Claude/Pickup/`). 구조는 같고 모두 `DefaultNetworkPrefabs`에 등록되어 있다(`WeaponSystem.md`).
- **회전 연출 (2026-12-26, 씬 담당):** 6종 모두 `Visual`에 `PickupSpinner`를 붙였다. 모델이 기울어진 채 수직축으로 초당 90° 돈다(사용자 기획: "사선으로 누워 빙글빙글 도는 형태"). 기울기(`tiltEuler`)는 배트·헤비배트 (0, 0, 60), 나머지 (0, 0, 45)이다(Prefab에는 같은 기울기로 저장했다). `localRotation`만 바꾸므로 활성화 확대(`localScale`)와 `InteractionPoint`(위치)에는 영향이 없다. 각 화면이 따로 계산하며 동기화하지 않는다(`FieldItemSpawner.md`).
- **Prefab 저장 (2026-12-27):** `FieldItemAppear`(NetworkBehaviour)가 늘어 6종을 다시 저장했다. `DefaultNetworkPrefabs` 목록은 그대로이다. 이전에 빌드한 Client는 다시 빌드해야 접속될 수 있다., 백업 폴더(등장 연결 전, `WeaponPickup.cs` 포함).

### Scene 배치

**ProtoField:** Pickup은 Scene에 직접 놓지 않고 `FieldItemSpawner`가 생성 마커 위치에 생성한다(Ruler 담당 작업, `FieldItemSpawner.md`).

| 마커 | 위치 | 생성 Prefab |
|---|---|---|
| `FieldItemSpawner/SpawnPoint_BatPickup` | (-1.49, 1, 2.69) | `BatPickup` |
| `FieldItemSpawner/SpawnPoint_HeavyBatPickup` | (1.51, 1, 2.69) | `HeavyBatPickup` |

- 입장 작업에서 `FieldItemSpawner`를 배치했다. Ruler가 있어 매치 재시작 시 복구된다. 안내 문구 표시용 `InteractionPrompt`도 SampleScene에서 복사해 두었다(`UISystem.md`).
- **(2026-12-26 변경) 처음부터 놓이지 않는다:** Spawner의 시작 배치를 비웠다. 위 마커 2개는 `FieldItemSpawnScheduler`의 스폰 위치로 쓰며, 매치 `InProgress`부터 일정 간격(30초, 테스트 값)으로 후보 5종(헤비배트 제외, 2026-12-26) 중 랜덤 무기가 빈 위치에 나온다. 위치마다 1개까지이고 주울 때까지 남는다. 표의 "생성 Prefab"은 이전 연결이다(`FieldItemSpawner.md`의 "주기 생성", 기획은 `WeaponDesign.md`의 "무기 스폰").

**SampleScene (2026-12-25 변경): 테스트 Pickup 줄**

- 무기를 여러 번 바꿔 보며 확인하기 위해, `FieldItemSpawner`를 지우고 같은 위치에 Pickup 6개를 Scene에 직접 놓았다(사용자 요청). 모두 `stayAfterPickup`을 켰다. 사용자가 Play 모드에서 확인했다.

| 오브젝트 | 위치 |
|---|---|
| `TestWeaponRack/BatPickup` | (-1.49, 1, 2.69) |
| `TestWeaponRack/HeavyBatPickup` | (1.51, 1, 2.69) |
| `TestWeaponRack/StonePickup` | (4.51, 1, 2.69) |
| `TestWeaponRack/HammerPickup` | (7.51, 1, 2.69) |
| `TestWeaponRack/LaserHelmetPickup` | (10.51, 1, 2.69) |
| `TestWeaponRack/GlovePickup` | (13.51, 1, 2.69) |

- `TestWeaponRack`은 Transform만 있는 묶음 오브젝트이다. 각 Pickup은 Scene에 놓은(in-scene placed) NetworkObject이다.
- 주워도 남으므로 원하는 무기를 몇 번이든 다시 고를 수 있다. 같은 무기를 다시 주우면 탄과 내구도가 처음 값으로 돌아온다. 맨손 Pickup은 두지 않았다(사용자 결정).
- 바꾸기 전 SampleScene과 `WeaponPickup.cs`는 프로젝트 폴더의 백업 폴더에 백업했다.
- **이전 (참고):** SampleScene도 `FieldItemSpawner`가 마커 위치에 생성했다. 그 전에는 Pickup 두 개가 Scene에 직접 놓여 있었다. `GameMatchRuler`가 없어 주운 Pickup은 다시 접속할 때까지 복구되지 않았다.

---

# 흐름

대상의 범위에 Player가 들어오면 후보군에 들어가고, 조건을 충족하면 활성화 이벤트를 발행한다. Player가 E로 실행을 요청하고, 서버에서 실행한다.

1. **범위 진입/이탈** (서버와 모든 클라이언트에서 각각): Player 캡슐이 대상 트리거에 들어오면 `OnTriggerEnter`에서 `GetComponentInParent<IInteractable>()`로 대상을 찾아 후보에 추가한다(중복 없음). 나가면 후보에서 제거하고, 활성화 중이었으면 해제한다.
2. **활성화 대상 선택** (오너, 후보가 있을 때만 `Update`):
   - 범위 안에서 디스폰되었거나 꺼진 대상을 후보에서 제거한다(`IsAlive`).
   - `CanInteract`를 만족하고 카메라 정면 각도가 30° 이내인 대상 중 각도가 가장 작은 것을 고른다.
   - 바뀌면 이전 대상에 `OnFocusExit`, 새 대상에 `OnFocusEnter`를 호출하고 `FocusChanged`를 발행한다.
   - 후보가 0개면 컴포넌트의 `enabled`를 꺼서 `Update`가 돌지 않는다. 트리거 이벤트는 꺼진 컴포넌트에도 전달되어 진입은 계속 감지된다.
3. **입력** (오너): E를 누르면 활성화 대상의 `NetworkObject`로 `InteractionNetworkBridge.RequestInteract`를 호출한다.
4. **검증과 실행** (서버): 대상이 존재하는가 → 상호작용할 수 있는 상태인가(`actionGate.CanInteract`: 사망이나 공격 중이면 false) → 서버 쪽 후보 목록에 있는가(서버 기준 범위 안, 꺼진 대상은 정리된 뒤) → `CanInteract` → `Interact(주체)`. 결과는 대상이 동기화한다. 사망이나 공격 중에 온 요청은 버리며, 나중에 실행하도록 보관하지 않는다.

## 무기 줍기 흐름

1. Player가 Pickup의 트리거에 들어오면 후보에 들어간다.
2. 오너에서 카메라 정면 각도 30° 이내이고 `CanInteract`를 만족하면 활성화된다(`Visual` 1.1배). UI가 그 위에 `Pick Bat` 같은 문구를 띄운다(`UISystem.md`). 등장 연출 중인 Pickup은 `CanInteract`가 false라 활성화되지 않는다(2026-12-27).
3. E를 누르면 서버에 요청한다.
4. 서버: 상호작용할 수 있는 상태인가(`PlayerActionGate`) → 서버 쪽 후보 목록에 있는가 → `CanInteract` → `Interact`.
5. `Interact`가 `Holder.Equip(weaponPrefab)`을 호출해 Holder의 무기 ID가 바뀐다. 모든 머신에서 손의 무기와 공격 클립이 바뀐다(`WeaponSystem.md`).
6. Pickup이 Spawner의 Pool로 반납되어(서버는 `Despawn(false)` 후 끔, Client 복사본은 파괴) 모든 머신에서 사라진다. `stayAfterPickup`이 켜진 테스트 Pickup(SampleScene)은 이 단계 없이 그대로 남는다.
7. 매치 재시작 시 `FieldItemSpawner.ResetAll()`이 Pool에서 다시 꺼내 마커 위치에 생성한다. 서버 인스턴스는 `OnNetworkSpawn`에서 상태가 초기화되고, Client는 새로 생성한다. Ruler와 Spawner가 없는 SampleScene에서는 이 단계가 없다.
   - **(2026-12-26) ProtoField:** 시작 배치가 없어 재시작 때 필드가 비기만 한다. 무기는 다음 `InProgress`부터 `FieldItemSpawnScheduler`가 다시 낸다. Pool에서 다시 꺼낸 Pickup은 위와 같이 상태가 초기화된다.

무기를 바꾸는 경로는 이제 줍기뿐이다(매치 재시작 시의 `Holder.ResetToDefault()`, 다 쓴 무기의 버리기 제외). 테스트용 Q 교체(`WeaponSwapTest`)는 줍기 확인 후 삭제했다(`WeaponSystem.md`). SampleScene에서 무기를 여러 번 바꿔 볼 때는 테스트 Pickup 줄을 쓴다.

## 실행 위치

| 처리 | 서버 | 오너 클라이언트 | 다른 클라이언트 |
|---|---|---|---|
| 후보 관리 (트리거) | O | O | 이벤트는 오지만 비오너라 `enabled`가 꺼져 있음(목록은 관리됨) |
| 각도 계산, 활성화 표시 | X | O | X |
| 입력, 요청 전송 | X | O | X |
| 검증, `Interact` | O | X | X |
| Pickup 반납/재생성 (`FieldItemSpawner`) | O | X (NGO가 생성·파괴) | X (NGO가 생성·파괴) |
| Pickup 주기 생성 (`FieldItemSpawnScheduler`, 2026-12-26) | O | X (NGO가 생성) | X (NGO가 생성) |
| 회전 연출 (`PickupSpinner`, 2026-12-26) | O (화면이 있으면) | O | O |
| 등장 완료 판단 (`FieldItemAppear.IsReady`, 2026-12-27) | O (서버 시각으로 판단) | O (동기화된 시각) | O |

---

# 설계 결정

## 주체가 대상을 판단하고 활성화를 전달

사용자가 정한 방향이다. 상호작용 주체(Player)가 대상이 `IInteractable`인지 확인하고 대상에 활성화를 전달한다. 대상은 자기 연출(하이라이트, 문구)을 스스로 가지므로, Player나 UI가 대상 종류를 몰라도 된다.

## 활성화는 내 화면에서만, 상태 변경은 서버만

활성화를 네트워크로 보내면 상대 화면에도 표시되거나, 두 Player가 같은 대상을 동시에 활성화해 상태가 꼬인다. 그래서 `OnFocusEnter`/`OnFocusExit`는 오너 화면에서만 호출하고 게임 상태를 바꾸지 않는다. 1:1에서 같은 대상을 동시에 요청하면 서버에 먼저 도착한 쪽만 통과한다. 테스트 Pickup(`stayAfterPickup`)은 두 요청 모두 통과한다.

## 범위 판단은 트리거

처음 구현은 오너의 `Update`에서 매 프레임 `ColliderDetectorTest.DetectTargets`(`OverlapSphere`)로 대상을 찾았다. 사용자가 매 프레임 연산 비용을 지적해 트리거 방식으로 바꿨다.

| 항목 | 처음 방식 (매 프레임 `OverlapSphere`) | 트리거 + 범위 안에서만 각도 계산 |
|---|---|---|
| 실행 위치 | 오너 클라이언트에서 내 Player 하나만 | 물리 엔진이 서버와 모든 클라이언트에서 트리거 겹침 계산 |
| 근처에 대상이 없을 때 | 매 프레임 질의 1회와 후보 확인 | 스크립트 비용 0 (컴포넌트 꺼짐). 물리 엔진의 겹침 계산만 남음 |
| 대상 근처에 있을 때 | 위와 같음 + 각도 계산 | 후보 몇 개의 각도 계산 |
| 메모리 할당 | 매 프레임 배열 생성 | 없음 |

- 두 방식 모두 마이크로초 단위라 이 규모(1:1, 대상 몇 개)에서는 체감 차이가 거의 없다. 처음 방식의 실제 문제는 매 프레임 배열 할당이었다.
- **트리거 방식을 고른 이유:** 평소(근처에 대상 없음) 스크립트 비용이 0이다. 서버 검증이 서버 쪽 후보 목록 확인으로 단순해져 거리 계산과 허용 오차가 필요 없다. 대상마다 범위를 정할 수 있다.
- **감수점:** 대상마다 트리거가 물리 엔진에 상주하고 서버와 모든 클라이언트가 계산하므로, 대상이 수십 개 이상으로 늘면 다시 검토한다. 범위 안에서 대상이 디스폰되거나 꺼지면 `OnTriggerExit`가 오지 않아, 사용할 때 정리한다.

## 꺼진 대상도 살아 있지 않은 것으로 본다 (Pool 대응)

- **문제:** `FieldItemSpawner`의 Pool은 주운 Pickup을 파괴하지 않고 끈다. Unity는 오브젝트가 꺼질 때 `OnTriggerExit`를 보내지 않고, 이전 `IsAlive`는 파괴 여부만 봤다. 그래서 서버 쪽 후보 목록에 꺼진 Pickup이 남았다. 재시작으로 다시 켜지면, 그사이 범위 밖으로 나간 Player도 범위 안으로 처리되어 서버 범위 검증이 빠진다. Host는 활성화 표시도 이 서버 목록으로 정하므로 멀리서도 주울 수 있게 된다. 원격 Client 화면은 복사본이 매번 새로 생성되어 영향이 없다(서브 에이전트 검토에서 발견).
- **수정 (사용자 승인, Spawner와 연계라 Ruler 담당이 맡음):** `IsAlive`가 꺼져 있거나 Spawn 상태가 아닌 대상을 false로 본다. 기존 정리 단계가 그대로 후보에서 뺀다.
- 다시 켜질 때 Player가 범위 안에 있으면 `OnTriggerEnter`가 다시 와서 후보에 들어간다. 중복은 `Contains`로 막힌다.
- 끄기 전에 대상을 멀리 옮겨 `OnTriggerExit`를 일으키는 방법은 물리 이벤트 타이밍에 기대는 우회라 택하지 않았다. "꺼진 대상은 후보가 아니다"는 상호작용 쪽 규칙으로 둔다.
- (2026-12-26) 주기 생성으로 Pool의 인스턴스가 다른 위치에서 다시 켜질 수 있다. 다시 켜질 때 트리거 진입이 다시 오므로 같은 규칙으로 처리된다(Play 모드 미확인, `FieldItemSpawner.md`의 "미검증 항목").

## 등장 중에는 주울 수 없다 (2026-12-27)

사용자 결정이다(`claude/FieldItemAppearPickupRequest.md`). 등장 연출(Dissolve) 동안 Pickup은 보이지만 주울 수 없다. "언제 등장이 끝나는가"는 매치/필드 담당의 `FieldItemAppear`가 정하고, `WeaponPickup`은 `CanInteract`에서 `IsReady`만 읽는다. 상호작용 쪽 다른 코드(`PlayerInteraction`)는 이미 `CanInteract`로 활성화와 서버 검증을 하므로 바꾸지 않았다. 컴포넌트가 없으면 검사하지 않아 기존 배치(테스트 Pickup)는 그대로이다.

## 카메라 정면 조건은 범위 안에서만 계산

범위 안에 서서 마우스만 돌려도 조건이 바뀌므로, 트리거만으로는 판단할 수 없다. 후보가 있을 때만 `Update`를 켜는 방식(A)을 택했다. E를 누를 때만 계산하는 방식(B)은 비용 이득이 거의 없고, 여러 대상이 붙어 있을 때 무엇을 집을지 미리 보여줄 수 없다.

## PlayerInteraction은 Player Root

트리거 이벤트는 Collider나 Rigidbody가 있는 오브젝트에만 전달된다. 그래서 `PlayerInteraction`을 Rigidbody가 있는 Root에 두고, 이벤트 전달용 클래스를 따로 두지 않았다. Player의 Collider는 캡슐 하나 그대로이고, 트리거는 대상에만 있다.

## 서버는 카메라 각도를 다시 확인하지 않음

서버는 카메라를 갖고 있지 않고, 오른쪽 어깨 카메라와 캐릭터 정면의 차이 때문에 가까운 대상이 잘못 거부될 수 있다. 그래서 서버는 범위(후보 목록)와 `CanInteract`만 확인한다.

## 테스트 대상의 시각과 범위 분리

Root 크기를 바꾸면 트리거 범위도 같이 커지므로, 활성화 확대는 시각 오브젝트(`Visual`)에만 적용한다. `WeaponPickup`도 같은 방식이다. (2026-12-26) 회전 연출(`PickupSpinner`)도 `Visual`에만 붙여 트리거 범위(Root)는 돌지 않는다.

## 무기 줍기를 상호작용 시스템으로 구현

사용자 결정이다. 이후 무기에 내구도가 생기면 Player는 주기적으로 무기를 다시 주워야 하므로, 줍기를 일회성 장치가 아니라 공용 상호작용 시스템의 대상으로 만들었다.

## Pickup은 무기 ID가 아니라 무기 Prefab을 참조

`WeaponPickup.weaponPrefab`은 Holder 목록에 있는 무기 Prefab을 직접 참조하고, Holder가 그 Prefab의 index를 찾는다(`Equip(GameObject)`). ID 숫자를 Pickup에 적지 않으므로, Holder 목록의 순서가 바뀌어도 Pickup이 다른 무기를 주지 않는다. 목록에 없는 무기면 Holder가 경고를 남긴다.

## Pickup은 Spawner를 모른다

Pickup이 사라질 때 Spawner 클래스를 직접 호출하지 않고, Spawner가 넘겨준 반납 함수(`IFieldItem.SetReleaseHandler`)만 호출한다. 반납 함수가 없으면 직접 파괴하므로 Spawner 없이 Scene에 놓는 테스트 배치도 계속 쓸 수 있다(`FieldItemSpawner.md`). (2026-12-26) 주기 생성(`FieldItemSpawnScheduler`)도 생성은 Spawner를 거치므로 Pickup 쪽은 바뀌지 않았다.

## 테스트 Pickup은 주워도 남는다 (2026-12-25)

사용자 요청이다. SampleScene에서 무기를 여러 번 바꿔 보려고, Pickup이 사라지지 않게 하는 칸(`stayAfterPickup`)을 `WeaponPickup`에 두었다. 테스트 전용 Pickup 클래스나 Prefab을 따로 만들지 않고, 기존 Prefab을 Scene에 놓은 인스턴스에서만 켠다. 기본값이 꺼짐이라 ProtoField와 Spawner의 동작은 그대로이다.

## 들고 있던 무기는 사라진다

사용자 결정(A안)이다. 무기를 주우면 들고 있던 무기는 필드에 떨어뜨리지 않고 사라진다. 이전 "확장 시 고려사항"의 "기존 무기는 버리고 바꾼다" 방향을 이 방식으로 정했다. 떨어뜨리기는 계획하지 않는다.

## 같은 무기도 주울 수 있다 (2026-12-25 변경)

사용자 결정이다. 들던 무기를 버리고 새로 장착한다(탄·내구도가 처음 값으로). 남은 수를 채우는 갱신 기능은 따로 두지 않는다(`WeaponDesign.md`의 "무기 공통 규칙"). 이전에는 같은 무기면 `CanInteract`가 false라 주울 수 없었다.

## 사망, 공격 중에는 상호작용하지 않음

Player의 행동 판단(`PlayerActionGate`, `WeaponSystem.md`)을 따른다. 서버가 `PlayerInteraction.ServerTryInteract`에서 `actionGate.CanInteract`를 확인해, 사망(HP 0)이거나 공격 중이면 요청을 버린다. 공격 모션 도중 무기와 공격 클립이 바뀌는 것을 막고, 진 Player가 재시작 전까지 무기를 줍지 못하게 한다. 처음에는 `IsAttacking`을 직접 확인했으나, 조건(사망, 이후 피격 중)이 늘어나 판단을 Gate 한곳으로 모았다(사용자 결정). (2026-12-26) 매치 카운트다운 중에도 Gate가 상호작용을 막는다(`Player.md`).

---

# 확인된 사항

처음 구현(매 프레임 탐색)에서 사용자가 Play 모드로 확인했다.

- A 화면에서 활성화로 대상이 커져도, B 화면에서는 그대로이다.
- A가 상호작용해 색이 바뀌면, B 화면에서도 바뀐 색이 보인다.

Spawner 작업 후 SampleScene(Ruler가 있던 시점)에서 사용자가 확인했다(`FieldItemSpawner.md`).

- Spawner가 생성한 Pickup이 Host와 Client 화면 모두에 보이고, 주우면 양쪽 화면에서 사라진다.
- 재시작으로 다시 나타난 Pickup은 범위 밖에서는 활성화되지 않는다(`IsAlive` 수정 확인).
- 재시작 후 범위 안에서 다시 주울 수 있다.
- 나갔다가 다시 접속한 Client는 그 시점의 Pickup 배치를 받는다.

무기 줍기를 사용자가 Play 모드에서 확인했다. 의도대로 동작한다.

- 줍기로 무기가 장착되고, Pickup이 사라진다.
- 공격 중 줍기가 무시된다(공격 중 행동 제한 확인 때 함께 확인).
- 사망(HP 0)한 Player는 줍기를 할 수 없고, 재시작 후에는 다시 할 수 있다(`PlayerActionGate` 확인 때 함께 확인).

SampleScene 테스트 Pickup 줄(2026-12-25)을 사용자가 Play 모드에서 확인했다.

---

# 미검증 항목

아래는 코드와 Prefab으로 확인한 내용이며, Play 모드에서 따로 확인한 것은 아니다. 확인되면 이 섹션에서 지우거나 설계 결정으로 옮긴다.

- **원격 클라이언트의 트리거:** 클라이언트에서는 `NetworkRigidbody`가 Rigidbody를 Kinematic으로 만든다. Kinematic Rigidbody와 정적 Trigger 사이에서도 트리거 이벤트가 발생하는 것이 Unity 규칙이다. 줍기가 정상 동작하는 것은 확인했으나, 원격 클라이언트 쪽 후보 관리를 따로 확인하지는 않았다.
- **대상당 하나:** 한 `NetworkObject`에 `IInteractable`이 여러 개면 서버는 첫 번째(`GetComponentInChildren`)만 처리한다.
- **ProtoField 입장 후 줍기:** ProtoTitle → ProtoField로 함께 입장했을 때 Pickup이 양쪽 화면에 보이고 주울 수 있는지 확인하지 않았다. 입장 시 처음 배치 시점을 조정했다(`FieldItemSpawner.md`, `EntrySystem.md`).
- **주기 생성 Pickup 줍기와 회전 연출 (2026-12-26):** 스케줄러가 낸 Pickup이 양쪽 화면에 보이고 주울 수 있는지, 회전 중에도 활성화 확대와 안내 문구 위치가 맞는지 확인하지 않았다(`FieldItemSpawner.md`).
- **등장 중 줍기 막힘 (2026-12-27):** 스케줄러가 낸 Pickup이 등장(1초) 동안 안내 문구가 뜨지 않고 E가 무시되다가, 끝나면 주울 수 있는지. SampleScene 테스트 Pickup은 처음부터 주울 수 있는지. 컴파일 오류 없음.
- **새 줍기 모델 (2026-12-27):** 모델 가운데를 축으로 도는지, 높아진 `Visual`(배트 0.61, 망치 0.76) 위치와 안내 문구 위치가 괜찮은지(`claude/WeaponModel.md`).

---

# 임시 구현과 알려진 약점

- **테스트 대상:** `TestInteractable`은 시스템 확인용이다. Scene 인스턴스는 제거했고 Prefab만 남아 있다.
- **안내 문구가 영어:** 한글 폰트가 들어오면 `InteractionText`를 다시 한글로 바꿀지 정한다(`UISystem.md`).
- **쓰지 않는 필드:** `PlayerInteraction.playerBlendAnimator`는 Gate로 바꾼 뒤 쓰지 않는다. 지우지 않고 "(이전)" 주석을 달았다.
- **대상 찾기:** 트리거 이벤트마다 `GetComponentInParent`를 호출한다. 진입/이탈 때만 발생해 빈도가 낮으므로 문제는 없다. `IsAlive`도 후보마다 `GetComponentInParent<NetworkObject>`를 호출하지만, 후보가 있을 때만 돌고 후보가 몇 개라 비용은 미미하다.

---

# 확장 시 고려사항

아래는 현재 구현에 포함되지 않으며, 필요해질 때 별도 작업으로 검토한다.

## 2단계 이후: 무기 줍기의 남은 작업

무기 줍기 자체는 구현되었다(위 "WeaponPickup"). 장착은 `PlayerWeaponHolder`가 무기 ID(`NetworkVariable`)로 동기화한다(`WeaponSystem.md`). 아래는 남은 작업이다.

- **내구도 (구현됨, 2026-12-25):** 무기의 탄과 내구도는 Holder가 가진다. 다 쓰면 맨손으로 돌아가고, Player는 다시 Pickup을 찾아 줍는다. Pickup 쪽은 바꾸지 않았다(`WeaponSystem.md`, `WeaponDesign.md`). 주기적인 무기 생성은 `FieldItemSpawner`에 추가한다(`FieldItemSpawner.md`). → **(2026-12-26) 주기적인 무기 생성은 별도 `FieldItemSpawnScheduler`로 구현했다**(`FieldItemSpawner.md`의 "주기 생성", 기획은 `WeaponDesign.md`의 "무기 스폰"). Pickup 쪽은 바뀌지 않았다.
- **무기 이름을 무기 DataSet으로:** 지금은 Pickup의 `weaponName`에 이름을 따로 적는다. 무기 DataSet(`WeaponSystem.md`)에 이름을 넣고 Pickup이 그것을 읽으면, 무기를 추가할 때 이름을 두 곳에 맞추지 않아도 된다. 다음 무기를 추가할 때 함께 하는 것을 추천한다.
- **재시작 시 Pickup 복구 (완료, Ruler 담당):** 사용자 결정으로 별도 Spawner(`FieldItemSpawner`, 서버 쪽 Object Pool)가 맡는다. 재시작 시 `GameMatchRuler`가 `ResetAll()`을 호출해 처음 배치로 되돌린다(`FieldItemSpawner.md`). (2026-12-26) ProtoField는 처음 배치가 없어 필드를 비우기만 한다.
- **안내 문구 UI (완료, UI 담당):** `InteractionPromptUI`가 `FocusChanged`를 구독해 활성화된 대상 위에 `InteractionText`를 표시한다(`UISystem.md`).
- **무기 떨어뜨리기:** 계획하지 않는다(들고 있던 무기는 사라진다).
- **줍기 때 사라지는 연출:** 지금은 줍는 즉시 사라진다(등장 연출 요청의 범위 밖, 2026-12-27).

## 그 외

- **길게 누르기, 시전 시간, 상호작용 애니메이션:** 필요해지면 `IInteractable`에 항목을 추가하는 방식으로 확장한다.
- **ProtoField (완료):** 입장 작업에서 `FieldItemSpawner`와 마커, `InteractionPrompt`를 ProtoField에 배치했다(`EntrySystem.md`).
- **무기가 아닌 필드 아이템 (2026-12-26, 사용자 검토 중):** 회복, 공격력 증가처럼 옵션이 붙은 아이템을 생각 중이다. `WeaponPickup`은 무기 전용이라 별도 Pickup 클래스(`IInteractable`, `IFieldItem` 구현)가 필요하다. 스폰은 `FieldItemSpawnScheduler`를 그대로 쓸 수 있다(`FieldItemSpawner.md`).

---

# 참고

상호작용 작업으로 Player Prefab을 저장하면서 `NetworkObject`의 `GlobalObjectIdHash`가 새로 계산된 적이 있다(2206629465 → 3490838614). 이후 작업에서 확인한 현재 값은 2206629465이다(무기 교체, 공격 중 행동 제한, 맨손, Q 교체 삭제, `PlayerActionGate` 작업에서 저장 전후 모두 같았다). Prefab을 저장해 값이 바뀌면, 이전에 빌드한 클라이언트는 다시 빌드해야 접속된다. Spawner 작업과 입장 작업에서는 Player Prefab을 저장하지 않았다. 주기 생성 작업(2026-12-26)에서도 Player Prefab은 저장하지 않았다(Pickup Prefab 6종만 저장). 줍기 모델 교체와 등장 연결(2026-12-27)에서도 Player Prefab은 저장하지 않았다(Pickup Prefab 6종과 `WeaponPickup.cs`만).
