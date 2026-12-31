# UISystem

> 이 문서는 Client 측 UI 시스템(UIManager)의 구조와 초기화 흐름, 현재 상태를 기록한 문서이다.
> 현재는 **프로토타입** 단계이며, UI를 추가하거나 초기화 흐름을 바꿀 때 현재 구조와 확인 상태를 확인하는 용도로 사용한다.

---

# 개요

- **목적:** 로컬 Client의 UI를 한곳(UIManager)에서 참조하고, 로컬 Player의 데이터가 준비되면 각 UI에 데이터를 주입해 초기화한다.
- **현재 범위:** HP Bar(`HealthBarUI`), 조준점(`CrosshairUI`), 상호작용 안내 문구(`InteractionPromptUI`), 무기 정보(`WeaponInfoUI`, `PlayerWeaponHolder`와 연결됨), 게임 내 메뉴(`MenuUI`, 나가기·종료와 커서·입력 차단이 각 담당에서 연결됨), 매치 결과 화면(`MatchResultUI`, `GameClient` 이벤트 구독), Title 상태 문구 상자(`TitleStatusBoxUI`), 설정 창(`SettingsPanelUI`, 게임 중 ESC 메뉴와 Title에서 같은 창, 2026-12-27). MP는 포함하지 않는다. 상대 플레이어 정보는 HUD에 표시하지 않는다(사용자 결정: 내 정보만 표시).
- **UI의 책임 범위 (사용자 결정):** UI는 **데이터를 참조해 받아 표시하는 것까지만** 설계·구현한다. 데이터를 만들고 UI에 연결하는 일은 담당 에이전트가 맡으며, 연결해야 할 항목은 아래 "데이터 연결 인계"에 적는다.
- **입장 화면:** 방 만들기/방 코드 참가 UI(`TitleConnectionUI`)가 따로 있다. 입장 작업(`EntrySystem.md`)에서 만들었으며, UIManager와 연결되지 않은 독립 UI이다. 입장 화면은 UI 에셋과 폰트로 꾸민 `Title` Scene 하나이며, 메인 Scene(빌드 순서 0)이다(아래 "Title UI"). 처음 동작 확인에 쓰던 `ProtoTitle`은 삭제했다(사용자 결정).
- **사용 환경:** Unity, NGO(Netcode for GameObjects), uGUI, TextMeshPro
- **namespace:** 모두 `ClaudeScript` (`GameClient`, `UIManager`, `HealthBarUI`, `CrosshairUI`, `InteractionPromptUI`, `WeaponInfoUI`, `IReadOnlyWeaponDisplayData`, `MenuUI`, `MatchResultUI`, `TitleStatusBoxUI`, `TitleConnectionUI`). Player 쪽(`Player`, `PlayerInteraction`, `IReadOnlyRuntimeData`)도 리팩토링으로 `ClaudeScript`가 되었다(`claude/PlayerRefactor.md`). UI 코드에 Test namespace 참조는 없다.
- **스크립트 경로 (리팩토링, 2026-12-24):** UI 스크립트는 `Assets/Scripts/UI/Claude/`, `GameClient`는 `Assets/Scripts/GameSystem/Claude/Client/` (`TitleConnectionUI`는 `Assets/Scripts/Network/Claude/`). 이전 위치 `Assets/Scripts/GameSystem/Claude/Test/`, `Assets/Scripts/UI/Test/`는 비어서 지웠다
- **Prefab:** `Assets/Prefabs/Claude/UI/ClientUI.prefab`. 인게임 Client UI(UIManager, HUD, 메뉴, 안내 문구)를 묶은 Prefab 하나이며, SampleScene과 ProtoField에 같은 Prefab의 인스턴스가 들어 있다(아래 "ClientUI Prefab").
- **UI 에셋 경로:** `Assets/UIAssets/` (Sprite 분리 정보는 아래 "UI 에셋")
- **폰트 경로:** `Assets/Fonts/` (Orbitron, Teko, ChakraPetch의 TMP Font Asset. 모두 한글 없음)
- **관련 문서:** Player의 초기화와 데이터 구조는 `Player.md`, 카메라는 `ClientCamera.md`, 공격 흐름은 `WeaponSystem.md`, 매치 시작과 결과 판정은 `GameMatchRuler.md`, 상호작용은 `InteractionSystem.md`, 입장(Title → ProtoField)은 `EntrySystem.md`, Scene 구성은 `SceneBuild.md`

---

# 구조

## 구성 요소

| 스크립트 | 경로 | 종류 | 책임 |
|---|---|---|---|
| `GameClient` | `Assets/Scripts/GameSystem/Claude/Client/GameClient.cs` | `MonoBehaviour`, Scene 싱글톤 | 로컬 Client의 진입점. 로컬 Player가 접속하면 Client 측 시스템(UIManager)에 연결해 초기화한다. 매치 시작과 결과를 받고, Host 이탈을 판정한다. 메뉴의 나가기·종료 버튼을 `SessionExit`에 연결하고, Host와 끊기면 3초 뒤 Title로 돌아간다(입장 작업, `EntrySystem.md`) |
| `UIManager` | `Assets/Scripts/UI/Claude/UIManager.cs` | `MonoBehaviour` | Client가 쓰는 UI를 Component로 참조하고, 받은 데이터를 각 UI에 주입한다 |
| `HealthBarUI` (이전 `HealthBarTest`) | `Assets/Scripts/UI/Claude/HealthBarUI.cs` | `MonoBehaviour` | 주입받은 데이터의 `HealthPoint`와 `MaxHealthPoint`로 채움 비율과 `현재 / 최대` 문구를 표시하고, HP 변경 이벤트를 구독해 갱신한다. 피해·회복 때 잔상(`Trail`)이 따라가는 효과가 있다(2026-12-27, 아래 "HP 잔상") |
| `CrosshairUI` | `Assets/Scripts/UI/Claude/CrosshairUI.cs` | `MonoBehaviour` | 화면 중앙 조준점의 표시/숨김(`Show`, `Hide`). 데이터가 필요 없다 |
| `InteractionPromptUI` | `Assets/Scripts/UI/Claude/InteractionPromptUI.cs` | `MonoBehaviour` | 로컬 Player의 `PlayerInteraction.FocusChanged`를 구독해, 활성화된 대상의 `InteractionText`를 **대상 바로 위 월드 공간**에 표시하고(카메라를 향하게 회전), 대상이 없으면 숨긴다. Canvas를 쓰지 않는다 |
| `WeaponInfoUI` | `Assets/Scripts/UI/Claude/WeaponInfoUI.cs` | `MonoBehaviour` | 화면 오른쪽 아래 장착 무기 정보. `IReadOnlyWeaponDisplayData`를 받아 `WeaponChanged`(이름·아이콘·남은 수)와 `AmmoChanged`(남은 수)를 구독해 갱신한다. 남은 수는 받은 `AmmoText`를 그대로 표시한다. 데이터가 없으면 기본 문구(`UNARMED`, 남은 수 `-`)를 표시한다. `UIManager.Initialize`가 호출한다 |
| `IReadOnlyWeaponDisplayData` | `Assets/Scripts/UI/Claude/IReadOnlyWeaponDisplayData.cs` | `interface` | 무기 정보 UI가 읽는 데이터 약속(`WeaponName`, `WeaponIcon`, `WeaponChanged`, `AmmoText`, `AmmoChanged`). Player의 `PlayerWeaponHolder`(GamePlay 자식)가 구현한다(무기 담당) |
| `MenuUI` | `Assets/Scripts/UI/Claude/MenuUI.cs` | `MonoBehaviour` | 게임 내 메뉴. ESC로 열고 닫고, 버튼이 눌렸다는 신호만 이벤트로 알린다(`OpenStateChanged`, `LeaveRequested`, `QuitRequested`). `SETTINGS`를 누르면 메뉴 상자를 숨기고 설정 창을 연다. 설정 창이 열려 있을 때 ESC는 메뉴로 돌아간다(2026-12-27). 실제 동작은 각 담당이 구독해 처리한다(아래 "데이터 연결 인계"). `LeaveRequested`, `QuitRequested`는 `GameClient`가 구독한다. `OpenStateChanged`는 Player 쪽 `PlayerMenuInputBlocker`가 구독한다(카메라 커서·시점도 여기서 처리, `ClientCamera.md`, `Player.md`) |
| `MatchResultUI` | `Assets/Scripts/UI/Claude/MatchResultUI.cs` | `MonoBehaviour` | 매치 결과 띠. `GameClient.Instance`의 `MatchStarted`(닫기), `MatchResultReceived`(라운드 결과 / 최종 결과 표시), `ReturningToTitle`(귀환 카운트다운)을 `Start`에서 구독하고 `OnDestroy`에서 해제한다. 최종 결과는 2.5초 뒤 `MatchResultScreenUI`를 연다(2026-12-29). `UIManager`를 거치지 않는다(Player 데이터가 필요 없음). 아래 "매치 결과 화면" |
| `MatchResultScreenUI` (2026-12-29) | `Assets/Scripts/UI/Claude/MatchResultScreenUI.cs` | `MonoBehaviour` | 매치가 끝난 뒤의 결과 화면(이름·점수·판 수, Restart / Room / Title, Restart 투표 표). `MatchResultUI`가 열고 닫는다. 매 프레임 `GameClient`의 `CanChooseNext`, `IsRestartRequested`, `RestartCountdownRemaining`을 읽는다. `OpenStateChanged(bool)` 발행. 아래 "매치 결과 화면" |
| `RoomOptionsUI` (2026-12-29) | `Assets/Scripts/UI/Claude/Room/RoomOptionsUI.cs` | `MonoBehaviour` | Room의 판 수(1 / 3 / 5) 선택, 색 견본 선택, Room 모델 몸 색. `RoomSession`을 읽고 요청만 보낸다. 아래 "Room 화면" |
| `MatchTimerUI` (2026-12-26) | `Assets/Scripts/UI/Claude/MatchTimerUI.cs` | `MonoBehaviour` | 라운드 남은 시간(위 가운데)과 시작 전 카운트다운(가운데). 남은 시간은 `GameClient.RoundTimeRemaining`을 매 프레임 읽고, 카운트다운은 `CountdownStarted`(켜기), `MatchStarted`(`FIGHT`), `MatchWaiting`(끄기)로 바꾼다. `UIManager`를 거치지 않는다. 아래 "라운드 시간과 카운트다운" |
| `RoomPlayersUI` (2026-12-29) | `Assets/Scripts/UI/Claude/Room/RoomPlayersUI.cs` | `MonoBehaviour` | Room의 두 Player 칸(왼쪽 나, 오른쪽 상대): 이름, 상태, 캐릭터 화면, 이동 중 문구. `RoomSession`의 공개 값만 읽는다. 아래 "Room 화면" |
| `RoomLeaveButtonUI` (2026-12-29) | `Assets/Scripts/UI/Claude/Room/RoomLeaveButtonUI.cs` | `MonoBehaviour` | Room 나가기 버튼. Host `CLOSE ROOM` → 확인 창 → `Leave()`, Client `LEAVE` → 바로 `Leave()` |
| `ScoreBoardUI` (2026-12-28) | `Assets/Scripts/UI/Claude/ScoreBoardUI.cs` | `MonoBehaviour` | 시간 창 아래 점수판(이름 / 점수 / 라운드). 매 프레임 `GameClient`의 `GetRoundWins`, `RoundNumber`, `LocalSeat`를 읽어 바뀔 때만 `Display`(2026-12-29 연결). 자리 이름 `GetSeatName(seat)`을 결과 화면도 쓴다. 아래 "점수판" |
| `CooldownIconsUI` (2026-12-27) | `Assets/Scripts/UI/Claude/CooldownIconsUI.cs` | `MonoBehaviour` | 공격 쿨타임 표시(무기 정보 창 위). 쿨타임 중인 공격 칸만 버프 칸 모양으로 보여 주고 어두운 원형이 줄어들면 사라진다. `IReadOnlyWeaponDisplayData`를 매 프레임 읽는다. 아래 "공격 쿨타임" |
| `BuffIconsUI` (2026-12-27) | `Assets/Scripts/UI/Claude/BuffIconsUI.cs` | `MonoBehaviour` | 받은 버프(보호막, 공격력 증가)를 체력 바 오른쪽에 받은 순서대로 칸으로 표시. 끝나면 빠지고 뒤 칸이 당겨진다. `PlayerItemEffects`를 매 프레임 읽는다. 아래 "버프 칸" |
| `ShieldBarUI` (2026-12-27) | `Assets/Scripts/UI/Claude/ShieldBarUI.cs` | `MonoBehaviour` | 보호막 표시. HP 바 위에 흰 바탕·밝은 회색 칸·검은 잔상·`+남은 양`을 겹쳐 그린다. Player의 `PlayerItemEffects`를 `UIManager.Initialize`에서 받아 매 프레임 읽고 `ShieldBlocked`를 구독한다. 아래 "보호막 표시" |
| `FieldItemNoticeUI` (2026-12-27) | `Assets/Scripts/UI/Claude/FieldItemNoticeUI.cs` | `MonoBehaviour` | 필드 아이템 등장 알림(오른쪽 위). `GameClient.FieldItemsAppeared`를 구독해 무기가 주울 수 있게 되면 문구와 필드 총 수를 2초 표시한다. `UIManager`를 거치지 않는다. 아래 "필드 아이템 등장 알림" |
| `TitleStatusBoxUI` | `Assets/Scripts/UI/Claude/TitleStatusBoxUI.cs` | `MonoBehaviour` | Title 상태 문구 상자. `TitleConnectionUI.StatusChanged`를 구독해 문구 종류(안내/진행 중/오류)에 따라 색 막대·아이콘·문구 색을 바꾼다. 문구 내용은 바꾸지 않는다. 아래 "Title 상태 문구 상자" |
| `TitleConnectionUI` | `Assets/Scripts/Network/Claude/TitleConnectionUI.cs` | `MonoBehaviour` | Title의 입장 UI. 방 만들기(Host), 방 코드 표시·복사, 입장 시작, 방 코드 입력 참가(Client), 상태 문구. UIManager와 무관하다(`EntrySystem.md`) |
| `SettingsPanelUI` + `ISettingsTab` (2026-12-27) | `Assets/Scripts/UI/Claude/Settings/SettingsPanelUI.cs` | `MonoBehaviour` + `interface` | 설정 창. 열기·닫기(`Open`, `Close`, `IsOpen`, `Closed` 이벤트), 탭 전환, `RESET`, `BACK`/`X`. 닫을 때 `GameSettings.Save()`. 아래 "설정 화면" |
| `DisplaySettingsTab` (2026-12-27) | `…/Settings/DisplaySettingsTab.cs` | `MonoBehaviour`, `ISettingsTab` | 해상도·화면 모드 선택과 `APPLY`(`Screen.SetResolution`) |
| `SoundSettingsTab` (2026-12-27) | `…/Settings/SoundSettingsTab.cs` | `MonoBehaviour`, `ISettingsTab` | 볼륨 슬라이더 3개 → `GameSettings` 저장 |
| `ControlsSettingsTab` (2026-12-27) | `…/Settings/ControlsSettingsTab.cs` | `MonoBehaviour`, `ISettingsTab` | 마우스 감도 슬라이더와 키 9줄 변경(맞바꾸기, ESC 취소, `RESET`). 둘 다 `APPLY`를 눌러야 `GameSettings`에 저장·적용 |
| `GameSettings` (2026-12-27) | `…/Settings/GameSettings.cs` | `static class` | 설정 값 보관소(PlayerPrefs 저장, `Changed` 이벤트). 사운드·카메라·Player 입력이 읽는다 |
| `QuitGameButton` (2026-12-28) | `Assets/Scripts/UI/Claude/QuitGameButton.cs` | `MonoBehaviour` | Title의 게임 종료 버튼. `Quit()`: 빌드에서는 `Application.Quit()`, 에디터에서는 Play 정지. 버튼 onClick에 연결한다. 인게임 메뉴의 `QUIT GAME`은 `SessionExit.QuitGame()`을 쓴다(네트워크 Shutdown 포함) |
| `UIClickSound` (2026-12-30) | `Assets/Scripts/UI/Claude/UIClickSound.cs` | `MonoBehaviour` | 같은 오브젝트의 `Button.onClick`에 클릭 소리(`SC_UI_Click`). 정적 `Play(SoundCue)`는 여닫는 스크립트도 쓴다(`SoundManager.Instance.PlaySfx`). 아래 "UI 소리" |

## UI 소리 (2026-12-30, `claude/UISoundRequest.md`)

Cue는 사운드 쪽 `Assets/GameData/Claude/Sound/SC_UI_Click`, `SC_UI_Open`, `SC_UI_Close`(Effects 채널, 화면 전체음, 로컬). 사운드 시스템 코드는 바꾸지 않았다.

- **규칙 (사용자 승인):** 칸·창을 **여닫는 버튼은 클릭 소리 없이 열기·닫기 소리만** 낸다(두 소리가 겹치지 않게). 그 외 버튼은 `UIClickSound`. 막힌 버튼은 소리가 없다.

| 열기·닫기 (스크립트의 `openSound` / `closeSound`) | 열기 | 닫기 |
|---|---|---|
| `TitleJoinToggleUI` | Join으로 입력 칸 펼침 | 다시 Join으로 접음 |
| `SettingsPanelUI` (`SettingsPanel.prefab`, Title·Room·메뉴 공통) | `Open` (톱니바퀴, 메뉴 SETTINGS) | `Close` (BACK, X, ESC) |
| `MenuUI` | ESC로 메뉴 열기 | 메뉴 닫기. 설정 창이 같이 닫히면 설정 창 닫기 소리만 |
| `RoomLeaveButtonUI` (`clickSound`도 있음) | Host `CLOSE ROOM` → 확인 창 | 확인 창 Cancel / ESC. Client `LEAVE`와 확인 창 `Close`는 클릭 |

| `UIClickSound`를 붙인 버튼 | |
|---|---|
| Title | `CreateRoomButton`, `EnterButton`, `CancelButton`, `ExitButton` |
| Room | `CopyCodeButton`, `PreviousMapButton`, `NextMapButton`, `Round1/3/5`, `Swatch0~3`, `ReadyButton`, `EnterButton` |
| `ClientUI` | 메뉴 `LeaveMatchButton`, `QuitGameButton`, 결과 화면 `RestartButton`, `RoomButton`, `TitleButton` |
| `SettingsPanel.prefab` | 탭 3개, `<` `>` 4개, `ApplyButton` 2개, 키 칸 9개, `ResetButton` (BACK, X 제외) |

- 결과 화면은 매치가 끝나면 저절로 열리므로 열기 소리를 넣지 않았다.

## GameClient의 공개 진입점

| 메서드 | 호출하는 곳 | 내용 |
|---|---|---|
| `RegisterLocalPlayer(IReadOnlyRuntimeData)` | `Player.DataInit` (오너) | 같은 오브젝트에서 `PlayerInteraction`을, 자식에서 `IReadOnlyWeaponDisplayData`(`GetComponentInChildren`)를 찾아 `UIManager.Initialize(playerData, interaction, weaponData)` 호출. 찾지 못한 것은 경고 로그를 남기고 null로 넘긴다(그 UI만 연결되지 않음. 무기 정보는 `UNARMED`로 남는다) |
| `NotifyMatchStarted()` | `GameMatchRuler` (상태가 `InProgress`가 될 때, 클라이언트 인스턴스) | "매치 진행 중"을 기억하고 로그를 남긴다 |
| `NotifyMatchResult(ulong winnerClientId)` | `GameMatchRuler` (상태가 `Ended`가 될 때, 클라이언트 인스턴스) | "매치 진행 중"을 끄고, 로컬 ClientId와 비교해 Win/Lose 결과를 출력한다 |

결과 출력은 내부 메서드 `ShowMatchResult(MatchResultInfo)` 한곳에 모여 있다. 로그를 남기고 결과 UI용 이벤트를 발행한다(매치 담당, 2026-12-24). **결과 UI 연결 안내는 `claude/MatchResultUIRequest.md`**에 있다.

| 결과 UI용 이벤트 | 언제 | 데이터 |
|---|---|---|
| `MatchStarted` | 매치 시작·재시작 | 없음 |
| `MatchResultReceived` | 결과가 나왔을 때 | `MatchResultInfo` (`Outcome` Win/Lose/NoWinner, `Reason` Normal/OpponentLeft) |
| `ReturningToTitle` | Host와 끊겨 Title로 돌아가기 시작할 때 | `float` 남은 초 |

`GameClient`는 `Start`에서 `NetworkManager.OnClientDisconnectCallback`을 구독하고 `OnDestroy`에서 해제한다(Host 이탈 판정용). 끊김 사유(`DisconnectReason`)가 있으면 `[Match] 접속 종료 사유: ...` 로그를 남긴다. Title에는 `GameClient`가 없으므로, Title에서 거부된 접속은 `TitleConnectionUI`가 표시한다.

`GameClient`는 같은 `Start`에서 `uiManager.Menu`가 있으면 `LeaveRequested += SessionExit.LeaveToTitle`, `QuitRequested += SessionExit.QuitGame`으로 구독하고 `OnDestroy`에서 해제한다(입장 작업). 메뉴가 없는 Scene에서는 구독하지 않는다. Inspector 필드 `returnToTitleDelay`(기본 3초)는 Host 이탈 후 Title로 돌아가기까지의 대기 시간이다. 상세는 `EntrySystem.md`의 "9. 나가기 / 게임 종료".

## 참조 관계

```
Player (Owner)       ──RegisterLocalPlayer(IReadOnlyRuntimeData)──▶  GameClient  ◀──NotifyMatchStarted / NotifyMatchResult──  GameMatchRuler
   └ PlayerInteraction (같은 Root, GameClient가 GetComponent로 찾음)      │  ▲
                                                       [SerializeField] │  └── OnClientDisconnectCallback (NetworkManager)
                                                                        ▼
                                                                    UIManager
                                                    [SerializeField]    │    [SerializeField]
                              ┌─────────────────────────────────────────┼──────────────────────────────┐
                              ▼                                         ▼                              ▼
                        HealthBarUI                                CrosshairUI                 InteractionPromptUI
            (RegisterHealthChanged ─▶ Player.healthPoint)         (Show/Hide)       (FocusChanged ─▶ PlayerInteraction)
```

| 컴포넌트 | 필드 | 연결 대상 |
|---|---|---|
| `GameClient` | `uiManager` | Scene의 `ClientUI`(Prefab 인스턴스)의 `UIManager`. **Scene에서 연결하는 유일한 UI 참조** |
| `UIManager` (`ClientUI` 루트) | `healthBar` | `ClientUI/HUDCanvas/HPPanel/HealthBar`의 `HealthBarUI` |
| `HealthBarUI` | `filledImage` | `HealthBar/Filled` |
| | `emptyImage` | `HealthBar/Empty` (코드에서 바꾸지 않는다) |
| | `textUI` | `HealthBar/Numbers` |
| | `trailImage` (2026-12-27, 선택) | `HealthBar/Trail`. 비어 있으면 잔상 없이 바로 바뀐다 |
| | `crosshair` | `ClientUI/HUDCanvas/Crosshair`의 `CrosshairUI` |
| | `interactionPrompt` | `ClientUI/InteractionPrompt`의 `InteractionPromptUI` |
| | `weaponInfo` | `HUDCanvas/WeaponInfo`의 `WeaponInfoUI` |
| | `menu` | `MenuCanvas`의 `MenuUI`. 다른 담당이 구독할 수 있도록 `UIManager.Menu` 속성으로 공개한다 |
| | `cooldownIcons` (2026-12-27, 선택) | `HUDCanvas/CooldownRow`의 `CooldownIconsUI`. `weaponData`를 넘긴다 |
| | `buffIcons` (2026-12-27, 선택) | `HPPanel/BuffRow`의 `BuffIconsUI`. `shieldBar`와 같은 `PlayerItemEffects`를 넘긴다 |
| | `shieldBar` (2026-12-27, 선택) | `HealthBar/Shield`의 `ShieldBarUI`. `Initialize`에서 `playerData`(Player 컴포넌트)의 `GetComponent<PlayerItemEffects>()`를 넘긴다. `GameClient`는 바꾸지 않았다 |
| `MenuUI` | `visualRoot` | `MenuCanvas/Visual` (켜고 끄는 단위) |
| | `settingsButton` (2026-12-27) | `MenuCanvas/Visual/Frame/Buttons/SettingsButton` |
| | `settingsPanel` (2026-12-27) | `MenuCanvas/Visual/SettingsPanel`의 `SettingsPanelUI` |
| | `hideWhileSettings` (2026-12-27) | `Visual/Title`, `Visual/Frame` (설정 창이 열린 동안 숨김). 이전 `settingsContent`(`SettingsContent`)는 지웠다 |
| | `leaveMatchButton` | `MenuCanvas/Visual/Frame/Buttons/LeaveMatchButton` |
| | `quitGameButton` | `MenuCanvas/Visual/Frame/Buttons/QuitGameButton` |
| `CrosshairUI` | `crosshairImage` | 같은 오브젝트의 `Image` |
| `InteractionPromptUI` | `promptText` (`TMP_Text`) | `InteractionPrompt/Visual/Text`의 `TextMeshPro`(3D) |
| | `visualRoot` | `InteractionPrompt/Visual` (선택. 비어 있으면 `promptText`만 켜고 끈다) |
| | `worldOffset` | (0, 0.5, 0). 대상 `InteractionPoint` 기준 월드 오프셋 |
| `WeaponInfoUI` | `weaponNameText` (`TMP_Text`) | `HUDCanvas/WeaponInfo/WeaponName` |
| | `weaponIcon` (`Image`, 선택) | `HUDCanvas/WeaponInfo/Icon`. 아이콘이 없으면 꺼진다 |
| | `defaultText` | `UNARMED`. 데이터가 없거나 이름이 비어 있을 때 표시 |
| | `ammoText` (`TMP_Text`, 선택) | `HUDCanvas/WeaponInfo/AmmoValue` |
| | `defaultAmmoText` | `-`. 데이터가 없거나 `AmmoText`가 비어 있을 때 표시 |

- `GameClient`만 `Instance`로 접근하는 싱글톤이다. `UIManager`는 싱글톤이 아니며 `GameClient`가 Inspector 참조로 가진다.
- UI는 데이터를 `IReadOnlyRuntimeData`(읽기 전용 인터페이스)로만 받는다. UI가 Player의 값을 바꿀 수 없다.
- `InteractionPromptUI`는 `PlayerInteraction`의 이벤트를 구독만 한다. 상호작용 실행이나 대상 선택에는 관여하지 않는다.
- `GameMatchRuler`는 UI를 모르고 `GameClient`에만 알린다.
- `UIManager.Initialize`는 `interactionPrompt.Bind(...)`를 null 확인 없이 호출한다. `InteractionPrompt`는 `ClientUI` Prefab 안에 함께 들어 있으므로 Prefab을 쓰면 빠질 일이 없다.

## ClientUI Prefab

`Assets/Prefabs/Claude/UI/ClientUI.prefab`. 사용자 결정: 인게임 UI는 Prefab으로 만들고, Scene에 적용할 때마다 Prefab에서 가져온다.

