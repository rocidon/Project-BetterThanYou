# EntrySystem

> 이 문서는 Title에서 방을 만들거나 방 코드로 참가해 ProtoField로 입장하는 입장 시스템을 기록한 문서이다.
> 친구 방 구도(Host가 방을 만들고 코드를 알려 주면 Client가 코드를 입력해 참가)를 전제로 한다.
> 입장 UI, Unity Relay 전환, 귀환 흐름 등 남은 작업을 진행할 때 현재 구조와 확인 상태를 확인하는 용도로 사용한다.
>
> **변경 (2026-12-29, 사용자 결정): Room(대기실)이 생겼다.** Title에는 Create Room과 Join만 남는다. Host는 방을 만들면 바로 **Room Scene**으로 가고, Client는 접속하면 자동으로 Room에 들어간다. Room에서 Host가 맵을 고르고(맵 4개), Client가 Ready하면 Host가 Enter로 고른 Field에 들어간다. **Room에 있을 때만 참가를 받는다**(매치 중 참가 거절). 방 코드 표시·복사·Start는 Room으로 옮겼다. 상세는 `claude/RoomSystem.md`. 아래 본문 중 "1. 방 만들기"~"5. 늦게 참가"와 Title의 Copy/Start 설명은 **이전 흐름**이며, 새 흐름은 "Room 흐름 (2026-12-29)"을 본다. 컴파일 오류 0건, Play 모드 미확인.
>
> **알림 반영 (2026-12-28, 연출 담당 `연출/TitleIntroEntryNotice.md`):** 게임을 켠 뒤 처음 Title에서는 약 11초 인트로가 재생되고, **끝나기 전에는 Title 버튼(Create Room, Join, 설정)이 눌리지 않는다**(`TitlePanel`의 `CanvasGroup`). 아무 키로 Skip하면 바로 눌린다. Room·게임에서 Title로 돌아오면 인트로 없이 바로 눌린다. 연출은 `TitleConnectionUI`가 켜고 끄는 오브젝트의 `SetActive`를 쓰지 않는다. MPPM에서는 가상 플레이어 창마다 처음 한 번 인트로가 나온다. 입장 코드 변경은 없다.

---

# 개요

- **목적:** Title에서 네트워크 세션을 만들고, 두 Player가 모이면 ProtoField로 함께 이동해 매치를 진행한다.
- **입장 Scene:** `Title`(UI 에셋으로 꾸민 화면) 하나이며 메인 Scene(빌드 순서 0)이다. 동작 확인용으로 쓰던 `ProtoTitle`은 Title과 설정이 같음을 확인한 뒤 삭제했다(사용자 결정: "시스템 구조가 완성이 되었다면 ProtoTitle은 삭제").
- **입장 방식 (사용자 결정):** 친구 방 구도. Host가 "방 만들기"로 방 코드를 받고, Client가 방 코드를 입력해 참가한다. 버튼 구성은 기존 HOST/CLIENT 버튼과 같은 방식이다.
- **Player 생성 위치 (사용자 결정):** Title에서는 Player를 만들지 않는다. ProtoField의 `PlayerSpawner`가 `SpawnPoint`에 Player를 생성한다.
- **방 코드 (사용자 결정, 2026-12-26):** 전처리기로 나눈다. **빌드는 B안(Unity Relay Join Code)**, **Unity 에디터(MPPM 포함)는 A안(IPv4 + 포트를 코드로 표기)**이다. 에디터에서 Relay를 시험할 때는 `Tools > Claude > Relay In Editor`로 `RELAY_IN_EDITOR` 정의 기호를 켠다(아래 "Relay / LAN 전환").
- **취소 (사용자 결정, 2026-12-26):** Title에 취소 버튼을 둔다. Host는 만든 방을 닫고, Client는 접속(대기)을 그만둔다. 둘 다 처음 화면으로 돌아간다("10. 취소").
- **권한 구조:** 서버 권위. 접속 승인, Scene 이동, Player 생성은 모두 서버(Host)가 한다.
- **namespace:** 새 스크립트는 모두 `ClaudeScript`
- **관련 문서:** 매치 룰은 `GameMatchRuler.md`, Scene 구성은 `SceneBuild.md`, 카메라는 `ClientCamera.md`, UI는 `UISystem.md`, 필드 아이템은 `FieldItemSpawner.md`에 기록되어 있다.

---

# 구조

## 구성요소

| 구성 | 위치/파일 | 역할 |
|---|---|---|
| `RoomCode` | `Assets/Scripts/Network/Claude/RoomCode.cs` (static) | IPv4 주소와 포트를 방 코드로 변환(`Encode`)하고 되돌린다(`TryDecode`). 로컬 IPv4 주소를 구한다(`GetLocalIPv4`) |
| `ConnectionApprover` | `Assets/Scripts/Network/Claude/ConnectionApprover.cs` (`MonoBehaviour`, `RequireComponent(NetworkManager)`) | 접속 승인(인원 제한). 입장 Scene(Title)의 `NetworkManager` 오브젝트에 붙는다 |
| `RoomSession`, `RoomUI`, `FieldMapList` (2026-12-29) | `Assets/Scripts/Network/Claude/Room/` | Room 상태(맵, 인원, Ready, 방 코드, 이동 중), 입장, 나가기, 기본 화면. `claude/RoomSystem.md` |
| `TitleConnectionUI` | `Assets/Scripts/Network/Claude/TitleConnectionUI.cs` (`MonoBehaviour`) | 방 만들기(**만들면 Room으로 이동**, 2026-12-29), 코드 입력 참가, **취소**, 상태 표시, Room·게임에서 돌아왔을 때 남긴 문구 표시. ~~방 코드 표시·복사, 입장 시작~~(Room으로 옮김). 입장 Scene(Title)의 `Canvas`에 붙는다. 상태 문구가 바뀔 때 `StatusChanged(문구, TitleStatusKind)`를 발행하고 `CurrentStatus`/`CurrentStatusKind`를 공개한다(UI 연결용, 2026-12-24, `claude/EntryUIRequest.md`). 파일 맨 위 전처리기(`CLAUDE_USE_RELAY`)로 Relay / LAN을 고른다(2026-12-26) |
| `RelayConnector` | `Assets/Scripts/Network/Claude/RelayConnector.cs` (static, 2026-12-26) | UGS 초기화와 익명 로그인(`EnsureSignedInAsync`), Relay 방 만들기(`CreateRoomAsync` → Join Code), 참가(`JoinRoomAsync`), 입력 코드 정리(`TryNormalizeJoinCode`). `UnityTransport`에 Relay 정보를 넣기까지만 하고 `StartHost`/`StartClient`는 `TitleConnectionUI`가 한다 |
| `RelayInEditorMenu` | `Assets/Scripts/Network/Claude/Editor/RelayInEditorMenu.cs` (에디터 전용, 2026-12-26) | 메뉴 `Tools > Claude > Relay In Editor`. Standalone 정의 기호 `RELAY_IN_EDITOR`를 켜고 끈다(체크 표시). Play 중에는 비활성 |
| `PlayerSpawner` | `Assets/Scripts/GameSystem/Claude/PlayerSpawner.cs` (`NetworkBehaviour`) | ProtoField에서 접속한 Client마다 `SpawnPoint`에 Player를 생성한다. 매치 재시작 시 `MoveToSpawnPoint(clientId)`로 Player를 배정된 `SpawnPoint`로 되돌린다. 서버 전용 |
| `SessionExit` | `Assets/Scripts/Network/Claude/SessionExit.cs` (static) | 세션 종료. `LeaveToTitle()`(네트워크 종료, `NetworkManager` 파괴, 커서 해제, Title 로드), `QuitGame()`(네트워크 종료 후 게임 종료, 에디터에서는 Play 정지), `IsLeaving`(직접 나가는 중). (2026-12-29) `LeaveToTitle(문구, 종류)`: Title에 돌아가 보일 문구를 남긴다, `TakePendingMessage`: Title이 한 번 꺼낸다 |
| `GameClient` (수정) | `Assets/Scripts/GameSystem/Claude/Client/GameClient.cs` (UI 리팩토링으로 `Test/`에서 옮김, 2026-12-24) | 메뉴 이벤트(`LeaveRequested`, `QuitRequested`)를 `SessionExit`에 연결한다. Host와 끊기면 `ReturningToTitle(초)`를 발행하고 `returnToTitleDelay`(3초) 뒤 Title로 돌아간다. 결과 UI용 이벤트는 `claude/MatchResultUIRequest.md` |
| `GameMatchRuler` (수정) | `Assets/Scripts/GameSystem/Claude/GameMatchRuler.cs` | 접속 승인 코드를 제거했다(`Start` 등록, `ApproveConnection`, `isApprovalRegistered`, `MatchFullReason`). 승인은 `ConnectionApprover`가 맡는다. 준비 등록, HP 0 종료, 연결 끊김 종료, 재시작은 그대로이다. (위치 초기화 작업) `playerSpawner` 필드를 추가해 재시작 시 `MoveToSpawnPoint`를 호출한다 |

