# SceneBuild

> 이 문서는 새 Scene을 만들 때 기준이 되는 기본 구성과 판단 근거를 기록한 가이드라인이다.
> Scene을 만들거나 수정할 때 현재 기준과 근거를 확인하는 용도로 사용한다.
>
> **추가 (2026-12-27, 필드 담당):** 플레이 필드는 **닫힌 형태**여야 한다(사용자 규칙). 아래 "필드 규칙".
>
> **추가 (2026-12-28, 필드 담당):** 엄폐물 높이를 **점프 정점과 비슷하게 두지 않는다**(사용자 규칙, 플레이 피드백). 아래 "필드 규칙"의 "3. 엄폐물 높이". ProtoField 낮은 벽 8개를 1.4 m에서 **1.7 m**로 올렸다.
>
> **추가 (2026-12-29, 필드 담당):** `ProtoField2`, `ProtoField3`, `ProtoField4`를 매치가 돌아가는 구성으로 만들고 빌드 목록 체크를 켰다(`claude/FieldSceneSetupRequest.md`). 아래 "ProtoField2, ProtoField3, ProtoField4".
>
> **이름 변경 (2026-12-30 21:30, 필드 담당, 사용자 결정):** `ProtoField` → **`Field_Forest`**, `ProtoField2` → **`Field_SkyIsland`**, `ProtoField3` → **`Field_Warehouse`**, `ProtoField4` → **`Field_Volcano`**. 이 문서와 다른 문서의 옛 이름은 이 대응으로 읽는다. Room 맵 목록(`FieldMapList`)의 Scene 이름·화면 이름·Preview 사진도 바꿨다(`claude/FieldRenameNotice.md`).
>
> **추가 (2026-12-30, 필드 담당):** 네 맵 디자인(숲·하늘 섬·창고·화산 구덩이)을 반영했다. **낙사 맵은 "닫힌 필드" 규칙의 예외**로 정했다(아래 "필드 규칙"의 "1-1"). 바닥 텍스처 촬영용 Scene `TextureCapture`를 만들었다(빌드 목록 밖). 바닥 머티리얼은 `claude/FieldMaterialRequest.md`.
>
> **추가 (2026-12-31, 필드 담당):** **Collider는 보이는 모양에 맞추고, 카메라 자리(약 2.2 m)보다 낮은 엄폐물에는 `CameraPassThrough`를 붙인다**(카메라 담당 협의·사용자 결정, 아래 "필드 규칙"의 "4. Collider와 카메라"). 창고 드럼통 12개를 Capsule Collider로 바꾸고, 숲의 회색 중간 바위 8개에 Collider를 넣고, 네 맵의 낮은 엄폐물 31개에 `CameraPassThrough`를 붙였다(`claude/CameraPropCollisionSync.md`).

---

# 개요

- **목적:** 새 Scene을 만들 때 빠뜨리기 쉬운 기본 요소를 일관되게 구성한다.
- **범위:** 기본 요소(카메라, 라이트, 바닥, Volume, 네트워크, 입력)까지만 다룬다. 전투, 지형, UI 등 세부 시스템은 Scene별 작업에서 추가한다.
- **사용 환경:** Unity URP, NGO(Netcode for GameObjects), Multiplayer Play Mode, 2인 접속
- **저장 경로:** AI가 만드는 Scene은 `Assets/Scenes/Claude/`에 저장한다.

---

# 구조

## Hierarchy

| 오브젝트 | 컴포넌트 | 설정 | 역할 |
|---|---|---|---|
| `Main Camera` | `Camera`, `AudioListener`, `UniversalAdditionalCameraData` | 위치 (0, 5, -10), 회전 (20, 0, 0), Tag `MainCamera`, Post Processing 켜짐 | 기본 카메라. 카메라 시스템은 별도 작업 |
| `Directional Light` | `Light`, `UniversalAdditionalLightData` | Directional, Intensity 2, Shadows Soft, 회전 (50, -30, 0) | 기본 조명 |
| `Ground` | `MeshFilter`, `MeshCollider`, `MeshRenderer` | Plane, Scale (10, 1, 10), URP/Lit | 최소 바닥 |
| `Global Volume` | `Volume` | Is Global 켜짐, Profile `Assets/Settings/SampleSceneProfile.asset` | URP 후처리 |
| `NetworkManager` | `NetworkManager`, `UnityTransport` | `NetworkTransport` 연결, Player Prefab 비움, Enable Scene Management 켜짐 | 네트워크 세션 |
| `SpawnPoints/SpawnPoint_1` | Transform만 | 위치 (-3, 0, 0), 회전 Y 90 | 스폰 위치 표시 |
| `SpawnPoints/SpawnPoint_2` | Transform만 | 위치 (3, 0, 0), 회전 Y -90 | 스폰 위치 표시 |
| `EventSystem` | `EventSystem`, `InputSystemUIInputModule` | Actions Asset `DefaultInputActions` | UI 입력 처리 (UI를 쓰는 Scene에서 사용) |
| `Canvas` | `Canvas`, `CanvasScaler`, `GraphicRaycaster` | Screen Space Overlay, Constant Pixel Size | 선택. 접속 테스트 UI용 |

이 표는 새 네트워크 Scene의 기본 템플릿이다. ProtoField는 입장 시스템에 따라 의도적으로 이 템플릿과 다르게 구성한다(`NetworkManager` 없음, 아래 "현재 Scene 역할"). **매치를 돌리는 필드(Field) Scene에는 `NetworkManager`를 두지 않는다**(Title의 것을 쓴다).

---

# 현재 Scene 역할

## 빌드 순서

