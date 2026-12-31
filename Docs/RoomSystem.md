# RoomSystem

> 이 문서는 Title과 Field 사이의 **Room(대기실)**을 기록한 문서이다.
> Host가 방을 만들면 Room으로 가서 맵을 고르고, 상대가 들어와 Ready하면 Host가 Enter로 Field에 들어간다.
> 입장 전체 흐름은 `EntrySystem.md`, 화면 디자인 요청은 `claude/RoomUIRequest.md`, 맵 Scene 준비 요청은 `claude/FieldSceneSetupRequest.md`.

작성: 2026-12-29, 입장/네트워크 담당(Claude). 컴파일 오류 0건, **Play 모드 미확인.**

---

# 사용자 결정 (2026-12-29)

| 항목 | 결정 |
|---|---|
| Title | **Create Room과 Join만** 남는다. 방 코드 표시·복사·Start는 Room으로 옮긴다 |
| Create Room | NetworkManager(Host)를 시작하면 **Room Scene으로 이동해 대기**한다 |
| Room | Field 맵을 고를 수 있다. **고르는 권한은 Host만**(Client는 보기만) |
| 입장 | 한 명이 더 들어오면 입장할 수 있게 된다. **만든 사람(Host)이 Enter 버튼으로 입장** |
| 맵 목록 | 지금 있는 **4개**(`ProtoField`, `ProtoField2`, `ProtoField3`, `ProtoField4`). 표시 이름은 우선 Scene 이름 |
| 참가 시점 | **Room에 있을 때만** 받는다. Field로 들어간 뒤의 참가는 거절 |
| 게임 중 나가기 | 지금처럼 **Title로** |
| 추가 기능 (모두 진행) | Ready(Client가 준비해야 Enter가 켜짐), 입장·퇴장 알림, 이동 중 버튼 막기, 설정 버튼, Room BGM, 맵 미리보기 칸, Room 나가기 UI |
| 판 수 설정, 캐릭터 색 선택 | ~~UI에 자리만 표시~~ → **기능 구현 (2026-12-29 저녁, 라운드 시스템과 함께).** 판 수 1 / 3 / 5(기본 3, Host만), 색은 각자 고름(같은 색 허용) |
| 매치 뒤 (2026-12-29) | 결과 화면의 **Room** 버튼(Host만)으로 두 사람이 Room에 돌아온다. 이전 맵·판 수·색이 그대로 보인다. 다시 Ready → Enter |

---

# 흐름

```
Title ── Create Room ──▶ Host 시작 → 방 코드 복사 → NGO Scene 이동 ──▶ Room (Host 1/2)
      └─ Join ─────────▶ 코드로 접속 → NGO Scene 동기화로 자동 ──────▶ Room (2/2)
                                                                          │
                         Client: Ready  →  Host: Enter 켜짐(2/2 + Ready)   │
                                                                          ▼ Enter
                                                         고른 Field 맵 (두 Player 함께 이동)
                                                         이때부터 새 접속은 거절
```

| 상황 | 동작 |
|---|---|
| Host가 Create Room | `StartHost` → 코드를 클립보드에 복사 → `NetworkManager.SceneManager.LoadScene("Room")`. Title 문구 `Room created. Code copied. Entering the room...` |
| Client가 Join | 접속되면 `Connected. Entering the room...` → NGO가 Host가 있는 Room을 불러온다(이동 코드 없음) |
| Room에 상대가 들어옴 | 인원 `2 / 2`, 알림 `A player joined.` |
| Client가 Ready | Host 화면 `Opponent: READY`, Enter가 눌린다 |
| Host가 Enter | `entering` 켜짐(모든 버튼 막힘) → 새 접속 거절 시작 → 고른 맵으로 NGO Scene 이동 |
| Client가 Leave | Client만 Title로(`You left the room.`). Host는 `1 / 2`, `A player left.`, Ready 초기화, Enter 꺼짐. 다른 사람이 같은 코드로 들어올 수 있다 |
| Host가 Leave | 방이 닫힌다. Host는 Title(`Room closed.`), Client는 끊겨 Title(`The host closed the room.`) |
| Field 진행 중 Join | 거절(`Match started`) → Title `The match has already started.` |
| 게임 중 나가기 | 지금처럼 Title (`SessionExit.LeaveToTitle`). (2026-12-29) 남은 상대도 결과 3초 뒤 Title |
| 매치 끝 → Room (2026-12-29) | Host가 결과 화면에서 Room → `GameMatchRuler`가 NGO로 Room을 불러온다 → `RoomSession`이 `AcceptingJoins`를 다시 켜고, 맵·판 수·색을 `MatchSettings`에서 읽는다. Ready는 꺼진 상태로 시작 |