## Inspector 설정

### `ConnectionApprover`

| 필드 | 기본값 | 내용 |
|---|---|---|
| `maxPlayers` | 2 | 접속을 받는 최대 인원(Host 포함) |
| (실행 중) `AcceptingJoins` | true | (2026-12-29) 새 접속을 받을지. Room에서 켜고 Enter로 Field에 갈 때 끈다. 꺼져 있으면 Host 외 접속을 `"Match started"`로 거절 |
| (실행 중) `RoomCode` | - | (2026-12-29) 방 코드. Title이 방을 만들 때 넣고 Room이 모든 화면에 보인다 |

### `TitleConnectionUI`

| 필드 | 기본값 | 내용 |
|---|---|---|
| `roomSceneName` (2026-12-29) | `"Room"` | 방을 만든 뒤 Host가 이동할 Scene. 이전 `fieldSceneName`(`ProtoField`)은 없앴다. 이동할 Field는 Room에서 고른다 |
| `port` | 7777 | 방을 만들 때 사용하는 포트. LAN 방 코드(에디터)에서만 쓴다 |
| `createRoomButton` | `CreateRoomButton` | 방 만들기 버튼 |
| ~~`roomCodeText`, `copyCodeButton`, `startButton`~~ | - | (2026-12-29) 없앴다. Room 화면으로 옮김 |
| `roomCodeInput` | `RoomCodeInput` (`TMP_InputField`) | 방 코드 입력 |
| `joinButton` | `JoinButton` | 참가 버튼 |
| `cancelButton` | `CancelButton` (UI 담당이 만들어 연결, 2026-12-26, `claude/EntryUIRequest.md`) | 취소 버튼. (2026-12-29) Host는 방을 만드는 중, Client는 접속 중에만 켜진다. 비어 있어도 다른 동작에는 문제가 없다 |
| `statusText` | `StatusText` | 접속 상태 표시 |

### `PlayerSpawner`

| 필드 | 내용 |
|---|---|
| `playerPrefab` | 생성할 Player Prefab. **`Player`** (`Assets/Prefabs/Claude/Player.prefab`, 리팩토링 1단계에서 `DummyPlayerBlendVer1`에서 바꿈, `claude/PlayerRefactor.md`) |
| `spawnPoints` | 생성 위치 목록 (`SpawnPoint_1`, `SpawnPoint_2`) |

### `GameClient` (나가기 관련)

| 필드 | 기본값 | 내용 |
|---|---|---|
| `returnToTitleDelay` | 3 | Host와 끊긴 뒤 결과를 보여 주고 Title로 돌아가기까지 기다리는 시간(초, 실제 시간 기준) |

## Title UI 구성 (Title의 `Canvas`)

| 오브젝트 | 역할 |
|---|---|
| `Canvas` | `TitleConnectionUI`가 붙는다 |
| `TitlePanel` | Title UI 묶음 |
| `TitlePanel/TitleLogo` | 로고 이미지 |
| `TitlePanel/TitleText` | 로고 옆 `I'M` 태그 |
| `TitlePanel/CreateRoomButton` | 방 만들기 |
| `TitlePanel/RoomCodeText` | **(2026-12-29) 쓰지 않음.** 코드는 Room에 보인다. UI 담당이 지운다(`claude/RoomUIRequest.md`) |
| `TitlePanel/CodeButtonRow/CopyCodeButton` | **(2026-12-29) 쓰지 않음.** Room으로 옮김. 지우기 전까지 눌러도 반응이 없다 |
| `TitlePanel/CodeButtonRow/StartButton` | **(2026-12-29) 쓰지 않음.** Room의 Enter로 바뀜 |
| `TitlePanel/RoomCodeInput` | 방 코드 입력 |
| `TitlePanel/JoinButton` | 입력한 코드로 참가 |
| `TitlePanel/StatusText` | 접속 상태 표시 |
| `TitlePanel/CancelButton` (2026-12-26) | 방 닫기 / 참가 취소. `TitleConnectionUI.cancelButton`에 연결됨(UI 담당). 켜고 끄는 것은 `TitleConnectionUI`가 한다("10. 취소") |
| `TitlePanel/SettingsButton` (2026-12-27, UI 담당) | 오른쪽 위 설정 버튼. 누르면 `Canvas/SettingsPanel`의 `SettingsPanelUI.Open`을 부른다(Inspector 클릭 연결). **`TitleConnectionUI`와 관계없다**(입장 코드는 바뀌지 않음) |
| `Canvas/SettingsPanel` (2026-12-27, UI 담당) | 설정 창(`SettingsPanel.prefab` 인스턴스, 게임 중 ESC 메뉴의 `SETTINGS`와 같은 창). `TitlePanel` 밖, Canvas의 마지막 자식이라 Title UI 위에 그려진다. ESC로 닫힌다(`closeOnEscape`). 내용(해상도, 사운드, 키)은 `UISystem.md`의 "설정 화면" |

- **설정 창과 입장 흐름 (2026-12-27):** 설정 창은 입장 상태(방 만들기, 참가, 취소)를 바꾸지 않는다. 방을 만든 뒤나 참가 대기 중에 설정 창을 열고 닫아도 세션은 그대로 유지된다. 다만 창이 열린 동안 Host가 `Start`를 누를 수는 없다(창이 Title 버튼 위를 덮는다). 대기 중인 Client는 창이 열려 있어도 Host의 `Start`로 ProtoField에 함께 이동한다. 이때 창은 Title과 함께 사라진다.

UI 문구는 영어만 쓴다. Title에 쓴 폰트(Orbitron, Teko, ChakraPetch)에 한글 글리프가 없기 때문이다. Title의 배치와 꾸미기는 `UISystem.md`의 "Title UI (Title, 꾸민 화면)"에 기록되어 있다.

## 서버 전용 데이터 (`PlayerSpawner`)

- ClientId → 사용 중인 `SpawnPoint` 인덱스 (`Dictionary`). 연결이 끊기면 해당 자리를 비운다. `TryGetSpawnPoint`와 `MoveToSpawnPoint`가 이 값으로 Client의 스폰 위치를 찾는다.

---

# 흐름

## Room 흐름 (2026-12-29, 현재)

1. **Host:** `Create Room` → (빌드는 Relay 로그인·방 만들기) → `StartHost` → 방 코드를 클립보드에 복사하고 `ConnectionApprover.RoomCode`에 넣는다 → `NetworkManager.SceneManager.LoadScene("Room")`. Title 문구 `Room created. Code copied. Entering the room...`. 이때부터 취소 버튼은 꺼진다(Room의 Leave로 나간다).
2. **Client:** 코드 입력 → `Join` → 접속되면 `Connected. Entering the room...` → NGO Scene 동기화로 Room에 자동으로 들어간다.
3. **Room:** Host가 맵을 고르고, Client가 Ready하면 Host의 Enter가 켜진다. Enter → `AcceptingJoins` 끔 → 고른 맵으로 NGO Scene 이동(두 Player 함께). 이후 Field의 Player 생성("6. Player 생성")과 매치는 그대로이다.
4. **매치 중 참가:** 거절된다(`Match started` → Title `The match has already started.`). 아래 "5. 늦게 참가"는 더 이상 일어나지 않는다.
5. **Room에서 나가기:** Host = 방 닫기(둘 다 Title, Client는 `The host closed the room.`), Client = 혼자 Title(`You left the room.`).
6. **게임 중 나가기:** 그대로 Title("9. 나가기 / 게임 종료").

상세, 동기화 값, 확인 순서는 `claude/RoomSystem.md`.

## (이전 흐름) 1. 방 만들기 (Host)

