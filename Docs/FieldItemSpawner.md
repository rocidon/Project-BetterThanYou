# FieldItemSpawner

> 이 문서는 필드 아이템(무기 Pickup 등)을 생성 위치에 배치하고, 서버 쪽 Object Pool로 재사용하는 `FieldItemSpawner`를 기록한 문서이다.
> 필드 아이템을 추가하거나, 주기적인 생성(내구도 등)이나 Client 쪽 Pool을 추가할 때 현재 구조와 확인 상태를 확인하는 용도로 사용한다.
>
> **변경 (2026-12-25, 무기/Player 담당이 사용자 요청으로 직접 적음):** **SampleScene에서 `FieldItemSpawner`를 지웠다.** 대신 무기를 여러 번 바꿔 볼 수 있는 테스트 Pickup 줄(`TestWeaponRack`)을 같은 위치에 Scene에 직접 놓았다. Spawner 스크립트와 ProtoField의 Spawner는 바뀌지 않았다. 아래 "Scene 배치"의 "SampleScene".
>
> **변경 (2026-12-26 밤, 매치/필드 담당, 사용자 결정):** 스케줄러를 고쳤다. 컴파일 오류 0건, **Play 모드 미확인.**
> - **A. 위치 점유:** Spawn할 때 받은 `NetworkObjectId`로 판단한다(0.2 m 거리 판정 삭제).
> - **B. 간격:** `spawnInterval`(30초) 대신 첫 울림 `firstSpawnDelay` 10초, 그다음은 울릴 때마다 `intervalMin` 10 ~ `intervalMax` 20초 랜덤.
> - **C. 등장:** 새 컴포넌트 `FieldItemAppear`(Pickup 루트). Spawn 직후 등장 연출(Dissolve 예정)을 시작하고, 그동안 **보이지만 주울 수 없다.** 연출이 끝나 주울 수 있게 된 순간 모든 Client에 등장 알림(`GameClient.FieldItemsAppeared`)을 보낸다. 줍기에는 알림이 없다. 타이머는 보내지 않는다.
> - **D. 종류:** 스케줄러에 `category`(Weapon / Item). ProtoField에 **아이템용 스케줄러를 하나 더** 붙였다(준비만, 위치·후보 비어 있음).
> - 요청 문서: UI `claude/FieldItemAppearUIRequest.md`, Pickup 연결(무기·Player 담당) `claude/FieldItemAppearPickupRequest.md`, Dissolve(이펙트 담당) `claude/FieldItemAppearEffectRequest.md`.
>
> **변경 (2026-12-26, 매치 담당):** **Ruler가 `ResetAll`을 부르는 때가 늘었다.** 재시작 때뿐 아니라 **카운트다운이 시작될 때마다(첫 판 포함)** 부른다(사용자 결정: "카운트다운 시작 = 매치 (재)시작"). 대기 중에 나온 무기는 없지만(스케줄러는 `InProgress`에서만 동작), 정리 흐름이 판마다 같아진다. Spawner와 스케줄러 코드는 바꾸지 않았다. 아래 "재시작 (`ResetAll`, 서버)".
>
> **변경 (2026-12-26, 씬 담당이 사용자 요청으로 적음):** **주기 생성을 별도 컴포넌트 `FieldItemSpawnScheduler`로 추가했다.** ProtoField는 이제 **시작 배치가 없다**(`spawnEntries`를 비움). 매치가 `InProgress`가 되면 스케줄러가 일정 간격으로 무기 Pickup을 낸다. Spawner에는 공개 메서드 `SpawnItem` 하나만 추가했다. Pickup Prefab 6종의 `Visual`에는 회전 연출 `PickupSpinner`를 붙였다. 아래 "주기 생성 (`FieldItemSpawnScheduler`)". 기획은 `WeaponDesign.md`의 "무기 스폰". **Play 모드 미확인.**

---

# 개요

- **목적:** 필드 아이템의 생성과 재사용을 한곳에서 맡는다. 매치 재시작 시 필드를 처음 배치로 되돌린다. (2026-12-26) 주기 생성은 `FieldItemSpawnScheduler`가 "언제, 어디에, 무엇을"을 정하고, 실제 생성은 이 Spawner가 한다.
- **책임 분리 (사용자 결정):** `GameMatchRuler`는 "언제 되돌릴지"만 정하고, "무엇을 어디에 생성할지"는 Spawner가 맡는다. 이후 내구도에 따른 주기적인 무기 생성도 이 Spawner에 추가한다. → **(2026-12-26 변경)** 주기 생성은 이 Spawner 안에 넣지 않고 별도 `FieldItemSpawnScheduler`로 만들었다. Spawner는 생성·풀링·반납만 맡는다(아래 설계 결정 "주기 생성은 별도 컴포넌트").
- **권한 구조:** 서버 권위. 생성, 반납, Pool 관리는 서버만 한다. Client는 NGO의 Spawn/Despawn 메시지로 각자 생성·파괴한다. 스케줄러도 서버에서만 동작한다.
- **파일:** `Assets/Scripts/GameSystem/Claude/FieldItemSpawner.cs`, namespace `ClaudeScript`. 본 게임에서도 쓸 예정이라 `Test` 폴더 밖에 둔다. (2026-12-26) 같은 폴더에 `FieldItemSpawnScheduler.cs`, `PickupSpinner.cs`(namespace `ClaudeScript`)를 추가했다.
- **담당:** `GameMatchRuler`와 연계되므로 Ruler 담당이 맡는다(사용자 결정). 주기 생성(2026-12-26)은 씬 담당이 사용자 요청으로 만들었고, 이후 작업은 사용자가 정한 담당이 맡는다.
- **관련 문서:** 재시작 흐름은 `GameMatchRuler.md`, 무기 Pickup과 상호작용은 `InteractionSystem.md`, 무기 장착은 `WeaponSystem.md`, Title → ProtoField 입장 흐름은 `EntrySystem.md`, Player 리팩토링(새 이름)은 `claude/PlayerRefactor.md`, 무기 스폰 기획은 `WeaponDesign.md`의 "무기 스폰", 줍기 모델은 `claude/WeaponModel.md`에 기록되어 있다.

---

# 구조

## 구성요소