```
ClientUI                     : UIManager (UI 참조 다섯 개가 모두 Prefab 안에서 연결됨)
├─ HUDCanvas                 : Screen Space Overlay, Scale With Screen Size 1920 × 1080 / Expand, 레이어 UI
│   ├─ HPPanel               : HealthBar (HealthBarUI)
│   ├─ WeaponInfo            : WeaponInfoUI
│   ├─ MatchTimer            : MatchTimerUI (Visual 아래 남은 시간)
│   ├─ ScoreBoard            : ScoreBoardUI (Visual 아래 이름·점수·라운드, 2026-12-28)
│   ├─ Countdown             : 카운트다운 글자 (MatchTimerUI가 켜고 끔)
│   ├─ FieldNotice           : FieldItemNoticeUI (Visual 아래 바탕 상자와 글자)
│   └─ Crosshair             : CrosshairUI (마지막 자식)
├─ ResultCanvas              : Sort Order 5, GraphicRaycaster(2026-12-29, 결과 화면 버튼용), MatchResultUI
│   ├─ Visual                : 라운드·최종 결과 띠
│   └─ ResultScreen          : MatchResultScreenUI (Visual 아래 Dim, Panel)
├─ MenuCanvas                : Sort Order 10, GraphicRaycaster, MenuUI (Visual 아래 SettingsPanel Prefab 인스턴스)
└─ InteractionPrompt         : InteractionPromptUI (월드 공간)
```

**Scene에 적용하는 방법:**
1. `ClientUI.prefab`을 Scene 루트에 놓는다.
2. Scene의 `GameClient.uiManager`에 이 인스턴스의 `UIManager`를 연결한다. Scene에서 연결할 것은 이것 하나뿐이다.
3. Scene에 `EventSystem`(`InputSystemUIInputModule`)이 있어야 메뉴 버튼이 눌린다. EventSystem은 Scene 공용이라 Prefab에 넣지 않았다.

- 메뉴의 나가기·종료는 `GameClient`가 `uiManager.Menu`로 연결하고, 커서·입력 차단은 Player 쪽 `PlayerMenuInputBlocker`가 Scene에서 `MenuUI`를 찾아 연결한다. 그래서 Prefab을 놓고 `GameClient.uiManager`만 연결하면 다른 담당의 코드 변경 없이 동작한다.
- **Prefab에 넣지 않은 것:** `GameClient`(Scene별 진입점, 다른 담당이 함께 수정), `EventSystem`, 기존 `Canvas`(SampleScene 전용 접속 버튼).
- UI의 모양이나 구성을 바꿀 때는 Scene이 아니라 **Prefab을 수정**한다. 두 Scene에 함께 반영된다.

## Scene 배치

| Scene | `ClientUI` | 그 외 UI 관련 |
|---|---|---|
| SampleScene (`Assets/Scenes/TestScene/SampleScene.unity`) | Prefab 인스턴스. `GameClient.uiManager` 연결 | 기존 `Canvas`(Constant Pixel Size)에 `HOST`/`CLIENT`/`Server` 접속 버튼(왼쪽 위로 옮김, y 515), `Image`(꺼짐). `EventSystem` |
| ProtoField (`Assets/Scenes/Claude/ProtoField.unity`) | Prefab 인스턴스. `GameClient.uiManager` 연결 | `EventSystem`. 꺼진 `Image`만 남아 있던 기존 `Canvas`(Constant Pixel Size)는 지웠다(2026-12-27, 사용자 결정, 참조 없음 확인) |

- 두 Scene에서 옛 `Canvas/UIMananger`(`UIManagerTest`, 이전 `UIManager` 위치)를 지웠다(사용자 결정). `UIManagerTest.cs` 파일은 Player 리팩토링 때 Player 담당이 지웠다.
- 두 Scene의 `Canvas/Result`(`GameOverUITest`, 쓰지 않던 이전 결과 표시)를 지우고, `GameOverUITest` 스크립트도 지웠다(리팩토링, 사용자 결정 A안, 2026-12-24). 결과 화면은 `ClientUI/ResultCanvas`(`MatchResultUI`)로 새로 만들었다(아래 "매치 결과 화면").
- ProtoField의 옛 상단 HP Bar(`Canvas/UIMananger/HealthBar`), `Canvas/Crosshair`, 루트 `InteractionPrompt`는 Prefab으로 바꾸면서 지웠다.
- 두 Scene 모두 저장 후 끊어진 참조(Missing)가 0개인 것을 확인했다.
- SampleScene의 `GameMatchRuler`는 입장 작업에서 제거했다(사용자 결정, SampleScene은 Player 기능 확인용). 그래서 SampleScene에서는 `NotifyMatchStarted`/`NotifyMatchResult`가 호출되지 않는다.

## Player HUD 배치

Overwatch 2의 배치(왼쪽 아래 내 상태, 오른쪽 아래 무기·행동)를 참고했다. 1:1이지만 **내 정보만** 표시한다(사용자 결정). 1920 × 1080 기준 값이며, `HUDCanvas`가 화면 크기에 맞춰 비율로 확대·축소한다.

```
┌──────────────────────────────────────────────────────────┐
│ [Host][Client][Server]  (SampleScene에만 있음, 기존 Canvas) │
│                                                          │
│                           +  조준점                       │
│                                                          │
│ 250 / 250        HP                  ⌈ (아이콘) STONE    ⌉ │
│ ▰▰▰▰▰▰▰▰▰▰                            ⌊          AMMO  1/2 ⌋ │
└──────────────────────────────────────────────────────────┘
```

| 오브젝트 | Anchor / 위치 / 크기 | 내용 |
|---|---|---|
| `HUDCanvas/HPPanel` | 왼쪽 아래 (0, 0) / (48, 40) / 460 × 190 | HP 묶음. 초상화 틀(`Portrait`)은 지웠다(사용자 결정, 2026-12-25) |
| `HPPanel/HealthBar` | 왼쪽 아래 / (0, 12) / 440 × 130 | `HealthBarUI`. 초상화를 지우면서 왼쪽으로 옮겼다. 숫자와 `HP` 문구는 그대로 둔다(사용자 결정) |
| `HealthBar/Image` | - | 기존 `StatFrame_0` 배경. **꺼 둠**(삭제하지 않음) |
| `HealthBar/Empty` | 아래 띠, 높이 68 | `Hp bar_1`. `Filled`보다 먼저 그리도록 순서를 바꿨다(이전에는 빈 칸이 채움 위에 그려졌다) |
| `HealthBar/Trail` (2026-12-27) | 아래 띠, 높이 68 (`Filled` 복사) | `Hp Bar Fill_1`, Filled / Horizontal / 왼쪽 기준, 재질 `WeaponIcon Tint`(칸 모양을 단색으로 칠함). `Filled` 바로 앞 형제라 채움 뒤에 그려진다. 아래 "HP 잔상" |
| `HealthBar/Filled` | 아래 띠, 높이 68 | `Hp Bar Fill_1`, Filled / Horizontal / 왼쪽 기준 |
| `HealthBar/Numbers` | 위쪽, 높이 70 | Teko 72, 흰색, 왼쪽 아래 정렬. `HealthBarUI`가 `현재 / 최대`로 갱신한다(에디터 표시값 `250 / 250`) |
| `HealthBar/HPLabel` (신규) | 오른쪽 위 | ChakraPetch 22, 청록, `HP`. 고정 문구 |
| `HUDCanvas/WeaponInfo` | 오른쪽 아래 (1, 0), Pivot (1, 0) / (-40, 40) / 440 × 130 | `WeaponInfoUI`. 자체 `Image`는 없다. 2026-12-27에 680 × 200에서 줄였다(아래 "무기 정보 축소") |
| `WeaponInfo/Back` | 가운데 / 400 × 100 | 옅은 반투명 `Image`(0.03, 0.04, 0.06, 0.45). 좌우 선 사이 바탕 |
| `WeaponInfo/FrameLeft`, `FrameRight` | (∓212, 0) / 길이 136 × 두께 24, Z 회전 90° / -90° | 세로선. 결과 화면 좌우 선과 같은 방식으로 `PureFrame_LineEnd` 조각 두 개(`EndA`, 좌우 뒤집은 `EndB`)를 이어 붙여 양 끝이 안쪽으로 꺾인다. 청록 (0.35, 0.9, 1) 고정(상황별 색 없음). 부모 오브젝트에는 Image가 없다 |
| `WeaponInfo/Icon` | (-142, 0) / 100 × 72 | `Image`, Preserve Aspect, 재질 `WeaponIcon Tint`(아래), 색 (0.91, 0.93, 0.96). 왼쪽. 아이콘이 없으면(헤비배트) 꺼지고 이름만 보인다 |
| `WeaponInfo/WeaponName` | (12, 26) / 200 × 22 | ChakraPetch 16, 청록, 자간 4, 왼쪽 위 정렬, 넘치면 `…`. 아이콘 오른쪽 위. `WeaponInfoUI`가 갱신한다. 기본 `UNARMED` |
| `WeaponInfo/AmmoLabel` | (12, 2) / 200 × 20 | ChakraPetch 13, 회청색 (0.62, 0.72, 0.8), 왼쪽 위 정렬, `AMMO`. 이름 바로 아래 |
| `WeaponInfo/AmmoValue` | (110, -2) / 140 × 84 | Teko (Auto Size 32~72), 흰색, **오른쪽** 정렬, 줄바꿈 없음. `WeaponInfoUI.ammoText`. 오른쪽 끝에서 바탕 가장자리까지 약 15 띄움(사용자 요청: 숫자 오른쪽 Padding) |
| `HUDCanvas/Crosshair` | Anchors 0.47~0.53 | 아래 "조준점 설정" |

- **무기 정보 새 디자인 (2026-12-25, 사용자 결정):** 사용자 스케치대로 위아래 선 + 이름 | 구분선 | AMMO 칸으로 바꿨다. 남은 수는 그림 글자(`NumberSheetVer2`) 대신 **Text**로 표시한다(사용자 결정). 무기 쪽 형식에 `-`가 있어 그림 글자로는 표시할 수 없고, Text는 받은 문자열을 그대로 보여 준다. 이름 위의 `WEAPON` 문구는 이전에 지운 그대로이다.
- **무기 정보 축소 (2026-12-27, 사용자 결정):** 680 × 200이 화면 너비의 약 1/3이라 커서 줄였다. 시안 A(그대로 65% 축소), B(한 줄 압축, 440 × 130), C(최소형, 아래 짧은 선만, 380 × 100) 중 **C의 배치를 B의 크기로** 하고, 가로선 대신 **좌우 세로선**(결과 화면과 같은 꺾인 끝 선)을 달았다. 구분선(`Divider`)은 지웠다. A는 글자가 약 10px로 작아져 뺐다.
- **무기 아이콘 (2026-12-26, `claude/WeaponIconUIRequest.md`):** 처음에는 AMMO 칸처럼 위에 작은 글자(무기 이름), 가운데에 아이콘을 두었다(사용자 결정). 2026-12-27 축소로 아이콘은 왼쪽, 이름은 그 오른쪽으로 바뀌었다. 아이콘 원본은 투명 바탕에 검은 선이라 `Image.color`(곱하기)로는 밝게 할 수 없어, 아이콘 모양(알파)만 쓰고 색은 `Image.color`로 칠하는 셰이더 `Claude/UI Icon Tint`(`Assets/Shaders/Claude/UIIconTint.shader`, 재질 `Assets/UIAssets/Claude/WeaponIcon Tint.mat`)를 썼다. 아이콘 원본과 무기 DataSet은 그대로이고, 새 아이콘도 자동으로 같은 색으로 보인다. 색을 바꾸려면 `Icon`의 `Image.color`만 바꾼다. RectMask2D 잘림과 Mask(Stencil)를 지원한다.
- **AMMO 칸은 숨기지 않는다:** 무기 쪽이 제한 없는 무기에 빈 문자열 대신 `-`를 넘기기로 했다. 빈 문자열이 오면 `defaultAmmoText`(`-`)를 표시한다.
- 모든 HUD `Image`/`Text`는 Raycast Target을 껐다(클릭을 가로채지 않음).
- 화면을 렌더링해 배치와 이미지를 확인했다(Play 모드 아님).
- **HP 잔상 (2026-12-27, 사용자 결정):** 피해를 받으면 `Filled`가 바로 줄고, 줄어든 부분이 **붉은 연홍** (1, 0.32, 0.38)으로 남았다가 `followDelay`(0.4초) 뒤 `followSpeed`(초당 채움 1.0)로 따라 줄어든다. 회복하면 회복된 부분이 **연두** (0.61, 1, 0.34)로 먼저 차고, 같은 대기 뒤 `Filled`가 따라 차오른다(재시작으로 가득 찰 때도 같다). 연속으로 바뀌면 대기를 다시 세어 여러 번 맞은 양이 쌓여 보인다. 처음 값(초기화)은 잔상 없이 바로 맞춘다. 숫자는 바로 바뀐다(정확한 값이 바로 보이게).
  - **색 입힘:** HP 칸 그림이 빛나는 청록이라 `Image.color` 곱하기로는 탁해져, 무기 아이콘에 쓴 `Claude/UI Icon Tint` 재질(`WeaponIcon Tint.mat`)을 재사용했다. 새 셰이더는 없다.
  - **색 결정 과정:** 피해 색은 흰색·주황·연홍(진한·옅은)·붉은 연홍·빨강을 비교해 붉은 연홍으로 정했다. 주황은 경고·패배 색과 겹치고, 빨강은 어두워 덜 띈다.
  - 실제 시간(`Time.unscaledTime`) 기준. 컴파일만 확인했다(Play 미확인).
- **보호막 표시 (2026-12-27, `claude/ShieldUIRequest.md`, 사용자 결정):**

| 오브젝트 | 내용 |
|---|---|
| `HealthBar/Shield` | `ShieldBarUI` + `CanvasGroup`(보이고 흐려짐). HealthBar 전체 크기. `Filled` 다음, `Numbers` 앞 |
| `Shield/Base` | `Filled` 복사, 재질 `WeaponIcon Tint`, 흰색 30%, 채움 1(HP 바 전체). 보호막 중 바탕 |
| `Shield/Trail` | 같은 방식, 검은색 (0.04, 0.05, 0.06, 0.85). 막아서 깎인 부분 |
| `Shield/Fill` | 같은 방식, 밝은 회색 (0.8, 0.82, 0.85, **0.6**). 남은 양 / 먹었을 때의 양. 60%라 아래 청록 HP 칸이 비친다 |
| `Shield/Amount` | Teko, HP 숫자의 0.6배, 밝은 회색, `+남은 양`. HP 숫자의 실제 그려진 너비(`renderedWidth`) 바로 오른쪽에 매 프레임 맞춘다(Auto Size라 `preferredWidth`는 실제보다 크다) |
| `Shield/Icon` | 28 × 28, `+남은 양` 오른쪽. `ActiveShieldData.Icon`이 있을 때만 켜진다(지금 데이터 비어 있음) |

  - **동작:** 얻으면 흐리게 나타나며 회색 칸이 차오른다(초당 4). `ShieldBlocked`가 오면 회색 칸이 0.12초 흰색으로 번쩍이고 깎인 부분이 검은 잔상으로 남아 0.4초 뒤 따라 줄어든다(초당 1). 막은 직후(0.5초 안)에 줄어든 경우만 검은 잔상을 남기고, 시간 끝·판 종료는 그냥 흐려진다. 깨지면 `+0`과 검은 잔상이 남았다가 함께 흐려진다.
  - **막대 길이:** `ShieldAmount / ShieldMax`(먹었을 때의 양 기준). 40이든 140이든 얻은 순간 가득 차고 크기는 `+숫자`로 구분한다. HP 바 최대값은 바꾸지 않는다(보호막은 HP가 아님).
  - **남은 시간은 표시하지 않는다.** 상대 HP Bar가 없어 상대 보호막은 표시하지 않는다.
  - 시안을 장면별(흰 바탕만, 가득, 깎이는 중, 깨지는 순간)로 확인받았다. 사용자 요청: **앞으로 시안은 장면별로 여러 장 보여 준다.**
- **버프 칸 (2026-12-27, 사용자 결정):** `HPPanel/BuffRow`(왼쪽 아래 기준 (456, 46), 체력 칸과 같은 높이). `HorizontalLayoutGroup`(간격 10, 왼쪽 가운데). 칸은 꺼 둔 `SlotTemplate`(52 × 52, 어두운 바탕 (0.03, 0.04, 0.06, 0.6) + 밝은 회색 `Outline`, 자식 `Icon` 40 × 40, 재질 `WeaponIcon Tint`)을 복사해 만든다.
  - **순서:** 받은 순서대로 왼쪽부터. 끝나면 그 칸을 지우고 뒤 칸이 앞으로 당겨진다(사용자 결정).
  - **다시 받음:** 칸을 늘리지 않고 원래 칸 바탕이 0.15초 흰색으로 번쩍인다. 얻을 때도 번쩍인다.
  - **아이콘:** `ItemData.Icon`. 지금 아이템 아이콘이 비어 있어 빈 네모 칸으로 보인다. `Power_ItemData`, `Shield_ItemData`의 `Icon`에 Sprite를 넣으면 코드 수정 없이 보인다(`claude/BuffIconTimerUIRequest.md`).
  - **남은 시간 (2026-12-27, 사용자 결정 A안):** 칸 원본에 `Sweep`(기본 UISprite, 검정 55%, Filled / Radial 360, 위에서 시작, 반시계 채움)을 두고, 지나간 비율(`1 - 남은 시간 / ItemData.Duration`)만큼 칸이 시계 방향으로 어두워진다. 다시 먹으면 다시 밝아진다. 데이터가 아직 없으면 숨긴다. 숫자·막대 시안(B, C)도 비교했다. 끝나기 전 깜빡임은 넣지 않았다(미결정).
  - 공격력 증가 표시(`claude/ItemEffectUIRequest.md`의 2번)를 이것으로 처리했다.
- **공격 쿨타임 (2026-12-27, `claude/CooldownUIRequest.md`, 사용자 결정):** `HUDCanvas/CooldownRow`(오른쪽 아래 기준, Pivot (1, 0.5) / (-60, 210), 무기 정보 창 위, `HorizontalLayoutGroup` 오른쪽 정렬, 간격 10). 칸 원본 `SlotTemplate`은 버프 칸 원본을 복사해 만들었다. 자식은 `Icon`(36 × 36, 위로 5, Preserve Aspect) → `Sweep` → `Label`(ChakraPetch, Auto Size 7~10, 아래 정렬) 순서라 어두운 원형이 아이콘을 덮고 글자는 맨 위에 보인다(2026-12-27 아이콘 추가).
  - **쿨타임 중에만** 칸이 생기고, 어두운 원형(`Sweep`)이 `remaining / duration`으로 줄어들어 0이 되면 사라진다. 숫자 없음.
  - **아이콘과 글자 (2026-12-27, 사용자 결정):** 공격 종류 아이콘 + 아래 작은 글자. Combo1~3 = 칼 하나 `NormalAttackIcon_Clean` + `GROUND`, Special = 칼 두 자루 `SpecialAttackIcon_Clean` + `GROUND SP`, JumpAttack = 날개와 칼 `JumpAttackIcon_Clean` + `AIR`, JumpSpecial = 날개와 칼 두 자루 `SpecialJumpAttackIcon_Clean` + `AIR SP`. 아이콘·글자는 `CooldownIconsUI`의 Inspector 필드(`groundLeftIcon`/`Label` 등)에서 바꾼다. 아이콘이 비어 있으면 글자만 보인다. 칸은 `AttackSlot` 순서.
  - **이전 글자(`LMB`/`RMB`, `AIR LMB`/`AIR RMB`)를 뺀 이유:** 설정 창에서 키를 바꿀 수 있게 되어 키 글자가 실제 키와 달라질 수 있다. 시안 A(아이콘만)와 B(아이콘 + 키 글자) 중 A의 아이콘에 공격 종류 글자를 더하는 것으로 정했다. `GROUND SP`는 칸이 좁아 Auto Size로 약 7pt까지 작아진다.
  - 지금 쿨타임 칸: 맨손 흘리기·글러브 스텝 `RMB`, 레이저 헬멧 점프 특수 `AIR RMB`.
- **HP 숫자는 텍스트 하나이다:** 초안의 "큰 현재값 + 작은 최대값" 표시는 텍스트가 두 개 필요해 `HealthBarUI` 수정이 필요하다. 지금은 하지 않았다.

## 게임 내 메뉴

사용자 결정: **설정, 매치 나가기, 게임 종료** 세 버튼을 둔다(2026-12-27에 `SETTINGS` 추가. 처음에는 두 버튼과 상자 안 설정 칸이었다). `SETTINGS`는 별도 설정 창을 연다(아래 "설정 화면"). `MENU` 문구는 상자 바깥 위쪽에 둔다. 계속(Resume) 버튼은 두지 않고 ESC로 다시 닫는다.

```
                 MENU
          ┌──────────────────┐
          │  [   SETTINGS  ] │  ← 청록, 설정 창 열기
          │  [ LEAVE MATCH ] │
          │  [  QUIT GAME  ] │
          └──────────────────┘
```

| 오브젝트 | 위치 / 크기 (1920 × 1080 기준) | 내용 |
|---|---|---|
| `MenuCanvas` | - | `MenuUI`가 붙는다. 이 오브젝트는 항상 켜 둔다 |
| `Visual` | 화면 전체 | `visualRoot`. Scene에는 꺼진 상태로 저장했다(`Awake`에서도 숨긴다) |
| `Visual/Dim` | 화면 전체 | 어두운 반투명 `Image`(0.03, 0.04, 0.06, 0.7). Raycast Target 켜짐: 메뉴 뒤의 UI가 클릭되지 않게 막는다 |
| `Visual/Title` | (0, 322) / 500 × 100 | Orbitron 72, 청록 (0.35, 0.9, 1), 자간 12, `MENU`. 상자 바깥 위 |
| `Visual/Frame` | (0, -30) / 430 × 600 | `InfomationBox_Tall` (Preserve Aspect) |
| `Frame/Buttons` | 상자 아래쪽 기준, 아래에서 120 위 / 240 × 360 | `Vertical Layout Group`(가운데, 간격 18). 버튼 세 개라 2026-12-27에 240 × 234 / 72에서 바꿨다. 빈 `SettingsContent`는 지웠다 |
| `Buttons/SettingsButton` (2026-12-27) | 220 × 108 | `ButtonSet_Medium_1`(청록), Sprite Swap(눌림·비활성 `PressedButtonSet_Medium_1`), 문구 `SETTINGS`. 나가기 버튼을 복사해 만들었다 |
| `Buttons/LeaveMatchButton` | 220 × 108 | `ButtonSet_Medium_5`, Sprite Swap(눌림·비활성 `PressedButtonSet_Medium_5`), 문구 Teko 44(Auto Size 28~44) `LEAVE MATCH` |
| `Buttons/QuitGameButton` | 220 × 108 | 위와 같음, `QUIT GAME` |
| `Visual/SettingsPanel` (2026-12-27) | 화면 전체 | `SettingsPanel.prefab` 인스턴스. 메뉴에 이미 `Dim`이 있어 인스턴스의 `Visual/Dim`은 꺼 두었다. `closeOnEscape` 꺼짐(ESC는 `MenuUI`가 처리) |

- 버튼은 나가기 계열이라 주황(`Medium_5`)을 썼다. Navigation은 None(키보드 방향키 이동 없음).
- 화면을 렌더링해 배치를 확인했다(Play 모드 아님).

### MenuUI 동작

| 항목 | 내용 |
|---|---|
| 열기/닫기 | ESC(`Keyboard.current.escapeKey`, Input System)로 토글. 다른 담당의 InputActions 파일은 고치지 않았다. 코드에서 `Open()`, `Close()`, `Toggle()`도 호출할 수 있다 |
| `IsOpen` | 메뉴가 열려 있는지 |
| `OpenStateChanged(bool)` | 열림/닫힘이 바뀔 때 발행. 처음 `Awake`의 숨김에서는 발행하지 않는다 |
| `LeaveRequested` | `LEAVE MATCH`를 누르면 발행. 구독자가 없으면 `[Menu] Leave Match pressed. No handler connected yet.` 로그만 남긴다. `GameClient`가 구독해 `SessionExit.LeaveToTitle()`을 호출한다 |
| `QuitRequested` | `QUIT GAME`을 누르면 발행. 구독자가 없으면 `[Menu] Quit Game pressed. No handler connected yet.` 로그만 남긴다. `GameClient`가 구독해 `SessionExit.QuitGame()`을 호출한다 |
| `SETTINGS` (2026-12-27) | `hideWhileSettings`(MENU 글자, 메뉴 상자)를 숨기고 `settingsPanel.Open()`. 설정 창이 `Closed`를 내면 다시 보여 준다 |
| ESC (설정 창이 열려 있을 때) | 설정 창만 닫고 메뉴로 돌아간다. 메뉴를 닫을 때 설정 창이 열려 있으면 함께 닫는다. 설정 창이 열려 있어도 `IsOpen`은 true(입력 차단 유지) |

- `MenuUI`는 다른 시스템을 직접 호출하지 않는다. 나가기, 종료, 커서, 입력 차단은 모두 각 담당이 이벤트를 구독해 처리한다.
- **에디터 주의:** Unity 에디터 Play 모드에서는 ESC가 에디터의 커서 잠금 해제에도 쓰인다. 메뉴 토글은 그대로 동작하지만, 커서가 먼저 풀려 보일 수 있다. 빌드에서는 이 현상이 없다.

## 매치 결과 화면

`claude/MatchResultUIRequest.md`의 요청으로 만들었다(2026-12-24). 디자인은 초안이며, 나중에 모양만 바꾼다(사용자 결정: "우선 만들어 두면 디자인만 변경"). 화면 가운데 가로 띠에 결과를 표시한다.

```
──────────────────────────────────────── (가운데 어두운 띠)
                 VICTORY                 ← 결과 (승리 청록 / 패배 주황 / 우승자 없음 흰색)
        CONNECTION TO HOST LOST          ← 이유가 OpponentLeft일 때, 또는 귀환 안내만 올 때
       Returning to title in 3           ← ReturningToTitle일 때, 1초마다 줄어듦
────────────────────────────────────────
```

| 오브젝트 | 위치 / 크기 (1920 × 1080 기준) | 내용 |
|---|---|---|
| `ResultCanvas` | - | Screen Space Overlay, Sort Order 5(HUD 위, 메뉴 아래), Scale With Screen Size 1920 × 1080 / Expand(2026-12-27, 이전 Match 0.5). `GraphicRaycaster`(2026-12-29 추가, 결과 화면 버튼. 띠의 글자·선은 Raycast Target 꺼짐). `MatchResultUI`가 붙고 항상 켜 둔다 |
| `Visual` | 화면 전체 | `visualRoot`. Prefab에는 꺼진 상태로 저장했다(`Awake`에서도 숨긴다) |
| `Visual/Band` | 가운데 / 1700 × 380 | 어두운 반투명 `Image`(0.024, 0.031, 0.047, 0.78). 처음에는 가로 전체였고, 좌우 선을 넣으면서 두 선 사이 너비로 줄였다 |
| `Visual/LineLeft`, `Visual/LineRight` (2026-12-24) | (∓850, 0) / 길이 480 × 두께 32, Z 회전 90° / -90° | 세로선. 각각 `PureFrame_LineEnd` 조각 두 개(`EndA`, 좌우 뒤집은 `EndB`)를 이어 붙여 양 끝이 대칭으로 꺾인다. **꺾인 끝은 띠 안쪽을 향한다**(사용자 결정, 2026-12-25: 흰색 선으로 바꾸면서 바깥을 향하게 되었던 것을 처음 방향으로 되돌림). 띠보다 조금 길어 위아래로 살짝 나온다. `MatchResultUI.frameLines`에 네 조각이 연결되어 결과 색(승리 청록 / 패배 주황 / 우승자 없음·귀환 안내만 흰색)으로 물든다 |
| `Visual/Content` | Band와 같은 영역 | `Vertical Layout Group`(가운데 정렬, 간격 6). 꺼진 줄은 빠지므로 결과 글자가 없을 때 안내 줄이 띠 가운데로 온다 |
| `Content/Outcome` | 1600 × 190 | Orbitron 160, 자간 16 |
| `Content/Reason` | 1600 × 50 | ChakraPetch 34, 밝은 회색, 자간 6. 라운드 결과에서는 `ROUND n`(시간 종료면 `ROUND n · TIME UP`) |
| `Content/Score` (2026-12-29) | 1600 × 64 | Orbitron 52, 흰색, `a - b`(자리 0 - 자리 1). `MatchResultUI.scoreText`. 상대 이탈·귀환 안내에서는 꺼짐 |
| `Content/Returning` | 1600 × 46 | ChakraPetch 30, 회청색, 자간 2 |