| 순서 | Scene | 상태 |
|---|---|---|
| 0 | `Title` | 활성 (메인 Scene, 빌드 실행 시 처음 열림) |
| 1 | `Room` | 활성 (대기실, 입장 담당 `claude/RoomSystem.md`) |
| 2 | `Field_Forest` (이전 `ProtoField`) | 활성 |
| 3 | `SampleScene` | 꺼짐 |
| 4 | `Field_SkyIsland` (이전 `ProtoField2`) | 활성 (2026-12-29 켬) |
| 5 | `Field_Warehouse` (이전 `ProtoField3`) | 활성 (2026-12-29 켬) |
| 6 | `Field_Volcano` (이전 `ProtoField4`) | 활성 (2026-12-29 켬) |

- 동작 확인용 입장 Scene이던 `ProtoTitle`은 Title과 설정이 같은 것을 확인한 뒤 삭제했다(사용자 결정, `EntrySystem.md`의 "ProtoTitle을 삭제했다").
- 위 순서와 상태는 2026-12-29 에디터에서 읽은 값이다. `Room`과 `SampleScene` 상태는 입장 담당 작업이다.

## Player Prefab (리팩토링 완료, `claude/PlayerRefactor.md`)

새 Scene을 만들거나 Player를 배치할 때는 **`Player` Prefab**을 쓴다. 원본 프로토타입(`DummyPlayerBlendVer1` 등)은 지워졌다(2026-12-24).

| 항목 | 내용 |
|---|---|
| 쓰는 Prefab | `Assets/Prefabs/Claude/Player.prefab` (`Player`, 스크립트는 `Assets/Scripts/Player/Claude/`, namespace `ClaudeScript`) |
| NGO Prefab 목록 | `Assets/DefaultNetworkPrefabs.asset`: `Player`, `BatPickup`, `HeavyBatPickup` 세 개. 이 목록을 쓰는 `NetworkManager`는 따로 등록할 필요가 없다. 새 네트워크 Prefab을 만들면 여기에 추가한다 |
| Player를 만드는 곳 | 매치 Scene(ProtoField): `PlayerSpawner.playerPrefab` = `Player`. 기능 테스트 Scene(SampleScene): `NetworkManager`의 `PlayerPrefab` = `Player` |
| 무기·Pickup | Player의 `PlayerWeaponHolder`가 무기 Prefab(`Assets/Prefabs/Claude/Weapon/`)을 쓴다. Pickup Prefab은 `Assets/Prefabs/Claude/Pickup/`(`BatPickup`, `HeavyBatPickup`)에 있다 |
| 판정 시스템 | Player의 피격 등록과 공격 판정이 Scene의 `DetectSystem`(이전 `ColliderDetector`, `Assets/Scripts/GameSystem/Claude/DetectSystem.cs`)을 찾는다. **Player가 싸우는 Scene에는 `DetectSystem` 오브젝트를 하나 둔다.** ProtoField와 SampleScene에 있다 |

- 새 Scene에 Player를 생성하려면 둘 중 하나로 한다. 입장 흐름을 쓰는 매치 Scene은 `PlayerSpawner`(+ `SpawnPoint` 마커)를 두고, 혼자 테스트하는 Scene은 그 Scene의 `NetworkManager.PlayerPrefab`에 `Player`를 넣는다. 두 방법을 한 Scene에서 같이 쓰지 않는다(Player가 두 번 생성된다).

## Title (`Assets/Scenes/Claude/Title.unity`)

- **역할:** 입장 화면이자 메인 Scene. 방 만들기와 방 코드 참가(`EntrySystem.md`). 외형은 UI 에셋과 폰트로 꾸몄다(`UISystem.md`의 "Title UI").
- **구성:** `Main Camera`(Clear Flags `Solid Color`, 배경색 (0.118, 0.122, 0.149)), `Directional Light`, `Global Volume`(`SampleSceneProfile`), `EventSystem`(`InputSystemUIInputModule`), `NetworkManager`, `Canvas`(`TitleConnectionUI`, `TitlePanel`)
- **NetworkManager:** 매치 흐름에서 `NetworkManager`는 Title에만 있다. `DontDestroyOnLoad`로 ProtoField까지 유지된다.
  - Player Prefab 비움. Title에서는 Player를 만들지 않는다(ProtoField의 `PlayerSpawner`가 만든다).
  - Connection Approval 켜짐, `ConnectionApprover` 부착(인원 제한 2명).
  - Enable Scene Management 켜짐. NetworkPrefabs는 `DefaultNetworkPrefabs`(새 `Player` 포함).
  - `UnityTransport` 127.0.0.1:7777, listen `0.0.0.0`. 주소는 실행 중 UI가 덮어쓴다. 빌드에서는 Relay 정보로 덮어쓴다(2026-12-26, `EntrySystem.md`의 "Relay / LAN 전환").
- **취소 버튼:** `TitleConnectionUI.cancelButton`은 아직 비어 있다. UI 담당이 버튼을 만들어 연결한다(`claude/EntryUIRequest.md`의 "2차 요청").
- **Title로 돌아올 때:** 게임 내 메뉴의 나가기나 Host 이탈로 돌아오면, 이전 `NetworkManager`는 파괴되고 Title의 `NetworkManager`가 새로 쓰인다(`EntrySystem.md`의 "9. 나가기 / 게임 종료"). 그래서 Title에 `NetworkManager`를 두는 구성을 유지해야 한다.

## ProtoField (`Assets/Scenes/Claude/ProtoField.unity`)

> 2026-12-30부터 `Field_Forest`(`Assets/Scenes/Claude/Field_Forest.unity`). 아래는 처음 구성 기록이다.