| 구성 | 위치/파일 | 역할 |
|---|---|---|
| `FieldItemSpawner` | `Assets/Scripts/GameSystem/Claude/FieldItemSpawner.cs` (`NetworkBehaviour`) | 생성 위치(마커)마다 Prefab을 생성한다. Prefab별 서버 Pool, 처음 배치, `ResetAll`, `Release`. (2026-12-26) 외부에서 하나를 생성하는 `SpawnItem(prefab, point)`. (2026-12-26 밤) 선택 인자 `beforeSpawn`(Spawn 직전에 부를 함수) 추가. 여기서 정한 NetworkVariable 값이 Spawn 메시지에 함께 담긴다 |
| `IFieldItem` | 같은 파일 (인터페이스) | 필드 아이템이 구현한다. `SetReleaseHandler(Action<NetworkObject>)`. Spawner가 꺼낼 때 반납 함수를 넘겨준다 |
| `FieldItemSpawnScheduler` (2026-12-26) | `Assets/Scripts/GameSystem/Claude/FieldItemSpawnScheduler.cs` (`NetworkBehaviour`, Spawner와 같은 GameObject에 붙여 그 `NetworkObject`를 같이 쓴다) | 매치 `InProgress` 동안 일정 간격으로 SpawnPoint(누적 float)를 쌓고, 정수 부분만큼 빈 스폰 위치에 아이템을 낸다. 생성은 Spawner의 `SpawnItem`을 부른다. Ruler의 `State`는 읽기만 한다 |
| `PickupSpinner` (2026-12-26) | `Assets/Scripts/GameSystem/Claude/PickupSpinner.cs` (`MonoBehaviour`, Pickup Prefab의 `Visual`) | 모델이 기울어진 채 수직축(Y)을 기준으로 계속 도는 시각 연출. 네트워크·게임 상태와 무관하다 |
| `FieldItemAppear` (2026-12-26 밤) | `Assets/Scripts/GameSystem/Claude/FieldItemAppear.cs` (`NetworkBehaviour`, Pickup Prefab의 **루트**) | 등장이 끝나는 서버 시각(`readyTime`)을 동기화한다. `IsReady`(주울 수 있는지), `AppearProgress`(0 → 1), `AppearDuration`(Inspector `appearDuration`, 기본 1초), `AppearStarted(남은 초)` 이벤트, `ReadyTime`, 서버 `ArmAppear()`(Spawn 직전에 부름). 서버 `OnNetworkSpawn`에서 `ArmAppear`가 있었으면 등장 시각을, 없으면 0을 넣는다(Pool 재사용 때 이전 값도 여기서 지워진다). **Prefab에 붙이는 일은 무기·Player 담당에게 요청 중** |
| `FieldItemAppearInfo` (2026-12-26 밤) | `Assets/Scripts/GameSystem/Claude/FieldItemAppearInfo.cs` | `enum FieldItemCategory { Weapon, Item }`, 등장 알림 데이터 `FieldItemAppearInfo(Category, AppearedCount, FieldTotal)` |
| `GameClient` (수정, 2026-12-26 밤) | `Assets/Scripts/GameSystem/Claude/Client/GameClient.cs` | 등장 알림 이벤트 `FieldItemsAppeared(FieldItemAppearInfo)`와 `NotifyFieldItemsAppeared`. 로그 `[Field] 등장: Weapon +1 (field 2)` |
| `WeaponPickup` (수정) | `Assets/Scripts/GameSystem/Claude/Interaction/WeaponPickup.cs` (리팩토링 3단계에서 Test 폴더 밖으로 옮김, GUID 유지) | `IFieldItem` 구현. 주우면 반납 함수로 Spawner에 돌려준다(`InteractionSystem.md`). `stayAfterPickup`이 켜져 있으면 반납하지 않는다(아래 "테스트 Pickup"). 주기 생성 작업에서는 바꾸지 않았다 |
| `GameMatchRuler` (수정) | `Assets/Scripts/GameSystem/Claude/GameMatchRuler.cs` | `ResetPlayersAndField()`에서 `fieldItemSpawner.ResetAll()` 호출. 카운트다운이 시작될 때마다(첫 판 포함)와 인원 부족으로 대기에 돌아갈 때 불린다(2026-12-26, 이전에는 재시작 때만). 주기 생성 작업에서는 바꾸지 않았다 |
| `PlayerInteraction` (수정) | `Assets/Scripts/Player/Claude/PlayerInteraction.cs` (namespace `ClaudeScript`, 리팩토링 1단계에서 옮김) | 꺼져 있거나 Spawn 상태가 아닌 대상을 후보에서 제외(아래 "Pool과 상호작용 후보"). 이 처리는 새 위치에도 그대로 옮겨졌다. 원본 프로토타입의 `PlayerInteraction`(`ClaudeTest`)은 지워졌다 |

## Inspector 설정

| 필드 | 내용 |
|---|---|
| `spawnEntries` | 생성 항목 목록. 항목마다 `point`(생성 위치와 회전, Transform)와 `prefab`(생성할 Prefab). **ProtoField는 2026-12-26부터 비어 있다**(시작 배치 없음) |

- `prefab`은 `NetworkObject`가 있고 NetworkManager의 Prefab 목록(`Assets/DefaultNetworkPrefabs.asset`)에 등록된 Prefab이어야 한다. 등록되지 않으면 Client가 생성하지 못한다.
- Prefab 안에 `NetworkObject`가 중첩되면 안 된다. 동적으로 Spawn하는 오브젝트의 중첩 NetworkObject는 NGO가 동기화하지 않는다. 현재 `BatPickup`, `HeavyBatPickup`은 루트에 하나씩만 있다.
- **Pickup Prefab (리팩토링):** `BatPickup`, `HeavyBatPickup`은 `Assets/Prefabs/Claude/Pickup/`에 있다(Test 폴더에서 옮김, GUID 유지라 `spawnEntries`와 `DefaultNetworkPrefabs` 연결은 그대로). `weaponPrefab`은 새 무기 Prefab `BatWeapon`, `HeavyBatWeapon`(`Assets/Prefabs/Claude/Weapon/`)을 가리킨다. Spawner는 Pickup Prefab만 다루므로 Spawner 쪽 설정은 바뀌지 않았다(`claude/PlayerRefactor.md`).
- **무기 Pickup 추가 (2026-12-25, 무기/Player 담당):** `StonePickup`, `HammerPickup`, `LaserHelmetPickup`, `GlovePickup`이 같은 폴더에 있다. 모두 `DefaultNetworkPrefabs`에 등록되어 있다(2026-12-26 다시 확인).

### `FieldItemSpawnScheduler` (2026-12-26)

| 필드 | ProtoField 값 | 내용 |
|---|---|---|
| `fieldItemSpawner` | 같은 오브젝트의 `FieldItemSpawner` | 생성과 Pool을 맡길 Spawner |
| `matchRuler` | ProtoField의 `GameMatchRuler` | `State`를 읽어 `InProgress`일 때만 동작한다. 비어 있으면 서버가 시작된 직후부터 동작한다(테스트 Scene용) |
| `category` (2026-12-26 밤) | `Weapon` | 아이템 종류. 등장 알림에 함께 보낸다 |
| `firstSpawnDelay` (2026-12-26 밤) | 10 | 초. `InProgress` 시작부터 첫 울림까지 (사용자 결정: 첫 스폰은 무조건 10초 뒤) |
| `intervalMin` / `intervalMax` (2026-12-26 밤) | 10 / 20 | 초. 그다음 울림 간격. 울릴 때마다 이 사이에서 랜덤 (사용자 결정) |
| `maxOnField` (2026-12-27) | **6** (아이템용 0) | **필드 상한.** 이 스케줄러가 필드에 동시에 둘 수 있는 최대 수. **스폰 지점 수와 다른 값이다**(사용자 결정: "스폰 지점 수 != 필드 상한"). 0 = 상한 없음(지점 수만큼) |
| (이전) `spawnInterval` | 30 | 고정 간격(테스트 값). 2026-12-26 밤에 위 세 값으로 바꾸고 지웠다 |
| `spawnPointPerTick` | 1.3 | 한 번 울릴 때 SpawnPoint에 더하는 값. 소수 셋째 자리까지만 의미가 있다 |
| `spawnPointCap` | 3 | 모든 연산 뒤 `%` 하는 값. SpawnPoint는 이 값 미만이라 한 번에 최대 2개이다 |
| `spawnLocations` | `SpawnPoint_BatPickup`, `SpawnPoint_HeavyBatPickup` | 아이템이 놓일 위치와 회전(Transform). 위치마다 최대 1개 |
| `candidates` | `BatPickup`, `GlovePickup`, `HammerPickup`, `LaserHelmetPickup`, `StonePickup` | 후보 Prefab **5종**. 균등 랜덤으로 고른다. 처음에는 6종 전부(사용자 결정)였으나 **헤비배트는 쓰지 않는 무기라 뺐다**(사용자 결정, 2026-12-26, 매치 담당이 ProtoField 저장) |