아래는 LAN(에디터) 흐름이다. 빌드(Relay)에서는 1~3이 "Relay / LAN 전환"의 Host 흐름으로 바뀌고 4부터는 같다.

1. `CreateRoomButton`을 누르면 `RoomCode.GetLocalIPv4()`로 로컬 IPv4 주소를 구한다.
2. `UnityTransport.SetConnectionData(로컬 IPv4, 7777, 0.0.0.0)`으로 주소를 설정한다. 수신 주소(listen)는 `0.0.0.0`이다.
3. `StartHost`를 호출한다. Host 자신의 접속도 `ConnectionApprover`를 거친다.
4. `RoomCode.Encode`로 만든 방 코드를 `RoomCodeText`에 표시하고 클립보드(`GUIUtility.systemCopyBuffer`)에 복사한다.
5. `CopyCodeButton`, `StartButton`을 표시한다. 로그 `[Entry] 방 생성: CODE (ip:port)`를 남긴다.
6. Title에서는 Player를 만들지 않는다(`PlayerPrefab`이 비어 있어 `CreatePlayerObject`가 false).

## 2. 방 코드 전달

Host가 방 코드를 Client에게 알려 준다. 코드는 만들 때 이미 클립보드에 복사되며, `CopyCodeButton`으로 다시 복사할 수 있다.

## 3. 입장 시작 (Host)

1. Host가 `StartButton`을 누른다.
2. `NetworkManager.SceneManager.LoadScene("ProtoField", LoadSceneMode.Single)`을 호출한다.
3. 접속해 있는 Client도 NGO Scene 동기화로 함께 ProtoField로 이동한다.
4. `NetworkManager`는 `DontDestroyOnLoad`라 ProtoField로 그대로 넘어간다.

## 4. 참가 (Client)

아래는 LAN(에디터) 흐름이다. 빌드(Relay)에서는 2~3이 "Relay / LAN 전환"의 Client 흐름으로 바뀐다.

1. `RoomCodeInput`에 방 코드를 입력하고 `JoinButton`을 누른다.
2. `RoomCode.TryDecode`로 IP와 포트를 얻는다. 실패하면 참가하지 않는다.
3. `UnityTransport.SetConnectionData(ip, port)` 후 `StartClient`를 호출한다.
4. 상태 표시가 바뀐다.
   - 접속 중: `Connecting...`
   - 접속 완료: `Connected. Waiting for the host to start.`
5. Host가 입장을 시작하면 Client도 ProtoField로 이동한다(3. 입장 시작).

## 5. Host가 이미 ProtoField에 있을 때 늦게 참가

1. Host가 입장을 시작한 뒤에도 Client는 Title에서 방 코드로 참가할 수 있다.
2. 접속하면 NGO Scene 동기화로 Client가 현재 Scene(ProtoField)을 로드한다.
3. 동기화가 끝나면(`SynchronizeComplete`) 서버의 `PlayerSpawner`가 그 Client의 Player를 생성한다.

## 6. Player 생성 (서버, ProtoField)

1. `PlayerSpawner.OnNetworkSpawn`(서버)에서 `SceneManager.OnSceneEvent`를 구독한다. 접속한 Client가 Host뿐이면 여기서 바로 Host의 Player를 생성한다.
2. Scene 이벤트에서 Player를 생성한다.
   - `LoadComplete`(이 Scene에 대한 이벤트): Host 자신의 로드 완료와, 입장 시작으로 함께 이동한 Client의 로드 완료이다. Title에서 기다리던 Client가 있으면 Host의 Player도 이 시점에 생성한다(아래 "설계 결정"의 "Scene 로드 중 생성을 미룬다").
   - `SynchronizeComplete`: 늦게 참가한 Client의 Player를 생성한다.
3. `TrySpawn(clientId)`:
   - 그 Client가 이미 `PlayerObject`를 가지고 있으면 건너뛴다.
   - 비어 있는 첫 `SpawnPoint`를 고른다. 비어 있는 자리가 없으면 Spawner 위치에 경고 로그와 함께 생성한다.
   - `Instantiate` 후 `SpawnAsPlayerObject(clientId, destroyWithScene: true)`로 Spawn한다.
   - 로그 `[Entry] Client N의 Player 생성 (SpawnPoint_1)`를 남긴다.
4. 연결이 끊긴 Client의 `SpawnPoint` 자리를 비운다.
5. 생성된 Player는 기존 초기화 흐름(HP 초기화 → `GameMatchRuler.RegisterReadyPlayer`)을 그대로 거쳐 매치에 참가한다(`GameMatchRuler.md`).

## 7. 접속 거부 (서버)

1. `ConnectionApprover`는 `Start`에서 `ConnectionApprovalCallback`을 등록하고 `OnDestroy`에서 지운다. Connection Approval이 꺼져 있으면 경고 로그를 남긴다.
2. 현재 접속 수(`ConnectedClientsIds.Count`, Host 포함)가 `maxPlayers` 이상이면 거부한다. `Reason`은 `"Room is full"`(`ConnectionApprover.RoomFullReason`)이고, 서버에 로그 `[Entry] 접속 거부: Client N (현재 x/y)`를 남긴다.
3. 그보다 적으면 승인한다. `CreatePlayerObject`는 `PlayerPrefab != null`이므로 입장 Scene에서는 false이다.
4. 거부된 Client는 연결이 끊긴다.
   - `TitleConnectionUI`가 사유가 `"Room is full"`이면 `The room is full.`을, 그 외(주소가 틀림, 시간 초과, Host 종료 등)에는 `Could not connect to the room.`을 표시하고 UI를 처음 상태로 되돌린다. 사유 원문은 로그 `[Entry] 접속 종료: ...`로 남긴다. 서버가 사유를 보내지 않으면 NGO가 만든 내부 문자열이 오기 때문에 원문을 화면에 그대로 쓰지 않는다(코드 검토에서 발견).
   - 거부는 Title에서 일어나고 Title에는 `GameClient`가 없으므로, `[Match] 접속 종료 사유` 로그는 출력되지 않는다.

## 8. 재시작 시 위치 초기화 (서버, ProtoField)

사용자 결정("위치만 초기화, 방향은 카메라 담당에게 요청")으로 추가했다. ProtoField에서 재시작 후 두 Player가 스폰 위치로 바로 돌아오는 것을 사용자가 확인했다(리팩토링 전 Player 기준). 몸 방향은 카메라 담당이 만든 `ServerResetYaw`로 이후에 추가했다(7번, Play 모드 미확인).

1. 매치 재시작 시 `GameMatchRuler.RestartMatch`가 Player마다 `PlayerSpawner.MoveToSpawnPoint(clientId)`를 호출한다(`GameMatchRuler.md`의 "3-1. 재시작").
2. `MoveToSpawnPoint`는 `TryGetSpawnPoint`로 그 Client에 배정된 `SpawnPoint`를 찾는다. 없으면 경고 로그 `[Entry] Client N의 스폰 위치가 없어 위치를 되돌리지 않습니다.`를 남기고 false를 반환한다.
3. `ConnectedClients[clientId].PlayerObject`를 얻는다. 옮길 수 없으면 false를 반환한다.
4. Rigidbody의 `linearVelocity`/`angularVelocity`를 0으로 만들고 `body.position`을 스폰 위치로 맞춘다.
5. `NetworkTransform.Teleport(position, rotation, scale)`(서버 권위)로 옮긴다. 다른 화면에서도 보간 없이 바로 이동한다. `NetworkTransform`이 없으면 `transform.SetPositionAndRotation`으로 대신한다.
6. **몸 방향이 `Teleport`만으로는 돌아가지 않는 이유:** 서버의 `PlayerMovement.ApplyRotation`이 매 `FixedUpdate`마다 몸을 오너 카메라 yaw로 돌려 `Teleport`의 회전을 덮어쓴다. 그래서 카메라 yaw를 바꿔야 한다.
7. **몸 방향 되돌리기 (2026-12-24, 카메라 담당 요청 처리):** 위치를 옮긴 직후 Player 안의 `ClaudeScript.PlayerCameraController`를 찾아 `ServerResetYaw(point.eulerAngles.y)`를 호출한다. 카메라 쪽이 오너에게 RPC를 보내 오너 카메라 yaw를 스폰 방향으로 바꾸고, 서버 Movement가 그 yaw로 몸을 돌린다(`ClientCamera.md`의 "매치 재시작 시 yaw를 스폰 방향으로 되돌리기").
   - `PlayerCameraController`를 찾지 못하면 경고 `[Entry] Client N의 Player에서 PlayerCameraController를 찾지 못해 방향은 되돌리지 않습니다.`를 남기고 위치만 되돌린다. 원본 프로토타입이 지워진 뒤(2026-12-24) 이 경우는 Player Prefab 구성이 바뀌었을 때뿐이라, 조용히 넘어가지 않게 경고로 바꿨다(이전에는 원본 Player를 위해 경고 없이 넘어갔다).
   - 오너에게 RPC가 도착하기 전(왕복 지연) 동안은 몸이 이전 카메라 방향을 유지한다. pitch는 되돌리지 않는다.
   - 컴파일 오류 0건. Play 모드에서는 아직 확인하지 않았다.