- **역할:** 매치 진행 Scene. Title에서 입장한다.
- **NetworkManager 없음:** Title의 `NetworkManager`를 사용한다.
- **구성:**
  - `DetectSystem`(이전 `ColliderDetector`, 오브젝트 배치는 그대로), `GameClient`(`Assets/Scripts/GameSystem/Claude/Client/GameClient.cs`, `uiManager` → `ClientUI`의 `UIManager`), `EventSystem`
  - `ClientUI` (Prefab 인스턴스, `Assets/Prefabs/Claude/UI/ClientUI.prefab`): HUD, 조준점, 게임 내 메뉴, 안내 문구. UI 구성은 Prefab에서 바꾼다(`UISystem.md`의 "ClientUI Prefab")
  - 기존 `Canvas`: `Image`만 남아 있다(`Result`는 UI 리팩토링에서 지웠다, 2026-12-24, `UISystem.md`)
  - `GameMatchRuler`(`NetworkObject`, `requiredPlayerCount` 2, `restartDelay` 3, `fieldItemSpawner`, `playerSpawner` 연결)
  - `FieldItemSpawner`(`SpawnPoint_BatPickup` (-1.49, 1, 2.69) → `BatPickup`, `SpawnPoint_HeavyBatPickup` (1.51, 1, 2.69) → `HeavyBatPickup`)
  - `PlayerSpawner`(`playerPrefab` = `Player`, `SpawnPoint_1` (-3, 0, 0) 회전 Y 90, `SpawnPoint_2` (3, 0, 0) 회전 Y 270). 매치 재시작 시 이 위치와 방향으로 되돌린다
  - `Main Camera`는 ProtoField 자체의 기본 카메라이다. `PlayerCameraController`는 `Camera.main`만 사용한다.
  - **(2026-12-27 갱신, 필드 담당)** 위 `FieldItemSpawner`와 `PlayerSpawner`의 마커는 바뀌었다. 무기 8곳·아이템 2곳 스폰 지점과 시작 위치(2층 단상 위 (4, 3, −20) / (−4, 3, 20))는 `claude/FieldSpawnPointGuide.md`의 "완료 후" 표가 기준이다. 지형(2층 단상, 경사로, 엄폐물)은 `Environment` 아래에 있다.
  - **(2026-12-28, 필드 담당)** `Environment`의 엄폐물 높이: 낮은 벽 `Wall_Low_*` 4개와 단상 위 `Parapet_*` 4개 **1.7 m**(이전 1.4 m, 바닥에 붙은 채 위로만 늘림), 높은 벽 2.5 m, 상자 2 m, 기둥 3 m. 모두 `Wall` 레이어.
- **Ground Layer:** `Ground`(점프 바닥 검사).

## 맵 디자인 (2026-12-30, 필드 담당)

사용자가 경계·모양·포인트를 정하고, 필드 담당이 AssetPublisher에서 에셋을 골라 꾸몄다. 에셋은 `Assets/ImportAsset/`. 스폰 마커 좌표는 `claude/FieldSpawnPointGuide.md`.

| Scene | 컨셉 | 경계 | 특징 |
|---|---|---|---|
| `Field_Forest` (WILD FOREST) | 숲 | 투명 벽 48개(반지름 30 m, 높이 15 m, `Default` 레이어) + 바깥 나무 띠 | 2층 단상·경사로·엄폐물(바위 모델 + 숨긴 박스 콜라이더). 회색 중간 바위 8개(`GroundDecor/NF_Prop_Rock_03`)는 낮은 장애물(`Ground`, 0.85 m 이하, 2026-12-31). 바닥 `Tile_Forest`, 단상 윗면 `Tile_Dirt_PlatformTop`, 경사로 `Tile_Dirt_Ramp` |
| `Field_SkyIsland` (SKY ISLAND) | 공중 전장 (하늘 섬) | **없음 (낙사 맵)** | 원기둥 섬 `IslandTop`(반지름 24 m) + 뒤집힌 바위 아랫면. 섬 아래 y −25에 낙사 감지 영역 `DeadZone`(트리거). 바닥 `Tile_SkyGrass` |
| `Field_Warehouse` (WAREHOUSE) | 창고 | 경계 벽 12 m(`Wall`) + 천장(콜라이더 없음) | ㄷ자 벽(3.5 m, `Wall`), 컨테이너 트럭·상자·울타리·드럼통 엄폐물(드럼통은 `CapsuleCollider`, 2026-12-31), 조명 6개. 바닥 `Tile_Factory`, 외벽 `Tile_FactoryWall_Outer`, ㄷ자 벽 `Tile_FactoryWall_U`(월드 좌표 셰이더 — 벽 높이를 바꾸면 머티리얼 담당에게 알린다) |
| `Field_Volcano` (VOLCANO CRATER) | 화산 (가운데 낙사 구멍) | 투명 벽 44개(바깥) | 고리 바닥 메시 `LavaRingFloor`(안쪽 반지름 7 m 구멍, `Floor_VolcanoPit`), 구멍 안 용암·연기, 구멍 아래 `DeadZone`(트리거), 점프대 `JumpPad_E`/`JumpPad_W`(트리거 + `LandingTarget`) |