- 후보 Prefab도 `spawnEntries`와 같은 조건(NetworkObject, `DefaultNetworkPrefabs` 등록, 중첩 NetworkObject 없음)을 따른다.
- SpawnPoint(누적 float)는 실행 중 값이라 Inspector에 없다(코드의 `spawnPoint` 필드). 이름이 같은 위치 마커(`SpawnPoint_*`)와 다르다. 코드에서는 위치를 `spawnLocations`라고 부른다.
- **아이템용 스케줄러 (2026-12-26 밤 준비, 2026-12-27 사용 시작):** 같은 `FieldItemSpawner` 오브젝트의 두 번째 `FieldItemSpawnScheduler`(`category` `Item`). **(2026-12-27) 아이템 3종을 넣었다**(`claude/ItemSystem.md`).
  - `spawnLocations`: `ItemSpawnPoint_1` (-1.49, 1, -2.69), `ItemSpawnPoint_2` (1.51, 1, -2.69). `FieldItemSpawner` 오브젝트의 자식이다. 무기 지점과 공유하지 않는다.
  - `candidates`: `HealItemPickup`, `PowerItemPickup`, `ShieldItemPickup` (`Assets/Prefabs/Claude/Pickup/Item/`).
  - 간격 (사용자 결정): `firstSpawnDelay` 35, `intervalMin` = `intervalMax` = 35 (첫 스폰 라운드 시작 35초 뒤, 그다음도 매번 정확히 35초).
  - `maxOnField` 2 (테스트 값). +1.3, 상한 3은 무기와 같다.

### `PickupSpinner` (2026-12-26)

| 필드 | 값 | 내용 |
|---|---|---|
| `tiltEuler` | `BatPickup`, `HeavyBatPickup` (0, 0, 60) / 나머지 4종 (0, 0, 45) | 눕힌 기울기. 모델의 길쭉한 방향에 맞춰 조정한다 |
| `spinSpeed` | 90 | 초당 회전 각도 |

- 6종 모두 `Visual`에 붙였다. Prefab의 `Visual` 회전도 `tiltEuler`와 같은 값으로 저장해 편집 화면에서 기울어진 모습으로 보이게 했다(실행 중에는 Spinner가 덮어쓴다). 이전 회전은 배트·헤비배트 (0, 0, 90), 나머지 (0, 0, 0)이었다.

## 서버 전용 데이터

| 데이터 | 내용 |
|---|---|
| `pool` (`Dictionary<GameObject, Stack<NetworkObject>>`) | Prefab별로 쉬고 있는(반납된) 인스턴스 |
| `prefabOf` (`Dictionary<NetworkObject, GameObject>`) | 인스턴스 → 원본 Prefab |
| `activeItems` (`HashSet<NetworkObject>`) | 지금 필드에 나와 있는 인스턴스 |

스케줄러 (2026-12-26):

| 데이터 | 내용 |
|---|---|
| `spawnPoint` (`float`) | 누적 SpawnPoint. 매치가 `InProgress`가 아니면 0 |
| `timer` (`float`) | 다음 울림까지 흐른 시간 |
| `currentDelay` (`float`, 2026-12-26 밤) | 이번 울림까지의 간격. 처음 `firstSpawnDelay`, 울릴 때마다 `intervalMin` ~ `intervalMax` 랜덤 |
| `occupants` (`List<NetworkObject>`) | 스폰 위치별로 마지막에 놓은 인스턴스. 위치가 비었는지 판단한다 |
| `occupantIds` (`List<ulong>`, 2026-12-26 밤) | 그 인스턴스를 놓을 때의 `NetworkObjectId`. 위치 점유 판정에 쓴다 |
| `pending` (2026-12-26 밤) | 등장 중인 아이템(인스턴스, ID, 등장이 끝나는 서버 시각). 끝나면 묶어서 알린다 |

## Scene 배치

```
FieldItemSpawner (Root) : NetworkObject, FieldItemSpawner, FieldItemSpawnScheduler × 2 (ProtoField: Weapon, Item)
├─ ItemSpawnPoint_1           : Transform만, 위치 (-1.49, 1, -2.69)  (아이템, 2026-12-27)
├─ ItemSpawnPoint_2           : Transform만, 위치 (1.51, 1, -2.69)   (아이템, 2026-12-27)
├─ SpawnPoint_BatPickup       : Transform만, 위치 (-1.49, 1, 2.69) → BatPickup
└─ SpawnPoint_HeavyBatPickup  : Transform만, 위치 (1.51, 1, 2.69)  → HeavyBatPickup
```

### ProtoField (매치 테스트 Scene)

- 위와 같은 구성의 `FieldItemSpawner` 오브젝트를 새로 만들었다. 마커 위치는 SampleScene과 같다.
- ProtoField의 `GameMatchRuler`의 `fieldItemSpawner`에 연결했다. 재시작 시 Ruler가 `ResetAll()`을 호출한다.
- Spawner `NetworkObject`의 `GlobalObjectIdHash`는 1676235610이다.
- Scene 구성과 입장 흐름은 `EntrySystem.md`를 참고한다.
- **(2026-12-26) 시작 배치 없음:** `spawnEntries`를 비웠다(이전 2개: `BatPickup`, `HeavyBatPickup`). 두 마커는 `FieldItemSpawnScheduler`의 `spawnLocations`로 쓴다. 위 그림의 `→ BatPickup` 등은 이전 연결이며, 지금은 두 위치 모두 후보 5종(헤비배트 제외) 중 아무 무기나 나온다. 마커 이름은 바꾸지 않았다.
- 스케줄러를 붙인 뒤 Spawner `NetworkObject`의 `GlobalObjectIdHash`는 다시 확인하지 않았다. → **(2026-12-26 밤) 아이템용 스케줄러를 붙이고 저장한 뒤 다시 확인했다. 1676235610 그대로이다.**

### SampleScene (Player 기능 테스트 Scene)

- **지금 (2026-12-25): `FieldItemSpawner`가 없다.** 사용자 요청으로 Spawner 오브젝트(마커 6개: 배트, 헤비배트, 돌멩이, 망치, 레이저 헬멧, 글러브)를 지우고, 같은 위치·회전에 테스트 Pickup 6개를 Scene에 직접 놓았다(아래 "테스트 Pickup"). 무기를 여러 번 바꿔 보며 확인하기 위해서이다. 지우기 전에 Scene에서 Spawner를 참조하는 곳이 없는지 확인했다(SampleScene에는 `GameMatchRuler`가 없다). 사용자가 Play 모드에서 확인했다(2026-12-25).
- 바꾸기 전 SampleScene은 프로젝트 폴더의 백업 폴더에 백업했다.
- **이전 (참고):** Scene에 직접 놓여 있던 `BatPickup`, `HeavyBatPickup` 인스턴스를 같은 위치·회전의 마커로 바꿔 Spawner를 두었다(Spawner `GlobalObjectIdHash` 1991572955). 이후 `GameMatchRuler`를 제거하면서 Spawner만 남겼고(사용자 결정, "FieldItemSpawner만 유지"), 무기를 추가할 때마다 마커를 늘렸다. Ruler가 없어 주운 Pickup은 자동으로 복구되지 않았다.
- (2026-12-26) 주기 생성 작업에서 SampleScene은 바꾸지 않았다. 테스트 Pickup도 같은 Prefab이라 `PickupSpinner` 회전 연출이 함께 적용된다.

### 테스트 Pickup (SampleScene, 2026-12-25)