모든 글자의 Raycast Target은 꺼져 있다. 문구와 색은 `MatchResultUI`의 Inspector 필드에서 바꾼다.

| 필드 | 기본값 |
|---|---|
| `winText` / `loseText` / `noWinnerText` | `VICTORY` / `DEFEAT` / `NO CONTEST` |
| `drawText` / `timeUpText` (2026-12-26) | `DRAW` / `TIME UP`. 시간 종료(`Reason == TimeUp`)일 때 `NoWinner`는 `DRAW`로, 아랫줄은 `TIME UP`으로 표시한다 |
| `opponentLeftText` | `YOUR OPPONENT LEFT THE MATCH` (2026-12-29 바뀜, 이전 `CONNECTION TO HOST LOST`. 이제 Host 화면에도 상대 이탈이 오고 Title 버튼으로 나간 경우도 같은 흐름이라 두 화면에 맞는 문구로) |
| `roundWinText` / `roundLoseText` / `roundFormat` / `scoreFormat` (2026-12-29) | `WIN` / `LOSE` / `ROUND {0}` / `{0} - {1}` |
| `roundResultSound` / `winMusic` / `loseMusic` (2026-12-30) | `SC_UI_RoundResult` / `SC_Music_Win` / `SC_Music_Lose`. 라운드 결과 띠를 열 때 효과음. 결과 화면을 열 때 승리(무승부 포함)·패배 곡(Music). 상대 이탈 판정승 띠를 열 때 승리 곡 (`claude/MatchSoundUIRequest.md`) |
| `ringOutText` (2026-12-30) | `RING OUT`. `Reason == Fall`(낙사 맵에서 떨어짐)일 때 `TIME UP` 자리에 붙는다. 라운드 `ROUND n · RING OUT`, 최종 `RING OUT`. 두 화면 같은 문구(사용자 결정, `claude/RingOutUIRequest.md`) |
| `roundOutcomeSize` / `finalOutcomeSize` / `finalHoldSeconds` (2026-12-29) | 120 / 160 / 2.5초 (최종 결과 연출 시간, 실제 시간) |
| `resultScreen` (2026-12-29) | `ResultCanvas/ResultScreen`의 `MatchResultScreenUI` |
| `returningFormat` | `Returning to title in {0}` (`{0}` = 남은 초, 올림) |
| `winColor` / `loseColor` / `noWinnerColor` | 청록 (0.35, 0.9, 1) / 주황 (1, 0.54, 0.24) / 흰색 (0.91, 0.93, 0.96) |

### MatchResultUI 동작

| 이벤트 | 동작 |
|---|---|
| `CountdownStarted` (2026-12-26) | 결과 화면을 닫는다. 재시작 순서가 결과 → 3초 → `CountdownStarted` → 3초 → `MatchStarted`로 바뀌어, 여기서 닫아야 카운트다운과 겹치지 않는다 |
| `MatchStarted` | 결과 화면을 닫는다(이미 닫혀 있으면 그대로) |
| `MatchResultReceived(info)`, `IsFinal == false` (2026-12-29) | 라운드 결과: `Outcome`으로 `WIN`(청록) / `LOSE`(주황) / `DRAW`(흰색), 크기 120, `ROUND n`, 점수. 다음 `CountdownStarted`에서 닫힌다 |
| `MatchResultReceived(info)`, `IsFinal == true` (2026-12-29) | 최종 결과: `MatchOutcome`으로 `VICTORY` / `DEFEAT` / `DRAW`, 크기 160, 점수. `finalHoldSeconds` 뒤 띠를 닫고 결과 화면(`MatchResultScreenUI.Show`)을 연다 |
| `MatchResultReceived(info)`, `Reason == OpponentLeft` | `VICTORY` + `YOUR OPPONENT LEFT THE MATCH`, 점수 없음. 결과 화면이 열려 있으면 닫는다. 결과 화면으로 넘어가지 않는다 |
| `ReturningToTitle(seconds)` | 카운트다운 줄을 켜고 `Time.unscaledTime` 기준으로 매 프레임 남은 초를 갱신한다. 결과 화면이 열려 있으면 닫고 띠로 보여 준다. 결과 없이 이것만 오면(대기 중 Host 이탈) 결과 글자를 끄고 안내와 카운트다운만 표시한다 |

- 정상 결과(HP 0, Client 이탈)에는 아랫줄을 넣지 않았다. 재시작까지 남은 시간이 데이터로 오지 않고, Client가 나간 경우에는 재시작이 없어 "다음 매치" 문구가 틀릴 수 있기 때문이다.
- 결과 화면이 떠 있는 동안 입력은 막지 않는다(요청서의 선택 사항, 지금은 필요 근거 없음).
- `GameClient`가 없는 Scene에서는 구독하지 않고 아무것도 표시하지 않는다. SampleScene에는 Ruler가 없어 `ReturningToTitle`만 올 수 있다.
- 승리·패배·Host 이탈·대기 중 Host 이탈 네 상태를 렌더링해 배치를 확인했다(Play 모드 아님).
- **좌우 선 (사용자 결정, 2026-12-24):** 위아래 가로선, 9-slice로 줄인 좌우 세로선, 시트에서 끝부분만 잘라 이어 붙인 좌우 세로선 세 시안 중 마지막을 골랐다. 9-slice로 1174 길이 선을 420으로 줄이면 가운데 장식과 사선이 눌려 보였기 때문이다.

### 결과 화면 (2026-12-29, `claude/MatchOverUIRequest.md`, `claude/MatchRestartVoteRequest.md`)

매치(판 수 1 / 3 / 5)가 끝나면 최종 결과 띠 뒤에 나온다. 자동으로 다시 시작하지 않는다.

```
 ══════════════════════════════════════  ← 위아래 선 (결과 색)
              VICTORY                    ← 승리 청록 / 패배 주황 / 무승부 흰색
   PLAYER 1     2 - 1     PLAYER 2       ← 자리 0 왼쪽, 내 이름 청록
             BEST OF 3
      WAITING FOR PLAYER 2...            ← 안내 줄
 [PLAYER 1][RESTART]  [ROOM]  [TITLE]    ← 누른 자리 표가 Restart 뒤에서 나옴
 ══════════════════════════════════════
```

| 오브젝트 (`ResultCanvas/ResultScreen/Visual` 아래) | 위치 / 크기 | 내용 |
|---|---|---|
| `Dim` | 화면 전체 | 검정 45%, Raycast Target 켜짐(뒤 클릭 막음) |
| `Panel` | (0, -60) / 1100 × 640 | 점수판과 겹치지 않게 60 아래. `Back`(0.024, 0.031, 0.047, 0.9), `LineTop`/`LineBottom`(4 두께, `frameLines`) |
| `Panel/Title` | (0, 200) | Orbitron 140, 결과 색 |
| `Panel/NameLeft`, `Score`, `NameRight` | y 50, x -320 / 0 / 320 | Teko 56 / Orbitron 90 / Teko 56. 이름은 `ScoreBoardUI.GetSeatName` |
| `Panel/BestOf` | (0, -30) | ChakraPetch 28, 회청색, `BEST OF n` |
| `Panel/Status` | (0, -100) | ChakraPetch 32. `PRESS RESTART TO PLAY AGAIN` / `WAITING FOR PLAYER x...` / `RESTARTING... N`(연두) |
| `Panel/Buttons` | (0, -210) | `RestartButton`(-260, `Medium_5`), `RoomButton`(0, `Medium_1`), `TitleButton`(260, `Medium_6`). 220 × 108, Sprite Swap, Navigation None. 메뉴의 `LeaveMatchButton`을 복사 |
| `Buttons/RestartTags` | Restart 왼쪽 170 × 108, `RectMask2D` | `Tag0`(위, 자리 0) / `Tag1`(아래, 자리 1): 연두 바탕 160 × 49 + 어두운 Teko 글자. 숨김 x 170(버튼 뒤, 마스크 밖) ↔ 보임 x 0, 초당 1200으로 미끄러진다 |

- **동작:** `CanChooseNext`가 false면 Restart·Room을 막고 안내 줄을 비운다. Title은 항상 눌린다. Restart는 토글(`RequestRestart`). Room은 누구든 누르면 둘 다 Room. 상대가 Title로 나가면 `OpponentLeft` 결과가 와서 결과 화면이 닫히고 띠로 귀환 안내가 나온다.
- **커서:** 결과 화면이 열리면 커서가 풀려야 버튼을 누를 수 있다. Player 담당에게 요청함(`claude/ResultScreenCursorRequest.md`). UI 쪽은 `IsOpen`과 `OpenStateChanged(bool)`을 공개했다.
- **결정 과정 (사용자 결정):** Restart는 두 사람 투표, 둘 다 누르면 3초 뒤. 누른 표시는 버튼에서 떨어진 표가 아니라 버튼에서 나오는 모양. Room 버튼은 두 화면 모두. 이름은 기본 `PLAYER 1` / `PLAYER 2`.
- 라운드 승리·무승부, 최종 승리, 상대 이탈, 결과 화면(아무도 / 한 명 / 둘 다 / 패배 화면의 자리 1) 여덟 상태를 렌더링해 확인했다(Play 모드 아님).

## 라운드 시간과 카운트다운

`claude/MatchTimerUIRequest.md`의 요청으로 만들었다(2026-12-26). 규칙(카운트다운 3초 → 라운드 120초, 시간 종료 시 HP 비교)은 `GameMatchRuler.md`의 "3-2. 라운드 시간과 카운트다운".

```
            ══════════
               1:59          ← 남은 시간 (10초 이하 주황)
            ══════════

                3            ← 카운트다운 3 → 2 → 1 → FIGHT(청록, 1초)
```

| 오브젝트 | 위치 / 크기 (1920 × 1080 기준) | 내용 |
|---|---|---|
| `HUDCanvas/MatchTimer` | 위 가운데 (0.5, 1), Pivot 위 / (0, -36) / 340 × 110 | `MatchTimerUI`. 이 오브젝트는 항상 켜 둔다 |
| `MatchTimer/Visual` | 부모 전체 | `timerRoot`. 매치 규칙이 없는 Scene(`RoundDuration` 0, SampleScene)에서는 끈다 |
| `Visual/Back` | 300 × 60 | 옅은 반투명 `Image`(0.03, 0.04, 0.06, 0.55) |
| `Visual/FrameTop`, `FrameBottom` | (0, ±40) / 340 × 30 | `PureFrame_Top` / `_Bottom`, Sliced, Pixels Per Unit Multiplier 1.4(작은 크기에서 끝 장식을 줄임). `timerLines`. 평소 청록, 10초 이하 주황 |
| `Visual/TimeText` | 300 × 60 | Orbitron 48, 자간 8, 가운데. `분:초`(올림, `0:00`은 끝나는 순간에만). 평소 흰색, 10초 이하 주황 |
| `HUDCanvas/Countdown` | 가운데 / (0, 170) / 1400 × 300 | Orbitron 220, 자간 20. `MatchTimerUI.countdownText`. 조준점과 겹치지 않게 위로 올렸다. 평소 꺼져 있다(`Awake`에서 숨김) |

| 필드 | 기본값 |
|---|---|
| `lowTimeThreshold` | 10 (초, 이하이면 경고 색) |
| `fightText` / `fightDuration` | `FIGHT` / 1초 (실제 시간) |
| `normalColor` / `lineColor` / `lowTimeColor` | 흰색 / 청록 (0.35, 0.9, 1) / 주황 (1, 0.54, 0.24) |
| `countdownColor` / `fightColor` | 흰색 / 청록 |
| `countdownSound` / `goSound` (2026-12-30) | `SC_UI_Countdown` / `SC_UI_CountdownGo` (`claude/CountdownSoundUIRequest.md`) |
| `timeWarningSound` (2026-12-30) | `SC_UI_TimeWarning`(약 10초짜리 하나). 라운드 진행 중 남은 시간이 `lowTimeThreshold`(10초)가 되어 주황으로 바뀌는 순간 한 번 (`claude/MatchSoundUIRequest.md`). **라운드가 끝나는 순간(`IsRoundTimerRunning` true → false)과 Field를 떠날 때(`OnDestroy`) `StopSfx`로 0.2초 동안 줄이며 멈춘다** (사용자 결정, `claude/SfxStopRequest.md`) |

### MatchTimerUI 동작

| 언제 | 동작 |
|---|---|
| 매 프레임 | `RoundDuration`이 0이면 남은 시간을 숨긴다. 아니면 `RoundTimeRemaining`을 올림해 표시한다. 값이나 경고 여부가 바뀔 때만 글자를 갱신한다. 대기·카운트다운 중에는 `2:00`, 판이 끝나면 멈춘 값(시간 종료면 `0:00`) |
| `CountdownStarted` | 카운트다운 글자를 켜고 `CountdownRemaining`을 올림해 `3`, `2`, `1`로 표시한다(매 프레임). 숫자가 바뀔 때마다 `countdownSound` 한 번. `CountdownRemaining`이 아직 0이면(Client에 값이 오기 전) 그리지 않는다(2026-12-30) |
| `MatchStarted` | `FIGHT`를 청록으로 1초 표시한 뒤 끈다. `goSound` 한 번 |
| `MatchWaiting` | 카운트다운을 끈다(카운트다운 중 상대가 나감) |

- `Start`에서 이미 카운트다운 중이면 바로 표시한다(늦게 구독한 경우).
- 숫자 전환에 움직임 연출은 넣지 않았다. 필요하면 아래 "확장 시 고려사항"의 DOTween 항목.
- 세 상태(카운트다운 + 남은 시간, `FIGHT` + 10초 이하, 시간 종료 무승부)를 렌더링해 배치를 확인했다(Play 모드 아님).

## Room 화면 (2026-12-29)

입장 담당의 요청(`claude/RoomUIRequest.md`)으로 Room(대기실) 기본 화면을 다시 꾸몄다. 사용자가 낸 구성도대로 3차 시안에서 정했다. 방 구조와 데이터는 `claude/RoomSystem.md`.

```
[CLOSE ROOM]        ═══ ROOM CODE  60N00-1E7K1  [Copy] ═══          [⚙]

   PLAYER 1              ┌──── SELECT MAP ────┐              PLAYER 2
  ══════════             │ <   미리보기     > │             ══════════
     HOST                │     ProtoField     │               READY
  ┌──────────┐           │  ROUNDS  1  3  5   │           ┌──────────┐
  │ 캐릭터    │           │    COMING SOON     │           │ 캐릭터    │
  └──────────┘           └────────────────────┘           └──────────┘
  [COLOR ■□□□]                A player joined.
  COMING SOON                  [  Enter  ]
```

| 오브젝트 (`Canvas/RoomScreen` 아래) | 위치 / 크기 (1920 × 1080 기준) | 내용 | 연결 |
|---|---|---|---|
| `LeaveButton` | (-760, 460) / 280 × 100 | `ButtonSet_Medium_6`, Teko 40. Host `CLOSE ROOM` / Client `LEAVE` | `RoomLeaveButtonUI` |
| `SettingsButton` | (864, 484) / 96 × 96 | `ButtonSet_Small_1` + 톱니바퀴 | 클릭 → `Canvas/SettingsPanel`의 `SettingsPanelUI.Open` |
| `RoomCodeBox` | (0, 450) | 반투명 바탕 + `PureFrame_Top/Bottom`(청록), `ROOM CODE`, `RoomCodeText`(Orbitron 36), `CopyCodeButton`(`ButtonSet_Medium_1`) | `RoomUI.roomCodeText`, `copyCodeButton` |
| `MySlot` / `OpponentSlot` | x -600 / 600 | `NameText`(Orbitron 40) + 밑줄, `StateText`(ChakraPetch 24), `CharacterView`(RawImage 372 × 290) + `ViewFrame`(`FrameBoxUI_Box`, 속 비움), `EmptyLabel` | `RoomPlayersUI.left` / `right` |
| `MySlot/ColorSelect` | (0, -190) | 견본 4개(청록·주황·연두·보라) 버튼. 흰 테두리(Outline)는 내 색(`LocalColor`)에만. Client가 Ready 중이거나 입장 중이면 `CanvasGroup` 알파 0.4로 흐리고 막는다. 상대 칸에는 없다(사용자 결정). `COMING SOON`은 지웠다(2026-12-29) | `RoomOptionsUI` → `RequestSetColor(i)` (`claude/RoomOptionsUIRequest.md`). 색 값은 `PlayerColorPalette.asset`(견본·Room 재질과 같은 값). 같은 색 허용 |
| `MapBox` | (0, 62) / 600 × 456 | `SELECT MAP`, `PreviewBack` + `NO PREVIEW` + `MapPreview`(그림 있을 때만 켜짐), `PreviousMapButton`/`NextMapButton`(**버튼 그림 없이** Orbitron 64 청록 `<` `>`, Color Tint), `MapNameText`(Orbitron 36) | `RoomUI.mapPreviewImage`, `previous/nextMapButton`, `mapNameText` |
| `MapBox/Rounds` | (0, -144) | `ROUNDS 1 3 5` **글자만**(버튼, Transition None), 고른 판 수(`BestOf`)에 청록 밑줄 `Selected`와 밝은 글자, 나머지 회청색 70%. **Host만, 입장 중이 아닐 때** 눌린다. `COMING SOON`은 지웠다(2026-12-29) | `RoomOptionsUI` → `RequestChangeRounds(1 / 3 / 5)` |
| `NoticeText` / `EnteringLabel` | (0, -245) | 알림(연두) / `ENTERING THE FIELD...`(청록, 이동 중에만) | `RoomUI.noticeText` / `RoomPlayersUI.enteringLabel` |
| `ReadyButton` / `EnterButton` | (0, -360) / 400 × 150 | Client 청록 `ButtonSet_Large_2` (`Ready`/`Cancel Ready`), Host 주황 `ButtonSet_Large_3` (`Enter`). Sprite Swap, 누를 수 없으면 눌림 이미지 | `RoomUI.readyButton`(+`readyButtonText`), `enterButton` |
| `Canvas/LeaveConfirm` | 화면 전체 | `Dim`(클릭 막음) + 상자, 주황 위아래 선, `CLOSE THE ROOM?`, `The other player will return to the title.`, `Close`(`Medium_5`) / `Cancel`(`Medium_1`). 처음 꺼짐 | `RoomLeaveButtonUI.confirmRoot` |
| `Canvas/SettingsPanel` | Canvas 마지막 자식 | `SettingsPanel.prefab` 인스턴스, `closeOnEscape` 켬 | - |

**캐릭터 화면 (사용자 결정: Room 전용 Player 모델 Prefab):**

```
RoomModels (월드 (1000, 0, 0), 기본 카메라 시야 밖)
├─ ModelLight      : Directional (모델 전용 빛)
├─ HostModel       : RoomPlayerModel.prefab 인스턴스, Y 200°
├─ GuestModel      : 같은 Prefab, (20, 0, 0), Y 160°, 재질 RoomGuest_* (주황)
├─ HostCamera      : FOV 30, → RT_RoomHost (720 × 560)
└─ GuestCamera     : FOV 30, → RT_RoomGuest
```

- `Assets/Prefabs/Claude/Room/RoomPlayerModel.prefab`: 연출의 `TitlePlayer`를 풀어 복사해 만든 **Room 전용** 모델이다. `Model`의 Animator에 `Assets/Animation/Claude/Room/RoomPlayerIdle.controller`(`HumanM@Idle01` 반복)만 붙였다. Title 전용 스크립트(`DirectionAnimationEventSink`)는 뺐다. 재질은 Room 전용 사본 `Room/Materials/RoomHost_Body`, `_Joints`(청록), `RoomGuest_*`(주황)이다. 연출 Prefab과 재질은 바꾸지 않았다.
- `RoomPlayersUI`가 자리(Host/Client)에 맞는 RenderTexture를 왼쪽·오른쪽 칸에 넣는다. 상대가 없으면 오른쪽 칸 화면을 끄고 틀을 35%로 흐리게, `EMPTY`.
- **모델 색 (2026-12-29):** `RoomOptionsUI`가 `HostColor` / `GuestColor`를 팔레트에서 읽어 `Alpha_Surface`에 `_BaseColor`(MaterialPropertyBlock), `Alpha_Joints`에 같은 색 × 0.55를 칠한다. 재질 파일은 그대로(처음 값은 청록 / 주황).

**`RoomPlayersUI` 동작:**

| 상황 | 왼쪽 (나) | 오른쪽 (상대) |
|---|---|---|
| Host, 혼자 | `PLAYER 1` / `HOST`(청록) | `- - -` / `WAITING FOR A PLAYER...` / `EMPTY` |
| Host, 상대 있음 | `PLAYER 1` / `HOST` | `PLAYER 2` / `READY`(연두) 또는 `NOT READY`(회청색) |
| Client | `PLAYER 2` / `READY` 또는 `NOT READY` | `PLAYER 1` / `HOST` |

- 이름은 임시(Host `PLAYER 1`, Client `PLAYER 2`, Inspector 문구 칸).
- `RoomSession`이 생길 때까지(Client는 잠깐 null) Host 혼자 상태로 보인다.

**`RoomUI`(입장 담당 코드)와 나눈 일:** 버튼 동작·방 코드·맵·알림은 그대로 `RoomUI`가 한다. 두 칸 배치는 `RoomUI`의 글자 칸 하나로 그릴 수 없어 `playerCountText`, `guestStateText`를 비우고 `RoomPlayersUI`가 맡았다. 나가기는 확인 창 때문에 `leaveButton`을 비우고 `RoomLeaveButtonUI`가 맡았다. `RoomUI` 코드는 바꾸지 않았다.

- **시안 과정 (사용자 결정):** 1차(방 코드·인원 상자·맵 가로 배치) → 사용자 구성도(좌우 Player 칸 + 가운데 맵)로 2차 → 3차: 색 선택은 자기 칸에만, Room 전용 모델로 캐릭터 화면, 맵 화살표·판 수는 버튼 그림 없이 글자만, 판 수는 선택에 밑줄 + 가운데 정렬.
- Canvas Screen Match Mode를 `Expand`로(다른 UI와 같게), `Main Camera` 배경색을 Title과 같게 했다.
- 렌더링으로 확인(Host 혼자 / 상대 Ready / 방 닫기 확인 창). Play 모드 미확인.

## 점수판 (2026-12-28)

사용자 요청: 제한 시간 아래에 점수판. 맨 위 좌우에 Player 이름(임시 `0`, `1`), 그 아래 점수, 그 아래 현재 라운드. **화면은 만들었고 데이터는 매치 담당에게 요청 중이다**(`claude/ScoreBoardUIRequest.md`).

```
            ══════════
               1:23          ← MatchTimer
            ══════════
     0                   1   ← 이름 (내 자리 청록, 상대 회청색)
     2         -         1   ← 이긴 판 수
            ROUND 4          ← 현재 라운드
```

| 오브젝트 | 위치 / 크기 (1920 × 1080 기준) | 내용 |
|---|---|---|
| `HUDCanvas/ScoreBoard` | 위 가운데 (0.5, 1), Pivot 위 / (0, -150) / 340 × 130 | `ScoreBoardUI`. 시간 창(아래 끝 y -146) 바로 아래. 항상 켜 둔다 |
| `ScoreBoard/Visual` | 부모 전체 | `visualRoot`. `RoundDuration`이 0이면(SampleScene) 끈다(시간 창과 같은 기준) |
| `Visual/Back` | 300 × 124 | 시간 창 바탕과 같은 반투명 `Image`(0.03, 0.04, 0.06, 0.55). 틀 선 없음(시간 창 아래 선과 겹쳐 보여서) |
| `Visual/NameLeft`, `NameRight` | (∓95, 40) / 120 × 32 | ChakraPetch 22, 자간 4. 기본 회청색 (0.62, 0.72, 0.8), 내 자리는 청록 |
| `Visual/ScoreLeft`, `ScoreRight` | (∓95, 2) / 120 × 60 | Orbitron 44, 흰색 |
| `Visual/Dash` | (0, 2) / 50 × 60 | Orbitron 36, 회청색, `-` |
| `Visual/Round` | (0, -42) / 260 × 30 | ChakraPetch 20, 자간 6, 청록, `ROUND {0}` |

| 필드 | 기본값 |
|---|---|
| `seatNames` | `PLAYER 1`, `PLAYER 2` (자리 0, 1의 기본 이름, 2026-12-29 바뀜. 이름 데이터는 보류, `claude/PlayerNameRequest.md`) |
| `roundFormat` | `ROUND {0}` |
| `localAlwaysLeft` | 꺼짐: 자리 0이 항상 왼쪽(A안, **사용자 결정 2026-12-28**). 켜면 내 자리가 항상 왼쪽(B안). 시안 비교 후 A안으로 정했다. 두 사람이 같은 좌우를 보아 점수를 말로 맞추기 쉽다 |
| `nameColor` / `localNameColor` | 회청색 / 청록 |

- **규칙 (사용자 결정):** 지금 방식(단판 반복)에서 이긴 판 수를 센다. 무승부는 라운드만 올리고 점수 없음. 상대가 나가 대기로 돌아가면 0 : 0, ROUND 1.
- **데이터 연결 (2026-12-29 연결함):** `Update`에서 `GameClient.GetRoundWins(0 / 1)`, `RoundNumber`, `LocalSeat`를 읽고 값이 바뀔 때만 `Display`. 규칙은 판 수 매치로 바뀌었다(`GameMatchRuler.md`의 "3-3").
- **이름과 Room의 차이:** 점수판·결과 화면은 자리 기준(자리 0 = `PLAYER 1`), Room은 Host = `PLAYER 1`. 자리는 스폰 순서라 보통 Host가 자리 0이지만 보장되지 않는다(매치 담당). 드물게 두 화면의 `PLAYER 1`이 다른 사람일 수 있다. 맞춰야 하면 매치 담당에게 자리의 Host 여부 값을 요청한다.
- 모든 글자는 Overflow(넘쳐도 자르지 않음)이다. 처음 Ellipsis로 만들었을 때 줄 높이가 칸보다 커서 글자가 사라졌다.
- 다섯 상태(시작 0 : 0, 진행 중, A안 상대 화면, B안 상대 화면, 10초 이하)를 렌더링해 확인했다(Play 모드 아님).

## 필드 아이템 등장 알림

`claude/FieldItemAppearUIRequest.md`의 요청으로 만들었다(2026-12-27). 스폰 흐름은 `FieldItemSpawner.md`.

```
                                         ┌──────────────────────┐
                    (시간 창)             │ WEAPON APPEARED  2   │ ← 오른쪽 위, 2초
                                         └──────────────────────┘
```