- **맵 기믹:** `DeadZone`(ProtoField2·4)에 `FallZone`, `JumpPad_E`/`JumpPad_W`(ProtoField4)에 `JumpPad`가 붙어 있다(System 담당, 2026-12-30, `claude/FieldGimmickRequest.md`·`claude/JumpPadPlayerSync.md`). 떨어지면 그 라운드 패배, 점프대는 자식 `LandingTarget`으로 날린다. **트리거 위치·크기와 `LandingTarget`을 옮기면 System 담당에게 알린다.** 필드 담당이 에디터에서 컴포넌트 부착과 트리거 크기 유지를 확인함(2026-12-30 20:00). Play 미확인.
- **Room Preview (2026-12-30):** `Assets/UIAssets/FieldPreview/Preview_Forest/SkyIsland/Warehouse/Volcano.png` (1280 × 720, Sprite). 맵 모습이 크게 바뀌면 필드 담당이 다시 찍는다(비스듬히 위에서 맵 전체, 촬영용 임시 카메라, 후처리 켬, UI 없음).
- **BGM (2026-12-30):** 네 맵 모두 루트에 `SceneMusic` 오브젝트(`SceneMusic` + `FieldMusicReplay`)가 있다. Cue `SC_Music_Field1`~`4`(ProtoField~ProtoField4 순서). 카운트다운마다 필드 곡으로 되돌린다(승패 곡 뒤). 새 필드 Scene을 만들면 이 오브젝트를 복사하고 Cue만 바꾼다(`claude/FieldBGMRequest.md`).
- **`LavaRingFloor` UV:** 벽 둘레가 Tiling 6(한 장 10 m)의 정수배가 되게 맞췄다. 바닥 Tiling을 바꾸면 벽에 세로 이음매가 생기므로 필드 담당과 같이 정한다(`claude/FieldMaterialRequest.md`의 "메시 UV 변경").
- **Collider 점검 (2026-12-31):** 네 맵의 `Wall`·`Ground` 소품 Collider 74개(바닥·경계벽 제외)가 보이는 모양보다 0.15 m 넘게 튀어나오지 않는 것을 확인했다(드럼통 수정 후). `Field_Volcano` 화로 아래 장식(`Coal`, `Spike`, `Wall` 레이어)은 `Spike`가 1.38 m로 엄폐물 높이 규칙(3번)의 피할 구간에 걸린다. 아직 바꾸지 않았다.
- **`CameraPassThrough` 붙인 곳 (2026-12-31, 31개):** `Field_Warehouse` 드럼통 12개·상자 3개·울타리 2개, `Field_Forest` `Wall_Low_*` 4개·`Parapet_*` 4개·`Crate_*` 4개(숨긴 박스 Collider 오브젝트), `Field_SkyIsland` 낮은 바위 `NF_Prop_Rock_08` 2개. `Field_Volcano`는 없음(엄폐물이 모두 2.2 m 이상). 목록과 이유는 `claude/CameraPropCollisionSync.md`의 "F3 처리 내용".

## TextureCapture (`Assets/Scenes/Claude/TextureCapture/TextureCapture.unity`, 2026-12-30)

- **역할:** 바닥 텍스처를 만들기 위한 촬영용 Scene. 빌드 목록에 넣지 않는다.
- **구성:** 10 × 10 m 패치 5개(`Patch_ForestFloor`, `Patch_SkyGrass`, `Patch_DirtPath`, `Patch_VolcanoFloor`, `Patch_VolcanoPit`, x 30 m 간격), 패치마다 위에서 내려다보는 정사각 직교 카메라(`Cam_*`, Ortho Size 5), 위에서 수직으로 비추는 그림자 없는 조명 `CaptureLight`. 가장자리에 걸친 에셋은 반대편에 복제해 이어 붙여도 끊기지 않는다.
- **촬영:** 카메라를 직접 렌더해 2048 × 2048로 저장한다(Game 뷰 캡처는 화면비 때문에 영역이 맞지 않는다). 2026-12-30 촬영본은 별도 폴더(Assets 밖).
- 머티리얼은 `Assets/Materials/Claude/TextureCapture/`(촬영 전용). `Patch_VolcanoPit` 바닥은 발광 마스크용으로 흰색이다(사용자 설정).

## ProtoField2, ProtoField3, ProtoField4 (2026-12-29, 필드 담당)

> 아래는 2026-12-29의 첫 매치 구성이다. 지형·경계·시작 위치는 위 "맵 디자인"(2026-12-30)으로 바뀌었다. 시스템 오브젝트 묶음과 `NetworkManager` 없음은 그대로다.

- **역할:** Room에서 고를 수 있는 매치 맵(`claude/RoomSystem.md`). Title → Room → Enter로 들어간다. 바로 Play할 수 없다(`NetworkManager` 없음).
- **처음 상태:** 기본 요소만 있는 Scene(B안, 2026-12-26)이었다. `claude/FieldSceneSetupRequest.md`에 따라 매치 구성으로 바꿨다.
- **구성 (세 Scene 같음):**
  - 기본 요소: `Main Camera`, `Directional Light`, `Ground`(100×100, `Ground` 레이어), `Global Volume`, `EventSystem`, `SpawnPoints/SpawnPoint_1·2`
  - `NetworkManager` **지움**
  - ProtoField에서 한 번에 복사: `ColliderDetector`(`DetectSystem`), `GameClient`, `GameMatchRuler`, `FieldItemSpawner`(스케줄러 Weapon·Item, `WeaponSpawnPoints`·`ItemSpawnPoints`), `PlayerSpawner`, `ClientUI`(Prefab 연결 유지). 참조는 모두 그 Scene 안을 가리킨다. `PlayerSpawner.spawnPoints`는 그 Scene의 `SpawnPoint_1·2`로 다시 연결했다
  - 시작 위치 `SpawnPoint_1` (0, 0, −14) Y 0, `SpawnPoint_2` (0, 0, 14) Y 180. 무기 8곳·아이템 2곳 마커는 `claude/FieldSpawnPointGuide.md`의 "완료 후"
  - `Environment/Boundary`: 경계 벽 4개, 안쪽 ±20 m 사각형, 높이 6 m, 두께 1 m, `Wall` 레이어, 머티리얼 `ProtoField_Wall`
- **임시 맵:** 지형(엄폐물, 단상 등)이 아직 없고 세 맵의 배치가 같다. 맵 기획이 정해지면 맵마다 지형과 스폰 위치를 다시 만든다.
- **Scene 배치 NetworkObject 해시:** 복사로 새로 정해졌고, ProtoField를 포함한 네 Scene에서 서로 겹치지 않는다(에디터 확인).
- **Play 모드 미확인.** 확인 순서는 `claude/FieldSceneSetupRequest.md`의 "확인".

## SampleScene (`Assets/Scenes/TestScene/SampleScene.unity`)