## 9. 나가기 / 게임 종료 (로컬)

사용자 결정으로 추가했다. 아래 동작을 사용자가 모두 Play 모드에서 확인했다("확인된 사항").

1. `GameClient.Start`에서 `uiManager.Menu`(`MenuUI`)를 찾아 `LeaveRequested += SessionExit.LeaveToTitle`, `QuitRequested += SessionExit.QuitGame`으로 구독한다. `OnDestroy`에서 해제한다. 메뉴가 없는 Scene에서는 구독하지 않는다. (UI 작업) 이제 SampleScene과 ProtoField 모두 `ClientUI` Prefab으로 메뉴가 있다(`UISystem.md`의 "ClientUI Prefab").
2. **`LeaveToTitle()`:**
   1. `IsLeaving`을 켠다. 이미 켜져 있으면 아무것도 하지 않는다(버튼 중복 입력 방지).
   2. `NetworkManager.Shutdown()`을 호출한다. 정상 종료라 상대는 시간 초과를 기다리지 않고 바로 끊김을 안다.
   3. `NetworkManager` 오브젝트를 파괴한다. `DontDestroyOnLoad`라 남아 있으면 Title의 `NetworkManager`와 두 개가 된다.
   4. 커서 잠금을 풀고 보이게 한다. 카메라가 잠근 상태로 Title에 가면 버튼을 누를 수 없기 때문이다. 카메라 코드는 고치지 않았다.
   5. 일반 Scene 로드(`SceneManager.LoadScene("Title", Single)`)로 Title을 연다. 네트워크는 이미 꺼졌으므로 NGO Scene 로드를 쓰지 않는다.
   6. Title이 로드되면 `IsLeaving`을 끈다.
3. **`QuitGame()`:** `IsLeaving`을 켜고 `NetworkManager.Shutdown()` 후 `Application.Quit()`을 호출한다. 에디터에서는 `Application.Quit`이 동작하지 않으므로 Play 모드를 끈다.
4. **메뉴는 닫지 않는다 (입장 담당 결정):** 닫으면 `OpenStateChanged(false)`가 발행되어, 카메라 쪽이 구독한 경우 나가는 순간 커서를 다시 잠가 2-4와 충돌한다. 메뉴는 Scene과 함께 사라진다.
5. **직접 나감 표시:** `GameClient.HandleClientDisconnect`는 `ShutdownInProgress` 또는 `SessionExit.IsLeaving`이면 상대 이탈로 처리하지 않는다. 직접 나간 쪽에는 `Win (상대 이탈)`이 출력되지 않는다.
6. **남은 Player 처리:**
   - **Host가 나간 경우 (사용자 결정, A안):** 남은 Client는 매치 중이면 `[Match Result] Win (상대 이탈)`을 출력하고, `[Match] Host와 연결이 끊겨 3초 뒤 Title로 돌아갑니다.` 로그 후 `returnToTitleDelay` 뒤에 `LeaveToTitle()`을 호출한다. 이유: 상대의 탈주로 이긴 것을 알 수 있어야 한다(사용자). 매치 중이 아닐 때(대기 중) Host가 나가도 같은 방식으로 Title로 돌아간다. 서버가 없어 그 Scene에서 할 수 있는 일이 없기 때문이다.
   - **Client가 나간 경우:** 따로 처리하지 않는다. Host가 남고, `GameMatchRuler`가 Host 승리로 끝낸 뒤 대기 상태로 돌아간다. 다른 Client는 방 코드로 다시 참가할 수 있다.
7. SampleScene에서도 같은 코드가 동작한다. SampleScene에서 나가면 Title로 이동한다.

## 10. 취소 (Title, 2026-12-26, 사용자 결정)

- **별도 취소 버튼 하나를 둔다 (사용자 결정, 2026-12-26):** 방에 대한 일(방 만들기, 참가)이 생겼을 때만 나타나고 평소에는 숨는다. 기존 버튼(`Create Room`, `Join`)이 `Cancel`로 바뀌는 방식도 검토했으나, 같은 자리를 두 번 눌러 바로 취소되는 실수를 피하려고 지금 방식을 쓴다. 나중에 바꿔도 `TitleConnectionUI`의 버튼 처리만 바뀐다.

| 상황 | 취소 버튼 | 누르면 |
|---|---|---|
| 처음 화면 | 꺼짐 | - |
| Host: Relay 방을 만드는 중(`Creating a room...`) | 켜짐 | 기다리던 응답을 버리고 처음 화면. 문구 `Room closed.` |
| Host: 방을 만든 뒤, `Start` 전 | 켜짐 | 네트워크를 끄고(`Shutdown`) 처음 화면. 문구 `Room closed.`. 들어와 있던 Client는 끊기고 `The host closed the room.`을 본다 |
| Host: `Start`를 누른 뒤 | 꺼짐 | Scene 이동이 시작되어 취소할 수 없다 |
| Client: 접속 중(`Connecting...`) 또는 대기 중(`Connected. Waiting…`) | 켜짐 | 네트워크를 끄고 처음 화면. 문구 `Join canceled.` |

1. **세션 번호(`attemptId`):** 방 만들기·참가를 시작할 때와 취소할 때 1씩 늘린다. Relay 응답(비동기)이 도착했을 때 번호가 바뀌어 있으면 그 응답을 버린다. 취소 뒤에 늦게 온 응답으로 방이 다시 열리지 않는다. 버린 Relay 방은 쓰지 않으면 Relay가 저절로 정리한다.
2. **직접 끈 것과 실패를 구분한다(`waitingForShutdown`):** 취소로 `Shutdown`을 부르면, 그 뒤 오는 끊김 콜백은 실패 문구(`Could not connect…`)로 바꾸지 않는다.
3. **Shutdown이 끝날 때까지 다시 시작을 막는다:** `Shutdown`은 바로 끝나지 않는다(`ShutdownInProgress`). 그 사이에 방 만들기·참가를 누르면 시작이 실패할 수 있어, `NetworkManager.OnServerStopped`/`OnClientStopped`가 올 때까지 `CreateRoomButton`, `RoomCodeInput`, `JoinButton`을 비활성으로 둔다.
4. **Host가 방을 닫았을 때 Client 문구:** Client가 한 번이라도 접속된 뒤(`OnClientConnectedCallback`) 끊기면 `The host closed the room.`(오류)을 보여 준다. 접속 전에 끊기면 기존처럼 `The room is full.` 또는 `Could not connect to the room.`이다.
5. `NetworkManager`는 파괴하지 않는다. Title의 `NetworkManager`를 그대로 다시 쓴다(게임 안 나가기의 `SessionExit.LeaveToTitle`과 다르다. 그쪽은 DontDestroyOnLoad로 넘어온 것을 지우고 Title을 다시 연다).

## Relay / LAN 전환 (2026-12-26, 사용자 결정)

### 전처리기

`TitleConnectionUI.cs` 맨 위에서 `CLAUDE_USE_RELAY`를 정한다.

```csharp
#if !UNITY_EDITOR || RELAY_IN_EDITOR
#define CLAUDE_USE_RELAY
#endif
```

| 실행 환경 | `RELAY_IN_EDITOR` | 방 코드 |
|---|---|---|
| 빌드 | 상관없음 | **Relay Join Code** |
| 에디터 / MPPM | 꺼짐 (기본) | **LAN 코드** `XXXXX-XXXXX` (지금까지와 같음) |
| 에디터 / MPPM | 켜짐 | Relay Join Code (에디터에서 Relay 시험) |