```
TestWeaponRack (Root) : Transform만 (NetworkObject 아님)
├─ BatPickup          (-1.49, 1, 2.69)
├─ HeavyBatPickup     (1.51, 1, 2.69)
├─ StonePickup        (4.51, 1, 2.69)
├─ HammerPickup       (7.51, 1, 2.69)
├─ LaserHelmetPickup  (10.51, 1, 2.69)
└─ GlovePickup        (13.51, 1, 2.69)
```

- 기존 Pickup Prefab을 Scene에 그대로 놓고, 인스턴스에서만 `WeaponPickup.stayAfterPickup`을 켰다. Prefab의 기본값은 꺼짐이다.
- **`stayAfterPickup`:** 켜면 주워도 반납하지도 Despawn하지도 않는다. 같은 Pickup을 몇 번이든 다시 주울 수 있다. 같은 무기를 다시 주우면 탄과 내구도가 처음 값으로 돌아온다.
- Scene에 놓은(in-scene placed) NetworkObject라 Spawner를 거치지 않는다. 반납 함수가 없으므로 Spawner와 관계없다.
- 맨손 Pickup은 두지 않았다(사용자 결정).

---

# 흐름

## 꺼내기 (`Get`, 서버)

1. 해당 Prefab의 Pool에 쉬고 있는 인스턴스가 있으면 꺼낸다(파괴된 인스턴스는 건너뜀). 마커 위치·회전으로 옮기고 오브젝트를 켠다.
2. 없으면 `Instantiate`로 새로 만들고 원본 Prefab을 기록한다. `NetworkObject`가 없으면 경고 후 생성하지 않는다.
3. 인스턴스의 모든 `IFieldItem`에 반납 함수(`Release`)를 넘긴다.
4. `Spawn(true)`로 모든 Client에 생성한다. 필드 목록(`activeItems`)에 넣는다.

- (2026-12-26) `SpawnItem(prefab, point)`는 서버에서 `prefab`과 `point`가 있으면 `Get(prefab, point.position, point.rotation)`을 부르고 그 인스턴스를 돌려준다. 스케줄러가 쓴다.

## 반납 (`Release`, 서버)

1. 필드 목록에 없는 인스턴스면 무시한다(두 번 반납 방지).
2. `Despawn(false)`: 서버 인스턴스는 파괴하지 않고 남긴다. Client 쪽 복사본은 NGO가 파괴한다.
3. 오브젝트를 끈다. 서버에서 보이거나 트리거로 남지 않게 하기 위해서이다.
4. 원본 Prefab의 Pool에 넣는다.

## 처음 배치 (서버)

- **ProtoField에 Client와 함께 입장할 때:** 접속한 Client가 있는 상태(Host 포함 2명 이상)로 Scene이 로드되면, `OnNetworkSpawn`에서 바로 꺼내지 않고 Host 자신의 `LoadComplete`(Client에 로드 이벤트를 보낸 뒤)에서 꺼낸다. 바로 꺼내면 아직 Title에 있는 Client가 생성 메시지를 Title Scene에서 받아 Scene 전환 때 잃는다(코드 검토에서 발견, `EntrySystem.md`의 "Scene 로드 중 생성을 미룬다"). 수정 후 함께 입장했을 때 두 Pickup이 Host와 Client 화면 모두에 보이는 것을 사용자가 확인했다.
- 그 외(접속한 Client가 Host뿐)에는 Spawner의 `OnNetworkSpawn`(서버)에서 모든 `spawnEntries`를 꺼낸다. Host 시작 시 Scene 배치 NetworkObject를 Spawn하는 과정(`ServerSpawnSceneObjectsOnStartSweep`)에서 실행되며, NGO는 목록을 미리 모은 뒤 Spawn하므로 새로 만든 아이템이 두 번 처리되지 않는다(패키지 소스 확인).
- 나중에 접속한 Client는 접속 시점에 Spawn되어 있는 아이템을 받는다. 이미 주워진 아이템은 받지 않는다.
- **(2026-12-26) ProtoField:** `spawnEntries`가 비어 있어 처음 배치는 아무것도 꺼내지 않는다(위 지연 처리는 코드에 그대로 있다). 주기 생성은 `InProgress`부터라 두 Player가 모두 ProtoField에 들어온 뒤에만 일어나므로, Scene 로드 중 생성 문제와 관계없다.

## 주기 생성 (`FieldItemSpawnScheduler`, 서버, 2026-12-26)

기획(사용자 결정)은 `WeaponDesign.md`의 "무기 스폰"이다.

1. 서버 `Update`에서 `matchRuler.State`가 `InProgress`가 아니면 SpawnPoint와 타이머를 0으로, 다음 간격을 `firstSpawnDelay`로 되돌리고 위치 기록과 등장 대기 목록(`pending`)을 비운다. 등장 중이던 아이템의 알림은 보내지 않는다. 필드에 남은 아이템은 Ruler가 부르는 `ResetAll`이 정리한다. `matchRuler`가 비어 있으면 서버가 시작된 직후부터 동작한다.
2. `InProgress` 동안 타이머가 `currentDelay`에 닿으면 한 번 울리고, 다음 간격을 `intervalMin` ~ `intervalMax`에서 랜덤으로 정한다. 그래서 매치 시작 직후 필드는 비어 있고, 첫 스폰은 `firstSpawnDelay`(10초) 뒤, 그다음은 10~20초마다이다(2026-12-26 밤, 이전에는 30초 고정).
   - 위치나 후보가 비어 있는 스케줄러(아이템용)는 경고를 한 번 남기고 울려도 아무것도 하지 않는다.
3. 울릴 때 SpawnPoint = (SpawnPoint + `spawnPointPerTick`) % `spawnPointCap`. 정수 부분 N을 읽는다.
4. **N, 비어 있는 스폰 위치 수, 필드 상한까지 남은 자리(`maxOnField` − 지금 필드 수) 중 가장 작은 수**만큼 소환한다(필드 상한은 2026-12-27 추가).
   - 스폰 지점은 여러 개이며, 이번에 낼 수만큼 빈 지점 중에서 고른다(사용자 설명). 지점 수와 필드 상한은 따로 정한다. 예: 지점 10곳, 상한 6이면 필드에 6개가 있는 동안은 빈 지점이 있어도 나오지 않는다.
   - 위치: 비어 있는 위치 중에서 서로 다른 곳을 균등 랜덤으로 고른다. 무기가 있는 위치에는 나오지 않는다.
   - 무기: 후보 중에서 균등 랜덤으로 고른다. 소환할 때마다 따로 고르므로 같은 무기가 겹쳐 나올 수 있다.
   - 생성: `fieldItemSpawner.SpawnItem(prefab, location)`. 돌아온 인스턴스와 그 `NetworkObjectId`를 그 위치에 기록한다.
   - **등장 (2026-12-26 밤):** `SpawnItem`의 `beforeSpawn`으로 Spawn 직전에 `FieldItemAppear.ArmAppear()`를 부른다. Pickup의 서버 `OnNetworkSpawn`이 등장이 끝나는 시각을 정하고, 이 값이 Spawn 메시지에 담겨 모든 화면이 처음부터 등장 중인 상태로 받는다(보이지만 주울 수 없음). 끝나는 시각(`ReadyTime`)을 `pending`에 넣는다. 컴포넌트가 없으면 끝나는 시각 = 지금이다.
   - **같은 인스턴스의 이전 기록 지우기 (2026-12-26 밤, 코드 검토 반영):** Spawn에 성공하면 그 인스턴스를 가리키던 다른 위치 기록과 대기 알림을 지운다(`ForgetInstance`). NGO는 Despawn된 ID를 120초 뒤 재활용하므로, Pool이 같은 인스턴스를 다른 위치에 다시 꺼내면서 같은 ID를 받으면 이전 위치가 계속 차 있는 것으로 보일 수 있었다.