---

# 구조

| 구성 | 위치 | 역할 |
|---|---|---|
| `Room` Scene | `Assets/Scenes/Claude/Room.unity` (빌드 목록 **1번**) | `Main Camera`(단색, AudioListener), `EventSystem`, `RoomSession`(NetworkObject), `SceneMusic`, `Canvas`(`RoomUI` + 기본 화면 `RoomPanel`) |
| `RoomSession` | `Assets/Scripts/Network/Claude/Room/RoomSession.cs` (`NetworkBehaviour`, Room Scene에 놓인 NetworkObject, `GlobalObjectIdHash` 3427465842) | 방 상태(아래 "동기화 값")와 Host·Client 요청 처리, 입장, 나가기, Host 끊김 처리 |
| `FieldMapList` | 스크립트 `.../Room/FieldMapList.cs`, 에셋 `Assets/GameData/Claude/Room/FieldMapList.asset` | 고를 수 있는 맵 목록. 칸 `sceneName`, `displayName`(비우면 Scene 이름), `preview`(Sprite, 선택) |
| `RoomUI` | `.../Room/RoomUI.cs` (Room `Canvas`) | `RoomSession` 값을 읽어 보여 주고 `Request~` 함수만 부른다. 칸이 비어도 동작. (2026-12-29 UI 담당 디자인 후) 방 코드·Copy·맵·Ready·Enter·알림을 맡고, `playerCountText`·`guestStateText`·`leaveButton` 칸은 비어 있다(아래 두 UI 스크립트가 맡음) |
| `RoomPlayersUI`, `RoomLeaveButtonUI` (UI 담당, 2026-12-29) | `Assets/Scripts/UI/Claude/Room/` | 왼쪽(나)·오른쪽(상대) 칸과 상태 표시, 나가기(Host는 `CLOSE ROOM` 확인 창 → `Leave()`, Client는 `LEAVE` → 바로 `Leave()`). `RoomSession`의 공개 값만 읽고 `Leave()`만 부른다. 화면 구성은 `UISystem.md`의 "Room 화면" |
| `SC_Music_Room` | `Assets/GameData/Claude/Sound/` | Room BGM Cue (Music, 반복). 클립 `RoomReady_Bass_electro` (2026-12-30, `claude/RoomBGMRequest.md`) |
| `SC_UI_PlayerJoined` (2026-12-30) | 〃 | 상대가 들어온 순간 소리. `RoomSession.playerJoinedSound`가 `A player joined.`와 같은 순간에 재생(`claude/RoomEnterSoundRequest.md`) |
| `ConnectionApprover` (수정) | Title `NetworkManager` | `AcceptingJoins`(새 접속 받기, 기본 true), `RoomCode`(방 코드 보관), 거절 사유 `MatchStartedReason = "Match started"` |
| `SessionExit` (수정) | 정적 | `LeaveToTitle(문구, 종류)`: Title에 돌아갔을 때 보일 문구를 남긴다. `TakePendingMessage`: Title이 한 번 꺼낸다. 기존 `LeaveToTitle()`은 그대로 |
| `TitleConnectionUI` (수정) | Title `Canvas` | 방을 만들면 Room으로 이동(`roomSceneName` = `Room`). 방 코드 표시·복사·Start 칸과 처리를 뺐다. 돌아왔을 때 남긴 문구를 보인다 |

## 동기화 값 (`RoomSession`, 서버만 씀, 모든 화면 읽기)