- `RELAY_IN_EDITOR`는 `Tools > Claude > Relay In Editor`로 켜고 끈다. Standalone Player Settings에 저장되므로 **시험이 끝나면 끈다**. 켜고 끌 때마다 다시 컴파일된다.
- `RelayConnector`와 Relay 패키지는 항상 컴파일된다. 전처리기는 `TitleConnectionUI`가 어느 흐름을 부를지만 고른다.
- 내부 테스트와 출시 빌드 구분은 "실행 중 선택(Inspector)" 안도 검토했으나, 사용자가 전처리기로 정했다.

### Host (Relay)

1. `CreateRoomButton` → 문구 `Creating a room...`(진행 중), 취소 버튼 켜짐.
2. `RelayConnector.EnsureSignedInAsync()`: UGS 초기화와 익명 로그인. 처음 한 번만 하고 이후에는 바로 끝난다. 실패하면 `Could not reach the online service.`(오류).
3. `CreateAllocationAsync(1)`(Host 외 1명) → `GetJoinCodeAsync` → `UnityTransport.SetRelayServerData(allocation.ToRelayServerData("dtls"))`. 실패하면 `Failed to create a room.`.
4. `StartHost` → Join Code를 `RoomCodeText`에 표시하고 복사한다. 이후는 LAN과 같다. 로그 `[Entry] 방 생성: CODE (Relay)`.

### Client (Relay)

1. `JoinButton` → 입력을 정리한다(공백 제거, 대문자). 비었거나 글자·숫자가 아닌 문자가 있으면 `Invalid room code.`.
2. 문구 `Connecting...`, 취소 버튼 켜짐. 로그인(Host와 같음).
3. `JoinAllocationAsync(code)` → `SetRelayServerData`. **없는 코드는 Relay가 바로 거절하므로** LAN처럼 60초를 기다리지 않고 `Could not connect to the room.`이 뜬다.
4. `StartClient` → 이후는 LAN과 같다(`Connected. Waiting…`, Host의 `Start`).

### 로그인 프로필

- 실행마다 새 프로필(`p` + 무작위 12자)로 익명 로그인한다. 같은 PC에서 빌드 2개나 MPPM 가상 플레이어를 띄워도 서로 다른 플레이어로 들어가야 Relay 시험이 되기 때문이다.
- 저장할 플레이어 데이터가 없어 매번 새 익명 플레이어여도 문제가 없다. 대신 Unity Cloud 대시보드의 플레이어 목록에 익명 플레이어가 계속 쌓인다.

### 준비 사항

| 항목 | 상태 |
|---|---|
| 패키지 `com.unity.services.multiplayer` 2.6.0 (Relay, Authentication 포함) | 설치함 (2026-12-26, `SceneBuild.md`) |
| Unity Cloud 대시보드에서 Relay 켜기 | 사용자가 켬 (2026-12-26) |

## 실행 위치

| 처리 | 서버(Host) | 클라이언트 |
|---|---|---|
| 방 만들기 (`StartHost`), 방 코드 생성 | O | X |
| 방 코드 해석, 참가 (`StartClient`) | X | O |
| 접속 승인 (`ConnectionApprover`) | O | X |
| ProtoField 로드 시작 (`LoadScene`) | O | X (동기화로 따라감) |
| Player 생성 (`PlayerSpawner`) | O | X |
| 재시작 시 위치 초기화 (`MoveToSpawnPoint`) | O | X |
| 나가기 / 게임 종료 (`SessionExit`) | O (자기 자신) | O (자기 자신) |
| Host 이탈 후 Title 자동 귀환 | X | O |
| 상태 표시 (`StatusText`) | O | O |

---

# 방 코드 형식

| 항목 | 내용 |
|---|---|
| 내용 | IPv4 주소 4바이트 + 포트 2바이트 = 48비트 |
| 표기 | Crockford Base32 10자, `XXXXX-XXXXX` |
| 예시 | `192.168.0.23:7777` → `60N00-1E7K1` |
| 입력 보정 | 대소문자, `-`, 공백을 무시한다. `O`는 `0`, `I`/`L`은 `1`로 읽는다 |
| 거부 | 길이가 맞지 않거나 포트가 0이면 실패한다 |
| 로컬 주소 | 동작 중(Up)이고 loopback이 아니며 Gateway가 있는 첫 NIC의 IPv4. 없으면 아무 IPv4, 그것도 없으면 `127.0.0.1` |

- 방 코드는 주소를 다른 형태로 적은 것일 뿐이며 보안 기능이 아니다.
- 같은 PC 또는 같은 LAN에서만 동작한다. NAT 통과 기능이 없다.
- 위 형식은 **에디터(LAN)** 방 코드이다. **빌드(Relay)**의 방 코드는 Relay가 만든 Join Code(지금은 6자, 영문 대문자·숫자)이며 입력 보정은 공백 제거와 대문자 변환만 한다.

---

# 설계 결정

## Scene 로드 중 생성을 미룬다 (코드 검토에서 발견)

- **문제:** Host가 `Start`를 누르면 NGO는 Host 쪽에서 ProtoField의 Scene 배치 오브젝트를 먼저 Spawn하고(`OnNetworkSpawn` 실행), 그 다음에 Client에 로드 이벤트를 보낸다(NGO 2.14 `NetworkSceneManager.OnSessionOwnerLoadedScene`, 패키지 소스 확인). 이때 `OnNetworkSpawn`에서 Host의 Player나 필드 아이템을 Spawn하면, 아직 Title에 있는 Client가 생성 메시지를 Title Scene에서 받는다. 이 오브젝트는 Scene 전환(Single) 때 Title과 함께 사라져, Client 화면에 Host의 Player와 Pickup이 보이지 않게 된다(서브 에이전트 검토, 패키지 소스 기준 추정).
- **수정:** 접속한 Client가 있는 상태(Host 포함 2명 이상)로 Scene이 로드되면, `PlayerSpawner`(Host의 Player)와 `FieldItemSpawner`(처음 배치)는 Host 자신의 `LoadComplete`까지 생성을 미룬다. 이 이벤트는 Client에 로드 이벤트를 보낸 뒤에 오므로, Client는 생성 메시지를 새 Scene 로드 중에 받아 보류했다가 처리한다.
- **확인:** 수정 후 함께 입장했을 때 Client 화면에 Host의 Player와 두 Pickup이 모두 보이는 것을 사용자가 Play 모드에서 확인했다. 수정 전 상태는 따로 재현하지 않았으므로, 문제가 실제로 일어났는지는 확인하지 않았다.
- 접속한 Client가 Host뿐이면 기다릴 이유가 없어 `OnNetworkSpawn`에서 바로 생성한다. SampleScene처럼 `StartHost`로 시작하는 Scene은 `LoadComplete`가 오지 않으므로 이 경로가 필요하다.
- 늦게 참가하는 Client(Host가 이미 ProtoField에 있음)는 Scene 동기화 데이터로 이미 있는 오브젝트를 받으므로 영향이 없다.

## Title에서는 Player를 만들지 않는다 (사용자 결정)

- **기존 초기화 흐름을 그대로 쓴다:** Player가 ProtoField 안에서 생성되므로 HP 초기화 → Ruler 등록 흐름이 SampleScene과 같다. Ruler, GameClient, UI 쪽 코드를 바꿀 필요가 없다.
- **카메라 문제가 생기지 않는다:** NGO는 Scene 전환 후에도 Player를 유지한다. Title에서 Player를 만들면 ProtoField 로드 시 Player 안의 `PlayerCameraController`가 파괴된 이전 Main Camera를 참조한다(`ClientCamera.md`의 알려진 문제). Player가 Scene 로드를 넘지 않으므로 입장 흐름에서는 이 문제가 생기지 않는다. Player를 Scene 로드 너머로 유지하게 되면 다시 적용된다.

## 접속 승인을 NetworkManager 오브젝트로 옮겼다

- 승인 콜백은 `StartHost`보다 먼저 등록되어야 한다. 입장 흐름에서는 `StartHost`가 Title에서 일어나지만 Ruler는 ProtoField에 있다. Ruler에 두면 방을 만드는 시점에 승인 콜백이 없다.
- `NetworkManager`와 함께 `DontDestroyOnLoad`로 유지되므로 ProtoField로 넘어간 뒤에도 인원 제한이 계속 적용된다.
- Ruler는 매치 룰만 맡고, 접속 인원 제한은 세션 쪽 책임으로 나눈다.