5. SpawnPoint = (SpawnPoint − 실제로 소환한 수) % `spawnPointCap`. 빈 위치나 필드 상한 때문에 덜 소환하면 덜 뺀다.
6. 로그 `[FieldItemSpawnScheduler] FieldItemSpawner (Weapon): SpawnPoint 1.6 -> 요청 1개, 빈 위치 2곳, 필드 0/6, 소환 1개, 남은 값 0.6, 다음 울림 14.2초 뒤`. 후보가 모두 비어 있으면 경고를 한 번 남기고 소환하지 않는다.
7. **등장 알림 (2026-12-26 밤, 사용자 결정):** 서버 `Update`가 매 프레임 `pending`을 보고, 등장이 끝난(주울 수 있게 된) 아이템을 모아 한 번에 `ItemsAppearedRpc(종류, 등장한 수, 필드 총 수)`를 모든 Client(Host 포함)에 보낸다. 받은 쪽은 `GameClient.NotifyFieldItemsAppeared` → `FieldItemsAppeared` 이벤트. 필드 총 수는 이 스케줄러가 놓은 아이템 중 지금 필드에 있는 수(등장 중인 것 포함)이다. 그사이 사라진 아이템은 알림 없이 목록에서 뺀다. 로그 `... (Weapon): 등장 1개, 필드 총 2개`. **줍기에는 알림이 없다. 타이머 값은 보내지 않는다.** UI 연결은 `claude/FieldItemAppearUIRequest.md`.
8. 아이템은 주울 때까지 남는다(자동 소멸 없음). 주우면 기존대로 Spawner의 Pool로 반납되고, 그 위치는 다음 울림부터 다시 쓸 수 있다.

**사용자 예시와 같은 값 (시작 0, 증가 1.3, 상한 3, 빈 위치가 충분할 때):**

| 울림 | 더한 뒤 | 소환 | 남은 값 |
|---|---|---|---|
| 1 | 1.3 | 1 | 0.3 |
| 2 | 1.6 | 1 | 0.6 |
| 3 | 1.9 | 1 | 0.9 |
| 4 | 2.2 | 2 | 0.2 |
| 5 | 1.5 | 1 | 0.5 |

**위치가 비었는지 (`IsFree`, 2026-12-26 밤 변경):** 기록한 인스턴스가 없거나, Spawn 상태가 아니거나, 꺼져 있거나, **지금 `NetworkObjectId`가 놓을 때 기록한 ID와 다르면** 비어 있다고 본다. 마지막 조건은 Pool이 반납된 인스턴스를 다른 위치에 다시 꺼내 쓴 경우를 거른다(NGO는 Spawn할 때마다 새 ID를 준다). 이전의 0.2 m 거리 조건은 지웠다(아래 설계 결정 "위치 점유는 NetworkObjectId로 판정").

## 재시작 (`ResetAll`, 서버)

`GameMatchRuler.ResetPlayersAndField()`가 Player의 HP·무기·위치 초기화 다음에 호출한다. 부르는 때(2026-12-26 갱신):

- **카운트다운이 시작될 때마다** (첫 판 포함, 재시작 포함). 사용자 결정 "카운트다운 시작 = 매치 (재)시작"
- **재시작 때 인원이 부족해 대기로 돌아갈 때**
- 첫 판 카운트다운에서 처음 배치보다 먼저 불리는 일은 없다. 2명이 준비 완료되려면 Client의 초기화 RPC 왕복이 필요해, Host의 `LoadComplete`(처음 배치)가 항상 먼저 끝난다(`GameMatchRuler.md`의 "3-2"의 1).

1. 필드에 남아 있는 아이템을 모두 반납한다.
2. 모든 `spawnEntries`를 다시 꺼낸다.
3. 로그 `[FieldItemSpawner] 처음 배치로 되돌렸습니다. (N개)`를 남긴다.

- (2026-12-26) ProtoField는 `spawnEntries`가 비어 있어 2에서 아무것도 꺼내지 않는다. 필드를 비우기만 하며 로그는 `(0개)`이다. 스케줄러는 `InProgress`를 벗어난 동안 SpawnPoint를 0으로 두므로, 다음 `InProgress`부터 처음 상태로 다시 시작한다.
- (2026-12-26) 판마다 `Ended`(3초) → `Countdown`(3초, 이때 `ResetAll`) → `InProgress` 순서이다. 필드는 `Ended` 동안에는 남아 있다가 카운트다운이 시작될 때 비워진다.

## 정리 (`OnNetworkDespawn`)

필드에 나와 있는 인스턴스는 NGO가 정리한다. Pool에서 쉬고 있는 인스턴스만 직접 파괴하고 목록을 비운다. (2026-12-26) 스케줄러도 Despawn 때 SpawnPoint, 타이머, 위치 기록을 비운다.

## 서버와 Client에서 일어나는 일

| 서버 (Spawner) | Client (NGO 자동 처리) |
|---|---|
| 마커 위치에 `Spawn()` | Spawn 메시지를 받아 같은 Prefab을 생성한다. 위치·회전도 메시지에 같이 온다 |
| 주웠을 때 `Despawn(false)` + 끄기 + Pool에 보관 | 자기 쪽 복사본을 파괴한다 |
| 재시작 때 같은 인스턴스를 다시 `Spawn()` | 새 Spawn 메시지를 받아 다시 생성한다 |
| (2026-12-26) 스케줄러가 울릴 때 `SpawnItem` → `Spawn()` | 위와 같다. 회전 연출(`PickupSpinner`)은 각 화면이 따로 계산한다 |

---

# 설계 결정

## 서버 쪽 Pool만 둔다 (사용자 결정, A안)

- Client 쪽 복사본까지 재사용하려면 NGO의 `INetworkPrefabInstanceHandler`를 서버와 모든 Client에 Prefab마다 등록해야 한다. 그러면 NGO가 생성·파괴 대신 Handler를 호출한다.
- 지금은 아이템이 2개이고 재시작과 줍기 때만 생성되므로 Client의 생성·파괴 비용이 문제가 되지 않는다. 그래서 서버 Pool만 두었다.
- 내구도에 따른 주기적인 생성으로 빈도가 높아지면 Handler를 추가한다. Spawner의 꺼내기·반납 구조는 그대로 두고 Handler만 등록하면 된다("확장 시 고려사항").
- (2026-12-26) 주기 생성이 생겼지만 30초 간격, 필드에 최대 2개라 아직 Handler가 필요할 만큼 잦지 않다.

## Client 쪽 Pool을 직접 RPC로 만들지 않는다

사용자가 "Client에도 Pool을 두고 서버가 SpawnRpc를 보내는 방식"을 물었고, 아래 이유로 택하지 않았다.

- 상호작용은 대상을 `NetworkObjectReference`로 서버에 보낸다. Client 쪽이 RPC로 켜는 일반 오브젝트면 서버와 같은 대상을 가리킬 수 없어 상호작용 흐름을 고쳐야 한다.
- RPC는 한 번 보내는 이벤트라 늦게 접속한 Client에게 현재 배치가 전달되지 않는다.
- 생성/파괴 메시지, 늦은 접속 동기화, 오브젝트 ID 대응을 다시 만들게 된다. 같은 아이디어를 NGO가 `INetworkPrefabInstanceHandler`로 제공한다(서버 `Spawn()`이 생성 메시지 역할, Client Handler가 자기 Pool에서 꺼냄).