- **역할:** Player 기능 테스트 Scene. 매치 테스트는 Title → ProtoField에서 한다(사용자 결정).
- **NetworkManager:** 자체 `NetworkManager`(`PlayerPrefab` = `Player`, `ConnectionUIforTest` HOST/CLIENT 버튼, 127.0.0.1:7777). Connection Approval 꺼짐.
- **UI:** `ClientUI` Prefab 인스턴스(`GameClient.uiManager` 연결). 기존 `Canvas`에 HOST/CLIENT/Server 접속 버튼이 있다.
- **GameMatchRuler 없음:** 공격은 항상 가능하고, HP 0이 되어도 아무 일도 일어나지 않으며, 접속 인원 제한이 없다.
- **FieldItemSpawner 유지:** Ruler가 `ResetAll`을 호출하지 않으므로 Pickup이 자동으로 복구되지 않는다.
- Player의 경고 로그 `GameMatchRuler not found in scene. Skip match registration.`은 의도적으로 남긴다(동작에 영향 없음).
- 메뉴의 `LEAVE MATCH`를 누르면 Title로 이동한다.

## 네트워크 패키지와 정의 기호 (2026-12-26)

| 항목 | 내용 |
|---|---|
| `com.unity.services.multiplayer` 2.6.0 | 설치함. Unity Relay와 Authentication이 들어 있다. 빌드의 Title이 Relay로 방을 만든다. 설치할 때 `com.unity.services.core`, `authentication` 등 의존 패키지가 함께 들어왔다 |
| 정의 기호 `RELAY_IN_EDITOR` | 에디터 시험용. 켜면 에디터에서도 Relay로 접속한다. `Tools > Claude > Relay In Editor`로 켜고 끈다. Standalone Player Settings에 저장되므로 평소에는 꺼 둔다. 빌드는 이 기호와 상관없이 Relay이다 |

- 새 Scene에서 Title처럼 방을 만들려면 Title의 `NetworkManager` 구성을 그대로 쓴다. Relay는 `TitleConnectionUI`가 실행 중에 `UnityTransport`에 넣으므로 Scene 쪽 설정은 필요 없다.

## NetworkManager가 없는 Scene은 바로 Play할 수 없다

ProtoField에는 `NetworkManager`가 없으므로 ProtoField에서 바로 Play하면 접속할 수 없다. 매치 흐름은 반드시 Title에서 Play를 시작한다. ProtoField2~4도 같다.

---

# 기본 요소

새 Scene을 만들 때 아래 항목을 확인한다.

| 요소 | 확인 사항 |
|---|---|
| 렌더 파이프라인 | 프로젝트 전체가 `PC_RPAsset`(URP)을 사용한다. Scene에서는 아래 URP 컴포넌트만 맞춘다 |
| `Main Camera` | Tag `MainCamera`, `AudioListener`는 Scene에 1개, `UniversalAdditionalCameraData` 부착 |
| `Directional Light` | `UniversalAdditionalLightData` 부착 |
| `Global Volume` | Is Global 켜짐, Profile 지정 |
| `EventSystem` | Input System 사용 프로젝트이므로 `InputSystemUIInputModule` 사용 |
| `NetworkManager` | 컴포넌트 추가 후 `NetworkTransport`에 `UnityTransport`가 연결되었는지 확인. **필드 Scene에는 두지 않는다** |
| Build Profile | `Enable Scene Management`가 켜진 `NetworkManager`가 있는 Scene은 빌드 목록(Scenes in Build)에 등록한다. 등록하지 않고 Play하면 확인 창이 뜨고, 여기서 Yes를 눌러 추가할 수 있다. Room에서 고르는 필드는 체크가 켜져 있어야 들어갈 수 있다 |
| Skybox | `Default-Skybox` (UI만 있는 화면은 카메라를 `Solid Color`로 둘 수 있다. 예: Title) |
| 필드 경계 (플레이 필드) | 필드는 닫힌 형태여야 한다. 아래 "필드 규칙" |
| 엄폐물 높이 (플레이 필드) | 점프 정점과 비슷하게 두지 않는다. 아래 "필드 규칙"의 "3. 엄폐물 높이" |
| Collider (플레이 필드) | 보이는 모양에 맞추고, 2.2 m 미만 엄폐물에는 `CameraPassThrough`. 아래 "필드 규칙"의 "4. Collider와 카메라" |

---

# 필드 규칙 (플레이 필드, 2026-12-27)

Player가 싸우는 필드(매치 Scene)를 만들 때 따르는 규칙이다. 경사로·벽 기준은 `claude/RampSlopeNotice.md`, 스폰 지점은 `claude/FieldSpawnPointGuide.md`를 함께 본다.

## 1. 필드는 닫힌 형태로 만든다 (사용자 규칙)

- **규칙:** 필드는 열린 형태로 두지 않는다. 벽이든 투명 벽이든 써서 Player가 너무 멀리 나가거나 떨어지지 못하게 막는다.
- **이유:** 지금 매치에는 맵 밖으로 떨어졌을 때의 처리(낙사, 복귀)가 없다. 바닥 끝 밖으로 나가면 매치가 끝날 때까지 돌아오지 못한다. (2026-12-30부터 낙사 처리 `FallZone`이 있다. 낙사가 기획인 곳만 1-1 예외로 연다.)
- **모양:** 사각형이 아니어도 된다. 원통형 등 **각 필드 기획에 따라** 정한다(사용자 결정). 다각형, 원형, 지형 절벽과 벽을 섞는 것 모두 된다. 중요한 것은 빈틈 없이 닫히는 것이다.

## 1-1. 예외: 낙사 맵 (2026-12-30)

- **예외:** 떨어지는 것이 맵의 기획인 곳(`Field_SkyIsland` 섬 가장자리, `Field_Volcano` 가운데 구멍)은 막지 않는다.
- **조건:** 떨어질 수 있는 곳 아래에는 **빈틈 없이 낙사 감지 영역(`DeadZone`, 트리거)** 을 둔다. Player가 감지 영역에 닿지 않고 계속 떨어지는 경로가 없어야 한다. 떨어지면 안 되는 나머지 방향은 1번 규칙대로 닫는다(`Field_Volcano` 바깥 투명 벽).
- **전제:** 낙사 처리 시스템이 있어야 이 예외가 성립한다. **(2026-12-30 처리됨)** System 담당이 `FallZone`(`Assets/Scripts/GameSystem/Claude/Gimmick/FallZone.cs`)을 두 맵의 `DeadZone`에 붙였다. 떨어지면 그 라운드 패배(`claude/FieldGimmickRequest.md`). 새 낙사 맵도 `DeadZone` 트리거에 `FallZone`을 붙이면 된다.