| 오브젝트 | 위치 / 크기 (1920 × 1080 기준) | 내용 |
|---|---|---|
| `HUDCanvas/FieldNotice` | 오른쪽 위 (1, 1), Pivot (1, 1) / (-40, -40) | `FieldItemNoticeUI`. 이 오브젝트는 항상 켜 둔다 |
| `FieldNotice/Visual` | 오른쪽 위 기준, 크기는 글자에 맞춤 | `visualRoot`. 반투명 `Image`(0.03, 0.04, 0.06, 0.55), `HorizontalLayoutGroup`(여백 좌우 22, 상하 12) + `ContentSizeFitter`(가로·세로 Preferred). 틀 없음(사용자 결정). Prefab에는 꺼진 상태로 저장했다 |
| `Visual/Text` | - | ChakraPetch 22, 자간 4, 줄바꿈 없음. 문구 연두 (0.61, 1, 0.34), 숫자 흰색(리치 텍스트 `<color>`) |

| 필드 | 기본값 |
|---|---|
| `weaponMessage` | `WEAPON APPEARED` |
| `messageColor` / `countColor` | 연두 (0.61, 1, 0.34) / 흰색 |
| `showDuration` | 2초 (실제 시간) |

- **표시:** `Category == Weapon`일 때만. 숫자는 `FieldTotal`(지금 필드에 있는 무기 총 수, 상한 6)이다. `×`·`EA` 없이 숫자만 쓴다(사용자 결정).
- **다시 올 때:** 보이는 중에 또 오면 숫자를 바꾸고 2초를 다시 센다.
- **색 (사용자 결정):** 연두. HUD 기본색 청록과 구분되고, 주황은 이미 경고·패배(10초 이하, `DEFEAT`, Title 오류)에 쓰여 뜻이 겹친다.
- **위치 (사용자 결정):** 오른쪽 위. 무기 정보 창(오른쪽 아래)과 같은 쪽이다.
- SampleScene에는 스케줄러가 없어 뜨지 않는다. 스크립트에 데이터를 직접 넣어 렌더링으로 확인했다(Play 모드 아님).

## Title 상태 문구 상자

`claude/EntryUIRequest.md`의 요청으로 만들었다(2026-12-24). 디자인은 초안이다.

```
 ════════════════════════════════════════════════   ← BlankFrameUI_Box 위 선 (청록 고정)
   ⓘ  Room created. Code copied. Share it, then press Start.
 ══════════════════════════════════════════╱═════   ← 아래 선
  아이콘·문구 색: 안내 청록(Info 아이콘) / 진행 중 흰색(Pause 아이콘) / 오류 주황(Close 아이콘, 문구도 주황)
```

| 오브젝트 | 위치 / 크기 (`TitlePanel` 중앙 기준) | 내용 |
|---|---|---|
| `StatusBox` | (0, -440) / 1150 × 64 | 옅은 반투명 `Image`(0.03, 0.04, 0.06, 0.55, 두 선 사이 글자 바탕). `TitleStatusBoxUI`가 붙는다. `StatusText`보다 먼저 그린다(형제 순서 앞) |
| `StatusBox/FrameTop`, `StatusBox/FrameBottom` (2026-12-25) | (0, ±52) / 1240 × 42 | `PureFrame_Top` / `PureFrame_Bottom`, Sliced. `TitleStatusBoxUI.frameLines`에 연결되어 문구 종류 색(안내 청록 / 진행 중 흰색 / 오류 주황)으로 물든다 |

| `StatusBox/Icon` | 왼쪽에서 40, 44 × 44 | `InformationIcon_Info` / `_Pause` / `_Close`, 종류별 색으로 물들임, Preserve Aspect |
| `StatusText` (기존, 이름·연결 유지) | (40, -440) / 1000 × 70 | 왼쪽 가운데 정렬. 글꼴·크기는 그대로(ChakraPetch 30) |

- **BlankFrame 적용 (2026-12-24, 사용자 결정):** 처음 초안은 단색 상자 + 왼쪽 색 막대(`AccentBar`)였다. 사용자가 가져온 `BlankFrameUI`를 틀로 바꿨다. 청록 네온 선이 로고·`Create Room` 버튼과 같은 계열이라 Title에 맞는다.
  - 틀은 물들이지 않는다. 청록 위에 주황을 곱하면 탁해지므로 종류 구분은 아이콘과 문구 색으로만 한다.
  - 틀 양 끝 장식과 겹쳐 보여 `AccentBar`를 지웠다(`TitleStatusBoxUI.accentBar` 필드는 비워 둠, 코드는 null이면 건너뛴다).
  - 틀 위 선이 `Copy`/`Start` 버튼에 붙지 않도록 상자를 y -420에서 -440으로 내렸다.

- `TitleStatusBoxUI`는 `Start`에서 `title`(Inspector 연결, 비어 있으면 `FindAnyObjectByType`)의 `StatusChanged`를 구독하고 `CurrentStatus`/`CurrentStatusKind`로 한 번 그린다. `OnDestroy`에서 해제한다.
- 색·아이콘은 Inspector 필드(`infoColor`/`infoIcon`, `progressColor`/`progressIcon`, `errorColor`/`errorIcon`, `normalTextColor`, `errorTextColor`)에서 바꾼다.
- 오류 팝업은 만들지 않았다(요청서의 선택 사항). 같은 상자에서 색으로 구분한다.
- 가장 긴 문구(55자)가 한 줄에 들어가는 것과 세 종류의 색을 렌더링으로 확인했다(Play 모드 아님).

## 설정 화면 (2026-12-27)

사용자 요청: 게임 중 ESC 메뉴의 `SETTINGS` 버튼과 Title의 설정 버튼에서 같은 설정 창을 연다. 해상도, 사운드, 키 설정을 둔다. **만들었다(사용자 승인, 2026-12-27).** 렌더링으로 확인했고 Play 모드는 미확인이다.

```
SettingsPanel (Assets/Prefabs/Claude/UI/SettingsPanel.prefab) : SettingsPanelUI
└─ Visual                        : visualRoot (Prefab에는 꺼짐, Awake에서도 숨김)
    ├─ Dim                       : 화면 전체 어두운 바탕 (Title에서 사용, 인게임 인스턴스는 꺼 둠)
    └─ Window (0, 35) 1240 × 600 : Back, FrameTop/FrameBottom(PureFrame 청록), Title "SETTINGS", CloseButton
        ├─ Tabs                  : Tab_Display / Tab_Sound / Tab_Controls (Button + Label + Frame(좌우 세로 틀))
        ├─ Divider
        ├─ Pages
        │   ├─ DisplayPage       : DisplaySettingsTab, Scroll, ApplyButton
        │   ├─ SoundPage         : SoundSettingsTab, Scroll
        │   └─ ControlsPage      : ControlsSettingsTab, Scroll
        ├─ ResetButton
        └─ BackButton
```

- **스크롤 (각 페이지 공통):** `Scroll`(-10, -48 / 1140 × 290)에 `ScrollRect`(세로만, Clamped, 감도 35). `Viewport`에 `RectMask2D`(상자 밖으로 나간 줄은 그리지 않음) + 투명 Image(휠·드래그 받기). `Content`는 `VerticalLayoutGroup` + `ContentSizeFitter`라 줄(`Row_*`, `LayoutElement` 높이 70~85)을 더하면 자동으로 길어진다. 스크롤 막대(`Scrollbar`, x 578, 청록 손잡이)는 **AutoHide**라 넘칠 때만 보인다(Play 중에 동작, 에디터 렌더링에서는 항상 보임).
- **탭:** 글자(Teko 44) 버튼. 선택하면 흰색 + `Frame`(좌우 세로 틀) 켜짐, 아니면 회청색 70%. `SettingsPanelUI.SelectTab(index)`이 페이지를 바꾸고 그 탭의 `Refresh()`를 부른다. 다시 열면 마지막 탭이 열린다.
- **DISPLAY:** 해상도(`Screen.resolutions`에서 가로 × 세로가 같은 것을 묶고 지금 크기를 더해 정렬), 화면 모드(`FULLSCREEN` = FullScreenWindow / `WINDOWED`). `<` `>` 버튼(`ButtonSet_Small_6`)으로 고르고 `APPLY`(`ButtonSet_Medium_5`)로 적용한다. `RESET`은 선택만 모니터 해상도 + 전체 화면으로 되돌린다(적용은 `APPLY`). 해상도와 화면 모드는 Unity가 스스로 기억하므로 `GameSettings`에 두지 않았다. **에디터 Game 뷰에서는 바뀌지 않고 빌드에서만 바뀐다.**
- **SOUND:** `MASTER`/`MUSIC`/`EFFECTS` 슬라이더(0~100 정수, 청록 채움 + 흰 손잡이) + 숫자. 움직이면 바로 `GameSettings`에 저장. 사운드 시스템이 없어 아직 소리는 바뀌지 않는다(`claude/SoundSystem.md`).
- **CONTROLS:** `MOUSE SENSITIVITY`(슬라이더 1~30 정수 ÷ 10 = 배율 0.1~3.0, 표시 `1.0`) → `GameSettings.MouseSensitivity`(카메라 담당이 연결함, `claude/MouseSensitivityRequest.md`). 키 9줄(`Move` forward/backward/left/right, `Jump`, `Interact`, `Attack`, `SpecialAttack`, `Reload`)은 `PlayerInputAction` 에셋에서 지금 키를 읽어 `W`, `SPACE`, `LMB`처럼 표시한다. 키 칸은 `FrameBoxUI_Box`(Sliced, Pixels Per Unit Multiplier 4.6, 190 × 62).
  - **키 변경 (2026-12-27, `claude/KeyRebindProposal.md` A안):** 칸을 누르면 글자가 주황 `PRESS KEY`, 아래 `WaitingHint`(주황 안내, RESET과 APPLY 사이)가 켜지고 다음에 누른 키나 마우스 버튼으로 바뀐다. ESC 취소. 다른 줄과 겹치면 맞바꾼다. 키 변경은 입력 파일의 작업용 사본에서 한다.
  - **APPLY로 적용 (2026-12-27, 사용자 결정):** 감도 슬라이더와 키 변경은 화면만 바꾸고, CONTROLS 탭의 `ApplyButton`(`ButtonSet_Medium_5`, DISPLAY와 같은 자리)을 눌러야 `GameSettings.MouseSensitivity`와 `GameSettings.KeyBindingOverrides`(JSON, 바뀐 키가 없으면 빈 문자열)에 저장되고 원본 에셋에도 불러온다. Player(`PlayerMenuInputBlocker`)와 카메라가 그 값을 읽는다. 바뀐 것이 없으면 `APPLY`는 비활성(눌림 이미지). 적용하지 않고 창을 닫으면 버리고(`ISettingsTab.DiscardChanges`), 탭을 오가는 동안은 유지한다. `RESET`도 감도·키를 기본값으로 바꿀 뿐 `APPLY`를 눌러야 적용된다. 원본을 직접 바꾸지 않는 이유는 `PlayerInput`이 원본을 그대로 쓰는 경우 `APPLY` 전에 적용되어 버리기 때문이다.
  - **ESC 가드:** 키를 기다리는 동안(과 끝난 그 프레임)에는 `SettingsPanelUI.IsCapturingInput`이 true라 `MenuUI`와 Title의 ESC 닫기가 동작하지 않는다.
- **아래 버튼:** `RESET`(`ButtonSet_Medium_2`, 지금 탭만 기본값), `BACK`(`ButtonSet_Medium_6`)과 `X`(닫기). 닫을 때 `GameSettings.Save()`로 디스크에 기록한다.
- **ESC:** 게임 중에는 `MenuUI`가 처리(설정 창 → 메뉴). Title 인스턴스는 `closeOnEscape`를 켜서 설정 창이 스스로 닫힌다.
- **`GameSettings` (정적 클래스):** `MasterVolume`, `MusicVolume`, `EffectsVolume`(0~100, 기본 100), `MouseSensitivity`(0.1~3.0, 기본 1.0), `KeyBindingOverrides`(문자열, 키 변경용으로 만들어 둠), `Changed`(어떤 값이든 바뀌면), `Save()`. PlayerPrefs 키는 `Settings.*`. 처음 읽을 때 불러온다. 다른 시스템은 이것만 읽고 설정 창은 모른다(`Changed` 구독 해제는 구독한 쪽이 한다).

- **정해진 것 (사용자 결정):**
  - 배치는 A안(탭을 위쪽 가로로). 탭은 버튼 그림 없이 글자만 두고, 선택된 탭을 좌우 세로 틀(`PureFrame_LineEnd` 두 조각, 무기 정보 창과 같은 방식)로 감싼다(2차 시안).
  - 내용이 길면 스크롤한다. 보이는 상자 밖의 줄은 그리지 않는다(`ScrollRect` + `RectMask2D`. `RectMask2D`는 상자 밖으로 완전히 나간 그래픽을 그리지 않는다).
  - **DISPLAY:** 해상도, 화면 모드(전체 화면/창 모드). `<` `>`로 고르고 `APPLY`로 적용한다. 해상도가 바뀌어 달라지는 것은 UI뿐이라 **UI 쪽에서 직접 적용**한다(`Screen.SetResolution`).
  - **SOUND:** `MASTER`, `MUSIC`, `EFFECTS` (0~100). 사운드 시스템이 없어 값만 저장한다. 요청은 `claude/SoundSystem.md`.
  - **CONTROLS:** 마우스 감도(배율, 카메라 담당 요청 `claude/MouseSensitivityRequest.md`)와 키 8개(이동 4, 점프, 줍기, 공격, 특수 공격). 키 변경은 Player 쪽과 방향 논의 중(`claude/KeyRebindProposal.md`).
  - 아래 버튼: `RESET`(지금 탭 기본값), `BACK`·`X`(닫기). **사운드는 바꾸는 즉시 적용, 화면·감도·키는 `APPLY`로 적용**(2026-12-27 감도·키 바뀜, 사용자 결정).
- **시안 구성:** 틀은 Title 상태 문구 상자와 같은 위아래 청록 선, 창 크기 1240 × 600(인게임에서 시간 창과 HP·무기 창에 겹치지 않게 맞춤). ESC 메뉴는 상자 맨 위에 `SETTINGS`(`ButtonSet_Medium_1`)를 추가하고 빈 `SettingsContent`는 없앤다. Title은 오른쪽 위에 톱니바퀴 버튼(`ButtonSet_Small_1` + `InformationIcon_Settings`).
- **키 칸 (사용자 결정):** `FrameBoxUI_Box`(색 고정) 한 장만 쓴다. 입력 대기 상태는 칸은 그대로 두고 글자만 주황 `PRESS KEY`로 바꾼다(B안). 아래 안내 문구도 주황이다. 비교한 안: 칸 전체 주황 곱하기(원본이 어두운 남색이라 탁한 갈색이 됨), 주황 테두리(`Outline`) + 위아래 선, 두 이미지 섞기(평소 색 고정 + 대기 칸 `PureFrameBoxUI_Box` 주황).
- **구조:** 설정 창 Prefab 하나를 인게임 메뉴(`ClientUI/MenuCanvas/Visual/SettingsPanel`)와 Title(`Canvas/SettingsPanel`)에 같이 넣었다. 모양을 바꿀 때는 `SettingsPanel.prefab`만 고친다.
- 인게임 설정은 멀티플레이라 게임이 멈추지 않는다. 메뉴와 같이 열려 있는 동안 입력만 막힌다(`PlayerMenuInputBlocker`는 그대로 동작, 메뉴의 `IsOpen`이 유지되므로).
- **탭별 스크립트로 나눈 이유:** 탭마다 내용과 적용 방식(즉시 저장 / `APPLY` / 읽기 전용)이 완전히 달라 한 파일로 합치면 400줄이 넘는다. 공통 동작은 `ISettingsTab`의 `Refresh`, `ResetToDefault` 두 개뿐이다.

## 데이터 연결 인계

UI 쪽은 받을 준비만 되어 있다. 아래는 담당 에이전트가 맡는다.

### 게임 내 메뉴 (입장 담당, 카메라 담당, Player 담당, 각 설정 담당)

`MenuUI`는 `GameClient` → `UIManager.Menu`로 찾을 수 있다. 각 담당은 아래 이벤트를 구독한다. 구독 해제(`OnDestroy` 등)도 각 담당이 맡는다.

| 담당 | 구독 | 할 일 |
|---|---|---|
| 입장 담당 | `LeaveRequested` | **(연결함)** `GameClient`가 구독해 `SessionExit.LeaveToTitle()` 호출(네트워크 Shutdown, `NetworkManager` 파괴, 커서 해제, Title 로드, "직접 나감" 표시). `EntrySystem.md`의 "9. 나가기 / 게임 종료" |
| 입장 담당 | `QuitRequested` | **(연결함)** `GameClient`가 구독해 `SessionExit.QuitGame()` 호출(Shutdown 후 `Application.Quit`, 에디터는 Play 정지) |
| 카메라 담당 | `OpenStateChanged` | **(연결함)** `PlayerCameraController.SetMenuOpen(bool)`로 커서 해제·시점 정지. 구독은 Player 쪽 `PlayerMenuInputBlocker`가 대신 한다. `ClientCamera.md`의 "게임 내 메뉴가 열려 있을 때 커서와 시점 회전" |
| Player 담당 | `OpenStateChanged` 또는 `IsOpen` | **(연결함)** `PlayerMenuInputBlocker`가 Scene에서 `MenuUI`를 찾아 구독하고, 메뉴가 열린 동안 Player 입력을 끈다. `Player.md` |
| 각 설정 담당 (2026-12-27 바뀜) | `GameSettings` | 설정 창은 UI 담당이 만들었다(위 "설정 화면"). 각 담당은 `GameSettings`의 값을 읽어 적용한다: 사운드 → `claude/SoundSystem.md`, 카메라(마우스 감도) → `claude/MouseSensitivityRequest.md`, Player(키 변경) → `claude/KeyRebindProposal.md`. 새 설정 항목이 필요하면 UI 담당에게 요청한다. 이전 안내(`MenuUI.SettingsContent` 아래에 항목 추가)는 없어졌다 |

- 연결 위치 예: `GameClient`에 메뉴 연결 코드를 두거나, 각 시스템이 초기화될 때 `GameClient.Instance`를 통해 구독한다. 방식은 연결하는 담당이 정한다.
- **입장 담당의 결정:** 나가기 전에 `menu.Close()`를 부르지 않는다. 닫으면 `OpenStateChanged(false)`로 카메라 쪽이 커서를 다시 잠가, Title에서 버튼을 누를 수 없게 될 수 있다. 메뉴는 Scene과 함께 사라진다. 카메라 담당은 `OpenStateChanged(false)`가 오지 않은 채 Scene이 바뀌는 경우가 있다는 것만 알면 된다(커서는 `SessionExit`가 풀어 둔다).
- **ProtoField 적용 (완료):** `ClientUI` Prefab으로 ProtoField에도 메뉴가 들어갔다. `GameClient.uiManager`가 Prefab의 `UIManager`를 가리키므로 나가기·종료 연결은 그대로 동작한다. 커서·입력 차단(`PlayerMenuInputBlocker`)도 Scene에서 `MenuUI`를 찾으므로 추가 작업이 없다. **이번 적용으로 다른 담당에게 새로 요청할 연결은 없다.**

### 무기 정보 (완료, 2026-12-24)

무기 담당이 1, 2를 구현했고(`WeaponSystem.md`의 "무기 정보 표시"), UI 담당이 3을 연결했다(Player.md의 UI 담당 요청 1번). 표시 이름은 `UNARMED`, `BAT`, `HEAVY BAT`이고 아이콘은 아직 모두 비어 있다(아이콘 `Image`는 꺼진 채로 둔다). 아래는 처음 요청 내용이다. 컴파일만 확인했고 Play 모드는 미확인이다.

1. **표시 데이터 추가 (무기 담당):** 무기마다 표시 이름(영어, 한글 폰트 없음)과 아이콘(선택)을 둔다. 예: `WeaponDataSet`에 `displayName`, `icon` 필드 추가. 맨손은 `UNARMED`, Bat는 `BAT`처럼.
2. **`IReadOnlyWeaponDisplayData` 구현 (무기 담당):** 로컬 Player의 장착 무기를 아는 쪽(예: `PlayerWeaponHolder`)이 구현한다.
   - `WeaponName`, `WeaponIcon`: 현재 장착 무기의 표시 이름과 아이콘.
   - `WeaponChanged`: `equippedWeaponId`가 바뀌어 새 무기가 적용된 뒤 발행한다. Client에서도 발행되어야 한다(UI는 오너 Client에서 동작).
   - 매치 재시작의 `ResetToDefault()`로 맨손이 될 때도 같은 이벤트가 나가야 한다.
3. **UI에 연결 (GameClient/UIManager) → 연결함:** `GameClient.RegisterLocalPlayer`가 Player 오브젝트의 자식에서 `GetComponentInChildren<IReadOnlyWeaponDisplayData>()`로 Holder를 찾아(Holder가 Root가 아니라 GamePlay에 있음) `UIManager.Initialize`에 넘기고, `UIManager.Initialize`가 `weaponInfo.Initialize(weaponData)`를 호출한다.
   - `WeaponInfoUI.Initialize`는 이전 구독을 해제한 뒤 다시 구독하므로 여러 번 호출해도 된다. null을 넘기면 기본 문구로 돌아간다.

### 무기 남은 수 (AMMO, 완료, 2026-12-25)

- 무기 담당이 `IReadOnlyWeaponDisplayData`에 `string AmmoText`, `event Action AmmoChanged`를 추가하고 `PlayerWeaponHolder`에 구현했다(`claude/WeaponAmmoUIRequest.md`, `WeaponSystem.md`의 "무기 정보 UI의 AMMO 칸").
- **형식 (무기 쪽 결정):** 투척 `탄창/예비`(`1/2`), 에너지·내구도 남은 % 정수(`73`), 제한 없는 무기 `-`.
- **UI 쪽 연결함:** `WeaponInfoUI`가 `AmmoChanged`를 구독하고, `WeaponChanged`에서도 `AmmoText`를 다시 읽는다. `GameClient`, `UIManager`의 연결은 바뀌지 않았다(같은 인터페이스). 컴파일만 확인했고 Play 모드는 미확인이다.

### HP

- **최대값 (해결, 2026-12-24):** Player 담당이 `IReadOnlyRuntimeData.MaxHealthPoint`(DataSet의 HP)를 추가했고, `HealthBarUI`가 이 값을 최대값으로 읽는다. 이전처럼 초기화 시점의 현재 HP를 최대값으로 저장하지 않는다. `MaxHealthPoint`가 0 이하이면 채움은 0으로 표시한다.
- **초상화:** 초상화 틀(`HPPanel/Portrait`)은 지웠다(사용자 결정, 2026-12-25).

### 다른 Scene 적용 (완료)

- `ClientUI` Prefab으로 ProtoField에 적용했다(위 "ClientUI Prefab", "Scene 배치"). 무기 정보 연결도 `GameClient` 코드에 있으므로 두 Scene에 같이 적용된다.

## Title UI

`Assets/Scenes/Claude/Title.unity`. 입장 작업에서 만든 동작 확인용 `ProtoTitle`을 UI 작업에서 복사해 외형만 바꾼 Scene이다. 오브젝트 이름과 `TitleConnectionUI`의 필드 연결 7개를 유지했으므로 입장 동작은 그대로이다(`EntrySystem.md`). ProtoTitle은 Title이 같게 동작하는 것을 확인한 뒤 삭제했다(사용자 결정). 1920 × 1080 기준으로 렌더링해 배치를 확인했다.

```
┌──────────────────────────────────────────────────────────┐
│     I'M                                                  │
│              [  Better than You  로고 ]                   │
│                                                          │
│   [ Create Room ]                  [ Room code 입력 ]     │
│     60N00-1E7K1                    [      Join      ]    │
│   [ Copy ] [ Start ]                                     │
│                                                          │
│                     상태 문구                              │
└──────────────────────────────────────────────────────────┘
  왼쪽 열: 방 만들기(Host)          오른쪽 열: 참가(Client)
```

### 배경과 Canvas

| 항목 | 값 | 비고 |
|---|---|---|
| `Main Camera` | Clear Flags `Solid Color`, 배경색 (0.118, 0.122, 0.149). `CinemachineBrain` 있음(연출 담당, 2026-12-28) | 처음에는 로고 이미지의 배경색과 맞춘 단색 배경이었다. 지금은 인트로 마지막 장면(3D)이 UI 뒤 배경이 된다 |
| `Canvas` | Screen Space Overlay, Scale With Screen Size 1920 × 1080, Expand(2026-12-27, 이전 Match 0.5) | `TitleConnectionUI`가 붙는다 |
| `TitlePanel` | Anchors 전체(0,0 ~ 1,1), 배경 `Image` 꺼짐. `CanvasGroup` 있음(연출 담당, 2026-12-28) | ProtoTitle의 700 × 520 반투명 패널을 화면 전체 묶음으로 바꿈. 인트로 동안 연출이 `CanvasGroup`으로 숨기고 막는다 |

### 새 구도 (2026-12-29, 사용자 구성도)

로고는 가운데 그대로, 버튼은 왼쪽 열(x -490, 기존 -330과 1차 시안 -650의 중간, 사용자 결정)로 모았다.

```
                [  로고  ]
 [ Create Room ] [Cancel]                ← Cancel: 방 만드는 중에만
 [    Join     ]  [ 방 코드 입력 ] [Enter] [Cancel]   ← Join을 누르면 펼침, Cancel: 접속 중에만
                [   상태 문구 상자   ]
```

- **`TitleJoinToggleUI`** (`Assets/Scripts/UI/Claude/TitleJoinToggleUI.cs`, `JoinButton`에 붙음): `Join`을 누르면 `RoomCodeInput`과 `EnterButton`을 켜고 끈다(`SetActive`, 두 오브젝트는 인트로 등장 목록에 없다). 입력 칸 Submit(키보드 Enter) → `EnterButton` 클릭. `Create Room`/`Enter`를 누르면 `CancelButton`을 그 옆으로 옮긴다(Cancel을 켜고 끄는 것은 그대로 `TitleConnectionUI`).
- **`TitleConnectionUI`(입장 담당 코드)는 바꾸지 않았다.** `joinButton` 칸을 `JoinButton`에서 `EnterButton`으로 바꿔 연결했을 뿐이다.
- **인트로 등장 목록(`TitleUIFlyIn.items`):** 처음에 숨겨진 `RoomCodeInput`, `CancelButton`을 뺐다. `JoinButton`은 왼쪽 열로 옮겨 방향 Left, 지연 0.12초로 바꿨다. 남은 목록: `CreateRoomButton`(0) → `JoinButton`(0.12) → `StatusBox`·`StatusText`(0.44) → `SettingsButton`(0.56) → `ExitButton`(0.6).
- 시안 4장(처음 / 방 만드는 중 / Join 펼침 / 접속 중)으로 확인했다. Play 미확인.

### 인트로 연출과의 관계 (2026-12-28, `연출/TitleIntroUINotice.md`)

연출 담당이 Title 인트로(3D 장면 → Title UI 등장)를 만들었다. 자세한 내용은 `연출/TitleIntro.md`. UI 코드는 바뀌지 않았다.