## 아이템은 Spawner 타입을 모른다 (`IFieldItem`)

Spawner가 꺼낼 때 반납 함수를 아이템에 넘기고, 아이템은 그 함수만 호출한다. 그래서 `WeaponPickup`은 Spawner 클래스를 참조하지 않는다. 반납 함수가 없으면(Spawner 없이 Scene에 직접 놓은 경우) 지금처럼 `Despawn(true)`로 파괴하므로 테스트 배치도 계속 쓸 수 있다. `stayAfterPickup`이 켜져 있으면 반납도 파괴도 하지 않는다(SampleScene 테스트 Pickup).

## Pool 클래스를 따로 만들지 않는다

지금 Pool을 쓰는 곳은 이 Spawner 하나라 Spawner 안에 둔다. 다른 곳에서도 Pool이 필요해지면 그때 분리한다.

## Ruler가 직접 호출한다

필드 복구는 재시작 순서(HP·무기 초기화 → 필드 복구 → 상태 변경) 안에서 일어나야 하므로, Spawner가 상태 변화를 구독하지 않고 Ruler가 `ResetAll()`을 호출한다. Ruler의 Spawner 참조는 Inspector 참조이며 비어 있으면 건너뛴다. (2026-12-26) 이 순서는 `ResetPlayersAndField()`로 묶였고 카운트다운 시작마다 불린다. 순서(HP·무기·위치 → 필드 → 상태 변경)는 그대로이다.

## 주기 생성은 별도 컴포넌트 (2026-12-26)

- **이전 계획:** "주기적인 생성도 이 Spawner에 추가한다"였다.
- **바꾼 이유:** "언제, 어디에, 무엇을 낼지"는 맵마다 다른 정책이고, 생성·풀링·반납은 공통 기능이다. 둘을 나눠 한쪽을 바꿔도 다른 쪽에 영향이 없게 했다. Spawner에는 공개 메서드 `SpawnItem` 하나만 더했고 기존 `spawnEntries` 시작 배치, `ResetAll`, `Release`는 그대로이다.
- **다른 아이템 (예정):** 회복, 공격력 증가처럼 옵션이 붙은 아이템을 생각 중이다(사용자). 스케줄러를 하나 더 두면 SpawnPoint, 간격, 증가량, 스폰 위치, 후보를 따로 가진다. 무기와 같은 속도로 내도 되면 후보 목록에 함께 넣으면 된다. 인터페이스나 상속은 만들지 않았다. 실제 아이템이 생길 때 필요한 것이 보이면 그때 확장한다.
- **Ruler와의 관계:** Ruler 코드는 바꾸지 않았다. 스케줄러가 Ruler의 `State`를 매 프레임 읽어 `InProgress`일 때만 동작한다. 필드 정리는 지금처럼 Ruler가 `ResetAll`로 한다.
- **같은 GameObject:** Spawner의 `NetworkObject`를 같이 써서 새 NetworkObject를 만들지 않았다.

## SpawnPoint 규칙 (사용자 결정, 2026-12-26)

- 한 번 울릴 때 1.3을 더하고, 정수 부분만큼 소환한 뒤 소환한 수만큼 뺀다. 같은 무기 중복 가능, 위치마다 1개, 주울 때까지 남는다.
- **상한:** "누적 상한 3, 매 연산마다 % 3으로 강제로 막는다"(사용자 결정). 그래서 한 번에 최대 2개이다. 필드가 가득 차 소환하지 못하는 동안 값이 3을 넘으면 감겨서 일부가 사라진다. 의도한 동작이다.
- **float 오차:** 2.0이 1.9999999로 저장되면 정수 부분이 1로 틀린다. 매 연산 뒤 소수 셋째 자리로 반올림한다(`AdvanceSpawnPoint`). 그래서 `spawnPointPerTick`은 소수 셋째 자리까지만 의미가 있다.

## 위치 점유는 NetworkObjectId로 판정 (2026-12-26 밤 변경, 사용자 승인)

- **문제:** Pool은 같은 Prefab의 인스턴스를 재사용한다. 어떤 위치에서 주워 반납된 인스턴스가 다른 위치로 다시 꺼내지면, 첫 위치의 기록이 그 인스턴스를 계속 가리켜 "차 있음"으로 잘못 보인다.
- **이전 방식 (2026-12-26, 씬 담당):** 기록한 인스턴스가 그 위치에서 0.2 m 안에 있을 때만 차 있다고 봤다. 거리 값에 기대는 우회라, 아이템이 움직이거나(떨어짐, 밀림) 마커를 가깝게 두면 틀린다.
- **지금 방식:** Spawn할 때 받은 `NetworkObjectId`를 위치별로 기록하고, 같은 인스턴스라도 ID가 바뀌었으면(다시 Spawn됨) 그 위치의 아이템이 아니라고 본다. NGO는 `Despawn(false)` 후 다시 `Spawn()`하면 새 ID를 준다(위 "확인된 사항 (코드)").
- **ID 재활용 보완 (코드 검토에서 발견):** NGO는 Despawn된 ID를 120초(`NetworkIdRecycleDelay`) 뒤 다시 나눠 준다(NGO 2.14 `NetworkSpawnManager`). 같은 인스턴스가 같은 ID를 다시 받으면 ID 비교만으로는 틀린다. 그래서 Spawn할 때 그 인스턴스를 가리키던 다른 위치 기록을 함께 지운다.
- **더 단순한 대안 (검토 의견, 지금은 택하지 않음):** Spawner의 `Release`에서 반납 이벤트를 받아 위치 기록을 비우면 ID 비교 자체가 필요 없다. Spawner에 이벤트를 더해야 해서 이번에는 하지 않았다. 위치 판정에 다시 문제가 생기면 이 방식으로 바꾼다.
- Spawner에 반납 이벤트를 새로 만드는 방법도 있지만, Spawner를 더 고쳐야 해서 택하지 않았다.
- 스케줄러끼리 같은 스폰 위치를 쓰지 않는 것을 전제로 한다.

## 등장 연출 동안 보이지만 주울 수 없다 (2026-12-26 밤, 사용자 결정)

- **사용자 구상:** 생성 이펙트는 Dissolve(연기처럼 생겨나는 효과). 이펙트를 보여 주려면 Pickup이 보여야 하므로 "보이되 주울 수만 없게" 한다.
- **원격 Client에서 튀지 않게 (코드 검토에서 발견):** 처음에는 Spawn 뒤에 등장 시각을 넣었다. 그러면 원격 Client가 먼저 "등장 시각 0"(다 보이고 주울 수 있음)인 Spawn 메시지를 받고, 1틱 + 왕복 지연 뒤에 등장이 시작되어 Dissolve가 "다 보임 → 사라졌다 다시 생성"처럼 튄다. 그래서 Spawn 직전에 준비(`ArmAppear`)하고 Pickup의 `OnNetworkSpawn`에서 값을 정해 Spawn 메시지에 담기게 바꿨다(NGO 2.14는 `OnNetworkSpawn` 뒤에 Spawn 메시지를 보낸다).
- **방식:** Pickup에 `FieldItemAppear`를 두고, 등장이 끝나는 서버 시각 하나만 동기화한다. 진행도는 각 화면이 NGO 서버 시간으로 계산한다(라운드 시간과 같은 방식, `GameMatchRuler.md`). 주울 수 있는지(`IsReady`)는 `WeaponPickup.CanInteract`가 확인한다(서버 검증이라 우회 불가).
- **검토한 다른 안:** 이펙트가 끝난 뒤 Spawn하는 방식(Pickup 수정 없음)도 있었지만, 연출 동안 Pickup이 보이지 않아 Dissolve를 쓸 수 없어 택하지 않았다.
- **책임:** 등장 길이(`appearDuration`)는 Pickup마다 다를 수 있어 컴포넌트에 둔다. Prefab에 붙이고 줍기 조건에 넣는 일은 Pickup Prefab 담당(무기·Player 담당), 연출은 이펙트 담당이 맡는다. 스케줄러는 "시작"과 "끝난 순간의 알림"만 맡는다.
- **알림 시점:** 연출이 끝나 주울 수 있게 된 순간(사용자 결정). 같은 순간에 끝난 것은 한 번에 묶는다.