| 값 | 타입 | 내용 |
|---|---|---|
| `MapIndex` / `CurrentMap` | `int` / `FieldMapList.Entry` | 고른 맵. 처음 0(`ProtoField`) |
| `PlayerCount` / `MaxPlayers` / `IsFull` | `int` / `int`(2) / `bool` | 인원 |
| `IsGuestReady` | `bool` | Client의 Ready. Client가 나가면 false |
| `IsEntering` | `bool` | Enter 뒤 이동 중. 모든 버튼을 막는다 |
| `RoomCode` | `string` | 방 코드(Host가 만들 때 `ConnectionApprover.RoomCode`에서 가져옴). Client 화면에도 보인다 |
| `IsLocalHost` | `bool` | 이 화면이 Host인지 |
| `CanEnter` | `bool` | `IsFull && IsGuestReady && !IsEntering && CurrentMap != null` |
| `BestOf` (2026-12-29) | `int` | 판 수 1 / 3 / 5. 처음 3 |
| `HostColor` / `GuestColor` / `LocalColor` / `ColorCount` (2026-12-29) | `int` | 색 번호(처음 0, 1), 이 화면의 색, 색 수(`PlayerColorPalette`) |

## 이벤트와 요청

| 이름 | 종류 | 내용 |
|---|---|---|
| `RoomSession.Instance` | static | Room에서 Spawn된 RoomSession. 없으면 null(Client는 Scene을 불러온 뒤 잠깐 null) |
| `Changed` | event | 위 값이 바뀔 때(모든 화면) |
| `Notice(string)` | event | 잠깐 보일 문구: `A player joined.`, `A player left.`, `This map is not available.`, `Failed to enter the field.` |
| `RequestChangeMap(delta)` | Host만 | 맵을 앞뒤로(끝에서 처음으로 돈다) |
| `RequestSetReady(bool)` | Client만 | Ready 켜고 끄기 |
| `RequestEnter()` | Host만 | `CanEnter`일 때 입장 |
| `Leave()` | 둘 다 | Host = 방 닫기, Client = 나가기. 이동 중에는 무시 |
| `RequestChangeRounds(int)` (2026-12-29) | Host만 | 판 수를 1, 3, 5 중 하나로 |
| `RequestSetColor(int)` (2026-12-29) | 둘 다 | 자기 색 번호. Client는 Ready 중에는 무시. 상세 `claude/RoomColorRequest.md` |

- **Enter 때 넘기는 값 (2026-12-29):** `MatchSettings.BestOf`(Ruler가 읽음), `MatchSettings.MapIndex`, `PlayerColorSelection.Set(clientId, 색)`(PlayerBodyColor가 읽음). `MatchSettings`는 `Assets/Scripts/GameSystem/Claude/MatchSettings.cs`(정적, 서버). Title에서 방을 만들 때 `MatchSettings.Clear()`, `PlayerColorSelection.Clear()`.

- 요청은 서버 RPC이고 서버가 보낸 사람을 확인한다(Host 전용 요청은 Host만, Ready는 Client만).
- Enter 때 맵 Scene이 빌드 목록에서 불러올 수 없으면(`Application.CanStreamedLevelBeLoaded`) 입장하지 않고 `This map is not available.`을 Host에 보인다.

---

# 설계 결정

- **Client를 Room으로 따로 옮기지 않는다:** Host가 Room에 있으면 NGO Scene 동기화가 접속한 Client에게 같은 Scene을 불러온다. 그래서 Title의 Join 코드는 접속만 하면 된다.
- **방 상태는 Room Scene의 NetworkObject 하나에:** 맵, 인원, Ready, 이동 중을 한곳에 두어 화면(RoomUI)과 분리했다. UI 담당이 화면을 다시 만들어도 `RoomSession`은 그대로다.
- **참가 제한은 승인 단계에서:** `ConnectionApprover.AcceptingJoins`를 Room에서 켜고 Enter 때 끈다. 매치·Ruler 코드는 바뀌지 않는다. 게임에서 나가면 NetworkManager가 파괴되므로 다음 방은 처음 값(true)으로 시작한다.
- **Host 끊김 대비 두 겹:** `RoomSession`이 끊김 콜백으로 Title로 보내고, 콜백을 놓쳐도 `RoomUI`가 네트워크가 꺼진 것을 보고 Title로 보낸다.
- **판 수·색 (2026-12-29 구현):** `RoomSession`의 동기화 값으로 두고, Field로는 정적 `MatchSettings`·`PlayerColorSelection`으로 넘긴다. Room이 사라져도 남고, Room으로 돌아오면 다시 읽는다.

---

# 지금 상태와 알아 둘 점