| 대상 | 연출이 바꾸는 것 |
|---|---|
| `TitlePanel` | `CanvasGroup`: 인트로 동안 `alpha 0 / interactable false / blocksRaycasts false`, 끝나면 `1 / true / true` |
| `TitleLogo`, `TitleText` | `localScale`: 등장 팝(0 → 1), 그 뒤 배경음 펄스(최대 1.06배) |
| `CreateRoomButton`, `RoomCodeInput`, `RoomCodeText`, `CodeButtonRow`, `JoinButton`, `CancelButton`, `StatusBox`, `StatusText`, `SettingsButton`, `ExitButton` | `anchoredPosition`: 화면 밖 → 원래 자리. 원래 자리는 Play 시작 때의 값. `ExitButton`은 UI 담당이 `TitleUIFlyIn.items` 끝에 넣었다(오른쪽에서, 지연 0.6초, Settings 0.56초 바로 뒤, 2026-12-28) |
| 새 오브젝트 `TitleIntro` | 3D 무대, 인물, 카메라, Skip 안내 Canvas(`SkipHintCanvas`, Sort Order 20) |

- 연출은 어느 UI에도 `SetActive`를 쓰지 않는다.
- **Title UI를 고칠 때 주의:**
  - 위 표의 오브젝트를 **지우면** 연출의 참조(`TitleIntro`의 `TitleUIFlyIn`, `MusicPulse`)에서 그 항목만 빠진다(오류 없음). 이름 바꾸기·옮기기는 괜찮다(참조는 오브젝트에 연결됨).
  - 위치를 바꾸는 것은 괜찮다(Play 시작 때 값을 읽는다). 이 오브젝트들에 **LayoutGroup을 붙이거나** Play 중에 다른 코드가 위치·크기를 바꾸면 연출과 겹친다.
  - **새 버튼은 `TitlePanel` 안에 넣는다.** 그래야 인트로 동안 숨겨지고 눌리지 않는다. `TitlePanel` 밖(`Canvas` 바로 아래)에 두면 인트로 중에도 보이고 눌린다(`Canvas/SettingsPanel`은 창이라 밖에 있어도 된다. 버튼으로만 열린다).
  - 새 버튼도 날아오게 하려면 `TitleIntro`의 `TitleUIFlyIn` → `items`에 넣고 방향(`from`)과 지연(`delay`)을 정한다. 코드 변경은 없다.
  - UI가 3D 배경 위에 그려지므로 배경 대비가 바뀌었다. 글자가 안 읽히는 곳이 있으면 연출 담당에 알린다(카메라 구도 또는 UI 바탕으로 맞춤).

### 오브젝트

위치는 `TitlePanel` 중앙 기준(Anchor 0.5, 0.5)이다.

| 오브젝트 | `TitleConnectionUI` 필드 | 위치 / 크기 | 이미지 | 폰트 / 크기 / 색 |
|---|---|---|---|---|
| `TitleLogo` (`Image`) | - | (0, 255) / 760 × 496 | `Title_0` (`Assets/UIAssets/Title.png`), Preserve Aspect, Raycast Target 꺼짐 | - |
| `TitleText` | - | (-330, 470) / 240 × 80, Z 회전 6° | - | Orbitron Bold 68, 청록 (0.35, 0.9, 1), 왼쪽 정렬, 자간 8, 문구 `I'M` |
| `CreateRoomButton` | `createRoomButton` | (-490, -95) / 420 × 160 (2026-12-29 왼쪽 열로, 이전 (-330, -95)) | `ButtonSet_Large_2` | Teko 60, 흰색 |
| ~~`RoomCodeText`, `CodeButtonRow`(Copy, Start)~~ | - | - | - | **지웠다 (2026-12-29).** 방 코드 표시·복사·입장은 Room 화면으로 옮겨졌다(`claude/RoomUIRequest.md` 5번). 인트로 등장 목록(`TitleUIFlyIn.items`)에서도 두 줄을 뺐다 |
| `RoomCodeInput` | `roomCodeInput` | (0, -275) / 520 × 96 (2026-12-29, 이전 (330, -95)). **처음에는 접혀 있고 `Join`을 누르면 나온다** | `ButtonSet_Medium_2`, **Sliced** | ChakraPetch 32 (입력 흰색, Placeholder 회청색 반투명), Caret 청록. Text Area 여백 좌우 48, 상하 14. 글자 수 제한 11, Placeholder `Enter room code` (2026-12-26, 빌드의 Relay 6자 코드와 LAN 11자 코드 모두에 맞게 형식을 뺌. 이전 `Room code (XXXXX-XXXXX)`) |
| `JoinButton` | - (2026-12-29부터 `TitleJoinToggleUI`) | (-490, -275) / 420 × 170 (이전 (330, -215)) | `ButtonSet_Large_3` | Teko 60, 흰색. **접속하지 않고** 입력 칸과 `EnterButton`을 펼치고 접는다. 방을 만드는 중이거나 접속 중에는 그대로 둔다 |
| `EnterButton` (2026-12-29) | `joinButton` | (390, -275) / 220 × 108 | `ButtonSet_Medium_5` (눌림·비활성 `PressedButtonSet_Medium_5`) | Teko 44, `Enter`. **실제 접속 버튼.** `CancelButton`을 복사해 만들었다. 입력 칸에서 키보드 Enter도 같은 동작 |
| `CancelButton` (2026-12-26) | `cancelButton` | (2026-12-29) Host가 방을 만드는 중에는 `Create Room` 옆 (-170, -95), Client가 접속 중에는 `Enter` 옆 (610, -275). 마지막으로 누른 버튼에 따라 `TitleJoinToggleUI`가 옮긴다. 이전 (0, -290) / 180 × 82 | `ButtonSet_Medium_6` (눌림·비활성 `PressedButtonSet_Medium_6`) | Teko 40 (Auto Size 24~40), 흰색, `Cancel`. Host·Client 공용이라 두 열 사이 가운데에 둔다. 켜고 끄는 것은 `TitleConnectionUI`가 한다(`claude/EntryUIRequest.md`의 2차 요청) |
| `StatusBox` (상태 문구 상자, 2026-12-24) | - | (0, -440) / 1150 × 64, 틀 1240 × 170 | `BlankFrameUI_Box`, `InformationIcon` | 위 "Title 상태 문구 상자" |
| `StatusText` | `statusText` | (40, -440) / 1000 × 70 (상자 추가 때 바꿈, 이전 (0, -420) / 1200 × 50) | - | ChakraPetch 30, 밝은 회색(오류일 때 주황), 왼쪽 가운데 정렬 |
| `SettingsButton` (2026-12-27) | - | 오른쪽 위 Anchor (1, 1) / (-160, -48) / 96 × 96 (2026-12-28 Exit 버튼 추가로 왼쪽으로 옮김, 이전 (-48, -48)) | `ButtonSet_Small_1` (눌림 `PressedButtonSet_Small_1`) + `Icon`(`InformationIcon_Settings` 54 × 54) | 클릭 → `Canvas/SettingsPanel`의 `SettingsPanelUI.Open` (Inspector 클릭 연결, `TitleConnectionUI`는 바꾸지 않음) |
| `ExitButton` (2026-12-28) | - | 오른쪽 위 Anchor (1, 1) / (-48, -48) / 96 × 96 (가장 바깥 모서리) | `SettingsButton`을 복사. `ButtonSet_Small_1` (눌림 `PressedButtonSet_Small_1`) + `Icon`(`InformationIcon_Close` 54 × 54) | 클릭 → 같은 오브젝트의 `QuitGameButton.Quit` (Inspector 클릭 연결). 확인 창 없음(사용자 결정: Title에서는 잃는 진행이 없음). `TitlePanel` 안이라 인트로 동안 숨겨지고 눌리지 않는다 |
| `Canvas/SettingsPanel` (2026-12-27, `TitlePanel` 밖 Canvas 마지막 자식) | - | 화면 전체 | `SettingsPanel.prefab` 인스턴스 | `closeOnEscape` 켜짐. `Dim` 사용 |

- **상태 문구 (2026-12-29 바뀜):** `Create a room or enter a room code.` → (Host) `Room created. Code copied. Entering the room...` / (Client) `Connecting...` → `Connected. Entering the room...` / 실패 시 `Invalid room code.`, `The room is full.`, `Could not connect to the room.`, `The match has already started.` / Room에서 돌아왔을 때 `Room closed.`, `You left the room.`, `The host closed the room.`, `Connection lost.` 모두 기존 상태 상자에 들어가 UI 변경은 없다.
- 흐름과 동작은 `EntrySystem.md`에 기록되어 있다.

### 버튼 상태

| 항목 | 값 |
|---|---|
| Transition | `Sprite Swap` (ProtoTitle은 Color Tint였다) |
| Pressed / Disabled Sprite | 같은 번호의 `PressedButtonSet_*` (예: `ButtonSet_Large_2` → `PressedButtonSet_Large_2`) |
| Highlighted / Selected Sprite | 비움 (기본 Sprite 그대로) |

- `ButtonSet`과 `PressedButtonSet`은 같은 좌표로 잘라 두었으므로(아래 "UI 에셋"), 눌러도 버튼 크기와 위치가 흔들리지 않는다.
- 방을 만든 뒤 `CreateRoomButton`은 비활성(interactable false)이 되어 눌린 이미지로 보인다.
- (2026-12-29) Title의 `CopyCodeButton`, `StartButton`은 지웠다. Room 화면에 있다.

### 폰트 사용

| 용도 | 폰트 | 이유 |
|---|---|---|
| 제목 태그(`I'M`), 방 코드 | Orbitron | 넓고 기계적인 글자꼴이라 로고 분위기와 맞고, 코드가 한 글자씩 또렷하게 보인다 |
| 버튼 | Teko | 세로로 좁고 굵어 버튼 안에서 크게 써도 넘치지 않는다 |
| 입력, 상태 문구 | ChakraPetch | 긴 문장을 읽기 쉽다 |

- 세 폰트 모두 화면에 쓰이는 영문 문구(상태 문구, Placeholder, 방 코드 문자 포함)의 글자가 다 들어 있는 것을 확인했다(Static Font Asset).
- **한글은 없다.** 문구는 영어만 쓴다.

## UI 에셋

`Assets/UIAssets/`의 시트 이미지를 Sprite Editor 방식(Sprite Mode Multiple)으로 나눠 두었다. 원본 PNG는 바꾸지 않았고 Import 설정만 바꿨다.

| 시트 | Sprite | 비고 |
|---|---|---|
| `Test/UI Alphabet.png` | `UI Alphabet_A` ~ `_Z` (26개) | 높이 174px로 통일, 너비는 글자마다 다름. 결과 화면용 |
| `ButtonSet.png` | `ButtonSet_Large_1~3`, `_Medium_1~6`, `_Small_1~6` (15개) | 기본 버튼. `ButtonSet_Medium_2`에 9-slice 경계(좌우 45, 상하 25)를 넣었다(Title 입력 칸용) |
| `PressedButtonSet.png` | `PressedButtonSet_Large_1~3`, `_Medium_1~6`, `_Small_1~6` (15개) | 눌린 버튼. `ButtonSet`과 같은 번호가 같은 버튼이고 좌표도 같다 |
| `InformationIcon.png` | `InformationIcon_Settings`, `_Sound`, `_Pause`, `_Close`, `_Info`, `_Mic` | 아이콘. 크기는 아이콘마다 다름 |
| `InfomationBox.png` | `InfomationBox_Wide` (473 × 223), `_Tall` (360 × 502), `_Small` (306 × 213) | 정보 상자 틀. 비스듬한 가로형, 세로형, 작은 가로형. 주황·청록 장식선까지 포함해 잘랐다. 9-slice 경계는 아직 넣지 않았다(늘려 쓸 곳이 정해지면 넣는다). 파일 이름은 원본 철자 그대로 `InfomationBox`이다(`InformationIcon`과 철자가 다르니 검색 시 주의) |
| `Title.png` | `Title_0` | "Better than You" 로고. Title 화면에서 사용 |
| `CrossHair.png` | (Single) | 조준점 |
| `FaceFrame.png` | (Single) | 육각형 틀 원본. 오른쪽 아래 별 표식이 틀과 가까워 사각형으로 잘라낼 수 없어, 별을 지운 사본을 따로 만들었다. 원본 Import 설정은 바꾸지 않았다 |
| `Claude/FaceFrame_Clean.png` (신규) | (Single) | `FaceFrame.png`에서 별 표식을 지우고 틀 영역(786 × 876)만 자른 사본. HUD 초상화 틀에 사용 |
| `Test/Hp bar.png`, `Test/Hp Bar Fill.png` | `Hp bar_0~1`, `Hp Bar Fill_0~1` | HP 빈 칸 / 채움. HUD는 `_1`(10칸)을 쓴다 |
| `BlankFrameUI.png` (2026-12-24) | `BlankFrameUI_Box` (85, 267, 1174 × 220) | 위아래 청록 가로선 두 줄로 된 틀(빛 번짐 포함, 색 고정). 9-slice 경계 좌 160 / 하 85 / 우 160 / 상 60. Title 상태 문구 상자에 썼다가 색을 입힐 수 있는 `PureFrameSheet`로 바꿔 지금은 쓰지 않는다(2026-12-25) |
| `VerticalFrame.png` (2026-12-24) | `VerticalFrame_Line` (85, 342, 1174 × 84), `VerticalFrame_LineEnd` (85, 342, 320 × 84) | **가로**선 1줄(파일 이름과 그림 방향이 반대). `_Line`은 9-slice 좌우 160. `_LineEnd`는 선의 왼쪽 끝부분(꺾인 끝과 빗금)만 자른 조각으로, 두 개를 좌우 뒤집어 이어 짧은 선을 만든다(결과 화면 좌우 선) |
| `HorizonFrame.png` (2026-12-24) | `HorizonFrame_Line` (630, 27, 64 × 702) | **세로**선 1줄(파일 이름과 그림 방향이 반대). 9-slice 상하 160 |
| `PureFrameSheet.png` (2026-12-25) | `PureFrame_Top` (90, 670, 1162 × 42), `PureFrame_Bottom` (91, 516, 1161 × 42), `PureFrame_Short` (90, 357, 915 × 53), `PureFrame_Vertical` (1099, 43, 35 × 436), `PureFrame_LineEnd` (90, 670, 320 × 42) | 흰색 선(빛 번짐 없음)이라 `Image.color`로 색을 입힐 수 있다. `_Top`/`_Bottom`은 BlankFrame의 위·아래 선과 같은 모양(9-slice 좌우 160), `_Short`는 사선이 있는 짧은 선, `_Vertical`은 세로선(9-slice 상하 100), `_LineEnd`는 `_Top`의 왼쪽 끝 조각. Title 상태 문구 상자와 결과 화면 좌우 선에 사용 |
| `WeaponIcon/*.png` (2026-12-26, 사용자가 넣음) | `UnArmed`, `BaseBallBet`, `RazerHelmet`, `Stone`, `Hammer`, `Glove` | 1024 × 1024. 오른쪽 아래 별 표식(880~927, 96~143)을 빼려고 Sprite Mode를 Multiple로 바꾸고 Sprite 하나를 (96, 96, 784 × 832)로 잘랐다(사용자 결정). 6개 모두 같은 범위라 아이콘끼리 크기 비율이 유지된다. **Sprite의 내부 ID를 Single 때와 같은 21300000으로 맞춰 무기 DataSet의 `icon` 참조가 끊기지 않게 했다**(6개 DataSet 모두 확인). 새 아이콘을 넣을 때도 같은 방식으로 자르거나 원본에서 별을 지운다. 원본 PNG는 바꾸지 않았다 |
| `PowerUpIcon.png` (2026-12-27, 사용자가 넣음) | `PowerUpIcon` | 공격력 증가 버프 아이콘. 무기 아이콘과 같은 방식으로 Multiple, (96, 96, 784 × 832)로 잘라 오른쪽 아래 별 표식을 뺐다. 내부 ID 21300000 유지. `Power_ItemData`의 `icon`에 넣으면 버프 칸에 보인다(등록은 사용자/Player 담당) |
| `ShieldIcon.png` → `Claude/ShieldIcon_Clean.png` (2026-12-27) | (Single) | 보호막 버프 아이콘. 그림이 별 표식 바로 옆까지 있어 사각형으로 자르면 그림이 잘리므로, **별 영역(876~931, 92~147)만 투명하게 지운 사본**을 만들었다(사용자 결정, `FaceFrame_Clean`과 같은 방식). 원본은 그대로. **`Shield_ItemData`의 `icon`에는 사본을 넣는다**(등록은 사용자/Player 담당) |
| `CrossHair.png` → `Claude/CrossHair_Clean.png` (2026-12-27) | (Single) | 조준점. `ShieldIcon`과 같은 이유로 별만 지운 사본. HUD `Crosshair`가 사본을 쓴다. 크기·비율은 원본과 같아 화면 크기도 같다 |
| `NumberSheetVer2.png` (2026-12-24) | `NumberSheetVer2_0` ~ `_9`, `NumberSheetVer2_Slash` (11개) | 청록 테두리 숫자. 줄마다 높이 266으로 통일, 너비는 글자마다 다름(114~206). 아직 쓰는 곳 없음(AMMO는 Text로 정해짐. HP 숫자 등에 쓰려면 TMP Sprite Asset이 필요) |
| `Claude/FaceFrame_Clean.png` | (Single) | HUD 초상화 틀을 지워 지금은 쓰지 않는다(파일은 남겨 둠) |
| `FrameBoxUI.png` (2026-12-27, 사용자가 넣음) | `FrameBoxUI_Box` (244, 198, 916 × 297) | 색이 정해진 상자 틀(어두운 남색 바탕 + 청록 테두리). 9-slice 경계 좌우 100 / 상하 70. 작은 크기에서는 Sliced + Pixels Per Unit Multiplier(예: 4.6)로 테두리를 줄여 쓴다. 설정 창 키 칸 시안에 사용 |
| `NormalAttackIcon.png`, `SpecialAttackIcon.png`, `JumpAttackIcon.png`, `Special Jump Attack Icon.png` → `Claude/NormalAttackIcon_Clean.png`, `Claude/SpecialAttackIcon_Clean.png`, `Claude/JumpAttackIcon_Clean.png`, `Claude/SpecialJumpAttackIcon_Clean.png` (2026-12-27, 사용자가 넣음) | (Single, Sprite) | 공격 기능 아이콘(일반 / 특수 / 점프 / 점프 특수). 1024 × 1024. 오른쪽 아래 별 표식(880~927, 96~143)을 빼야 하는데, 날개 아이콘은 그림이 별보다 아래·오른쪽까지 퍼져 있고 칼 두 자루 아이콘은 칼자루 끝이 별 바로 위에 붙어 있어 사각형으로 자를 수 없다. 그래서 **별에 이어진 픽셀만 지운 사본**을 만들었다(`ShieldIcon_Clean`과 같은 방식, 별 주변 2px까지 투명). 네 개 모두 1024 크기를 유지해 아이콘끼리 크기 비율이 같다. 원본은 그대로. 공격 쿨타임 칸(`CooldownIconsUI`)에서 쓴다 |
| `PureFrameBoxUI.png` (2026-12-27, 사용자가 넣음) | `PureFrameBoxUI_Box` (244, 198, 916 × 297) | 같은 모양의 흰색 판. `Image.color`로 색을 입힐 수 있다. 경계와 사용법은 위와 같다. 설정 창의 키 입력 대기 칸(주황) 시안에 사용 |

- 각 시트 오른쪽 아래의 반투명 별 표식은 분리 대상에서 뺐다.

## 조준점 설정

| 항목 | 값 | 이유 |
|---|---|---|
| 위치 | `ClientUI/HUDCanvas` 바로 아래(마지막 자식), Pivot (0.5, 0.5) | 화면 중앙 기준. 처음에는 기존 `Canvas`(Constant Pixel Size) 아래였고, Prefab으로 묶을 때 HUDCanvas로 옮겼다. Anchors 비율이라 보이는 크기와 위치는 같다(렌더링으로 확인) |
| Anchors | Min (0.47, 0.47), Max (0.53, 0.53), Left/Right/Top/Bottom 0 | 화면의 가운데 6% × 6% 영역. 해상도가 바뀌어도 화면에 비례한 크기로 표시된다 |
| 실제 표시 크기 | 화면 **높이의 6%** 정사각형 (1920 × 1080에서 약 65 × 65) | 가로 화면에서는 영역의 높이가 더 짧고, Preserve Aspect가 짧은 쪽에 맞춰 그린다 |
| Sprite | `Assets/UIAssets/Claude/CrossHair_Clean.png` (2026-12-27부터. 원본 `Assets/UIAssets/CrossHair.png`에서 오른쪽 아래 별 표식만 지운 사본, 1024 × 1024, Sprite, Single) | 사용자가 준비한 에셋. 그림이 있는 부분은 가운데 약 801 × 801(약 78%)이고 나머지는 투명 여백이다 |
| Preserve Aspect | 켜짐 | Sprite 비율 유지, 영역의 짧은 쪽 기준으로 정사각형 표시 |
| Raycast Target | 꺼짐 | 조준점이 UI 클릭을 가로채지 않도록 |
| 그리기 순서 | `Canvas`의 마지막 자식 | 다른 UI 위에 그려지도록 |

**모양을 바꿀 때:** `ClientUI.prefab`의 `HUDCanvas/Crosshair` `Image` Source Image만 바꾸면 된다. 코드 변경은 필요 없고, Prefab이라 두 Scene에 함께 반영된다.

**크기를 바꿀 때:** Anchors를 중앙(0.5) 기준으로 대칭이 되게 조정한다. 예를 들어 화면 높이의 8%로 키우려면 Min (0.46, 0.46), Max (0.54, 0.54)로 한다. Left/Right/Top/Bottom은 0으로 둔다.

## 안내 문구 설정

월드 공간 표시이다. 참고 자료(Steve Streeting, "Enemy health bars in 1 draw call in Unity")의 방식 중 **월드 공간 배치, 빌보드, 항상 위에 그리기**를 가져왔다.

```
InteractionPrompt (Scene 루트) : InteractionPromptUI
└─ Visual                      : visualRoot (켜고 끄는 단위)
    └─ Text                    : TextMeshPro (3D), RectTransform 2 × 0.4
```