## 빌드는 B안, 에디터는 A안 (사용자 결정, 2026-12-26)

- 처음에는 "A를 진행하고 마지막에 B로" 정했고, 매치 작업이 끝난 뒤 전처리기로 나누기로 했다.
- **A안 (에디터):** IPv4 + 포트를 코드로 표기한다. 인터넷과 서비스 없이 바로 동작하며 같은 PC(MPPM) 테스트에 충분하다.
- **B안 (빌드):** Unity Relay의 Join Code를 방 코드로 쓴다. 다른 네트워크의 친구와도 접속할 수 있고, 없는 코드는 바로 거절된다.
- 바뀐 곳은 `TitleConnectionUI`의 방 만들기/참가 처리와 새 `RelayConnector`뿐이다. 매치·Ruler·나가기 코드는 그대로이다.

## 자동 로드 대신 Start 버튼을 둔다

방을 만들자마자 ProtoField로 이동하면 Host가 방 코드를 확인하고 전달할 화면이 사라진다. Host가 코드를 볼 수 있도록 Title에 머물고, 직접 `StartButton`으로 입장을 시작한다.

## GUID를 방 코드로 쓰지 않는다

GUID는 무작위 값이라 주소를 담고 있지 않다. 서버(중계·조회 서버) 없이는 GUID에서 접속 주소를 되돌릴 수 없다. A안은 서버가 없으므로 주소를 그대로 되돌릴 수 있는 형식(48비트 → Base32)을 쓴다.

## Title은 ProtoTitle을 복사해 만들었다 (UI 작업)

꾸민 입장 화면(`Title`)은 동작 확인용 입장 화면이던 ProtoTitle Scene 파일을 복사한 뒤 Canvas 외형과 카메라 배경만 바꿔 만들었다. `NetworkManager` 구성, `ConnectionApprover`, `TitleConnectionUI`의 필드 연결과 오브젝트 이름이 그대로이므로 입장 코드를 바꿀 필요가 없었다.

## ProtoTitle을 삭제했다 (사용자 결정)

- 삭제 전에 Title과 ProtoTitle의 `NetworkManager`, `UnityTransport`, `ConnectionApprover`, `TitleConnectionUI`, `EventSystem`/`InputSystemUIInputModule` 직렬화 값을 비교했고 차이는 0건이었다. 사용자가 Title에서 입장 흐름을 실행해 ProtoTitle과 같게 동작하는 것도 확인했다.
- 그 뒤 ProtoTitle(`Assets/Scenes/Claude/ProtoTitle.unity`)을 삭제했다(OS 휴지통으로 이동). Title이 유일한 입장 Scene이자 메인 Scene이다.
- 방 코드 관련 스크립트(`FieldItemSpawner.cs`, `PlayerSpawner.cs`, `ConnectionApprover.cs`, `TitleConnectionUI.cs`)의 주석에 적힌 "ProtoTitle"을 "Title"로 바꿨다. 코드 동작은 바뀌지 않았고 컴파일 오류는 0건이다.

---

# Scene 구성 요약

상세 구성과 빌드 순서는 `SceneBuild.md`의 "현재 Scene 역할"을 참고한다.

| Scene | 역할 | 입장 시스템 관련 구성 |
|---|---|---|
| `Title` (`Assets/Scenes/Claude/Title.unity`) | 입장 화면 (UI 에셋으로 꾸밈), 메인 Scene | `NetworkManager`(`DontDestroyOnLoad`, Player Prefab 비움, Connection Approval 켜짐, `ConnectionApprover`), `Canvas`(`TitleConnectionUI`) |
| `Room` (`Assets/Scenes/Claude/Room.unity`, 2026-12-29) | 대기실, 맵 선택 | `RoomSession`(NetworkObject), `RoomUI`, `SceneMusic`. `NetworkManager` 없음(Title에서 넘어온 것을 쓴다) |
| `ProtoField` | 매치 진행 | `NetworkManager` 없음. `PlayerSpawner`, `GameMatchRuler`, `FieldItemSpawner`, `GameClient`, UI |
| `SampleScene` | Player 기능 테스트 | 자체 `NetworkManager`(Player Prefab 등록, HOST/CLIENT 버튼, Connection Approval 꺼짐). Ruler 없음. 입장 시스템을 쓰지 않는다 |

빌드 순서 (2026-12-29): 0 `Title`, 1 `Room`, 2 `ProtoField`, 4~6 `ProtoField2` ~ `4` (활성, 필드 담당이 Field 구성 후 켬). `SampleScene`(3)은 꺼져 있다. 빌드 시 처음 열리는 Scene은 Title이다.

---

# 테스트 방법 (Multiplayer Play Mode)

> (2026-12-29) Room이 생겨 아래 2~5는 이전 흐름이다. 새 확인 순서는 `claude/RoomSystem.md`의 "Play 모드에서 확인할 것".

1. Play는 반드시 **입장 Scene(Title)**에서 시작한다. ProtoField에는 `NetworkManager`가 없어 바로 Play하면 접속할 수 없다.
2. Host 창에서 `Create Room`을 누른다. 방 코드가 표시되고 클립보드에 복사된다.
3. Clone(Virtual Player) 창의 `RoomCodeInput`에 코드를 붙여 넣고 `Join`을 누른다. `Connected. Waiting for the host to start.`가 표시된다.
4. Host 창에서 `Start`를 누른다. 두 창 모두 ProtoField로 이동하고 각각 `SpawnPoint`에 Player가 생성되며 매치가 시작된다.
5. **늦게 참가:** Host가 먼저 `Create Room` → `Start`로 ProtoField에 들어간 뒤, Clone에서 코드를 입력해 `Join`한다. Clone이 ProtoField로 동기화되고 Player가 생성되는지 확인한다.
6. **3번째 접속 거부:** 2명이 접속한 상태에서 3번째 Clone이 `Join`하면 `The room is full.`이 표시되고, Host 콘솔에 `[Entry] 접속 거부`가 출력되는지 확인한다.
7. **취소 (취소 버튼을 연결한 뒤):** Host `Create Room` → 취소 → `Room closed.`와 처음 화면, 바로 다시 `Create Room` 가능. Clone `Join`(접속 중 또는 대기 중) → 취소 → `Join canceled.`. Clone 대기 중 Host 취소 → Clone에 `The host closed the room.`.
8. **에디터에서 Relay:** `Tools > Claude > Relay In Editor`를 켜고(컴파일 대기) 위 2~4를 반복한다. 방 코드가 6자 Join Code로 나오는지, 없는 코드로 `Join`하면 바로 실패하는지 본다. 끝나면 메뉴를 다시 눌러 끈다.
9. **빌드에서 Relay:** 빌드한 실행 파일 두 개(같은 PC 또는 다른 네트워크의 PC)로 2~4를 반복한다.

## 로그

| 로그 | 출력 위치 | 의미 |
|---|---|---|
| `[Entry] 방 생성: CODE (ip:port)` | Host | 방 생성 완료 |
| `[Entry] Client N의 Player 생성 (SpawnPoint_1)` | 서버 | ProtoField에서 Player 생성 |
| `[Entry] 접속 거부: Client N (현재 x/y)` | 서버 | 인원 초과로 접속 거부 |
| `[Entry] 접속 종료: ...` | 거부되거나 연결이 끊긴 Client (Title) | 끊김 사유 원문 |
| Connection Approval 꺼짐 경고 | 서버 (`ConnectionApprover`) | 인원 제한이 적용되지 않음 |
| `SpawnPoint` 부족 경고 | 서버 (`PlayerSpawner`) | Spawner 위치에 생성함 |
| `[Entry] Client N의 스폰 위치가 없어 위치를 되돌리지 않습니다.` | 서버 (`PlayerSpawner`) | 재시작 시 위치 초기화를 건너뜀 |
| `[Match] Host와 연결이 끊겨 3초 뒤 Title로 돌아갑니다.` | Client (`GameClient`) | Host 이탈 후 자동 귀환 대기 시작 |
| `[Entry] 방 생성: CODE (Relay)` | Host (Relay) | Relay 방 생성 완료 |
| `[Entry] 방 접속 시도: Relay CODE` / `ip:port` | Client | `StartClient` 호출 |
| `[Entry] 방 취소: 방을 닫았습니다.` / `[Entry] 접속 취소` | 취소한 쪽 | 취소 버튼 |
| `[Entry] UGS 로그인 실패: ...` | Relay 사용 시 | 인터넷, 대시보드 설정, 서비스 문제 |
| `[Entry] Relay 방 생성 실패: ...` / `[Entry] Relay 방 참가 실패(CODE): ...` | Relay 사용 시 | Relay가 거절함(없는 코드, Relay 꺼짐 등) |
| `[Entry] Relay In Editor: 켜짐/꺼짐 …` | 에디터 | 메뉴로 정의 기호를 바꿈 |