| 항목 | 상태 |
|---|---|
| 코드 | 컴파일 오류 0건 (2026-12-29) |
| Room Scene, 빌드 목록 1번 | 만듦 |
| Room 화면 | **UI 담당 디자인 완료 (2026-12-29).** 나·상대 칸(캐릭터 화면), 맵 상자, 설정 버튼, 나가기 확인 창, 판 수·색 자리(`COMING SOON`). 입장 담당 확인: 컴파일 오류 0, `RoomSession` NetworkObject 해시 그대로(3427465842), 칸 연결 정상, AudioListener 1개 |
| **맵 2 ~ 4** | **쓸 수 있다 (2026-12-29, 필드 담당 처리, 입장 담당 확인).** 세 Scene 모두 `NetworkManager` 없음, PlayerSpawner(Player Prefab, 시작 위치 2곳), Ruler(Spawner·PlayerSpawner 연결), FieldItemSpawner(무기 마커 8곳, 아이템 2곳, 두 스케줄러 연결), GameClient, DetectSystem이 ProtoField와 같다. 빌드 목록에서 켜져 있다. 세 맵의 지형·배치는 아직 같은 임시 배치이다(`claude/FieldSceneSetupRequest.md`) |
| Title 화면 | **정리됨 (2026-12-29, UI 담당).** `RoomCodeText`, `CodeButtonRow`를 지웠다(인트로 등장 목록에서도 뺌) |
| 캐릭터 색, 판 수 | **기능 구현 (2026-12-29), 컴파일 오류 0건.** Room의 `RoomSession`에 `colorPalette` 연결(해시 그대로). 화면 연결은 UI 담당 요청 `claude/RoomOptionsUIRequest.md`. 매치 결과 화면(Room 버튼)은 `claude/MatchOverUIRequest.md` |
| Play 모드 | **확인됨 (2026-12-30, 사용자).** Room 만들기·Join·맵·판 수·색·Ready·Enter, 매치 뒤 Room 복귀. 남은 미확인: 매치 중 세 번째 Join 거절(6번) |

## Play 모드에서 확인할 것 (MPPM, Title에서 시작)

1. Host `Create Room` → Room으로 이동, 방 코드와 `1 / 2`, 맵 `ProtoField`.
2. Clone `Join`(코드 붙여 넣기) → Clone도 Room, 두 화면 `2 / 2`, Host에 `A player joined.`.
3. Host `<` `>`로 맵 바꾸기 → Clone 화면도 바뀐다. Clone에는 화살표가 없다.
4. Clone `Ready` → Host `Opponent: READY`, Enter 눌림. Clone `Cancel Ready` → Enter 꺼짐.
5. 맵 `ProtoField`에서 Enter → 두 창 모두 ProtoField, 카운트다운 → 매치.
6. 매치 중 세 번째 Clone이 Join → `The match has already started.`.
7. Room에서 Clone `Leave` → Clone Title(`You left the room.`), Host `1 / 2`. 다시 Join 가능.
8. Room에서 Host `Leave` → 두 창 Title, Clone `The host closed the room.`.
9. 맵 `ProtoField2`, `3`, `4`로도 Enter → 같은 매치 흐름(2026-12-29 맵 준비됨).
10. (2026-12-29) 판 수 1로 Enter → 한 판으로 매치 종료. 결과 화면 Room → 두 창 Room, 맵·판 수·색 그대로, 3번째 Clone Join 가능.
11. (2026-12-29) 색을 바꾸고 Enter → Field Player 몸 색이 같다.

## 로그

| 로그 | 의미 |
|---|---|
| `[Room] 맵 선택: ...` | Host가 맵을 바꿈 |
| `[Room] 입장: SCENE` | Enter |
| `[Room] SCENE이(가) 빌드 목록에 없어 입장할 수 없습니다.` | 맵 Scene이 빌드 목록에 없음 |
| `[Room] 방을 닫았습니다.` / `[Room] 방에서 나갔습니다.` | Leave |
| `[Room] Host와 연결이 끊겨 Title로 돌아갑니다.` | Client, Host가 닫음 |
| `[Entry] 접속 거부: Client N (매치 진행 중)` | Field에 들어간 뒤 Join |

---

# 확장 시 고려사항

- **판 수 설정, 캐릭터 색, 매치 뒤 Room으로 돌아오기:** 2026-12-29 구현함(위).
- **맵 추가:** `FieldMapList`에 한 줄 + 빌드 목록에 Scene. 맵 Scene은 ProtoField와 같은 구성(`claude/FieldSceneSetupRequest.md`, `claude/FieldSpawnPointGuide.md`).