## 회전 연출은 시각 전용 (`PickupSpinner`, 2026-12-26)

- 기획: "무기 모델이 사선으로 누운 채 빙글빙글 도는 형태로 존재한다"(사용자).
- `Visual`의 `localRotation`만 바꾼다(`수직축 회전 × tiltEuler`). `WeaponPickup`의 포커스 확대는 `localScale`, `InteractionPoint`는 위치라 영향이 없다.
- 각 화면이 `Time.time`으로 계산하며 동기화하지 않는다. 화면마다 각도가 다를 수 있지만 게임 상태가 아니라 문제가 없다. Pool에서 다시 꺼내도 그대로 동작한다.

## Pool과 상호작용 후보 (PlayerInteraction 수정)

- **문제 (서브 에이전트 검토에서 발견):** `PlayerInteraction`은 대상이 파괴되었는지만 보고 후보에서 뺐다. Pool은 아이템을 파괴하지 않고 끄는데, Unity는 오브젝트가 꺼질 때 `OnTriggerExit`를 보내지 않는다. 그래서 서버 쪽 후보 목록에 꺼진 Pickup이 남는다. 재시작으로 다시 켜지면, 그사이 범위 밖으로 나간 Player도 범위 안으로 처리되어 서버 범위 검증이 빠진다. Host는 활성화 표시도 이 서버 목록으로 정하므로 멀리서도 주울 수 있게 된다. 원격 Client 화면은 복사본이 매번 새로 생성되어 영향이 없다.
- **수정 (사용자 승인, Ruler 담당이 맡음):** `PlayerInteraction.IsAlive`가 오브젝트가 꺼져 있거나(`activeInHierarchy` false) NetworkObject가 Spawn 상태가 아니면(`IsSpawned` false) 살아 있지 않은 것으로 본다. 기존 정리 단계(`RemoveDeadCandidates`)가 후보에서 뺀다.
- **택하지 않은 방법:** 끄기 전에 아이템을 멀리 옮겨 `OnTriggerExit`를 일으키는 방법은 물리 이벤트 타이밍에 기대는 우회라 택하지 않았다.
- 다시 켜질 때 Player가 범위 안에 있으면 `OnTriggerEnter`가 다시 와서 후보에 들어간다. 중복은 기존 `Contains` 검사로 막힌다.

---

# 확인된 사항 (Play 모드)

SampleScene에서 Host + Client(Multiplayer Play Mode)로 사용자가 확인했다.

- 처음 배치(두 Pickup)가 Host와 Client 화면 모두에 보인다.
- 한쪽이 주우면 양쪽 화면에서 사라진다.
- 매치 재시작 시 로그 `[FieldItemSpawner] 처음 배치로 되돌렸습니다. (2개)`가 출력되고 다시 나타난다.
- 재시작 후 범위 밖에서는 Pickup이 활성화되지 않는다. `PlayerInteraction.IsAlive` 수정(꺼진 대상 제외)이 의도대로 동작한다.
- 재시작 후 범위 안에서 다시 주울 수 있다.
- 한 명이 나간 뒤 다시 접속한 Client가 현재 배치를 받는다.
- 위 항목은 Ruler를 ProtoField로 옮기기 전(SampleScene)에 확인한 것이다. 지금 SampleScene에는 Spawner가 없다(위 "SampleScene").
- **ProtoField 입장 후 처음 배치:** Title에서 기다리던 Client와 함께 입장했을 때 두 Pickup이 Host와 Client 화면 모두에 보인다(생성 시점을 미룬 수정 확인).
- **ProtoField 재시작 복구:** ProtoField에서 매치 재시작 시 필드 아이템이 처음 배치로 돌아오는 것을 사용자가 확인했다(리팩토링 전 Player 기준).
- **SampleScene 테스트 Pickup (2026-12-25):** Spawner를 테스트 Pickup 줄로 바꾼 뒤 사용자가 Play 모드에서 확인했다.
- 위 ProtoField 두 항목은 시작 배치가 있던 때(2026-12-26 이전)의 확인이다.

# 확인된 사항 (코드, NGO 2.14 패키지 소스 기준)

서브 에이전트가 패키지 소스와 대조해 확인했다. Play 모드 확인은 아니다.

- `Despawn(false)` 후 같은 인스턴스를 다시 `Spawn()`할 수 있다. Spawn마다 새 `NetworkObjectId`를 받는다. 켠 뒤 Spawn하고, Despawn 후 끄는 순서가 맞다.
- 서버의 NetworkVariable 값은 Despawn으로 초기화되지 않는다. `WeaponPickup`에는 NetworkVariable이 없어 해당 없다. NetworkVariable이 있는 아이템을 추가하면 `OnNetworkSpawn`에서 직접 초기화해야 한다.
- Scene 배치가 아닌 동적 오브젝트는 Client에서 Despawn 시 항상 파괴된다(`destroy` 인자와 무관). Client에 꺼진 복사본이나 중복이 남지 않는다.
- 한 번 반납된 아이템을 다시 반납해도 무시된다. 줍기와 `ResetAll`이 같은 프레임에 일어나도 안전하다(줍기는 즉시 반납).
- 컴파일 오류 0건.

# 확인된 사항 (주기 생성, 2026-12-26, 에디터)

씬 담당이 에디터에서 확인했다. Play 모드 확인은 아니다.

- 컴파일 오류 0건.
- SpawnPoint 계산(`FieldItemSpawnScheduler.AdvanceSpawnPoint`)을 에디터에서 실행해 사용자 예시와 같은 값을 얻었다(위 표). 0.7 + 1.3 → 정확히 2, 3 바로 아래 값(2.9999998) → 0으로 감긴다. 10만 번 반복에서 한 번에 요청되는 최대 수는 2였다.
- 후보 Pickup 6종이 모두 `DefaultNetworkPrefabs`에 등록되어 있다. (이후 헤비배트를 후보에서 빼 지금 후보는 5종)
- ProtoField 저장 후 스케줄러 필드(위 표의 값)와 `spawnEntries` 0개를 다시 읽어 확인했다.

---

# 미검증 항목

아래는 Play 모드에서 확인하지 않았다. 확인되면 "확인된 사항"으로 옮긴다.