---

# 확인된 사항

입장 Scene → ProtoField 흐름을 사용자가 Multiplayer Play Mode에서 확인했다.

- **방 만들기와 함께 입장:** Host가 방을 만들고 Client가 방 코드로 참가한 뒤 Host가 `Start`하면, 두 창이 ProtoField로 이동하고 `준비 완료 (1/2)` → `(2/2)`가 출력되며 매치가 시작된다.
- **Client 화면의 Host Player와 Pickup:** 함께 입장했을 때 Client 화면에도 Host의 Player와 무기 Pickup 두 종류가 보인다. Host 화면도 같다("Scene 로드 중 생성을 미룬다" 수정 확인).
- **늦게 참가:** Host가 먼저 ProtoField에 들어간 뒤 Client가 참가해도 Player가 생성되고 매치가 시작된다.
- **3번째 접속 거부:** 2명이 접속한 상태에서 3번째 Client가 참가하면 거부되고 `Room is full`이 표시된다.
- **SampleScene 분리:** 입장 시스템을 쓰지 않는 SampleScene에서 혼자 접속해 공격할 수 있다(Ruler 제거, Approval 꺼짐).
- **Title에서 시작:** 사용자가 Title에서 입장 흐름을 실행해 ProtoTitle과 같게 동작하는 것을 확인했다. ProtoTitle 삭제 전에 두 Scene의 `NetworkManager`, `UnityTransport`, `ConnectionApprover`, `TitleConnectionUI`, `EventSystem`/`InputSystemUIInputModule` 직렬화 값을 비교해 차이가 0건인 것도 확인했다.

- **나가기 / 게임 종료 (SampleScene):** ESC → `LEAVE MATCH`를 누르면 Title로 이동하고, `QUIT GAME`을 누르면 Play 모드가 끝나는 것을 사용자가 확인했다.
- **Title 귀환 후 다시 방 만들기:** 매치를 떠나 Title로 돌아온 뒤 다시 방을 만들 수 있고, Virtual Player 1이 참가할 수 있다. `NetworkManager` 정리와 커서 해제가 의도대로 동작한다.
- **Client가 나간 뒤 다른 Client 참가:** Virtual Player 1이 참가했다가 끝낸 뒤 Virtual Player 2가 같은 방에 참가할 수 있다. 나간 Client의 자리가 비워진다.
- **Host 이탈 후 자동 귀환 (ProtoField):** Host가 메뉴로 나가면 Client에 `Win (상대 이탈)`이 출력되고 3초 뒤 Title로 돌아간다. 나간 Host 쪽에는 결과가 출력되지 않는다.
- **ProtoField 매치 진행:** HP 0 승패, 재시작 시 HP·무기·필드 아이템 복구가 SampleScene 때와 같이 동작한다.
- **재시작 시 위치 초기화:** 재시작 후 두 Player가 미끄러지지 않고 `SpawnPoint_1`/`SpawnPoint_2`로 바로 이동한다.
- **처음 생성 위치:** 두 Player가 `SpawnPoint_1`, `SpawnPoint_2`에 각각 생성된다.
- **Title UI 세부 동작:** `CopyCodeButton`, 잘못된 코드 입력 시 `Invalid room code.`, 접속 실패 시 `Could not connect to the room.` 표시.
- **새 `Player`로 입장 (리팩토링 후):** Title → ProtoField 흐름에서 새 `Player`가 정상 동작하는 것을 사용자가 확인했다(2026-12-24, `claude/PlayerRefactor.md`).

이전 SampleScene 구성(입장 시스템 도입 전)에서 매치 시작, HP 0 승패, 대기·종료 중 공격 차단, 재시작과 두 번째 매치, HP Bar 복구, 필드 아이템 표시·복구, 3번째 접속 거부, Host·Client 이탈 결과, 재시작 시 맨손 복귀, 재참가 시 현재 Pickup 배치 수신도 사용자가 확인했다. 상세는 `GameMatchRuler.md`, `FieldItemSpawner.md`를 참고한다.

---

# 미검증 항목

확인되면 이 섹션에서 지우거나 "확인된 사항"으로 옮긴다.

- **로컬 IPv4 선택:** `GetLocalIPv4`가 테스트 PC에서 의도한 NIC를 고르는지. 같은 PC(MPPM) 테스트에서는 영향이 없다.
- **재시작 시 몸 방향 ("8. 재시작 시 위치 초기화"의 7):** 재시작 후 두 Player의 몸과 카메라가 스폰 방향(`SpawnPoint_1` Y 90, `SpawnPoint_2` Y 270)을 보는지, 양쪽 화면 모두 같은지.
- **취소 ("10. 취소", 2026-12-26):** 컴파일 오류 0건. 취소 버튼은 UI 담당이 만들어 연결했다. Play 모드에서는 아직 확인하지 않았다. 특히 Host 취소 후 Client가 `The host closed the room.`을 바로 받는지(정상 종료 메시지가 가지 않으면 `DisconnectTimeoutMS` 30초 뒤에 받는다).
- **Relay ("Relay / LAN 전환", 2026-12-26):** `RELAY_IN_EDITOR` 켠 상태와 끈 상태 모두 컴파일 오류 0건. 실제 Relay 접속(로그인, 방 만들기, 참가, 없는 코드 거절)은 Play 모드와 빌드에서 확인하지 않았다.



## 알려진 한계

- **에디터(LAN)는 같은 PC / 같은 LAN만:** A안은 NAT 통과 기능이 없다. 다른 네트워크와는 빌드(Relay) 또는 `RELAY_IN_EDITOR`가 필요하다.
- **에디터(LAN)에서 없는 방 접속 실패까지 약 60초:** Title `UnityTransport`의 `Connect Timeout MS` 1000 × `Max Connect Attempts` 60(Unity 기본값) 때문이다. **그대로 둔다(사용자 결정, 2026-12-24).** 빌드(Relay)는 없는 코드를 Relay가 바로 거절해 기다리지 않는다. 기다리는 중에는 이제 취소 버튼으로 그만둘 수 있다("10. 취소").
- **Host가 방을 닫음과 Host 네트워크 끊김을 구분하지 않는다:** Title에서 대기 중인 Client는 둘 다 `The host closed the room.`을 본다.
- **Relay는 인터넷과 서비스가 필요하다:** Unity Cloud 대시보드에서 Relay가 꺼지거나 서비스에 문제가 있으면 빌드에서 방을 만들거나 참가할 수 없다(LAN으로 되돌리는 실행 중 선택은 없다, 사용자 결정).
- **동시 승인:** 승인 처리 중인 접속은 접속 수에 들어가지 않는다. 정확히 동시에 승인된 두 접속은 둘 다 통과할 수 있다. 1:1 테스트 환경에서는 거의 일어나지 않아 처리하지 않았다.

- **Client 자신의 끊김:** Client 자신의 네트워크가 끊겨도 Host 이탈과 구분하지 못해 `Win (상대 이탈)`이 출력된 뒤 3초 후 Title로 돌아간다. Title로 가는 동작은 맞지만 결과 문구는 틀리다(`GameMatchRuler.md`).
- **LAN 주소 선택:** `RoomCode.GetLocalIPv4`는 게이트웨이가 있는 첫 네트워크 어댑터의 IPv4를 고른다. VPN이나 가상 어댑터(Hyper-V, VirtualBox)에 게이트웨이가 있으면 그 주소가 방 코드에 들어가 같은 LAN의 다른 PC가 접속하지 못할 수 있다(코드 검토에서 발견). 같은 PC(MPPM) 테스트에는 영향이 없다.
- **한글 폰트 없음:** UI 문구는 영어만 쓴다. 한글을 쓰려면 TMP 한글 폰트가 필요하다. Title에 추가한 폰트(Orbitron, Teko, ChakraPetch)도 한글이 없다.