## 2. 경계를 만들 때 기준

| 항목 | 기준 |
|---|---|
| 위치 | 가장 바깥 지형(경사로 끝, 단상 끝 등)에서 몇 m 여유를 두고 바깥에 둔다. 스폰 지점과 시작 위치는 모두 안쪽에 있어야 한다 |
| 빈틈 | 경계 조각 사이, 경계와 바닥 사이에 Player 캡슐(반지름 0.35)이 빠져나갈 틈이 없게 한다. 원형 경계를 조각으로 만들면 이음매를 겹친다 |
| 높이 | 가장 높은 발판에서 넘지 못할 만큼 높게. 점프(약 1.27 m)뿐 아니라 레이저 헬멧 점프 특수 반동, 넉백, 돌진도 생각한다. 보이는 벽이 낮으면 그 위를 투명 벽으로 높인다 |
| 보이는 벽 | `Wall` 레이어. 공격·투사체·카메라를 막아 엄폐물과 같은 규칙이 된다. Player가 경계를 눈으로 알 수 있다 |
| 투명 벽 | Collider만 두고 Renderer는 두지 않는다. Player는 막되 공격 판정과 카메라 충돌에는 걸리지 않는 레이어를 쓴다(허공에서 레이저가 멈춰 보이지 않게). 어떤 레이어가 맞는지는 물리 충돌 설정과 각 시스템의 레이어 마스크로 확인하고 적는다. 새 레이어가 필요하면 프로젝트 설정 변경이므로 사용자에게 먼저 묻는다 |
| 바닥 | 경계 바깥까지 바닥이 있어도 된다(경계가 막으므로). 경계 안 바닥에는 구멍이 없게 한다 |
| 계층 | `Environment/Boundary` 아래에 묶는다 |

- **적용 상태:** 이 규칙을 정한 시점(2026-12-27)에 ProtoField는 아직 열린 형태이다. ProtoField에 경계를 넣는 작업은 사용자 승인 후 진행한다. 넣으면 이 줄을 갱신한다.
- **적용 (2026-12-29):** ProtoField2~4는 닫혔다. 안쪽 ±20 m 사각형, 보이는 벽 높이 6 m(`Wall`). 평면 맵이라 투명 벽 없이 보이는 벽을 높여 레이저 반동까지 막았다. **ProtoField는 아직 열린 형태이다.**
- **적용 (2026-12-30, 맵 디자인 후):** ProtoField 투명 벽 원형(반지름 30 m), ProtoField3 경계 벽 12 m, ProtoField4 바깥 투명 벽으로 닫았다. ProtoField2(섬 가장자리)와 ProtoField4(가운데 구멍)는 1-1 예외(낙사 맵)이다. 투명 벽은 `Default` 레이어라 Player만 막고 공격·카메라는 통과한다(공격·카메라 마스크가 `Ground`+`Wall`).

## 3. 엄폐물 높이 (사용자 규칙, 2026-12-28)

- **규칙:** 엄폐물 높이를 Player의 점프 높이와 **비슷하게 두지 않는다.** 점프가 엄폐물보다 낮으면 낮았지, 같게 하지 않는다.
- **이유 (플레이 피드백):** ProtoField의 낮은 벽(1.4 m)이 점프 정점(약 1.22~1.27 m)과 거의 같아, 점프하면 벽 꼭대기에 매달리는 듯한 느낌이 났다.

| 항목 | 기준 |
|---|---|
| 점프 정점 | `JumpForce² ÷ (2 × 9.81)`. 지금 `JumpForce` 5(`Assets/GameData/Claude/Player/PlayerData.asset`) → 계산 1.27 m, 물리 프레임(0.02초) 시뮬레이션 1.22 m. Player 담당이 `JumpForce`나 중력을 바꾸면 다시 계산한다 |
| `Wall` 엄폐물 | **점프 정점 + 0.3 m 이상.** 지금 기준 1.6 m 이상. ProtoField의 낮은 벽은 **1.7 m**(사용자 결정, 머리까지 거의 가리는 높이) |
| 넘어가게 할 낮은 장애물 | 필요하면 점프 정점보다 **충분히 낮게**(약 0.9 m 이하) 만들고, 올라설 윗면은 `Ground`로 분리한다(`Wall` 윗면은 접지로 인식되지 않는다, `claude/RampSlopeNotice.md`) |
| 피할 구간 | 약 0.9 m ~ 1.6 m (지금 점프 기준). 정점 근처라 걸치거나 매달려 보인다 |
| 참고 | Player 키 1.8 m. 1.7 m 엄폐물은 머리 끝만 살짝 보인다 |

- **적용 (2026-12-28):** ProtoField의 `Wall_Low_*` 4개와 `Parapet_*` 4개를 1.4 m → 1.7 m로 올렸다. 아래 면은 그대로(바닥 0, 단상 위 3)이고 위로만 늘렸다. 높은 벽(2.5 m), 상자(2 m), 기둥(3 m)은 기준을 넘어 바꾸지 않았다. 스폰 지점·시작 위치와 겹치지 않는 것을 에디터에서 확인했다. **Play 모드 미확인.**
- **적용 (2026-12-31, 낮은 바위):** `Field_Forest`의 회색 중간 바위(`GroundDecor/NF_Prop_Rock_03`) 8개에 `BoxCollider`(`Ground` 레이어, 올라설 수 있음, 모양 너비의 85%)를 넣고, 0.85 m 넘던 5개를 0.85 m로 낮췄다(사용자 요청: 크기가 있는데 몸이 통과해 이상함). 0.3 ~ 0.5 m 자갈(`NF_Prop_Rock_01`)은 Player가 계단을 자동으로 오르지 못해 걷다가 걸리므로 Collider를 넣지 않는다(사용자 결정). **Play 모드 미확인.**