- (확인됨) 새 `Player`로 Title → ProtoField 흐름이 정상 동작하는 것을 사용자가 확인했다(2026-12-24, `claude/PlayerRefactor.md`). 줍기와 재시작 후 다시 줍기를 따로 적어 확인하지는 않았다.
- **주기 생성 변경 (2026-12-26 밤):** 확인할 것.
  - 첫 무기가 `InProgress` 10초 뒤에 나오고, 그다음은 10~20초 간격인지(로그의 "다음 울림 N초 뒤").
  - Pool에서 다시 꺼낸 인스턴스가 다른 위치에 나와도 위치 판단(`NetworkObjectId`)이 맞는지.
  - 등장 알림 로그 `[Field] 등장: Weapon +1 (field N)`가 Host와 Client 모두에 한 번씩 나오는지, 줍기 때는 나오지 않는지, 두 개가 같은 순간 등장하면 묶여서 한 번 나오는지.
  - 늦게 참가한 Client가 등장 중인 Pickup의 남은 연출을 받는지(Pickup 연결 후).
  - 아이템용 스케줄러가 경고를 한 번만 남기고 조용한지.
  - Pickup 연결(무기·Player 담당) 후: 등장 중에는 활성화 표시·안내 문구가 뜨지 않고 E를 눌러도 주워지지 않는지.
- **주기 생성 (2026-12-26):** 확인할 것.
  - 카운트다운 동안과 `InProgress` 직후 필드가 비어 있고, (이전 30초 →) 10초 뒤 첫 무기가 나오는지.
  - 무기가 있는 위치에는 나오지 않고 빈 위치에만 나오는지. 두 위치가 다 차면 소환하지 않는지.
  - Host와 Client 화면 모두에 보이고, 기울어진 채 도는지. 포커스 확대와 안내 문구 위치가 그대로인지.
  - 주운 뒤 Pool에서 다시 꺼낸 인스턴스가 다른 위치에 나와도 위치 판단이 맞는지.
  - 매치 종료·재시작 때 필드가 비고, SpawnPoint가 0부터 다시 시작하는지(로그로 확인).
  - 늦게 참가한 Client가 그 시점의 무기를 받는지.
- (확인됨, 2026-12-26 밤) **`GlobalObjectIdHash`:** ProtoField Spawner는 스케줄러 2개를 붙인 뒤에도 1676235610 그대로이다.

## 알려진 약점 (낮은 위험)

- **Spawner가 아이템보다 먼저 사라지는 경우:** 반납 함수가 Spawner를 가리킨 채 남아, 줍기 시 `Release`가 아무것도 하지 않고 아이템이 필드에 남을 수 있다(`isPicked`라 다시 주울 수는 없음). 지금 흐름(재시작, Scene 재로드 없음)에서는 일어나지 않는다. 종료 방식을 바꿀 때 `Release` 실패 시 `Despawn(true)`로 처리하는 대비를 검토한다.
- **같은 Prefab이 여러 마커에 있을 때:** Pool이 Stack이라 재시작 후 인스턴스가 다른 마커에 놓일 수 있다. 위치는 마커 기준으로 맞춰지므로 동작에는 문제가 없다.
- **`stayAfterPickup`을 Spawner 항목에 쓰면:** 반납되지 않아 필드에 계속 남고, `ResetAll`에서도 반납 후 다시 꺼내므로 한 마커에 하나씩만 있다. 지금은 SampleScene 테스트용으로만 쓴다.
- **(2026-12-26) 스케줄러끼리 위치를 공유하면:** 서로 점유를 모르므로 한 위치에 두 아이템이 나올 수 있다. 스케줄러마다 다른 위치를 쓴다. 처음 배치(`spawnEntries`)의 위치와 스케줄러 위치가 겹쳐도 같다(스케줄러는 처음 배치 아이템을 모른다). Scene을 구성할 때 겹치지 않게 한다.
- **(2026-12-26 밤, 사용자 확인) 필드가 꽉 찼을 때 SpawnPoint:** 빈 위치가 없어 소환하지 못하면 값이 남아 있다가 다음 울림에 3을 넘으면 감긴다(예: 2.6 → +1.3 = 3.9 → 0.9). **의도한 동작이다.** 가득 찬 동안 값이 계속 쌓이는 것을 막으려고 `% 3`을 넣었고, 해소되지 않은 채 넘어가면 상한에서 멈추지 않고 초기화해 다시 쌓는다(사용자, 2026-12-27). 약점 아님.
- **스폰 위치를 늘릴 때:** `spawnPointCap` 3이면 한 번에 최대 2개이다. 맵의 스폰 위치가 많아져 한 번에 더 내고 싶으면 `spawnPointCap`도 함께 올린다(위치 수만 늘리면 한 번에 2개까지만 나온다). 필드 전체 수는 `maxOnField`(무기 6)가 막는다.
- **(2026-12-27) ProtoField는 스폰 지점이 2곳뿐이라** 필드 상한 6에 닿지 않는다. 상한 동작은 지점을 7곳 이상으로 늘린 맵(또는 `maxOnField`를 1로 낮춘 시험)에서 확인한다.
- **(2026-12-26) 마커 이름:** `SpawnPoint_BatPickup`, `SpawnPoint_HeavyBatPickup`이지만 지금은 어떤 무기든 나온다. 이름은 이전 용도의 흔적이다.
- **(2026-12-26, 처리함) 헤비배트를 후보에서 뺐다:** 헤비배트는 "사용 안 함"(`WeaponDesign.md`)이라 사용자 결정으로 `candidates`에서 지웠다. `HeavyBatPickup` Prefab과 `DefaultNetworkPrefabs` 등록은 그대로 두었다. ProtoField 파일에 `HeavyBatPickup` 참조가 남지 않은 것을 확인했다.

---

# 확장 시 고려사항

- **주기적인 생성 (내구도) (구현됨, 2026-12-26):** 별도 `FieldItemSpawnScheduler`로 구현했다(위 "주기 생성"). 처음에 적었던 "마커별 재생성 간격, 최대 개수 등을 Spawner에 추가한다" 대신 맵 단위 간격과 SpawnPoint 규칙(위치마다 1개, 한 번에 최대 2개)을 쓴다. 위치별 간격이 필요해지면 스케줄러에 추가한다.
- **Client 쪽 Pool:** 생성 빈도가 높아지면 `INetworkPrefabInstanceHandler`를 Prefab마다 서버와 모든 Client에 등록한다. 등록은 Spawner의 `Awake`(Scene 로드 시점, 접속 전)에서 하면 Client가 생성 메시지를 받기 전에 준비된다.
- **다른 필드 아이템:** `IFieldItem`을 구현하고 `spawnEntries`에 넣으면 된다. NetworkObject가 있고 Prefab 목록에 등록된 Prefab이어야 한다. (2026-12-26) 주기 생성으로 낼 때는 스케줄러의 `candidates`에 넣는다. 회복·공격력 증가 같은 아이템은 `WeaponPickup`(무기 전용)과 다른 Pickup 클래스(`IInteractable`, `IFieldItem` 구현)가 필요하다.
- **스폰 UI, 이펙트, 사운드:** (2026-12-26 밤) 등장 알림 데이터(UI)와 등장 연출 연결 지점(이펙트)은 만들었다. 실제 화면과 Dissolve는 각 담당에게 요청 중이다. 다음 스폰까지 남은 시간 표시는 하지 않는다(사용자 결정). 사운드는 만들지 않았다.
- **줍기 때 사라지는 Dissolve:** 지금은 줍는 즉시 Pool로 반납된다. 하려면 반납을 연출 길이만큼 늦추는 설계가 필요하다(`claude/FieldItemAppearEffectRequest.md`의 "범위 밖").
- **아이템용 스케줄러 (2026-12-27 사용 시작):** 아이템 Pickup 클래스 `ItemPickup`과 아이템 전용 마커를 만들어 넣었다(`claude/ItemSystem.md`).
- **ProtoField (완료):** ProtoField에 Spawner와 마커를 배치하고 Ruler에 연결했다(위 "Scene 배치"). (2026-12-26) 스케줄러를 추가하고 시작 배치를 비웠다.