---

# 남은 작업 (다른 에이전트용)

## UI 작업 (UI 담당 에이전트 전달)

- ProtoField의 UI 구성은 SampleScene 구성대로 복사했다(사용자 결정). **(정리함)** UI 작업에서 인게임 UI를 `ClientUI` Prefab으로 묶어 SampleScene과 ProtoField에 같이 적용했다(`UISystem.md`의 "ClientUI Prefab").
- 결과 UI 표시. **(데이터 준비됨, 2026-12-24)** 결과·Host 이탈 귀환 이벤트와 연결 안내는 `claude/MatchResultUIRequest.md`에 있다.
- Title의 접속 거부 사유 UI. 지금은 `"Room is full"`이 `StatusText`와 로그에만 표시된다. **(요청 문서 분리, 데이터 준비됨 2026-12-24)** Title 문구와 상자 디자인, 문구 종류 이벤트(`StatusChanged`) 연결 안내는 `claude/EntryUIRequest.md`에 있다.
- 한글 UI 문구가 필요하면 TMP 한글 폰트 준비.
- **Title 화면 디자인 (진행함):** UI 작업에서 꾸민 입장 화면 `Title` Scene을 만들었다(`UISystem.md`의 "Title UI (Title, 꾸민 화면)").
- **Title Cinemachine 연출 (보류, UI 담당 인계):** 카메라 연출 후 UI가 나타나는 연출은 입장 시스템 구조가 완성된 뒤 하는 부가 작업으로 미뤘다(사용자 결정). 내용은 `UISystem.md`를 참고한다.

## 입장 Scene 정리 (완료)

- Title을 메인 Scene(빌드 순서 0)으로 정하고 ProtoTitle을 삭제했다(사용자 결정). 위 "ProtoTitle을 삭제했다"를 참고한다.

## 방 코드 B안 (완료, 2026-12-26)

- 빌드는 Relay Join Code, 에디터는 LAN 코드로 나눴다("Relay / LAN 전환"). Play 모드와 빌드 확인이 남았다.

## Title 취소 (기능 완료, UI 연결 완료, 2026-12-26)

- 기능은 `TitleConnectionUI`에 있다("10. 취소"). 버튼 오브젝트 제작과 `cancelButton` 연결, Relay용 입력 칸 안내 문구 변경은 UI 담당이 처리했다(`claude/EntryUIRequest.md`, 사용자 결정: "기능만 만들고 UI 담당에게 연결을 맡긴다"). Play 모드 확인이 남았다.

## Title 설정 버튼 (UI 담당 완료, 2026-12-27)

- 설정 버튼과 설정 창은 UI 담당이 만들었다(`UISystem.md`의 "설정 화면"). 입장 코드는 바뀌지 않았다. 위 "Title UI 구성"에 오브젝트와 입장 흐름과의 관계를 적었다.

## 재시작 시 위치 초기화 (완료)

- `PlayerSpawner.MoveToSpawnPoint(clientId)`를 추가하고 `GameMatchRuler.RestartMatch`에서 호출하도록 연결했다("8. 재시작 시 위치 초기화", `GameMatchRuler.md`의 "위치 초기화"). ProtoField에서 확인되었다.
- **몸 방향 (처리함, 2026-12-24):** 카메라 담당이 만든 `ServerResetYaw`를 `MoveToSpawnPoint`에서 호출하도록 연결했다("8. 재시작 시 위치 초기화"의 7). Play 모드 확인은 아직이다.

## 나가기 / Title 귀환

- **진행 순서 (사용자 결정):** 메뉴/설정 UI를 먼저 만들고, 그 다음에 나가기 흐름을 진행한다. 돌아갈 Scene은 Title이다.
- **흐름:** 메뉴 열기 → 나가기 버튼 누르기 → Title 화면 이동 또는 게임 종료.
- **담당별 작업 (사용자가 각 담당에게 전달):**

| 담당 | 작업 |
|---|---|
| UI 담당 에이전트 | **(완료, SampleScene·ProtoField, `ClientUI` Prefab)** 게임 내 메뉴 `MenuUI`: ESC로 열고 닫기, 버튼 [Leave Match / Quit Game], 설정 항목 칸(지금은 비어 있음). 사용자 결정으로 Resume·Settings 버튼은 두지 않았다. 버튼은 함수를 직접 부르지 않고 이벤트(`LeaveRequested`, `QuitRequested`)를 발행한다(`UISystem.md`의 "게임 내 메뉴") |
| 카메라 담당 에이전트 | 메뉴가 열려 있는 동안 커서 잠금 해제·표시, 시점 회전 정지. 닫으면 다시 잠근다. 마우스 감도 설정값도 카메라 담당이다(`ClientCamera.md`) |
| Player 담당 에이전트 | 메뉴가 열려 있는 동안 공격·이동 입력을 막을지 정한다(`Player.md`) |
| 각 시스템 담당 | 설정값(예: 마우스 감도 = 카메라, 사운드)은 각 시스템 담당이 맡는다 |
| Claude (입장/네트워크 담당) | **(완료, Play 확인됨)** `SessionExit.LeaveToTitle()`, `SessionExit.QuitGame()`, `GameClient`에서 메뉴 이벤트 연결, 직접 나감 표시, Host 이탈 시 남은 Client는 결과 후 3초 뒤 Title 귀환(사용자 결정). "9. 나가기 / 게임 종료" |

- **입장 담당에게 온 요청 (UI 작업에서) → 처리함:** `LeaveToTitle()`, `QuitGame()`을 만들고 `GameClient`에서 `UIManager.Menu`의 `LeaveRequested`, `QuitRequested`에 연결했다. `OnDestroy`에서 해제한다. `menu.Close()`는 부르지 않기로 했다(이유는 "9. 나가기 / 게임 종료"의 4).
- ProtoField에도 `ClientUI` Prefab으로 `MenuUI`가 적용되었고, `GameClient.uiManager`가 Prefab의 `UIManager`를 가리킨다. 입장 쪽 코드는 바꾸지 않았다.
- 그 외 남은 작업(Relay, Cinemachine 등)은 계속 보류한다.

## 방 코드 B안 진행 시점과 방식 (사용자 논의, 2026-12-24)

- **시점:** 매치 관련 작업이 끝난 뒤 진행한다(사용자 의견, 입장 담당 동의). Relay는 방 만들기·참가 부분(`RoomCode`, `TitleConnectionUI`)만 바뀌고 매치·Ruler·나가기 코드는 그대로라, 나중에 해도 다시 할 작업이 없다.
- **내부 테스트와 출시 빌드 구분 → 전처리기로 정함 (사용자 결정, 2026-12-26):** 빌드는 Relay, 에디터는 LAN. 에디터 시험용 `RELAY_IN_EDITOR`를 함께 둔다("Relay / LAN 전환"). 검토했던 "실행 중 선택(Inspector)" 안은 쓰지 않는다.

---

# 확장 시 고려사항

아래는 현재 구현에 포함되지 않으며, 필요해질 때 별도 작업으로 검토한다.

- **Player 리팩토링 (1~3단계 완료, 2026-12-24):** 입장 쪽 연결은 `PlayerSpawner.playerPrefab` 하나만 바뀌었다(Player 담당이 다시 등록). 원본 프로토타입은 지워졌다. 입장 스크립트(`RoomCode`, `ConnectionApprover`, `TitleConnectionUI`, `SessionExit`, `PlayerSpawner`, `FieldItemSpawner`)에 이전 Player 이름과 Test namespace 참조가 없는 것을 확인했다. 리팩토링 문서의 입장 담당 요청(`PlayerSpawner`의 원본 Player 주석)은 경고 로그로 정리했다("8. 재시작 시 위치 초기화"의 7, `claude/PlayerRefactor.md`).
- **Player를 Scene 너머로 유지:** Player를 만든 채 Scene을 바꾸면 `ClientCamera.md`의 카메라 참조 문제가 다시 생긴다. 그 경우 카메라 쪽 처리 방향을 먼저 적용한다.
- **동시 승인 보강:** 승인 대기 중인 접속까지 세어야 하면 `ConnectionApprover`에서 처리한다.
- **인원 기준 통합:** `ConnectionApprover.maxPlayers`와 `GameMatchRuler.requiredPlayerCount`가 각각 2이다. 인원 규칙이 바뀌면 두 값을 함께 맞춘다.