## 4. Collider와 카메라 (2026-12-31, 카메라 담당 협의·사용자 결정, `claude/CameraPropCollisionSync.md`)

**카메라 기준 높이 (Player Prefab):** 궤도 중심(`CameraTarget`) **1.5 m**, 정면을 볼 때 카메라 자리(`CameraPivot`) **2.2 m** 높이·뒤 2 m. 카메라는 궤도 중심에서 카메라 자리까지 `Wall`·`Ground` Collider에 막히면 즉시 앞으로 당긴다.

| 기준 | 내용 |
|---|---|
| Collider는 보이는 모양에 맞춘다 | 원통은 `CapsuleCollider`, 돌린 상자는 Collider도 같이 돌린다. **보이지 않는 여유를 두지 않는다.** 카메라·이동·공격 모두 그 Collider를 벽으로 본다. (창고 드럼통 8개가 모양보다 0.24 ~ 0.6 m 큰 상자여서 빈 공간에서 카메라가 당겨지고 몸이 막혔다 → `CapsuleCollider`로 바꿈) |
| **2.2 m 미만 `Wall` 엄폐물에는 `CameraPassThrough`를 붙인다** | 이런 엄폐물을 등지고 서면 머리(1.5 m)에서 카메라(2.2 m)로 가는 선에 걸려 카메라가 머리 뒤까지 당겨진다(1인칭처럼 보임, 사용자 확인). `ClaudeScript.CameraPassThrough`(`Assets/Scripts/Player/Claude/CameraPassThrough.cs`, 빈 컴포넌트)를 Collider 오브젝트나 그 부모에 붙이면 **카메라만** 그 Collider를 무시한다. 레이어·Collider는 그대로라 근접·투사체·광선 막힘, 조준, 이동·올라서기, 발소리는 바뀌지 않는다. 카메라 자리가 엄폐물보다 높아 보통은 위에서 내려다본다 |
| 키 큰 벽·기둥·경계벽(2.2 m 이상)에는 붙이지 않는다 | 붙이면 카메라가 그 너머를 비춘다 |
| 낮은 바위 (0.9 m 이하, `Ground`) | 카메라에는 거의 영향이 없다. 붙이지 않는다 |
| 새 레이어는 쓰지 않는다 | 카메라만 무시하면 되는데, 새 레이어는 Player 쪽 마스크(근접·투사체·광선·조준·접지·발소리) 여러 곳을 고쳐야 한다. 그래서 표시 컴포넌트를 쓴다 |

- **알아 둘 점:** 아래를 내려다보는 각도(카메라가 낮아짐)에서는 카메라가 `CameraPassThrough` 소품 안에 들어갈 수 있다. 안쪽 면이 그려지지 않아 소품이 잠깐 투명하게 보이는 정도이다.
- **새 맵을 만들 때:** 엄폐물을 놓은 뒤 높이가 2.2 m 미만인 `Wall` 엄폐물에 `CameraPassThrough`를 붙인다. 묶음 소품은 하나의 큰 Collider로 감싸지 말고 각자 모양대로 둔다.
- **적용 (2026-12-31):** 네 맵 31개(위 "맵 디자인"의 "`CameraPassThrough` 붙인 곳"). **Play 모드 미확인.**

---

# 설계 결정

## Player Prefab을 Scene에서 비워두는 이유

Player Prefab은 별도 Scene에서 완성한 뒤 `NetworkManager`에 직접 등록한다. Scene 제작 단계에서는 슬롯을 비워둔다.

## 스폰 위치를 마커로만 두는 이유

스폰 스크립트가 없는 상태에서는 `NetworkManager`가 플레이어를 원점에 생성한다. 마커는 위치 기준만 표시하고, 실제 사용은 스폰 스크립트 작업에서 연결한다.

ProtoField에서는 `PlayerSpawner`가 이 마커(`SpawnPoint_1`, `SpawnPoint_2`)에 Player를 생성한다(`EntrySystem.md`). 새 Scene에서도 마커는 Transform만 두고, 생성은 Spawner가 맡는다.

## Build Profile에 Scene을 등록하는 이유

`Enable Scene Management`가 켜진 `NetworkManager`가 있는 Scene이 빌드 목록에 없으면, Play 시 확인 창이 뜬다. 안내 내용은 이 Scene이 빌드 목록에 추가되지 않으면 클라이언트가 이 Scene에 동기화할 수 없다는 것이다. 2인 접속이 목적이므로 등록한다.

- 확인 창에서 `Yes`를 누르면 해당 Scene이 빌드 목록에 추가된다.
- `No - Continue`를 누르면 그대로 Play는 진행되지만, 클라이언트가 동기화할 수 없고 Play할 때마다 확인 창이 다시 뜬다.

Title은 처음에 빌드 목록 맨 뒤에 추가했고, ProtoTitle을 삭제할 때 순서 0(메인)으로 옮겼다.

## Title은 ProtoTitle을 복사해 만들었다

입장 Scene의 네트워크 구성(`NetworkManager` 설정, `ConnectionApprover`, `TitleConnectionUI`의 필드 연결)을 다시 만들면 빠뜨리기 쉽다. Scene 파일을 복사하면 구성이 그대로 유지되고, 외형(Canvas, 카메라 배경)만 바꾸면 된다. 그 뒤 두 Scene의 설정이 같은 것을 확인하고 ProtoTitle을 삭제했다.

## 필드 시스템 오브젝트는 한 번에 복사한다 (2026-12-29)

`GameMatchRuler`, `FieldItemSpawner`, `PlayerSpawner`, `GameClient`, `ClientUI`, `DetectSystem`을 따로 복사하면 서로의 참조가 원래 Scene을 가리키거나 끊긴다. 한 번에 같이 복사하면 묶음 안의 참조가 새 Scene 것으로 유지되고, `PlayerSpawner.spawnPoints`(묶음 밖의 마커)만 다시 연결하면 된다. 새로 만드는 것보다 설정 값(카운트다운, 스케줄러 숫자, 후보)이 ProtoField와 같게 유지된다.