| 항목 | 값 | 이유 |
|---|---|---|
| 위치 | 활성화된 대상의 `InteractionPoint`(Pickup의 `Visual`) + `worldOffset` (0, 0.58, 0) (2026-12-31 두 줄이 되며 0.5에서 올림) | 아이템 바로 위. 참고 자료의 HP Bar가 적 바로 위에 놓이는 것과 같다 |
| 문구 (2026-12-31, `claude/InteractionPromptKeyRequest.md`) | 두 줄: 첫 줄 `push 키`(75% 크기, 키 글자 청록 #5AE6FF), 둘째 줄 대상의 `InteractionText`(`PickUp Bat`) | 키는 설정 창에서 바꿀 수 있어 대상이 적지 않고 UI가 `PlayerInteraction.InteractKeyDisplayName`으로 붙인다(사용자 결정 B안). 모양은 `keyLineFormat`(Inspector) |
| 회전 | 보이는 동안 `LateUpdate`에서 카메라를 향하게 한다. 정면 = 카메라→문구 방향, 위 = 그 방향 × 카메라 오른쪽 축 | 참고 자료의 빌보드 계산과 같다. 대상과 카메라가 움직인 뒤에 맞추려고 `LateUpdate`를 쓴다 |
| 글자 크기 | `fontSize` 약 1.34 → 글자 높이 약 0.15m (`Pick HeavyBat` 기준 약 0.87 × 0.15m) | 월드 단위. 줍는 범위(1.5m) 안에서 보므로 화면상 크기가 거의 일정하다 |
| 재질 | `Assets/UIAssets/Claude/InteractionPrompt Overlay.mat` (`TextMeshPro/Distance Field Overlay`, 기본 폰트 Atlas 사용) | 물체 뒤에 있어도 문구가 가려지지 않는다. 참고 자료의 Overlay 큐 + `ZTest Off`와 같은 목적. URP에서 동작 확인됨 |
| 정렬 / 줄바꿈 | 가운데 / 줄바꿈 없음 | 한 줄 문구 |
| 색 | 흰색 | |
| 폰트 | `LiberationSans SDF` (TMP 기본) | **한글이 없다.** 아래 "확인 필요 사항" 참고 |
| 개수 | Scene에 하나 | 대상이 바뀌면 그 대상 위로 옮긴다 |

**문구 내용을 바꿀 때:** 문구는 각 대상(`IInteractable.InteractionText`)이 정한다. UI 쪽은 바꿀 필요가 없다.

**높이를 바꿀 때:** `InteractionPromptUI`의 `worldOffset`을 조정한다.

**글자 크기를 바꿀 때:** `InteractionPrompt/Visual/Text`의 `fontSize`를 조정한다(1.34 ≈ 0.15m 높이).

**표시물을 추가할 때 (확장):** 입력 키 아이콘, 배경 패널 등은 `InteractionPrompt/Visual` 아래에 넣는다. 문구와 함께 켜지고 꺼지며 함께 따라다닌다. 3D 오브젝트(SpriteRenderer 등)나 World Space Canvas 모두 넣을 수 있다. 가려지지 않게 하려면 추가한 표시물도 Overlay 계열 재질을 써야 한다.

---

# 흐름

## 초기화

1. `DummyPlayer.OnNetworkSpawn`에서 Owner인 경우에만 `Initalize()`를 실행한다.
2. HP/MP `NetworkVariable`이 서버에서 설정될 때까지 기다린다 (`isDataInitialized`).
   - 이미 설정되어 있으면 바로 3번으로 간다.
   - 아니면 서버에 설정을 요청하고(`RequireSetNetVairableRpc`), `isDataInitialized`가 true로 바뀌면 3번으로 간다.
3. `Player.DataInit()`이 `GameClient.Instance.RegisterLocalPlayer(this)`를 호출한다.
   - `GameClient`가 Scene에 없으면 경고 로그를 남기고 건너뛴다.
4. `GameClient`가 등록된 Player 오브젝트에서 `PlayerInteraction`과 `IReadOnlyWeaponDisplayData`(자식의 `PlayerWeaponHolder`)를 찾고, `UIManager.Initialize(playerData, interaction, weaponData)`를 호출한다.
5. `UIManager`가 `HealthBarUI.Initialize(playerData)`, `CrosshairUI.Show()`, `InteractionPromptUI.Bind(interaction)`, `WeaponInfoUI.Initialize(weaponData)`를 호출한다. 무기 정보는 이후 `WeaponChanged`(줍기, 재시작의 맨손 복귀)마다 다시 그려진다.
6. `HealthBarUI`가 HP 변경 이벤트를 구독하고, 현재 HP와 `MaxHealthPoint`로 화면을 한 번 갱신한다.

ProtoField에서는 Player가 Scene 로드 뒤 `PlayerSpawner`로 생성되므로(`EntrySystem.md`), Player가 생성될 때 그 Scene의 `GameClient`와 UI가 이미 있다. 위 흐름이 그대로 동작한다.

## 조준점 표시

1. Scene이 로드되면 `CrosshairUI.Awake`가 `Hide()`로 조준점을 숨긴다. 접속 버튼 화면에는 조준점이 보이지 않는다.
2. 로컬 Player가 등록되면(위 5번) `Show()`로 조준점을 표시한다.

## 상호작용 안내 문구

1. Scene이 로드되면 `InteractionPromptUI.Awake`가 문구를 숨긴다.
2. 로컬 Player가 등록되면(위 5번) `Bind`가 `FocusChanged`를 구독하고, 이미 활성화된 대상이 있으면 바로 반영한다. (`PlayerInteraction.Initialize`는 `DataInit`보다 먼저 실행되므로, 구독 전에 활성화가 일어났을 수 있다.)
3. 오너의 `PlayerInteraction`이 활성화 대상을 바꾸면 `FocusChanged`가 발행된다.
   - 대상이 있으면 그 대상의 `InteractionText`를 넣고 `Visual`을 켠 뒤, 바로 대상 위로 옮기고 카메라를 향하게 한다(첫 프레임부터 제자리에 보이도록).
   - 대상이 없으면(null 또는 파괴됨) `Visual`을 끈다.
4. 보이는 동안에만 컴포넌트가 켜져 있고, `LateUpdate`에서 매 프레임 위치와 회전을 맞춘다. 숨으면 컴포넌트도 꺼져 매 프레임 비용이 없다.
5. 무기를 주워 Pickup이 디스폰되면 `PlayerInteraction`이 활성화를 해제하고 null을 발행하므로 문구가 사라진다. 그 사이 대상이 먼저 파괴되어도 `LateUpdate`에서 확인해 숨긴다.

`InteractionPromptUI`는 화면 공간(Overlay/Camera) Canvas 아래에 놓이면 위치와 회전을 바꾸지 않는다. 월드 공간 배치로 바꾸는 동안 이전 배치(조준점 아래 문구)가 깨지지 않게 하려는 처리였고, 지금 배치에서는 쓰이지 않는다.

## 갱신

1. 서버에서 `Player.SetHealth`로 `healthPoint`가 바뀐다.
2. 모든 Client에서 `healthPoint.OnValueChanged`가 발생한다.
3. 로컬 Client의 `HealthBarUI.OnHealthChanged`가 fill 비율과 텍스트를 갱신한다.

## 매치 시작과 결과

상세는 `GameMatchRuler.md`를 참고한다. Ruler가 있는 ProtoField에서만 일어난다.

1. 서버의 `GameMatchRuler`가 상태를 바꾸면, 각 클라이언트 인스턴스(Host 포함)에서 `matchState.OnValueChanged`가 발생한다.
2. `InProgress`가 되면 `GameClient.NotifyMatchStarted()`가 호출된다. `GameClient`가 "매치 진행 중"을 기억한다.
3. `Ended`가 되면 `GameClient.NotifyMatchResult(winnerClientId)`가 호출된다. "매치 진행 중"을 끄고 `[Match Result] Win` / `[Match Result] Lose`를 출력한다(우승자가 없으면 `우승자 없음`).

## Host 이탈

1. Host가 아닌 Client가 매치 진행 중에 서버와 끊기면 `OnClientDisconnectCallback`이 온다.
2. 로컬이 서버가 아니고, 스스로 종료하는 중(`ShutdownInProgress` 또는 메뉴로 나가는 중 `SessionExit.IsLeaving`)이 아니고, "매치 진행 중"이면 `[Match Result] Win (상대 이탈)`을 출력한다.
3. 이미 결과를 받았으면 다시 출력하지 않는다.
4. (입장 작업, 사용자 결정) 결과 출력 여부와 관계없이 `returnToTitleDelay`(3초) 뒤 Title로 돌아간다. 결과 UI가 생기면 이 3초 동안 결과가 보이게 된다.

## 입장 (Title)

`TitleConnectionUI`의 흐름은 `EntrySystem.md`에 있다. 요약하면, `Create Room` → 방 코드 표시·복사 → `Start`로 ProtoField 로드(접속한 Client도 함께 이동), 또는 방 코드 입력 → `Join` → Host가 `Start`할 때까지 대기이다. ProtoField로 넘어가면 Title UI는 Scene과 함께 사라지고, ProtoField의 `GameClient`와 UI가 위 흐름으로 초기화된다.

---

# 설계 결정

## 별도의 Client 객체(GameClient)를 두는 이유

이전 구조에서는 Player가 UIManager 싱글톤을 직접 호출했다. Player가 UI를 알아야 했다는 뜻이다. 이제 Player는 "로컬 플레이어 데이터가 준비되었다"는 사실만 `GameClient`에 알린다. 그 데이터를 누구에게 나눠 줄지(UI, 이후의 카메라, 게임 결과 화면 등)는 `GameClient`가 결정한다. Client 측 시스템이 늘어나도 Player 코드는 바뀌지 않는다.

`GameClient`는 로컬 Player가 접속했을 때 Client 측 시스템에 연결해 주는 싱글톤이며, 초기화 이후 Client Scene에서 Player와 연관된 시스템을 초기화하는 데 도움을 주는 역할이다(사용자가 정한 역할).

## Player가 GameClient에 알리는 방식(Push)을 택한 이유

`GameClient`가 NGO의 `LocalClient.PlayerObject`를 직접 찾는 방식(Pull)도 가능하다. 다만 UI는 HP/MP `NetworkVariable` 값이 확정된 뒤에 초기화해야 한다. 그 시점은 Player 내부의 `isDataInitialized`만 알고 있다. Pull 방식으로 하려면 `IReadOnlyRuntimeData`에 "데이터 준비 완료" 이벤트를 새로 노출해야 한다. 그래서 지금은 이미 있는 대기 흐름의 끝에서 Player가 한 번 알리는 방식이 변경이 가장 적다.

## 안내 문구는 PlayerInteraction을 GameClient가 찾아 연결한다

`PlayerInteraction`은 등록된 `DummyPlayer`와 같은 Player Root에 있다. 그래서 `GameClient.RegisterLocalPlayer`가 받은 Player에서 `GetComponent<PlayerInteraction>()`로 찾는다. 이 방식은 `DummyPlayer`와 `PlayerInteraction`을 수정하지 않는다. `DummyPlayer`가 `PlayerInteraction`을 함께 넘기는 방식도 가능하지만, `DummyPlayer.cs`는 UTF-8이 아닌 인코딩이라 수정 부담이 있고 다른 시스템의 코드를 건드리게 된다. 등록 시점(`DataInit`)에는 `PlayerInteraction.Initialize`가 이미 끝나 있으므로 연결 시점도 맞다.

## 문구 내용은 대상이 정하고 UI는 표시만 한다

`InteractionSystem.md`의 원칙(대상이 자기 연출과 문구를 가진다)을 따른다. `InteractionPromptUI`는 대상의 종류를 모르고 `InteractionText`를 그대로 보여준다. 새 상호작용 대상이 생겨도 UI는 바뀌지 않는다.

## 안내 문구는 화면 UI가 아니라 아이템 위 월드 공간에 띄운다

처음에는 조준점 아래(Screen Space Canvas)에 표시했고, Play 모드에서 동작을 확인했다. 사용자가 "아이템 옆에 뜨는 형태"를 원해, 참고 자료(적 머리 위 HP Bar)처럼 월드 공간에 띄우는 방식으로 바꿨다(사용자 결정).

- **가져온 것:** 월드 공간 배치(대상 바로 위), 빌보드(CPU에서 매 프레임 카메라를 향하게 회전), 항상 위에 그리기(Overlay 셰이더).
- **가져오지 않은 것:** GPU Instancing. 참고 자료는 수십 개의 HP Bar를 한 번에 그리기 위한 기법이고, 안내 문구는 내 화면에 한 번에 하나만 뜬다. 또 참고 자료의 셰이더는 채움 막대만 그리며 글자는 다루지 않는다.
- **대상의 자식으로 붙이지 않고 Scene에 하나만 둔다:** 참고 자료처럼 Pickup Prefab에 붙이면 무기 담당의 Prefab을 고쳐야 한다. 문구는 "내 화면에서 지금 보는 대상 하나"에만 뜨면 되므로, 하나를 대상 위로 옮기는 쪽이 단순하다.
- **화면 UI 방식(B안)과 비교:** 화면 UI가 아이템을 따라가는 방식은 거리와 관계없이 글자 크기가 일정하지만 월드에 붙은 느낌이 약하다. 월드 방식의 단점(거리에 따른 크기 변화)은 줍는 범위가 1.5m 이내라 작다. 가려짐은 Overlay 재질로 해결한다.

## 안내 문구는 visualRoot 단위로 켜고 끈다

확장을 고려한 구조이다(사용자 요청). 문구 외에 키 아이콘이나 배경 패널을 붙일 때 `Visual` 아래에 넣기만 하면 함께 켜지고 꺼지며 따라다닌다. `InteractionPromptUI`가 붙은 오브젝트 자신은 켜 둔 채 자식(`Visual`)만 켜고 끄므로, 조준점과 같은 `Awake` 순서 문제가 없다. `promptText`는 `TMP_Text` 타입이라 3D용 `TextMeshPro`와 World Space Canvas의 `TextMeshProUGUI` 모두 연결할 수 있다.

## 매치 결과도 GameClient를 거친다

`GameMatchRuler`는 판정만 하고 UI를 모른다. 결과를 어떤 UI로 보여줄지는 `GameClient`가 정한다. Player의 데이터 등록과 같은 원칙이다. 결과 출력은 `ShowMatchResult` 한곳에 모아 두어, 결과 UI를 붙일 때 이 메서드만 바꾸면 된다.

## Host 이탈은 GameClient가 판정한다

Host가 나가면 서버가 사라져 결과를 보낼 수 없으므로 Client가 스스로 판정한다. 연결이 끊기면 Client의 `GameMatchRuler`(NetworkObject)는 Despawn되지만 `GameClient`(MonoBehaviour)는 남는다. 그래서 `GameClient`가 "매치 진행 중" 여부를 직접 들고 판정한다. 상세는 `GameMatchRuler.md`를 참고한다.

## 화면 비율은 Expand로 맞춘다 (사용자 결정, 2026-12-27)

모든 UI Canvas(`HUDCanvas`, `ResultCanvas`, `MenuCanvas`, Title `Canvas`)는 Scale With Screen Size 1920 × 1080, Screen Match Mode `Expand`이다. 비례가 아닌 Canvas는 SampleScene의 테스트 버튼 `Canvas`(Constant Pixel Size)만 남았다(사용자 결정으로 바꾸지 않음).

- **점검 결과 (Match 0.5일 때):** 1280 × 720, 2560 × 1440, 1440 × 1080(4:3), 2560 × 1080(21:9)을 렌더링했다. 16:9는 모두 같았지만 4:3에서 결과 화면 띠(1700)와 좌우 선이 잘리고, 21:9에서 메뉴 `MENU`가 시간 창과 겹치고 Title의 `I'M`과 상태 문구 상자가 위아래로 잘렸다.
- **Expand를 고른 이유:** 기준 화면 1920 × 1080이 어떤 비율에서도 화면 안에 다 들어온다. 배치를 하나씩 고치지 않고 설정 하나로 세 문제가 모두 사라졌다(렌더링으로 확인).
- **영향:** 16:9는 이전과 같다. 21:9(2560 × 1080)는 1080p와 같은 크기이고 좌우에 여백이 생긴다. 4:3(1440 × 1080)은 UI가 0.75배로 작아진다.
- **새 UI를 만들 때:** 1920 × 1080 안에 배치하면 모든 비율에서 잘리지 않는다. 화면 가장자리에 붙일 요소는 Anchor를 가장자리에 둔다(넓은 화면에서 가장자리를 따라간다).

## UIManager를 싱글톤으로 두지 않는 이유

UIManager에 접근하는 쪽은 `GameClient` 하나뿐이다. 따라서 전역 접근점이 필요 없고, Inspector 참조로 충분하다. 싱글톤은 진입점인 `GameClient` 하나로 제한한다.

## UI를 명시적인 필드로 참조하는 이유

UI가 몇 개 수준이고 UI마다 필요한 데이터가 다르다(HP Bar는 데이터, 조준점은 없음, 안내 문구는 `PlayerInteraction`). 그래서 공통 인터페이스나 리스트로 묶지 않고, UI마다 필드를 하나씩 둔다. UI가 많아지고 초기화 방식이 같다는 것이 확인되면 그때 묶는다.

## HP Bar는 HealthBarTest를 이어받아 HealthBarUI로 정리했다

처음에는 이미 구현된 `HealthBarTest`를 수정 없이 썼다. UIManager에서 데이터를 주입받아 스스로 이벤트를 등록하는 형태가 이 구조와 맞았기 때문이다. Player 리팩토링 때 `ClaudeScript`의 `HealthBarUI`로 이름을 바꾸고(스크립트 GUID 유지, `ClientUI.prefab` 연결 그대로), 최대값을 `MaxHealthPoint`에서 읽도록 바꿨다. 구조(주입 → 구독 → 갱신)는 그대로이다. 글자가 깨져 있던 디버그 로그는 지웠다.

## 조준점은 표시만 담당한다

조준은 두 단계로 나눈다.

| 구분 | 내용 | 책임 | 시점 |
|---|---|---|---|
| 1단계: 조준점 UI | 화면 중앙 표시, 표시 시점 관리, Sprite | UI (`CrosshairUI`) | 구현됨 |
| 2단계: 조준 계산 | 조준 지점 계산, 서버 전달, 발사 방향 결정 | Player (오너 + 서버) | 원거리 공격/스킬 구현 시 |

조준 계산을 쓸 원거리 공격이나 스킬이 아직 없으므로, 지금은 1단계만 구현했다. 계산을 먼저 만들면 쓰는 곳 없는 구조가 된다. `CrosshairUI`는 조준 결과를 판정에 쓰지 않고 표시만 하므로, 2단계가 추가되어도 1단계 구조를 고칠 필요가 없다. 2단계의 방향은 "확장 시 고려사항"에 기록한다.

## 조준점을 Canvas 바로 아래에 둔 이유

(지금은 `HUDCanvas` 바로 아래에 있다. 아래는 처음 위치를 정한 이유이다.) `Canvas/UIMananger`는 화면 상단 띠 영역(Anchor y 0.9~1.0)이었다. 그 아래에 두면 화면 중앙이 아니라 띠의 중앙이 기준이 되어, 고정 오프셋으로만 중앙에 맞출 수 있고 해상도가 바뀌면 어긋난다. `UIManager`는 필드로 참조하므로 계층 위치와 무관하다.

## 조준점 크기는 고정 픽셀이 아니라 Anchors 비율로 정한다

조준점은 처음에 32 × 32 고정 크기였다. Canvas가 Constant Pixel Size라 해상도가 커질수록 상대적으로 작아지고, Sprite의 투명 여백(약 22%) 때문에 실제 그림은 약 25px이 되어 Play 화면에서 보이지 않았다. 그래서 Anchors를 화면 가운데 영역으로 벌려, 화면 크기에 비례해 표시되도록 바꿨다. Canvas 전체의 `CanvasScaler`를 Scale With Screen Size로 바꾸는 방법도 있지만, HP Bar 등 다른 UI의 배치에 모두 영향을 주므로 조준점에만 적용했다.

## 조준점은 GameObject가 아니라 컴포넌트를 켜고 끈다

`Awake`에서 숨기고 필요할 때 켜는 구조이다. GameObject 자체를 켜고 끄면, 오브젝트가 꺼진 상태로 Scene에 저장되었을 때 켜는 순간 처음 `Awake`가 실행되어 다시 숨겨진다. 그래서 GameObject는 켜 둔 채 `Image.enabled`만 바꾼다. 안내 문구는 같은 이유로 자기 자신이 아니라 자식(`Visual`)을 켜고 끈다.

## 인게임 UI는 ClientUI Prefab 하나로 묶는다 (사용자 결정)

처음에는 입장 작업에서 SampleScene의 UI를 ProtoField로 복사해, 두 Scene이 같은 구성을 따로 가졌다. 한쪽만 바꾸면 어긋나는 문제가 있어, HUD와 메뉴가 확정된 뒤 Prefab으로 묶었다(사용자 결정: "Prefab으로 만들어서 Scene 적용 시마다 Prefab에서 가져오기").

- **Prefab 하나로 묶은 이유:** `UIManager`가 HUD, 메뉴, 안내 문구를 모두 참조한다. 나눠서 Prefab을 여러 개 만들면 그 참조를 Scene마다 다시 연결해야 한다. 하나로 묶으면 참조가 Prefab 안에서 끝나고, Scene에서는 `GameClient.uiManager` 하나만 연결하면 된다.
- **UIManager를 Prefab 맨 위로 옮겼다:** 이전에는 기존 `Canvas/UIMananger`에 있었다. 그 오브젝트에는 쓰지 않는 `UIManagerTest`가 함께 있어, Prefab으로 옮기면서 두 Scene에서 지웠다(사용자 결정).
- **조준점을 HUDCanvas로 옮겼다:** HUD 요소를 한 Canvas에 모으기 위해서이다. Anchors 비율 방식이라 Canvas가 바뀌어도 보이는 크기는 같다.
- **GameClient는 넣지 않았다:** Scene마다 하나인 진입점이고, 입장·매치 담당도 함께 고치는 파일이다. UI Prefab에 넣으면 담당 경계가 섞인다.

## Title UI는 UIManager와 분리했다

`UIManager`는 로컬 Player의 데이터를 받아 초기화하는 UI를 맡는다. Title에는 Player가 없고, 입장 UI는 NetworkManager 조작(Host/Client 시작, Scene 로드)이 책임이라 `TitleConnectionUI` 하나에 두었다.

## 꾸민 Title은 ProtoTitle을 복사해 외형만 바꿨다

사용자 요청은 "ProtoTitle의 요소를 파악해 Title Scene에 추가하고, UI 에셋과 폰트로 꾸미기"였다. Scene 파일을 복사하면 `NetworkManager` 구성과 `TitleConnectionUI`의 필드 연결이 그대로 유지되어, 입장 코드를 고치지 않고 외형만 바꿀 수 있다. 오브젝트 이름도 유지해 `EntrySystem.md`의 구성 표가 그대로 맞는다. 로고(`TitleLogo`)만 새 오브젝트로 추가했다.

이후 입장 작업에서 두 Scene의 네트워크·입장 설정 값이 같은 것을 비교로 확인했고, 사용자가 Title에서 입장 흐름을 확인한 뒤 ProtoTitle을 지우고 Title을 메인(빌드 순서 0)으로 정했다(사용자 결정). 그래서 지금은 네트워크 설정을 두 Scene에 맞출 필요가 없다.

## 로고에 없는 "I'M"은 기존 TitleText로 채웠다

로고 이미지에는 "Better than You"만 있고, 게임 가제는 "I'm Better than You"이다. 별도 이미지 없이 기존 `TitleText`를 Orbitron 폰트의 `I'M` 태그로 바꿔 로고 왼쪽 위 빈 공간에 두었다. 처음 위치는 로고 틀 모서리와 겹쳐 렌더링 확인 후 옮겼다.

## Title은 두 열로 나눴다

Host 동작(방 만들기 → 코드 확인 → Copy/Start)과 Client 동작(코드 입력 → Join)은 한 사람이 동시에 쓰지 않는다. 왼쪽과 오른쪽으로 나눠 각자 자기 쪽만 보면 되게 했다. 큰 버튼 색으로도 구분했다(방 만들기 청록, 참가 주황). Start도 주황 계열로 두어 "다음 단계로 가는 버튼"이 같은 색이 되게 했다.

## 버튼은 Sprite Swap, 입력 칸은 9-slice

- **버튼:** 기본/눌림 이미지를 같은 좌표로 잘라 두었으므로 Sprite Swap으로 바꿔도 흔들리지 않는다. 비활성 상태도 눌림 이미지를 써서, 방을 만든 뒤 `Create Room`이 어두워 보인다.
- **입력 칸:** 버튼 Sprite는 대략 2.3:1 비율인데 입력 칸은 가로로 길어야 한다(520 × 96). 그대로 늘리면 비스듬한 모서리가 찌그러지므로 `ButtonSet_Medium_2`에 9-slice 경계를 넣어 가운데만 늘어나게 했다. 경계 값은 이 Sprite의 Import 설정에 저장되며, Simple로 쓰는 곳에는 영향이 없다.

## 배경은 카메라 단색으로 했다

로고 이미지의 배경색(어두운 남색 계열)과 같은 단색을 카메라 배경으로 썼다. 배경 이미지를 따로 두지 않아 구성이 단순하다. 배경 그림이 생기면 `TitlePanel` 뒤에 Image를 추가하면 된다.

## UI는 데이터를 받아 표시만 한다 (사용자 결정)

UI 작업은 "참조해서 데이터만 받아오는 구조"의 UI까지만 맡는다. 데이터를 만들고 연결하는 일은 각 담당 에이전트가 "데이터 연결 인계"를 보고 진행한다. UI가 다른 시스템의 코드를 고치지 않아도 되고, 담당이 바뀌어도 약속(인터페이스)만 지키면 된다.

## 무기 정보는 인터페이스로 받는다

HP가 `IReadOnlyRuntimeData`를 받는 것과 같은 방식이다. 지금 무기 쪽에 표시용 데이터가 없으므로, 무기 담당에게 "무엇을 만들어야 하는지"를 정해 주는 약속이 필요하다. `WeaponInfoUI`가 `PlayerWeaponHolder` 같은 무기 시스템 클래스를 직접 알지 않으므로, 무기 구조가 바뀌어도 UI는 바뀌지 않는다. 값을 직접 넣는 방식(`SetWeapon(name, icon)`)도 가능하지만, 그러면 "언제 다시 넣을지"를 연결하는 쪽이 매번 챙겨야 한다. 구독 방식이면 연결은 한 번이다.

## Player HUD는 별도 Canvas(HUDCanvas)에 둔다

HUD는 화면 크기에 비례해야 해서 Scale With Screen Size가 필요하다. 기존 `Canvas`의 Scaler를 바꾸면 접속 버튼, Result(지금은 지움), 조준점의 크기도 함께 바뀐다(조준점은 Anchors 비율이라 영향이 적지만 버튼과 Result는 고정 픽셀). 그래서 기존 Canvas는 두고 HUD만 새 Canvas에 넣었다. `UIManager`는 필드로 참조하므로 HP Bar를 다른 Canvas로 옮겨도 연결은 그대로이다.

## HP Bar는 HealthBarTest 코드를 바꾸지 않고 모양만 바꿨다

(HUD 작업 당시의 기록이다. 지금 이름은 `HealthBarUI`.) `HealthBarTest`는 `filledImage.fillAmount`와 텍스트 하나만 갱신한다. 그래서 오브젝트 배치, Sprite, 폰트만 바꿔도 새 HUD 모양이 된다. 기존 `StatFrame` 배경은 지우지 않고 꺼 두었다.

## 상대 정보와 대결 바는 넣지 않는다 (사용자 결정)

초안에는 상단 대결 바(내 HP vs 상대 HP)가 있었다. 사용자가 "상대 정보보다 내 정보만 있으면 된다"고 정해 뺐다. 상대 데이터를 받는 경로(`RegisterRemotePlayer`)도 만들지 않는다.

## 메뉴는 이벤트로 신호만 보낸다

메뉴 버튼이 나가기·종료 함수를 직접 부르면 UI가 입장 시스템을 알아야 하고, 함수가 아직 없어 지금 만들 수도 없다. 그래서 `MenuUI`는 "눌렸다"는 신호만 이벤트로 내고, 나가기·종료·커서·입력 차단은 각 담당이 구독한다. HUD의 "UI는 받기만 한다" 원칙과 같다. 한 이벤트(`OpenStateChanged`)를 카메라와 Player 담당이 함께 구독할 수 있어, 메뉴 쪽은 담당이 늘어나도 바뀌지 않는다.

## 메뉴는 버튼 두 개와 설정 칸만 둔다 (사용자 결정)

처음 초안은 [Resume / Settings / Leave / Quit] 네 버튼과 별도 설정 화면이었다. 사용자가 "지금은 매치 나가기, 게임 나가기만, 설정 항목은 상자 안에 추가"로 정했다. Resume은 ESC로 대신하고, 설정은 같은 상자에 바로 보이므로 화면 전환이 필요 없다. 설정 항목이 없는 지금 슬라이더 자리를 미리 만들지 않았다.

**(2026-12-27 바뀜)** 해상도·사운드·키 설정이 생기면서 항목이 메뉴 상자에 다 들어가지 않고 Title에서도 같은 화면이 필요해, 상자 안 설정 칸 대신 `SETTINGS` 버튼 + 별도 설정 창(`SettingsPanel.prefab`)으로 바꿨다(사용자 결정). Resume은 여전히 ESC이다.

## 메뉴는 HUD와 다른 Canvas(MenuCanvas)에 둔다

메뉴는 클릭을 받아야 하므로 `GraphicRaycaster`가 필요하고, HUD보다 위에 그려져야 한다(Sort Order 10). HUD Canvas는 클릭을 받지 않게 Raycaster 없이 두었으므로 따로 나눴다.

## 스킬·궁극기·MP 자리는 만들지 않았다

해당 시스템이 없다. 자리만 만들면 쓰는 곳 없는 UI가 된다. 시스템이 생기면 그때 배치를 정한다.

## DummyPlayer에서 경고 로그를 영어로 쓴 이유

`DummyPlayer.cs`는 UTF-8이 아닌 인코딩(기존 한글 주석)으로 저장되어 있다. 기존 한글 주석이 깨지지 않도록 파일을 바이트 단위로 유지한 채 해당 줄만 교체했다. 그래서 새로 넣은 문자열은 ASCII(영어)로 작성했다.

---

# 변경 이력

| 파일 | 변경 |
|---|---|
| (줍기 안내 키 줄, 2026-12-31) `InteractionPromptUI.cs`, `ClientUI.prefab` | `keyLineFormat`·`fallbackKey` 칸, 문구 앞에 `push 키` 줄. `worldOffset` y 0.58. 끊어진 참조 0, 콘솔 오류 0 |
| (경고음 멈춤, 2026-12-30) `MatchTimerUI.cs`, `claude/SfxStopRequest.md` (신규) | 라운드 종료·Field 이탈 때 시간 경고음 `StopSfx`. 사운드 쪽 `StopSfx` 추가는 사운드 시스템 담당. 콘솔 오류 0 |
| (매치 소리, 2026-12-30) `MatchResultUI.cs`, `MatchTimerUI.cs`, `SC_Music_Win`·`SC_Music_Lose`·`SC_UI_RoundResult`·`SC_UI_TimeWarning` (신규, `Assets/GameData/Claude/Sound/`), `ClientUI.prefab` | 라운드 결과음, 결과 화면 승패 곡, 상대 이탈 승리 곡, 시간 경고음. Scene 변경 없음. 끊어진 참조 0, 콘솔 오류 0 |
| (낙사 표시, 2026-12-30) `MatchResultUI.cs` | `ringOutText` 칸, `Reason == Fall`이면 라운드·최종 결과 아랫줄에 `RING OUT`. 콘솔 오류 0 |
| (카운트다운 소리, 2026-12-30) `MatchTimerUI.cs`, `SC_UI_Countdown.asset`·`SC_UI_CountdownGo.asset` (신규, `Assets/GameData/Claude/Sound/`), `ClientUI.prefab` | 숫자가 바뀔 때·`FIGHT` 때 소리, 시작 직후 0 값 무시. 끊어진 참조 0, 콘솔 오류 0 |
| (UI 소리, 2026-12-30) `UIClickSound.cs` (신규), `TitleJoinToggleUI.cs`, `SettingsPanelUI.cs`, `MenuUI.cs`, `RoomLeaveButtonUI.cs`, `SettingsPanel.prefab`, `ClientUI.prefab`, `Title`, `Room` | 네 스크립트에 `openSound`/`closeSound`(Room 나가기는 `clickSound`도) 칸과 재생 한 줄씩. 버튼 클릭 소리 컴포넌트 배치(위 "UI 소리"). 두 Scene 저장, 끊어진 참조 0, 콘솔 오류 0 |
| (매치 결과·Room 옵션·점수판 연결, 2026-12-29) `MatchResultScreenUI.cs` (신규), `RoomOptionsUI.cs` (신규, `Room/`), `MatchResultUI.cs`, `ScoreBoardUI.cs`, `ClientUI.prefab`, `Room`, `claude/ResultScreenCursorRequest.md` (신규) | `MatchResultUI`: 라운드/최종 결과 구분, 점수 줄, 결과 화면 열기, 상대 이탈 문구 변경. `ClientUI`: `ResultCanvas`에 `GraphicRaycaster`, `Content/Score`, `ResultScreen` 추가, 점수판 기본 이름. `ScoreBoardUI`: 데이터 읽기, `GetSeatName`. Room: ROUNDS·색 견본에 버튼, `ColorSelect`에 `CanvasGroup`, `RoomScreen`에 `RoomOptionsUI`, `COMING SOON` 두 개 삭제 (Scene 저장함). 끊어진 참조 0, 콘솔 오류 0 |
| (Title 새 구도, 2026-12-29) `TitleJoinToggleUI.cs` (신규), `Title` | 버튼 왼쪽 열(x -490), `EnterButton` 추가, `TitleConnectionUI.joinButton` → `EnterButton`, `JoinButton`에 `TitleJoinToggleUI`, `TitleUIFlyIn.items`에서 `RoomCodeInput`·`CancelButton` 제거와 `JoinButton` 방향 Left (Scene 저장함). 끊어진 참조 0, 콘솔 오류 0 |
| (Room 화면, 2026-12-29) `RoomPlayersUI.cs`, `RoomLeaveButtonUI.cs` (신규, `Assets/Scripts/UI/Claude/Room/`), `RoomPlayerModel.prefab`, `Room/Materials/RoomHost_*`·`RoomGuest_*`, `RT_RoomHost`·`RT_RoomGuest` (신규, `Assets/Prefabs/Claude/Room/`), `RoomPlayerIdle.controller` (신규, `Assets/Animation/Claude/Room/`), `Room`, `Title`, `claude/RoomColorRequest.md` (신규) | Room: `RoomPanel`을 지우고 `RoomScreen`·`LeaveConfirm`·`SettingsPanel`·`RoomModels` 추가, `RoomUI` 칸 다시 연결(인원·상대 상태·나가기 칸 비움), Expand, 카메라 배경색. Title: `RoomCodeText`, `CodeButtonRow` 삭제와 `TitleUIFlyIn.items` 두 줄 정리. 두 Scene 저장, 끊어진 참조 0, 콘솔 오류 0 |
| (점수판, 2026-12-28) `ScoreBoardUI.cs` (신규), `ClientUI.prefab`, `claude/ScoreBoardUIRequest.md` (신규) | 시간 창 아래 `HUDCanvas/ScoreBoard`(이름·점수·라운드) 추가. 데이터는 매치 담당에게 요청. `GameClient` 변경 없음. Prefab이라 SampleScene·ProtoField에 함께 반영 |
| (Title 종료 버튼, 2026-12-28) `QuitGameButton.cs` (신규), `Title` | `TitlePanel/ExitButton` 추가(오른쪽 위 모서리, `InformationIcon_Close`, `QuitGameButton.Quit` 연결), `SettingsButton`을 (-160, -48)로 옮김, `TitleIntro`의 `TitleUIFlyIn.items`에 `ExitButton`(Right, 0.6초) 추가 (Scene 저장함). 끊어진 참조 0, 콘솔 오류 0 |
| (Title 인트로 반영, 2026-12-28) `UISystem.md` | 연출 담당 알림(`연출/TitleIntroUINotice.md`)을 반영: Title UI에 "인트로 연출과의 관계"(연출이 바꾸는 오브젝트, UI를 고칠 때 주의) 추가, `Main Camera`·`TitlePanel` 행 갱신, 인계 항목 "Title Cinemachine 연출"을 연출 담당 처리로 바꿈. UI 파일 변경 없음 |
| (쿨타임 칸 아이콘, 2026-12-27) `CooldownIconsUI.cs`, `ClientUI.prefab` | 쿨타임 칸에 공격 종류 아이콘 4개를 넣고 글자를 `GROUND`/`GROUND SP`/`AIR`/`AIR SP`로 바꿈(사용자 결정). 스크립트에 아이콘 Sprite 필드 4개와 `IconOf` 추가, `SlotTemplate`에 `Icon` 추가, `Label`을 아래 정렬 Auto Size 7~10으로. Prefab에 저장된 글자 값도 새 값으로 바꿈 |
| (공격 아이콘, 2026-12-27) `Claude/NormalAttackIcon_Clean.png` 외 3개 (신규) | 사용자가 넣은 공격 아이콘 4개에서 별 표식만 지운 사본. Sprite(Single), 원본 Import 설정을 따름. 원본 PNG·Import 설정은 그대로 |
| (감도·키 APPLY 적용, 2026-12-27) `ControlsSettingsTab.cs`, `SettingsPanelUI.cs`, `DisplaySettingsTab.cs`, `SoundSettingsTab.cs`, `SettingsPanel.prefab` | 감도·키 변경을 작업용 값(사본)에 담았다가 CONTROLS `APPLY`로 저장·적용(사용자 결정). `ISettingsTab`에 `DiscardChanges` 추가, 창을 닫으면 미적용 변경을 버림. Prefab: `ControlsPage/ApplyButton` 추가, `WaitingHint`를 RESET과 APPLY 사이로 옮김(Auto Size 14~21). 에디터 시험: APPLY 전 저장 값·원본 그대로, 닫으면 되돌아감, APPLY 후 반영, RESET도 APPLY 후 반영 |
| (키 변경, 2026-12-27) `ControlsSettingsTab.cs`, `SettingsPanelUI.cs`, `DisplaySettingsTab.cs`, `SoundSettingsTab.cs`, `MenuUI.cs`, `SettingsPanel.prefab` | 키 변경 연결(맞바꾸기, ESC 취소, 저장, `RESET`). `ISettingsTab`에 `IsCapturingInput` 추가, `MenuUI`가 대기 중 ESC를 무시. Prefab에 `Row_Reload`, `WaitingHint` 추가(9줄). 인스턴스(`ClientUI`, Title)에 자동 반영. 끊어진 참조 0, 콘솔 오류 0 |
| (설정 화면, 2026-12-27) `GameSettings.cs`, `SettingsPanelUI.cs`, `DisplaySettingsTab.cs`, `SoundSettingsTab.cs`, `ControlsSettingsTab.cs` (신규, `Assets/Scripts/UI/Claude/Settings/`), `MenuUI.cs`, `SettingsPanel.prefab` (신규), `ClientUI.prefab`, `Title` | 설정 창 신규. `MenuUI`에 `settingsButton`, `settingsPanel`, `hideWhileSettings` 추가, ESC가 설정 창 → 메뉴 순으로 닫음, `settingsContent`·`SettingsContent` 삭제(쓰는 코드 없음 확인). `ClientUI`: 메뉴 상자에 `SettingsButton`, `Visual/SettingsPanel` 추가, `Frame/SettingsContent` 삭제. Title: 오른쪽 위 `SettingsButton`, `Canvas/SettingsPanel` 추가 (Scene 저장함). 끊어진 참조 0, 콘솔 오류 0 |
| (설정 화면 시안, 2026-12-27) `FrameBoxUI.png`, `PureFrameBoxUI.png` (Import 설정), `claude/SoundSystem.md`, `claude/KeyRebindProposal.md`, `claude/MouseSensitivityRequest.md` | 두 에셋을 Multiple로 바꿔 틀 부분만 Sprite로 자름(별 표식 제외, 9-slice 경계). 설정 화면 관련 문서 신규. Prefab·Scene·코드 변경 없음 |
| (화면 비율, 2026-12-27) `ClientUI.prefab`, `Title` | `HUDCanvas`, `ResultCanvas`, `MenuCanvas`, Title `Canvas`의 Screen Match Mode를 Match 0.5에서 `Expand`로 바꿈(사용자 결정). Scene 인스턴스에 덮어쓴 값 없음을 확인. 코드 변경 없음 (Title Scene 저장함) |
| (해상도 점검, 2026-12-27) `ProtoField` | 쓰지 않는 `Canvas`(꺼진 `Image`만 있음) 삭제 (Scene 저장함). 해상도 점검 결과는 "설계 결정"의 "화면 비율은 Expand로 맞춘다" |
| (공격 쿨타임, 2026-12-27) `CooldownIconsUI.cs`, `UIManager.cs`, `ClientUI.prefab` | 신규 `CooldownIconsUI`. `UIManager`에 `cooldownIcons` 필드와 초기화 한 줄. `HUDCanvas`에 `CooldownRow`(+ `SlotTemplate`) 추가 |
| (아이콘 정리, 2026-12-27) `PowerUpIcon.png`(Import 설정), `Claude/ShieldIcon_Clean.png`, `Claude/CrossHair_Clean.png`, `ClientUI.prefab` | `PowerUpIcon`을 별 없이 자름. `ShieldIcon`, `CrossHair`는 별만 지운 사본을 만듦(자르면 그림이 잘려서). HUD `Crosshair`를 사본으로 교체 |
| (버프 남은 시간, 2026-12-27) `BuffIconsUI.cs`, `ClientUI.prefab` | 칸마다 남은 시간을 원형으로 어둡게 표시. `SlotTemplate`에 `Sweep` 추가 |
| (버프 칸, 2026-12-27) `BuffIconsUI.cs`, `UIManager.cs`, `ClientUI.prefab` | 신규 `BuffIconsUI`. `UIManager`에 `buffIcons` 필드 추가, `PlayerItemEffects`를 한 번 찾아 보호막·버프 칸에 함께 넘김. `HPPanel`에 `BuffRow`(+ `SlotTemplate`) 추가 |
| (보호막 표시, 2026-12-27) `ShieldBarUI.cs`, `UIManager.cs`, `ClientUI.prefab` | 신규 `ShieldBarUI`. `UIManager`에 `shieldBar` 필드와 `PlayerItemEffects` 연결 추가. `HealthBar`에 `Shield`(Base, Trail, Fill, Amount, Icon) 추가. `GameClient`·Player 변경 없음 |
| (HP 잔상, 2026-12-27) `HealthBarUI.cs`, `ClientUI.prefab` | `HealthBarUI`에 `trailImage`, `damageColor`, `healColor`, `followDelay`, `followSpeed` 필드와 `Update` 추가(데이터 구독 방식은 그대로). `HealthBar`에 `Trail`(Filled 복사 + `WeaponIcon Tint` 재질) 추가 |
| (필드 아이템 등장 알림, 2026-12-27) `FieldItemNoticeUI.cs`, `ClientUI.prefab` | 신규 `FieldItemNoticeUI`. `HUDCanvas`에 `FieldNotice`(오른쪽 위, 틀 없는 바탕 상자) 추가. `GameClient` 변경 없음 |
| (무기 정보 축소, 2026-12-27) `ClientUI.prefab` | `WeaponInfo`를 440 × 130으로 줄이고 배치 변경. `FrameTop`/`FrameBottom`을 `FrameLeft`/`FrameRight`(꺾인 끝 세로선, `PureFrame_LineEnd` 두 조각)로 바꿈. `Divider` 삭제. 남은 수 오른쪽 정렬 + 오른쪽 여백. 코드 변경 없음 |
| (무기 아이콘, 2026-12-26) `ClientUI.prefab`, `UIIconTint.shader`, `WeaponIcon Tint.mat`, `WeaponIcon/*.png` (Import 설정) | `WeaponName`을 왼쪽 칸 위 작은 글자로, `Icon`을 왼쪽 칸 가운데(150 × 72)로 옮기고 색 입힘 재질 적용. 아이콘 6개를 별 표식 없이 잘라 둠. 코드 변경 없음 |
| (라운드 시간·카운트다운, 2026-12-26) `MatchTimerUI.cs`, `MatchResultUI.cs`, `ClientUI.prefab` | 신규 `MatchTimerUI`. `HUDCanvas`에 `MatchTimer`, `Countdown` 추가. `MatchResultUI`에 `drawText`, `timeUpText` 필드와 `CountdownStarted` 구독(결과 화면 닫기) 추가. `GameClient`는 바꾸지 않음. Prefab이라 SampleScene·ProtoField에 함께 반영 |
| (Title 취소 버튼, 2026-12-26) `Title` | `TitlePanel/CancelButton` 추가, `TitleConnectionUI.cancelButton` 연결, `RoomCodeInput` Placeholder를 `Enter room code`로 변경 (Scene 저장함) |
| (무기 정보 새 디자인·AMMO, 2026-12-25) `WeaponInfoUI.cs`, `ClientUI.prefab` | `WeaponInfoUI`에 `ammoText`, `defaultAmmoText` 필드와 `AmmoChanged` 구독 추가. `HPPanel/Portrait` 삭제, `HealthBar`를 왼쪽으로. `WeaponInfo`의 `InfomationBox_Wide` 이미지를 지우고 `Back`, `FrameTop`/`FrameBottom`, `Divider`, `AmmoLabel`, `AmmoValue` 추가. Prefab이라 SampleScene·ProtoField에 함께 반영 |
| (흰색 틀과 상황별 색, 2026-12-25) `TitleStatusBoxUI.cs`, `MatchResultUI.cs`, `Title`, `ClientUI.prefab` | `PureFrameSheet` 재단. Title 상자 틀을 `FrameTop`/`FrameBottom`으로 바꾸고, 사용자가 확정한 뒤 이전 `Frame`(`BlankFrameUI_Box`)을 지움. 결과 화면 좌우 선 조각을 `PureFrame_LineEnd`로 바꾸고 꺾인 끝을 안쪽으로. 두 스크립트에 `frameLines`(Graphic 배열) 필드를 추가해 문구 종류·결과 색을 틀에도 입힘 (Scene 저장함) |
| (결과 화면 좌우 선, 2026-12-24) `ClientUI.prefab` | `ResultCanvas/Visual`에 `LineLeft`, `LineRight` 추가, `Band`를 1700 너비로 변경 |
| (결과 화면, 2026-12-24) `MatchResultUI.cs`, `ClientUI.prefab` | 신규 스크립트. `ClientUI`에 `ResultCanvas`(Band, Content/Outcome·Reason·Returning) 추가. Prefab이라 SampleScene·ProtoField에 함께 반영 |
| (UI 에셋, 2026-12-24) `BlankFrameUI`, `VerticalFrame`, `HorizonFrame`, `NumberSheetVer2` (Import 설정) | Sprite로 분리(위 "UI 에셋"). 원본 PNG는 그대로 |
| (Title 상태 상자 틀, 2026-12-24) `Title` | `StatusBox/Frame`(`BlankFrameUI_Box`) 추가, `AccentBar` 삭제, 상자·문구를 y -440으로 이동 (Scene 저장함) |
| (Title 상태 상자, 2026-12-24) `TitleStatusBoxUI.cs`, `Title` | 신규 스크립트. `TitlePanel/StatusBox`(AccentBar, Icon) 추가, `StatusText` 위치·크기·정렬 변경(이름·연결 유지) (Scene 저장함) |
| (무기 정보 연결, 2026-12-24) `GameClient.cs`, `UIManager.cs` | `RegisterLocalPlayer`에서 `IReadOnlyWeaponDisplayData`를 `GetComponentInChildren`으로 찾아 넘김(없으면 경고 로그). `UIManager.Initialize`에 `weaponData` 인자를 추가하고 `weaponInfo.Initialize` 호출. `GameClient`의 입장 담당 코드(메뉴 연결, Host 이탈)는 바꾸지 않음 |
| (리팩토링, 2026-12-24) UI 스크립트 이동 | `UIManager`, `CrosshairUI`, `InteractionPromptUI`, `MenuUI`, `WeaponInfoUI`, `IReadOnlyWeaponDisplayData`를 `GameSystem/Claude/Test/`에서 `Assets/Scripts/UI/Claude/`로, `GameClient`를 `Assets/Scripts/GameSystem/Claude/Client/`로 옮김(GUID 유지, 코드 변경 없음). 이 표의 아래쪽 경로는 옮기기 전 경로이다 |
| `Assets/Scripts/UI/Claude/HealthBarUI.cs` (리팩토링) | `Assets/Scripts/UI/Test/HealthBarTest.cs`(`SettingTest`)를 옮기고 이름 변경(GUID 유지). namespace `ClaudeScript`. 최대값을 `MaxHealthPoint`에서 읽도록 변경, 깨진 디버그 로그 삭제 |
| `UIManager.cs`, `GameClient.cs` (리팩토링) | 쓰지 않는 `using SettingTest;` 삭제. `UIManager.healthBar` 타입 `HealthBarTest` → `HealthBarUI` |
| `GameOverUI Test.cs` (리팩토링) | 삭제(사용자 결정 A안). SampleScene·ProtoField의 `Canvas/Result`도 삭제 (Scene 저장함) |
| `Assets/Scripts/GameSystem/Claude/Test/GameClient.cs` | 신규. 이후 매치 진입점 추가: `NotifyMatchStarted`, `NotifyMatchResult`, 결과 출력 `ShowMatchResult`, Host 이탈 판정(`OnClientDisconnectCallback` 구독/해제). 이후 `RegisterLocalPlayer`에서 `PlayerInteraction`을 찾아 `UIManager`에 넘기도록 변경. 이후 끊김 사유 로그(`[Match] 접속 종료 사유`) 추가. 이후 (입장 작업) 메뉴 이벤트 구독/해제, `SessionExit.IsLeaving` 확인, Host 이탈 후 `returnToTitleDelay` 뒤 Title 귀환 추가 |
| `Assets/Scripts/Network/Claude/SessionExit.cs` | 신규 (입장 작업, `EntrySystem.md`). `LeaveToTitle`, `QuitGame`, `IsLeaving` |
| `Assets/Scripts/GameSystem/Claude/Test/UIManager.cs` | 신규. 이후 `crosshair` 필드 추가, `Initialize`에서 `crosshair.Show()` 호출. 이후 `interactionPrompt` 필드 추가, `Initialize(playerData, interaction)`로 변경 |
| `Assets/Scripts/GameSystem/Claude/Test/CrosshairUI.cs` | 신규 |
| `Assets/Scripts/GameSystem/Claude/Test/InteractionPromptUI.cs` | 신규. 이후 월드 공간 표시로 변경: 대상 위 배치(`worldOffset`), 빌보드(`LateUpdate`), `visualRoot` 단위 표시, `promptText` 타입을 `TMP_Text`로 확장, 화면 공간 Canvas 안에서는 이동하지 않는 처리 |
| `Assets/Scripts/GameSystem/Claude/Test/WeaponInfoUI.cs` | 신규 |
| `Assets/Scripts/GameSystem/Claude/Test/IReadOnlyWeaponDisplayData.cs` | 신규 |
| `Assets/Scripts/GameSystem/Claude/Test/UIManager.cs` | (추가) `weaponInfo` 필드 추가. `Initialize`는 바꾸지 않음. 이후 `menu` 필드와 `Menu` 속성 추가 |
| `Assets/Scripts/GameSystem/Claude/Test/MenuUI.cs` | 신규 |
| `Assets/UIAssets/Claude/FaceFrame_Clean.png` | 신규. `FaceFrame.png`의 별 표식 제거 사본 |
| `Assets/Scripts/Network/Claude/TitleConnectionUI.cs` | 신규 (입장 작업, `EntrySystem.md`). UI 작업에서는 변경하지 않음. ProtoTitle 삭제 때 주석의 Scene 이름만 `Title`로 바꿈 |
| `Assets/UIAssets/Claude/InteractionPrompt Overlay.mat` | 신규. 기본 폰트 재질 복제 + `TextMeshPro/Distance Field Overlay` |
| `Assets/UIAssets/*.png` (Import 설정) | `Test/UI Alphabet`, `ButtonSet`, `PressedButtonSet`, `InformationIcon`을 Sprite로 분리(위 "UI 에셋"). 이후 `ButtonSet_Medium_2`에 9-slice 경계(45, 25, 45, 25) 추가. 이후 `InfomationBox`를 3개 Sprite로 분리 |
| `Assets/Scripts/Player/Test/DummyPlayerVer.2/DummyPlayer.cs` | `DataInit()`의 `UIManagerTest.Instance.Initialize(this)`를 `GameClient.Instance.RegisterLocalPlayer(this)`로 교체 (null 체크 포함). 이후 매치 참가 등록 추가 (`GameMatchRuler.md`) |
| `SampleScene` | `GameClient` 오브젝트 추가, `Canvas/UIMananger`에 `UIManager` 추가, `Canvas/Crosshair` 추가, 각 참조 연결. 이후 `Crosshair` 크기를 32 × 32 고정에서 Anchors 비율(0.47~0.53)로 변경. 이후 `GameController`를 `GameMatchRuler`로 교체. 이후 `Canvas/InteractionPrompt` 추가, `UIManager.interactionPrompt` 연결 (Scene 저장함). 이후 `Canvas/InteractionPrompt`를 삭제하고 Scene 루트에 월드 공간 `InteractionPrompt`(Visual/Text) 추가, `UIManager.interactionPrompt` 재연결 (Scene 저장함). 이후 입장 작업에서 `GameMatchRuler` 제거 (UI 오브젝트는 그대로). 이후 (Scene 경로 `Assets/Scenes/TestScene/SampleScene.unity`) Player HUD 작업: `HUDCanvas` 추가, `HealthBar`를 `HUDCanvas/HPPanel`로 이동하고 모양 변경, `WeaponInfo` 추가, `UIManager.weaponInfo` 연결, 접속 버튼을 왼쪽 위로 이동 (Scene 저장함). 이후 `WeaponInfo` 틀을 `InfomationBox_Wide`(360 × 170)로 교체, `WEAPON` 문구(`Label`) 삭제, 무기 이름을 가운데로 옮기고 키움 (Scene 저장함). 이후 `MenuCanvas`(게임 내 메뉴) 추가, `UIManager.menu` 연결 (Scene 저장함). 이후 `HUDCanvas`, `MenuCanvas`, `InteractionPrompt`를 `ClientUI` 아래로 묶고 `Crosshair`를 HUDCanvas로 옮겨 Prefab으로 저장, `GameClient.uiManager`를 `ClientUI`로 재연결, `Canvas/UIMananger` 삭제 (Scene 저장함) |
| `ProtoField` | 입장 작업에서 SampleScene의 `GameClient`, `Canvas`(HOST/CLIENT/Server 제외), `InteractionPrompt` 복사, 참조 재연결. 기존 접속 버튼 Canvas 삭제 (Scene 저장함). 이후 `ClientUI` Prefab 적용: `Canvas/UIMananger`(HP Bar 포함), `Canvas/Crosshair`, 루트 `InteractionPrompt` 삭제, `GameClient.uiManager`를 `ClientUI`로 재연결 (Scene 저장함) |
| `Assets/Prefabs/Claude/UI/ClientUI.prefab` | 신규. SampleScene의 UI로 만든 인게임 UI Prefab |
| `ProtoTitle` | 신규 Scene(입장 작업). `Canvas`(`TitleConnectionUI`, `TitlePanel`), `EventSystem`. 이후 Title이 같게 동작하는 것을 확인한 뒤 **삭제**(사용자 결정) |
| `Title` (`Assets/Scenes/Claude/Title.unity`) | 신규 Scene. ProtoTitle을 복사한 뒤 카메라 배경(Solid Color), `TitlePanel` 배치·이미지·폰트 변경, `TitleLogo` 추가 (Scene 저장함). 처음에는 빌드 목록 맨 뒤에 추가했고, ProtoTitle 삭제 때 빌드 순서 0(메인)으로 옮김 |

`PlayerInteraction.cs`, `WeaponPickup.cs`는 UI 작업에서 변경하지 않았다. `HealthBarTest.cs`는 리팩토링 전까지 변경하지 않았다.

---

# 확인된 사항

사용자가 Play 모드(SampleScene)에서 확인했다.

- **안내 문구 (조준점 아래 화면 UI 방식, 이전 배치):** 활성화 시 조준점 아래에 문구가 표시되었다. 이후 월드 공간 방식으로 바꿨다.
- **안내 문구 위치와 빌보드 (월드 공간 방식):** Pickup에 시선을 맞추면 아이템 바로 위에 문구가 나타나고, 카메라를 돌려도 읽히는 방향을 유지한다.
- **안내 문구 가려짐 (월드 공간 방식):** URP에서 `TextMeshPro/Distance Field Overlay` 재질이 물체 위에 그려져, 벽이나 아이템 모델 뒤에서도 문구가 가려지지 않는다. Render Queue나 URP Renderer Feature 보정은 필요 없었다.
- **HP Bar 재시작 (Ruler가 있던 시점):** 매치 재시작 후 HP Bar가 최대값으로 돌아온다. HP 변경 이벤트 구조 그대로 동작했다(`GameMatchRuler.md`).
- **매치 결과 출력 (Ruler가 있던 시점):** 각 Client에 자신의 결과(`[Match Result] Win` / `Lose`)가 출력되고, 두 번째 매치에서도 출력된다. Host가 나가면 Client에 `Win (상대 이탈)`이 출력된다(Host 프로세스를 끈 경우 약 30초 뒤, `GameMatchRuler.md`).

사용자가 Play 모드(Title → ProtoField)에서 확인했다.

- **Title 입장 흐름:** Title에서 방 만들기, 방 코드 참가, 입장 시작, 늦게 참가, 3번째 접속 거부(`The room is full.`)가 ProtoTitle과 같게 동작한다(`EntrySystem.md`).

에디터에서 확인한 것(Play 모드 아님):

- **Title 배치:** 1920 × 1080으로 렌더링해 로고, 두 열 배치, 버튼 이미지, 폰트가 의도대로 보이는 것을 확인했다(방 코드와 상태 문구는 예시 값으로 채워 확인).
- **Title 연결:** 저장 후 `TitleConnectionUI`의 오브젝트 필드 7개가 모두 연결되어 있고, `NetworkManager`의 Connection Approval과 `ConnectionApprover`가 그대로인 것을 확인했다. 콘솔 오류 없음.
- **ProtoTitle과의 설정 비교:** ProtoTitle을 지우기 전에 두 Scene의 `NetworkManager`, `UnityTransport`, `ConnectionApprover`, `TitleConnectionUI`, `EventSystem` 설정 값을 비교해 차이가 없는 것을 확인했다.

---

# 확인 필요 사항

확인되면 이 섹션에서 지우거나 설계 결정으로 옮긴다.

- **한글 폰트가 없다 (무기 작업에 요청):** TMP 기본 폰트(`LiberationSans SDF`)에 한글이 없고, 프로젝트에 한글 TMP 폰트나 Fallback이 없다. 새로 추가한 Orbitron, Teko, ChakraPetch도 한글이 없다. 지금 `WeaponPickup.InteractionText`는 `"줍기: " + weaponName`이라 화면에 `□□: Bat`로 보인다.
  - **사용자 결정:** 폰트를 넣기 전까지 문구는 영어 `Pick Bat` 형식으로 쓴다. 사용자가 한글 폰트를 찾는 중이며, 넣은 뒤 알려 주기로 했다.
  - **무기 담당에 요청:** `WeaponPickup.InteractionText`를 `"줍기: " + weaponName`에서 `"Pick " + weaponName`으로 바꿔야 한다(`Pick Bat`, `Pick HeavyBat`). UI 쪽은 바꿀 것이 없다. 다른 시스템의 코드라 이 작업에서는 수정하지 않았다.
  - **폰트가 들어오면:** 한글 폰트로 TMP Font Asset(Dynamic)을 만들어 TMP 기본 폰트(와 사용하는 폰트)의 Fallback에 연결하면 모든 TMP 텍스트에 한글이 표시된다. 그때 문구를 다시 한글로 바꿀지 정한다. Title UI 문구도 같은 이유로 영어이다.
- **설정 화면 (Play 미확인, 2026-12-27):** ESC 메뉴의 `SETTINGS`로 열리고 `BACK`·`X`·ESC로 메뉴로 돌아가는지. 메뉴를 닫으면 설정 창도 닫히는지. 탭 전환, 탭 틀 이동. SOUND·감도 슬라이더 값이 저장되어 다시 켜도 유지되는지. `RESET`. CONTROLS가 넘칠 때만 스크롤 막대가 보이고 휠로 스크롤되는지. 키 변경: 칸을 누르고 키·마우스 버튼을 누르면 바뀌는지, 겹치면 맞바뀌는지, ESC가 취소만 하고 창은 닫지 않는지(버튼을 누른 왼쪽 클릭이 바로 키로 잡히지 않는 것은 사용자가 확인함), `APPLY`를 누르고 메뉴를 닫으면 Player가 새 키·감도로 움직이는지, 누르지 않고 닫으면 그대로인지, 다시 켜도 유지되는지. 빌드에서 해상도·화면 모드 `APPLY`. Title 톱니바퀴로 열리고 ESC로 닫히는지, 설정 창 뒤의 Title 버튼이 눌리지 않는지(`Dim`이 막음).
- **Title 새 구도 (Play 미확인, 2026-12-29):** 처음엔 `Create Room`, `Join`만 보이는지. `Join` → 입력 칸·`Enter`가 펼쳐지고 다시 누르면 접히는지. 코드 입력 후 `Enter`(또는 키보드 Enter)로 접속되는지, 접속 중 `Cancel`이 `Enter` 옆에 나오는지. `Create Room` → `Cancel`이 그 옆에 나오는지. 방을 만드는 중 `Join`이 펼쳐지지 않는지. 인트로 끝에 `Join`이 왼쪽에서 날아오는지.
- **Room 화면 (Play 미확인, 2026-12-29):** Host 혼자일 때 오른쪽 칸 `EMPTY`, 상대가 들어오면 `PLAYER 2`/`NOT READY`와 주황 모델이 보이는지. Client 화면은 자기가 왼쪽(`PLAYER 2`)이고 화살표가 없는지. Ready/Enter 전환, `CLOSE ROOM` 확인 창(Close/Cancel/ESC), Client `LEAVE`, 이동 중 `ENTERING THE FIELD...`와 버튼 막힘. 톱니바퀴 → 설정 창, ESC로 닫힘. 모델 카메라 두 대가 매 프레임 그리므로 느려지는지.
- **매치 소리 (Play 미확인, 2026-12-30):** 라운드 결과 띠에 결과음이 나고 필드 BGM이 계속되는지. 결과 화면이 열릴 때 승리(무승부)·패배 곡이 나오는지. 상대가 나가면 승리 곡. 남은 10초에 경고음이 한 번만 나는지. 경고음 중에 라운드가 끝나면(HP 0, 낙사) 바로 줄어들며 멈추는지, 그 직후의 라운드 결과음은 그대로 나는지.
- **줍기 안내 키 줄 (Play 미확인, 2026-12-31):** 무기·아이템 위에 `push E` / `PickUp 이름` 두 줄이 보이는지, 키를 F로 바꾸면 `push F`가 되는지, 아랫줄이 아이템과 겹치지 않는지.
- **낙사 표시 (Play 미확인, 2026-12-30):** `ProtoField2`·`ProtoField4`에서 떨어지면 두 화면에 `ROUND n · RING OUT`(떨어진 쪽 `LOSE`, 상대 `WIN`), 매치가 끝나면 `VICTORY`/`DEFEAT` 아래 `RING OUT`이 보이는지.
- **카운트다운 소리 (Play 미확인, 2026-12-30):** 판마다 `3`·`2`·`1`에 한 번씩, `FIGHT`에 시작음이 나는지. Client 화면에서 시작 직후 `1` 소리가 먼저 나지 않는지. 크기가 작게 들리는지.
- **UI 소리 (Play 미확인, 2026-12-30):** 버튼마다 클릭 소리가 한 번 나는지, Join·설정 창·메뉴·방 닫기 확인 창에서 열기·닫기 소리만 나고 클릭과 겹치지 않는지. Scene이 바뀌는 버튼(Create Room, Enter, Room, Title)의 소리가 끝까지 나는지. 설정 창 EFFECTS 볼륨을 따르는지.
- **매치 결과 화면 (Play 미확인, 2026-12-29):** 라운드가 끝나면 `WIN`/`LOSE`/`DRAW` + `ROUND n` + 점수가 뜨고 다음 카운트다운에 닫히는지. 매치가 끝나면 `VICTORY`/`DEFEAT` 2.5초 뒤 결과 화면이 열리는지. Restart를 한 명이 누르면 두 화면 모두 그 자리 표가 나오고 `WAITING FOR PLAYER x...`, 둘 다 누르면 `RESTARTING... 3 → 1` 뒤 새 매치(결과 화면 닫힘), 다시 누르면 취소되는지. Room을 누르면 두 사람이 Room으로 가는지. Title을 누르면 상대 화면에 상대 이탈 안내가 뜨는지. 커서가 풀리는지(Player 담당 처리 뒤).
- **Room 옵션 (Play 미확인, 2026-12-29):** Host가 ROUNDS를 누르면 두 화면의 밑줄이 같이 움직이는지, Client는 누를 수 없는지. 견본을 누르면 내 테두리와 내 모델 색이 바뀌고 상대 화면의 내 모델도 바뀌는지. Client가 Ready면 견본이 흐려지고 막히는지. 매치 뒤 Room으로 돌아오면 값이 그대로인지.
- **Title 종료 버튼 (Play 미확인, 2026-12-28):** 인트로가 끝날 때 Settings 뒤에 오른쪽에서 날아오는지, 인트로 중에는 눌리지 않는지, 누르면 에디터 Play가 멈추는지(빌드에서는 게임 종료). 방을 만든 상태(Host)에서 눌러도 문제없이 꺼지는지. 렌더링으로 배치만 확인했다.
- **화면 비율 (Play 미확인):** `Expand`로 바꾼 뒤 실제 창 크기(Game 뷰 비율 4:3, 21:9)에서 HUD·결과·메뉴·Title이 잘리지 않는지. 렌더링으로는 확인했다.
- **공격 쿨타임 (Play 미확인, 2026-12-27):** 맨손 우클릭(흘리기)이 끝난 뒤 무기 창 위에 `RMB` 칸이 생겨 2초 동안 밝아지다 사라지는지. 글러브 스텝 1.5초, 레이저 헬멧 공중 우클릭 6초(`AIR RMB`). 무기를 바꾸면 칸이 사라지는지.
- **버프 칸 (Play 미확인, 2026-12-27):** 칸이 10초 동안 시계 방향으로 어두워지고, 다시 먹으면 밝아지는지. 보호막·공격력 증가를 먹으면 체력 바 오른쪽에 칸이 받은 순서대로 생기는지. 앞 효과가 끝나면 뒤 칸이 앞으로 당겨지는지. 같은 아이템을 다시 먹으면 칸이 늘지 않고 번쩍이는지. 판이 끝나면 칸이 모두 사라지는지.
- **보호막 표시 (Play 미확인, 2026-12-27):** 보호막을 먹으면 흰 바탕과 회색 칸, `+40`이 나타나는지. 맞으면 회색 칸이 번쩍이고 검은 잔상이 따라 줄어드는지. 깨지거나 10초가 지나면 흐려지며 사라지는지. 판이 끝나면 사라지는지.
- **HP 잔상 (Play 미확인, 2026-12-27):** 맞으면 청록 칸이 바로 줄고 붉은 연홍 잔상이 0.4초 뒤 따라 줄어드는지. 연속으로 맞으면 잔상이 쌓였다가 한 번에 줄어드는지. 재시작으로 HP가 찰 때 연두가 먼저 차고 청록이 따라오는지.
- **필드 아이템 등장 알림 (Play 미확인, 2026-12-27):** ProtoField에서 라운드 시작 약 10초 뒤 오른쪽 위에 `WEAPON APPEARED  1`(연두 + 흰 숫자)이 2초 뜨는지. 두 번째 등장에 숫자가 `2`로 바뀌는지. 줍기에는 뜨지 않는지.
- **라운드 시간과 카운트다운 (Play 미확인, 2026-12-26):** ProtoField에서 두 Player가 모이면 `3` → `2` → `1` → `FIGHT`가 뜨고 시간이 `2:00`부터 줄어드는지. 10초 이하에서 주황으로 바뀌는지. HP 0 결과 3초 뒤 카운트다운이 시작될 때 결과 화면이 닫히는지. 시간 종료 시 `VICTORY`/`DEFEAT`/`DRAW` + `TIME UP`이 뜨는지. 카운트다운 중 상대가 나가면 카운트다운이 꺼지는지. SampleScene에서 시간이 숨겨지는지.
- **Title 취소 버튼 (Play 미확인, 2026-12-26):** 처음 화면에서 꺼지고, `Create Room`·`Join` 뒤 켜지고, `Start` 뒤 꺼지는지. Host 취소 시 `Room closed.`, Client 취소 시 `Join canceled.`, 대기 중 Host가 닫으면 Client에 `The host closed the room.`(주황)이 뜨는지.
- **Title 세부 표시:** 입장 흐름은 확인되었다(위 "확인된 사항"). 아래는 따로 확인하지 않았다.
  - 처음 화면에서 `Copy`, `Start`가 숨겨지는지.
  - 버튼을 누를 때 눌림 이미지로 바뀌는지, 방을 만든 뒤 `Create Room`이 눌림(비활성) 이미지로 보이는지.
  - 입력 칸 글자가 칸 안에 잘 들어오는지, 다른 해상도(예: 1280 × 720, 2560 × 1440)에서 배치가 유지되는지.
- **HP Bar 최대값 (리팩토링 후):** `HealthBarUI`가 `MaxHealthPoint`를 읽도록 바꿨다(컴파일 확인만). Play 모드에서 처음 표시가 `250 / 250`처럼 DataSet 값으로 나오는지, 피해 후 비율이 맞는지 확인한다. MP 최대값(`MaxMagicalPoint`)은 MP UI가 생길 때 정한다.
- **Player HUD (SampleScene):** 렌더링으로 배치만 확인했다. Play 모드에서 아래를 확인한다.
  - HP가 줄면 채움이 왼쪽 기준으로 줄고 숫자가 갱신되는지.
  - 무기 정보: 맨손이면 `UNARMED`, Bat를 주우면 `BAT`, HeavyBat는 `HEAVY BAT`, 재시작하면 다시 `UNARMED`로 바뀌는지. 상대가 무기를 주워도 내 화면의 무기 정보는 바뀌지 않는지.
  - AMMO (2026-12-25): 맨손·근접은 `-`, 돌멩이는 `1/2`처럼 던질 때마다 줄어드는지, 레이저 헬멧·글러브는 % 숫자가 줄어드는지.
- **AMMO 무기 교체 순간의 이전 값 (잠재적 위험 요소, 2026-12-25):** 무기 담당의 설명상, Client에서는 장착 무기와 남은 수가 따로 도착할 수 있어 무기를 바꾼 순간 이전 남은 수가 한 프레임 정도 보일 수 있다. **사용자가 Play 모드에서 확인했을 때는 보이지 않았다.** 지금은 고치지 않고 잠재적 위험 요소로 둔다(사용자 결정). 눈에 보이게 되면 해결 방법을 찾는다. 원인이 데이터 도착 순서이므로 무기 쪽에서 고치는 것이 맞다(`claude/WeaponAmmoUIRequest.md`의 "잠재적 위험 요소"). UI 쪽에서 표시를 늦추는 방식은 원인을 가리기만 하므로 쓰지 않는다.
  - 왼쪽 위로 옮긴 접속 버튼이 잘 눌리는지.
  - 다른 해상도(예: 1280 × 720, 2560 × 1440)에서 HUD가 비율대로 보이는지.
- **게임 내 메뉴 (SampleScene):** 렌더링으로 배치만 확인했다. Play 모드에서 아래를 확인한다.
  - ESC로 열고 닫히는지. 열렸을 때 뒤의 HUD가 어둡게 보이는지.
  - 버튼을 누르면 눌림 이미지로 바뀌고, 구독자가 없다는 로그가 남는지.
  - 지금은 카메라 쪽 연결 전이라 커서가 잠겨 있어 버튼을 클릭하기 어려울 수 있다(에디터에서는 ESC로 커서가 풀린다). 카메라 담당의 연결 후 다시 확인한다.
  - (입장 작업) `LEAVE MATCH`로 Title 이동, `QUIT GAME`으로 Play 정지가 되는지. `EntrySystem.md`의 미검증 항목.
  - (사용자 확인) 각 담당이 이벤트를 연결한 뒤 SampleScene에서 메뉴 버튼이 동작하는 것을 사용자가 확인했다.
- **매치 결과 화면 (Play 미확인):** ProtoField에서 HP 0 승패 시 `VICTORY`/`DEFEAT`가 뜨고 3초 뒤 재시작(`MatchStarted`)에 닫히는지. Host가 나가면 Client에 `VICTORY` + `CONNECTION TO HOST LOST` + 카운트다운(3 → 1)이 뜨고 Title로 가는지. 대기 중 Host 이탈 시 안내만 뜨는지. Client가 나갔을 때 Host 화면의 `VICTORY`가 다음 상대가 들어올 때까지 남는 것은 의도한 동작이다(요청서의 흐름표).
- **Title 상태 문구 상자 (Play 미확인):** 방 만들기·참가·오류 때 색 막대와 아이콘이 종류에 맞게 바뀌는지. `InformationIcon`은 색이 있는 그림이라 물들인 색이 어둡게 보이면 아이콘 색을 흰색으로 두는 쪽으로 바꾼다.
- **ProtoField의 ClientUI (Prefab 적용 후):** Title → ProtoField 입장 후 HUD(HP, 무기 정보, 조준점), 안내 문구, ESC 메뉴(나가기·종료, 커서 해제)가 SampleScene과 같이 동작하는지 Play 모드에서 확인하지 않았다.
- **조준점 표시 확인:** 32 × 32 고정 크기에서는 Play 화면에서 보이지 않는 것을 사용자가 확인했다. Anchors 비율(화면 높이의 6%)로 바꾼 뒤의 표시와 크기 적절성은 아직 Play 모드에서 확인하지 않았다.
- **안내 문구 남은 확인:** 위치/빌보드와 가려짐은 확인되었다(위 "확인된 사항"). 아래는 아직 따로 확인하지 않았다.
  - 접속 전에는 문구가 보이지 않는다.
  - 무기를 주우면 문구가 사라진다.
  - 상대 화면에는 내 문구가 보이지 않는다(오너에서만 발행).
- **안내 문구 높이와 글자 크기:** 현재 높이 0.5m(`worldOffset`), 글자 높이 약 0.15m(`fontSize` 1.34)이다. 사용자가 작업을 진행하면서 직접 조절하기로 했다. 값을 바꾸면 "안내 문구 설정" 표를 갱신한다.
- **구독 해제(Release)가 없다:** `HealthBarUI`는 HP 이벤트 구독을 해제하지 않는다(`IReadOnlyRuntimeData`에 해제 함수가 없다). `Player`의 `isDataInitialized.OnValueChanged` 구독도 해제하지 않는다. Player가 Despawn되거나 라운드를 다시 시작하면 구독이 남는다. 라운드 재시작을 구현할 때 `UIManager`/각 UI에 `Release()`를 추가하는 것을 검토한다. 조준점도 그때 `Hide()`를 호출한다. `InteractionPromptUI`는 다시 `Bind`하면 이전 구독을 해제하고, `OnDestroy`에서도 해제한다. Player가 Despawn되면 `PlayerInteraction`이 null을 발행하므로 문구는 숨겨진다.
- **UIManagerTest 정리 (완료):** 두 Scene의 `Canvas/UIMananger`(`UIManagerTest`)를 지웠고(사용자 결정), `UIManagerTest.cs` 파일은 Player 리팩토링 때 지워졌다.
- **NGO 환경:** Multiplayer Play Mode에서 Host와 Client 각각의 조준점, 안내 문구 초기화는 따로 확인하지 않았다.

- **Client 자신의 끊김:** Client 자신의 네트워크가 끊겨도 `Win (상대 이탈)`로 보이는 한계가 있다(`GameMatchRuler.md`). 메뉴로 직접 나간 경우는 제외된다.

---

# 확장 시 고려사항

아래는 현재 구현에 포함되지 않으며, 필요해질 때 별도 작업으로 검토한다.

## UI 담당 인계 (입장 작업에서 넘기는 항목)

- **Title Cinemachine 연출 (연출 담당 처리, `연출/TitleIntro.md`):** 연출 담당이 맡아 만들었다(2026-12-28). UI 쪽 영향과 주의는 위 "Title UI"의 "인트로 연출과의 관계".
- **인게임 메뉴와 설정 화면 (진행함, SampleScene):** 메뉴 UI를 만들었다(위 "게임 내 메뉴"). 연결 요청은 "데이터 연결 인계"에 있다. 아래는 처음 인계받은 내용이다. 흐름은 "메뉴 열기 → 나가기 버튼 → Title 화면 이동 또는 게임 종료"이다. UI 담당이 맡는 부분은 아래이다. 담당 전체 표는 `EntrySystem.md`의 "나가기 / Title 귀환"에 있다.
  - 메뉴 열기 입력(예: ESC), 메뉴 패널, 설정 화면, 버튼 [계속 / 설정 / Title로 나가기 / 게임 종료] 배치.
  - `Title로 나가기`, `게임 종료` 버튼은 입장 담당(Claude)이 만들 함수(`LeaveToTitle()`, `QuitGame()`)를 호출한다. 이 함수는 메뉴 UI가 생긴 뒤 만든다.
  - 메뉴가 열린 동안의 커서 해제·시점 정지는 카메라 담당(`ClientCamera.md`), 공격·이동 입력 차단 여부는 Player 담당이 정한다.
  - 설정 항목의 실제 값(예: 마우스 감도, 소리)은 각 시스템 담당이 적용한다. UI는 화면과 값 전달까지만 맡는다(위 "UI의 책임 범위").
- **게임 결과 UI (만듦, 2026-12-24):** 위 "매치 결과 화면". 아래는 처음 인계 내용이다.
- **게임 결과 UI (데이터 준비됨, 요청 문서 분리):** `GameClient`가 결과 UI용 이벤트(`MatchStarted`, `MatchResultReceived`, `ReturningToTitle`)를 발행한다(매치 담당, 2026-12-24). 화면은 UI 담당이 만들고, 이벤트 표·흐름별 순서·구독 예·주의점은 `claude/MatchResultUIRequest.md`에 있다. 이전 `GameOverUITest`(`Canvas/Result`)는 리팩토링 때 지웠으므로(사용자 결정), 결과 UI는 `ClientUI` Prefab 안에 새로 만드는 것을 권장한다. 분리해 둔 `UI Alphabet` Sprite를 결과 문구(예: WIN, LOSE)에 쓸 수 있다.
- **Title 문구 상자 (만듦, 2026-12-24):** 위 "Title 상태 문구 상자". 아래는 처음 인계 내용이다.
- **접속 거부·실패 표시 / Title 문구 상자 (요청 문서 분리):** Title 문구 목록, 문구 상자(UI Box) 디자인 요청, 이벤트·데이터 연결 안내는 `claude/EntryUIRequest.md`에 따로 정리했다. 상자 디자인은 코드 변경 없이 할 수 있다. 문구 종류(안내/진행 중/오류)는 `TitleConnectionUI.StatusChanged` 이벤트로 받을 수 있다(입장 담당, 2026-12-24).
- **Title 화면 디자인 (진행함):** 꾸민 입장 화면 `Title` Scene을 만들었다(위 "Title UI"). 필드 이름(`createRoomButton` 등)과 오브젝트 이름을 유지했으므로 코드 변경 없이 더 바꿀 수 있다.
- **ProtoField와 SampleScene의 UI 중복 (해결):** `ClientUI` Prefab으로 묶었다(위 "ClientUI Prefab").
- **한글 폰트:** 위 "확인 필요 사항" 참고. Title UI와 안내 문구 모두 해당한다.
- **나가기 / Title 귀환 (입장 쪽 완료):** `SessionExit`와 `GameClient` 연결로 구현했다(`EntrySystem.md`의 "9. 나가기 / 게임 종료"). ProtoField에도 `ClientUI` Prefab으로 메뉴가 적용되었다(위 "다른 Scene 적용").

## Title 화면 다음 단계

- **정식 입장 화면 (완료):** Title을 빌드 순서 0(메인)으로 정하고 ProtoTitle을 삭제했다(`SceneBuild.md`).
- **설정·종료 버튼 (완료):** 설정 버튼(2026-12-27)과 종료 버튼(`ExitButton`, 2026-12-28)을 오른쪽 위에 나란히 두었다(위 "Title UI").
- **캐릭터 초상화:** `FaceFrame.png`(육각형 틀)는 캐릭터 선택이나 매치 화면의 초상화 틀로 쓸 수 있다.
- **배경 연출:** 3D 배경과 카메라 연출은 연출 담당이 만들었다(위 "인트로 연출과의 관계"). 버튼 마우스 오버 연출(Highlighted Sprite 또는 크기 애니메이션)은 필요해지면 추가한다.

## 조준 계산 (2단계, 원거리 공격/스킬 구현 시)

업계에서 일반적인 3인칭 조준 방식을 따른다. 포트나이트(언리얼 엔진 커뮤니티의 표준 방식)와 Photon Fusion BR200 샘플을 참고했다. 마블 라이벌즈는 캐릭터에서 발사하지만 조준점과의 수렴이 약해, 플레이어가 상대의 오른쪽을 겨누는 보정을 하는 것으로 관찰된다. 그래서 동작 방향은 참고하되 그대로 따르지 않는다.

```
[오너]
PlayerAim: 카메라에서 화면 중앙으로 Ray → 맞은 지점(없으면 최대 사거리 지점) = 조준 지점 (자기 자신 제외)
    ▼
Combat: 공격 요청 RPC에 조준 지점을 함께 보냄
═══════════ [서버] ═══════════
    ▼
Combat: 조준 지점 검증 (서버 yaw 기준 허용 각, 사거리)
    ▼
발사: 캐릭터의 고정 발사 위치 → 조준 지점 방향으로 투사체 생성 또는 Raycast
```

- **조준 지점은 카메라 Ray, 발사는 캐릭터에서:** 어깨 시점 오프셋(카메라 x +0.5m) 때문에 생기는 차이가 해결된다. 카메라에서 직접 발사하면 엄폐물 뒤에서 카메라만 보고 쏘는 문제(코너 피킹)가 생기므로 하지 않는다.
- **발사 위치는 캐릭터의 고정 지점(어깨/가슴 높이):** 무기 본은 애니메이션에 따라 움직여 발사가 불안정하다(Photon 샘플과 같은 이유). 이 프로젝트는 Animator가 서버에서 돌고 동기화되는 구조라 무기 본 위치가 서버와 클라이언트 사이에서 어긋나기 쉬우므로, 고정 지점이 서버 검증에도 안정적이다.
- **조준 지점은 공격 요청에 실어 보냄:** 발사 순간의 값만 필요하므로 NetworkVariable로 계속 보내지 않는다. 서버 권위 원칙에 따라 서버가 허용 범위를 검증한다.
- **막힘 표시:** 캐릭터에서 조준 지점까지 막히면 실제로 맞는 지점에 표시한다(Photon 샘플의 빨간 X, 데드락도 같은 방식). `CrosshairUI`에 `SetBlocked(bool)` 같은 메서드를 추가하는 방식으로 확장한다.
- **근접 스킬도 같은 조준 지점 사용:** 돌진 같은 스킬의 방향도 조준점을 기준으로 한다(마블 라이벌즈의 울버린 돌진처럼). 원거리와 근접이 같은 `PlayerAim`을 공유한다.
- **pitch 동기화는 별개:** 상대 화면에 내 캐릭터가 위/아래로 겨누는 모습(상체 조준)은 판정과 별개이며 `ClientCamera.md`의 "상체 조준" 항목에서 다룬다.
- **상호작용 기준 통일 검토:** `PlayerInteraction`도 카메라 정면 기준 각도로 대상을 고르므로, `PlayerAim`을 만들 때 같은 기준을 쓰도록 맞출지 검토한다.

## 그 외

- **상대 플레이어 UI:** 넣지 않기로 했다(사용자 결정: HUD에는 내 정보만). 다시 필요해지면 `GameClient`가 상대 Player의 데이터를 받는 경로(예: `RegisterRemotePlayer`)가 필요하다.
- **MP Bar:** `SetMagical`이 아직 비어 있고 MP 변경 이벤트(`RegisterMagicalChanged`)도 없다.
- **UI 움직임 연출 (DOTween 검토, 2026-12-26):** 사용자가 DOTween 도입을 물었다. 프로젝트에는 아직 없다. DOTween은 기존 오브젝트의 크기·투명도·색·위치를 시간에 따라 바꾸는 도구라 지금 디자인과 구조를 그대로 두고 연출만 더할 수 있다(예: 카운트다운 숫자 튀어나오기, `FIGHT` 사라지기, 결과 띠 펼쳐지기). 도입은 사용자 결정 후 별도 작업.
- **안내 문구 꾸미기:** 입력 키 표시(예: `[E]`), 배경 패널, 외곽선 등은 필요해지면 `InteractionPrompt/Visual` 아래에 추가한다. `InformationIcon` 등 분리해 둔 UI 에셋을 쓸 수 있다. 가려지지 않게 하려면 Overlay 계열 재질을 쓴다.
- **안내 문구를 화면 고정 크기로:** 거리에 따라 크기가 달라지는 것이 문제가 되면, 카메라와의 거리에 비례해 `Visual`의 scale을 키우는 방식으로 화면상 크기를 일정하게 할 수 있다. 지금은 줍는 범위가 짧아 넣지 않았다.
- **Client 측 다른 시스템:** 카메라 등 로컬 Client 전용 시스템도 `GameClient`를 통해 초기화할지 검토한다.
- **UI가 데이터의 NGO 타입에 의존한다:** `RegisterHealthChanged`가 `NetworkVariable<float>.OnValueChangedDelegate`를 노출해 UI가 NGO 타입에 의존한다. 이 프로젝트는 NGO 전용이므로 지금은 유지한다.

---

# 참고 자료

- Photon Fusion BR200 Weapons (Third Person Shooting): https://doc.photonengine.com/fusion/v2/game-samples/br200/weapons
- 언리얼 엔진 포럼, 3인칭 Line Trace (카메라에서 Trace, 총구에서 발사, 엄폐 처리): https://forums.unrealengine.com/t/third-person-shooter-line-trace/472397
- 마블 라이벌즈 조준 관찰 (상대의 오른쪽을 겨눠야 하는 현상): https://opencritic.com/news/9757/marvel-rivals-psa-always-aim-to-the-right-of-your-opponent
- 안내 문구 월드 공간 배치 참고: Steve Streeting, "Enemy health bars in 1 draw call in Unity" (번역: https://sudonull.com/post/30047-Unity-draw-many-health-bars-in-one-drawcall/), 예제 프로젝트 https://github.com/sinbad/UnityInstancedHealthBars (The Unlicense)
- 포트나이트와 마블 라이벌즈 본편의 내부 구현은 공개되어 있지 않다. 위 자료는 관찰된 동작과 같은 엔진의 공개 자료를 근거로 한 참고이다.