## URP는 Scene 컴포넌트만 맞추는 이유

프로젝트 렌더 파이프라인이 이미 URP이므로 Scene에서는 `UniversalAdditionalLightData`, `UniversalAdditionalCameraData`, `Global Volume`만 구성한다.

## Global Volume이 기존 프로필을 참조하는 이유

새 프로필을 만들지 않고 기존 프로필(`SampleSceneProfile.asset`)을 참조해 구성을 단순하게 유지한다. 대신 이 프로필을 수정하면 참조하는 모든 Scene에 반영된다.

## 필드를 닫는 이유 (2026-12-27)

낙사나 복귀 같은 시스템을 만드는 것보다, 필드 쪽에서 나가지 못하게 막는 것이 단순하고 매치 규칙을 바꾸지 않는다. 경계 모양은 필드마다 다르게 해도 되므로 규칙은 "닫혀 있을 것"만 정하고 모양은 정하지 않는다(사용자 결정).

## 엄폐물을 점프보다 확실히 높게 두는 이유 (2026-12-28)

엄폐물 윗면이 점프 정점 근처에 있으면 발이 꼭대기에 걸쳐 멈춘 것처럼 보인다(매달림 느낌). Player의 점프나 물리를 바꾸는 대신 필드 쪽에서 높이 구간을 피하는 것이 단순하다. 1.6 m(정점 + 약 0.35 m)와 1.7 m(머리까지 거의 가림) 중 사용자가 1.7 m를 골랐다.

## 낮은 엄폐물은 카메라만 무시하게 한다 (2026-12-31)

처음에는 Collider를 모양에 맞추는 것(드럼통 Capsule)만으로 고치려 했다. 그 뒤에도 낮은 엄폐물을 등지면 카메라가 머리 뒤까지 당겨졌다. 원인이 Collider 크기가 아니라 높이(엄폐물이 머리와 카메라 사이를 가림)였기 때문이다. 엄폐물을 2.2 m 이상으로 높이면 엄폐물 높이 규칙(1.7 m)과 맵 시야가 바뀌고, 새 레이어는 여러 시스템을 고쳐야 한다. 그래서 카메라만 그 소품을 무시하는 표시 컴포넌트(`CameraPassThrough`)를 쓰기로 했다(사용자 결정 B안).

---

# 미검증 항목

- `Global Volume` 프로필을 Scene 간에 공유했을 때 의도치 않은 영향이 있는지 확인하지 않았다.
- (확인됨) Title에서 방 만들기, 참가, ProtoField 입장, 두 Player의 `SpawnPoint_1`/`SpawnPoint_2` 생성은 사용자가 확인했다(`EntrySystem.md`). 리팩토링 후 새 `Player`로 Title → ProtoField 흐름이 정상 동작하는 것도 사용자가 확인했다(2026-12-24).
- (2026-12-28) ProtoField 낮은 벽 1.7 m에서 점프 시 매달림 느낌이 사라졌는지 Play 모드에서 확인하지 않았다.
- (2026-12-29) ProtoField2~4에서 Room → Enter로 들어가 두 Player 생성, 매치 시작, 무기·아이템 스폰이 되는지 Play 모드에서 확인하지 않았다.
- (2026-12-30) 맵 디자인 후 네 맵 모두 Play 모드에서 확인하지 않았다(엄폐물 콜라이더, 투명 벽 빈틈, 발소리 표면).
- (2026-12-31) 낮은 엄폐물을 등졌을 때 카메라(`CameraPassThrough`), 숲 회색 바위 충돌·올라서기를 Play 모드에서 확인하지 않았다(`claude/CameraPropCollisionSync.md`의 "4. 확인 방법").

---

# 확장 시 고려사항

아래는 현재 구성에 포함되지 않으며, 필요해질 때 별도 작업으로 검토한다.

- **스폰 스크립트 (완료):** 마커 위치로 플레이어를 생성하는 로직. ProtoField의 `PlayerSpawner`로 구현했다(`EntrySystem.md`)
- **접속 인원 제한 (완료):** `NetworkManager` 자체에는 인원 제한이 없다. Title `NetworkManager`의 `ConnectionApprover`로 구현했다(`EntrySystem.md`)
- **입장 Scene 정리 (완료):** Title을 빌드 순서 0으로 정하고 ProtoTitle을 삭제했다
- **Test 에셋 2개는 남긴다 (사용자 결정, 2026-12-24):** `Assets/Prefabs/Test/`의 `CustomeNetWork.asset`(Network Simulator 프리셋), `New Material.mat`. Scene, Prefab, 에셋 어디에서도 참조하지 않지만 지우지 않는다
- **SampleScene 전용 테스트:** `SampleScene.unity`, `ConnectionUIforTest.cs`(HOST/CLIENT 버튼)는 Player 기능 테스트용으로 그대로 둔다(사용자 결정)
- **지형 오브젝트:** 현재는 평면 바닥만 있다. (2026-12-27) ProtoField에는 2층 단상, 경사로, 엄폐물이 있다(`Environment`). (2026-12-29) ProtoField2~4는 경계 벽만 있고 지형은 맵 기획 후 만든다. (2026-12-30) 네 맵 모두 지형이 있다(위 "맵 디자인").
- **카메라 시스템:** 현재는 고정 위치의 기본 카메라다
- **낙사·복귀 처리:** 없음. 필드를 닫아서 막는다(위 "필드 규칙"). 필요해지면 매치 규칙으로 따로 정한다
  - (2026-12-30) 낙사 맵 두 개가 생겨 필요해졌다. System 담당이 `FallZone`으로 처리했다(`claude/FieldGimmickRequest.md`, 위 "1-1")
