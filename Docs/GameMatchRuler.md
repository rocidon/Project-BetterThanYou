# GameMatchRuler

> 이 문서는 1:1 매치의 진행 룰(접속 확인, 우승 판정, 매치 종료)을 판정하는 `GameMatchRuler`를 기록한 문서이다.
> 본 게임에서도 사용할 것을 전제로 만든 시스템이며, 현재는 ProtoField에 배치되어 Title → ProtoField 흐름에서 매치를 확인하는 단계이다.
> 결과 UI 연결, 매치 종료 후 동작 등 남은 작업을 진행할 때 현재 구조와 확인 상태를 확인하는 용도로 사용한다.

---

# 개요

- **목적:** 두 Player가 게임을 할 수 있는 상태가 되었는지 확인하고, 매치 중 우승자를 판정하고, 매치를 종료한다.
- **라운드 시간 (사용자 결정, 2026-12-26):** 매 판 시작 전 카운트다운 3초 → 라운드 120초. 시간이 다 되면 HP가 많은 쪽이 승리하고, 같으면 무승부(우승자 없음)이다. 아래 "라운드 시간과 카운트다운".
- **라운드와 매치 (사용자 결정, 2026-12-29):** Room에서 고른 판 수(1 / 3 / 5, 기본 3)의 과반을 먼저 이기면 매치 승리. 라운드 사이는 3초 뒤 다음 카운트다운, 매치가 끝나면 결과 화면에서 Host가 재시작(같은 맵, 0 : 0) 또는 Room을 고르고, 누구나 Title로 나갈 수 있다. 상대가 나가면 둘 다 Title. 아래 "3-3. 라운드와 매치 종료". (이전의 단판 반복은 이것으로 바뀌었다)
- **권한 구조:** 서버 권위. 판정은 모두 서버가 하고, 클라이언트는 동기화된 상태와 우승자를 읽기만 한다.
- **파일:** `Assets/Scripts/GameSystem/Claude/GameMatchRuler.cs`, namespace `ClaudeScript`
  - 본 게임에서도 사용할 예정이라 `Test` 폴더가 아닌 `Claude/` 바로 아래에 둔다.
- **Scene 배치:** ProtoField의 `GameMatchRuler` 오브젝트(`NetworkObject` + `GameMatchRuler`, 새로 만듦). `requiredPlayerCount` 2, `restartDelay` 3, `fieldItemSpawner`는 ProtoField의 `FieldItemSpawner`에, `playerSpawner`는 ProtoField의 `PlayerSpawner`에 연결했다.
  - SampleScene의 Ruler(기존 `GameController` 오브젝트를 교체한 것)는 제거했다. SampleScene은 이제 Player 기능 테스트용 Scene이다(사용자 결정).
- **작업 Scene:** 매치 테스트는 Title → ProtoField 흐름에서 한다. 입장 흐름은 `EntrySystem.md`를 참고한다.
- **이전 프로토타입:** `GameControllerTest`(`Assets/Scripts/Network/Test/`)는 구현 확인용 프로토타입이며, 더 이상 사용하지 않는다. Scene과 코드 어디에서도 참조하지 않는다.
- **관련 문서:** Player 구조는 `Player.md`, GameClient와 UI는 `UISystem.md`, 공격 흐름은 `WeaponSystem.md`, 필드 아이템 생성은 `FieldItemSpawner.md`, Scene 구성은 `SceneBuild.md`, 입장 흐름과 접속 승인은 `EntrySystem.md`, Player 리팩토링(이전 이름 → 새 이름)은 `claude/PlayerRefactor.md`에 기록되어 있다.
- **Player 리팩토링 1단계 (2026-12-23):** Player 스크립트가 `Assets/Scripts/Player/Claude/`(namespace `ClaudeScript`)로 옮겨지고 이름이 바뀌었다(`DummyPlayer` → `Player`, `DummyPlayerVer2Combat` → `PlayerCombat` 등). Ruler는 Player 구체 클래스 대신 `IMatchPlayer` 인터페이스를 쓰도록 Player 담당이 다시 연결했다(특수 조건). 아래 본문은 새 이름으로 적는다. 2·3단계를 거쳐 리팩토링이 끝났고 원본 프로토타입(`DummyPlayer` 등)은 지워졌다(2026-12-24). Ruler 쪽 남은 요청이던 쓰지 않는 `using SettingTest;`도 지웠다(컴파일 오류 0건).
- **필드 무기 주기 생성 (2026-12-26, 씬 담당):** `FieldItemSpawnScheduler`가 Ruler의 `State`를 읽어 `InProgress` 동안 무기 Pickup을 일정 간격으로 낸다. ProtoField는 시작 배치가 없어졌다. **Ruler 코드는 바뀌지 않았다.** 아래 구성요소 표와 "3-1. 재시작"의 3, 상세는 `FieldItemSpawner.md`.

---

# 구조

## 구성요소

| 구성 | 위치/파일 | 역할 |
|---|---|---|
| `GameMatchRuler` | `Assets/Scripts/GameSystem/Claude/GameMatchRuler.cs` | 매치 상태 관리, 참가 Player 등록, 우승 판정, 매치 종료. `Instance`(static)로 접근한다 |
| `ConnectionApprover` | `Assets/Scripts/Network/Claude/ConnectionApprover.cs` (Title의 `NetworkManager` 오브젝트) | 접속 승인(인원 제한). `maxPlayers` 2, 거부 사유 `"Room is full"`. 상세는 `EntrySystem.md`를 참고한다 |
| `MatchState` | 같은 파일 (enum, `byte`) | `WaitingForPlayers`, `InProgress`, `Ended`(라운드 종료), `Countdown`(2026-12-26), `MatchOver`(매치 종료, 2026-12-29). byte로 동기화되므로 값 순서를 바꾸지 않고 새 상태는 뒤에 붙인다 |
| `MatchSettings` (2026-12-29) | `Assets/Scripts/GameSystem/Claude/MatchSettings.cs` (static, 서버) | Room에서 정한 판 수(`BestOf`)와 Room 선택(맵 번호, Host / Guest 색 번호)을 Field까지 들고 간다. Ruler가 Spawn 때 `BestOf`를 읽는다. Title에서 새 방을 만들 때 `Clear()` |
| `MatchEndReason` (2026-12-26) | 같은 파일 (enum, `byte`) | `None`, `HealthZero`, `PlayerLeft`, `TimeUp`, `Fall`(2026-12-30, 낙사). 매치가 끝난 이유 |
| `ReportFall(IMatchPlayer)` (2026-12-30) | 같은 파일 (서버 함수) | 낙사 구역(`FallZone`)이 부른다. 라운드 중이면 떨어진 쪽 패배(`Fall`), 언제나 스폰 위치로 되돌림. 상세 `claude/FieldGimmickRequest.md` |
| `IMatchPlayer` (리팩토링) | `Assets/Scripts/GameSystem/Claude/IMatchPlayer.cs` | Ruler가 Player에게 쓰는 것만 모은 인터페이스: `OwnerClientId`, `IsSpawned`, `gameObject`, `HealthPoint`(2026-12-26, 시간 종료 판정용. Player에 이미 있던 공개 속성이라 Player 코드는 바꾸지 않았다), `RegisterHealthChanged`, `ResetRuntimeData`. Player 구현이 바뀌어도 Ruler를 고치지 않게 한다 |
| `Player` (이전 `DummyPlayer`) | `Assets/Scripts/Player/Claude/Player.cs` | `IMatchPlayer` 구현. 서버에서 HP/MP 초기화가 끝나면 `GameMatchRuler.Instance.RegisterReadyPlayer(this)`를 호출한다. 매치 재시작용 서버 전용 메서드 `ResetRuntimeData()`(HP/MP를 DataSet 값으로 되돌림)를 제공한다 |
| `GameClient` (수정) | `Assets/Scripts/GameSystem/Claude/Client/GameClient.cs` (UI 리팩토링으로 `Test/`에서 옮김, 2026-12-24) | Ruler의 알림을 받는 Client 측 진입점: `NotifyCountdownStarted`, `NotifyMatchStarted`, `NotifyMatchResult(winnerClientId, endReason)`, `NotifyWaitingForPlayers`(2026-12-26). Host 이탈 판정. 로그를 남기고 UI용 이벤트를 발행한다: `CountdownStarted`, `MatchStarted`, `MatchResultReceived`, `MatchWaiting`, `ReturningToTitle`. 시간 표시용 값 `RoundTimeRemaining`, `IsRoundTimerRunning`, `RoundDuration`, `IsCountingDown`, `CountdownRemaining`을 공개한다(`claude/MatchResultUIRequest.md`, `claude/MatchTimerUIRequest.md`) |
| `MatchResultInfo` (2026-12-24) | `Assets/Scripts/GameSystem/Claude/MatchResultInfo.cs` | 결과 UI에 넘기는 데이터. `Outcome`(`Win`/`Lose`/`NoWinner`), `Reason`(`Normal`/`OpponentLeft`/`TimeUp`(2026-12-26)). 시간 종료 때 HP가 같으면 `NoWinner` + `TimeUp`(무승부) |
| `PlayerCombat` (이전 `DummyPlayerVer2Combat`) | `Assets/Scripts/Player/Claude/PlayerCombat.cs` | 서버의 `AttackEvent` 공격 가능 여부 검사에서 매치 상태를 확인한다. `InProgress`가 아니면 공격을 무시한다. (무기 작업) 매치 상태 검사 다음에 이미 공격 중(`BlendAnimator.IsAttacking`)이면 공격을 무시하는 검사가 추가되었다. 상세는 `WeaponSystem.md`를 참고한다 |
| `PlayerWeaponHolder` (무기 작업) | `Assets/Scripts/Player/Claude/PlayerWeaponHolder.cs` (`ClaudeScript`) | 재시작 시 Ruler가 `ResetToDefault()`(서버 전용, 맨손 ID 0)를 호출한다. Player의 GamePlay 자식에 있어 `player.gameObject.GetComponentInChildren`으로 찾는다 |
| `FieldItemSpawner` | `Assets/Scripts/GameSystem/Claude/FieldItemSpawner.cs` | 필드 아이템(무기 Pickup) 생성과 서버 Pool. 재시작 시 Ruler가 `ResetAll()`을 호출해 처음 배치로 되돌린다. 상세는 `FieldItemSpawner.md`를 참고한다. (2026-12-26) ProtoField는 처음 배치가 비어 있어 `ResetAll()`은 필드를 비우기만 한다 |
| `FieldItemSpawnScheduler` (2026-12-26) | `Assets/Scripts/GameSystem/Claude/FieldItemSpawnScheduler.cs` (ProtoField의 `FieldItemSpawner` 오브젝트) | Ruler의 `State`를 매 프레임 **읽기만** 한다. `InProgress` 동안 일정 간격으로 무기 Pickup을 내고, 그 밖의 상태에서는 처음 상태(0)로 돌아간다. Ruler는 이 컴포넌트를 모르며 Ruler 코드는 바뀌지 않았다. 상세는 `FieldItemSpawner.md`의 "주기 생성" |
| `PlayerSpawner` (위치 초기화 작업) | `Assets/Scripts/GameSystem/Claude/PlayerSpawner.cs` | Player 생성과 Client별 스폰 위치 관리. 재시작 시 Ruler가 Player마다 `MoveToSpawnPoint(clientId)`(서버 전용)를 호출해 스폰 위치로 되돌린다. 상세는 `EntrySystem.md`를 참고한다 |

## Inspector 설정

| 필드 | 기본값 | 내용 |
|---|---|---|
| `requiredPlayerCount` | 2 | 매치 시작에 필요한 준비 완료 Player 수 |
| `restartDelay` | 3.0 | 매치 종료 후 매치를 다시 시작하기까지의 시간(초) |
| `countdownDuration` (`[Header("Time")]`, 2026-12-26) | 3.0 | 라운드 시작 전 카운트다운(초) |
| `roundDuration` (2026-12-26) | 120.0 | 라운드 제한 시간(초) |
| `fieldItemSpawner` | ProtoField의 `FieldItemSpawner` | 재시작 시 필드 아이템을 되돌릴 Spawner. 비어 있으면 필드 복구를 건너뛴다 |
| `playerSpawner` (`[Header("Spawn")]`) | ProtoField의 `PlayerSpawner` | 재시작 시 Player를 스폰 위치로 되돌릴 Spawner. 비어 있으면 위치 초기화를 건너뛴다. (2026-12-29) 자리 번호(`GetSeat`)도 여기서 읽는다 |
| `defaultBestOf` (`[Header("Rounds")]`, 2026-12-29) | 3 | Room을 거치지 않았을 때의 판 수. Room을 거치면 `MatchSettings.BestOf` |
| `extraRounds` (2026-12-29) | 2 | 최대 판 수 = 판 수 + 이 값. 무승부가 이어질 때 멈추는 곳 |
| `roomSceneName` (2026-12-29) | `Room` | 결과 화면에서 Host가 Room을 고르면 갈 Scene |

## 동기화 값 (서버 쓰기, 모두 읽기)

| 값 | 타입 | 내용 |
|---|---|---|
| `winnerClientId` | `NetworkVariable<ulong>` | 우승자 ClientId. 우승자가 없으면 `GameMatchRuler.NoWinner`(`ulong.MaxValue`). `Ended`일 때만 의미가 있다 |
| `endReason` (2026-12-26) | `NetworkVariable<MatchEndReason>` | 매치가 끝난 이유. `Ended`일 때만 의미가 있다 |
| `phaseEndTime` (2026-12-26) | `NetworkVariable<double>` | 지금 단계(`Countdown` 또는 `InProgress`)가 끝나는 서버 시각(`NetworkManager.ServerTime.Time` 기준) |
| `bestOf`, `roundNumber`, `seat0Wins`, `seat1Wins`, `seat0Client`, `seat1Client`, `matchWinnerClientId` (2026-12-29) | `NetworkVariable<int>` / `<ulong>` | 판 수, 현재 라운드 번호(1부터), 자리 0·1의 이긴 판 수, 자리 0·1의 ClientId, 매치 전체 우승자(`MatchOver`일 때) |
| `matchState` | `NetworkVariable<MatchState>` | 현재 매치 상태. **맨 마지막에 선언한다**(위 값들이 먼저 동기화되어야 한다) |

공개 읽기 속성: `State`, `WinnerClientId`, `EndReason`, `CountdownDuration`, `RoundDuration`, `PhaseEndTime`, `PhaseRemaining`(지금 단계 남은 초, `Countdown`/`InProgress`가 아니면 0). (2026-12-29) `BestOf`, `WinsToWin`, `MaxRounds`, `RoundNumber`, `GetRoundWins(seat)`, `GetSeatClient(seat)`, `GetSeatOf(clientId)`, `MatchWinnerClientId`, `CanChooseNext`

## 서버 전용 데이터

- `readyPlayers` (`Dictionary<ulong, IMatchPlayer>`): 데이터 초기화를 마친 참가 Player. 키는 `OwnerClientId`
- `pendingPlayers` (`List<IMatchPlayer>`): Ruler가 Spawn되기 전에 들어온 참가 요청. `OnNetworkSpawn`(서버)에서 처리하고 비운다. SampleScene에서는 Host의 Player가 여기에 들어갔다(아래 "Host 등록 순서")

---

# 흐름

## 상태 전이

```
WaitingForPlayers ─(준비 완료 2명)─▶ Countdown ─(3초)─▶ InProgress ─(HP 0 / 연결 끊김 / 120초)─▶ Ended ─(restartDelay 후 재시작)─┐
       ▲                               │  ▲                                                                            │
       │                               │  └──────────────────────── 참가 Player 2명 남음 ──────────────────────────────┤
       ├────── 카운트다운 중 연결 끊김 ─┘                                                                               │
       └─────────────────────────────────────────────────────────── 참가 Player 부족 ──────────────────────────────────┘
```

Scene은 다시 로드하지 않는다. 같은 Scene에서 상태만 되돌린다.

## 0. 접속 승인 (서버)

1인 대 1인 게임이라 접속은 2명까지만 받는다(사용자 결정).

1. 접속 승인은 Title의 `NetworkManager` 오브젝트에 있는 `ConnectionApprover`가 한다(`maxPlayers` 2, 거부 사유 `"Room is full"`). 상세는 `EntrySystem.md`를 참고한다.
2. Ruler는 더 이상 `ConnectionApprovalCallback`을 등록하지 않는다. 승인 코드(`ApproveConnection`, `MatchFullReason` 등)는 Ruler에서 제거했다.
3. 거부된 Client는 연결이 끊긴다. 거부는 Title에서 일어나고 Title에는 `GameClient`가 없으므로, 화면 표시와 로그는 `TitleConnectionUI`가 맡는다(`EntrySystem.md`). `GameClient`의 `[Match] 접속 종료 사유` 로그는 SampleScene 시절의 거부 확인에 쓰였다.
4. 한 명이 나가면 자리가 생겨 다른 Player가 다시 들어올 수 있다.

## 1. 접속 확인 (서버)

"접속 완료"의 기준은 **두 Player의 HP 초기화가 끝난 시점**이다. Player가 들어오고 초기화가 끝나야 게임을 할 수 있기 때문이다.

1. 오너의 `Player.Initialize`가 서버에 `RequestInitialDataRpc`를 보낸다(리팩토링 3단계에서 이전 `Initalize`, `RequireSetNetVairableRpc`의 오타를 고친 이름).
2. 서버가 HP/MP를 설정하고 `isDataInitialized`를 true로 바꾼 직후, `GameMatchRuler.Instance.RegisterReadyPlayer(this)`를 호출한다. Ruler가 Scene에 없으면 경고 로그를 남기고 건너뛴다.
3. `RegisterReadyPlayer`:
   - Ruler가 아직 Spawn 전이면(`IsSpawned`가 false) `pendingPlayers`에 넣고 로그(`Ruler Spawn 전이라 ... 대기 목록에 넣습니다`)를 남긴다. 이 함수는 서버 RPC에서만 호출되므로 호출한 쪽은 항상 서버이다.
   - Spawn된 뒤인데 서버가 아니면 경고 로그를 남기고 무시한다.
   - `WaitingForPlayers`가 아니면 경고 로그를 남기고 무시한다.
   - 이미 등록된 ClientId면 무시한다.
   - `readyPlayers`에 추가하고, `RegisterHealthChanged`로 해당 Player의 HP 변경을 구독한다.
   - 준비 완료 수가 `requiredPlayerCount` 이상이면 카운트다운을 시작한다(`Countdown`, 2026-12-26. 이전에는 바로 `InProgress`).
4. Ruler의 `OnNetworkSpawn`(서버)이 `pendingPlayers`를 복사해 비운 뒤, 아직 Spawn 상태인 Player만 `RegisterReadyPlayer`로 다시 등록한다. 서버가 아니면 대기 목록을 비우기만 한다.

### Host 등록 순서

- **ProtoField (현재):** Host의 Player는 `PlayerSpawner`가 생성한다(접속한 Client가 Host뿐이면 `OnNetworkSpawn`에서, Title에서 기다리던 Client가 있으면 Host 자신의 `LoadComplete`에서, `EntrySystem.md`). `PlayerSpawner`도 Scene 배치 오브젝트라 Scene 로드 시 Ruler와 함께 Spawn되므로, Ruler와 `PlayerSpawner` 중 어느 쪽이 먼저 Spawn되는지는 보장되지 않는다. Player가 먼저 등록을 요청하는 경우에도 대기 목록(`pendingPlayers`)이 처리하므로 등록은 누락되지 않는다. Client의 Player는 Scene 로드 완료 후 생성된다(`EntrySystem.md`).
- **SampleScene 시절 (참고):** Host를 시작하면 NGO(2.14, `NetworkManager.HostServerInitialize`)는 **Host의 Player를 먼저 생성하고, 그 다음에 Scene 배치 NetworkObject(Ruler)를 Spawn했다.** Host의 초기화 RPC는 Host 자신에게 바로 실행되므로, Host의 `RegisterReadyPlayer`는 항상 Ruler Spawn 전에 호출되었다. 그래서 Host는 대기 목록을 거쳐 등록되고, Client는 Ruler Spawn 후에 들어오므로 바로 등록되었다. 아래 그림은 이 시절의 동작이다.

```
StartHost (SampleScene 시절)
 ├─ Host Player Spawn → 초기화 RPC(즉시 실행) → RegisterReadyPlayer → pendingPlayers (Ruler Spawn 전)
 ├─ Scene 배치 NetworkObject Spawn → Ruler.OnNetworkSpawn → pendingPlayers 처리 → Host 등록 (1/2)
 └─ (이후) Client 접속 → Client Player 초기화 RPC → RegisterReadyPlayer → 등록 (2/2) → InProgress
```

## 2. 우승 판정 (서버)

- **HP 0:** `InProgress` 중 HP가 0보다 큰 값에서 0 이하로 바뀌면 그 Player가 패배하고, 상대가 우승한다.
- **연결 끊김:** `OnClientDisconnectCallback`에서 끊긴 클라이언트가 `readyPlayers`에 있으면 목록에서 뺀다. `InProgress` 중이었으면 남은 Player가 우승한다. `WaitingForPlayers` 중에는 목록에서 빼기만 한다. `Countdown` 중이면 싸우기 전이라 승패 없이 `WaitingForPlayers`로 돌아간다(2026-12-26). Shutdown 중에는 처리하지 않는다.
- **시간 종료 (2026-12-26):** `InProgress`에서 `phaseEndTime`이 지나면 `EndByTimeUp`이 참가 Player의 `HealthPoint`를 비교한다. 가장 많은 쪽이 우승, 가장 많은 HP가 같으면 `NoWinner`(무승부). 로그 `[Match] 시간 종료. HP: Client 0=… Client 1=…`.
- 상대를 찾지 못하면 우승자는 `NoWinner`이다.
- 끝난 이유는 `endReason`(`HealthZero` / `PlayerLeft` / `TimeUp`)으로 함께 동기화된다.

## 3. 매치 종료 (서버)

1. `EndMatch(winner, reason)`가 `winnerClientId`, `endReason`을 설정한 뒤 `matchState`를 `Ended`로 바꾼다. 이미 `Ended`면 아무것도 하지 않는다(중복 종료 방지). 로그 `[Match] 매치 종료 (TimeUp). 우승: …`.
2. `restartDelay` 뒤 `RestartMatch`로 같은 Scene에서 매치를 다시 시작한다(아래 "3-1. 재시작").

## 3-1. 재시작 (서버)

`RestartMatch`는 상태가 `Ended`일 때만 동작한다.

(2026-12-26) 아래 2~3의 초기화는 `ResetPlayersAndField()`로 묶었고, 인원이 되면 `StartCountdown`이 이것을 부른다(첫 판도 같다). 인원이 부족하면 `RestartMatch`가 직접 부른 뒤 대기로 간다. 순서와 내용은 그대로이다.

1. `readyPlayers`에서 그 사이 Despawn된 Player를 뺀다. 연결이 끊긴 Player는 `HandleClientDisconnect`에서 이미 빠진다.
2. 남은 참가 Player마다 `IMatchPlayer.ResetRuntimeData()`를 호출해 HP/MP를 DataSet 값으로 되돌리고, `PlayerWeaponHolder.ResetToDefault()`로 장착 무기를 맨손으로 되돌린다(`ResetWeapon`). Holder를 찾지 못하면 경고 로그를 남기고 건너뛴다. 같은 반복 안에서 `playerSpawner.MoveToSpawnPoint(player.OwnerClientId)`로 위치를 스폰 위치로 되돌린다. Spawner 참조가 비어 있으면 건너뛴다. Player마다 HP/MP → 무기 → 위치 순서이다.
3. `fieldItemSpawner.ResetAll()`로 필드 아이템(무기 Pickup)을 처음 배치로 되돌린다. Spawner 참조가 비어 있으면 건너뛴다(`FieldItemSpawner.md`).
   - **(2026-12-26) ProtoField:** 처음 배치가 비어 있어 필드를 비우기만 한다(로그 `(0개)`). 무기는 `InProgress`가 된 뒤 `FieldItemSpawnScheduler`가 다시 낸다. 스케줄러는 `Countdown`·`Ended` 동안 0으로 돌아가 있으므로 판마다 처음부터 시작한다.
4. `winnerClientId`를 `NoWinner`로 비운다.
5. 참가 Player가 `requiredPlayerCount` 이상이면 카운트다운부터 다시 시작한다(`[Match] 매치 재시작 (2/2)` → `Countdown`, 2026-12-26). 부족하면 `WaitingForPlayers`(`[Match] 참가 인원이 부족해 대기 상태로 돌아갑니다 (1/2)`)로 바꾼다. 부족한 경우 새로 들어온 Player가 기존 등록 흐름(1. 접속 확인)으로 참가하면 매치가 시작된다.

**재시작에 따라 자동으로 처리되는 것:**
- HP Bar는 HP 변경 이벤트로 갱신된다(UI 코드 변경 없음).
- 각 Client는 `Countdown`을 받아 `GameClient.NotifyCountdownStarted()`가, 3초 뒤 `InProgress`를 받아 `GameClient.NotifyMatchStarted()`가 호출되고 `[Match] 매치 시작`이 출력된다(2026-12-26부터 카운트다운이 먼저 온다). Host 이탈 판정은 `InProgress`부터 다시 켜진다.
- 공격 차단은 `InProgress`가 되면 풀린다. 카운트다운 중 움직임 잠금도 `InProgress`가 되면 풀린다(Player 담당 처리 후, "3-2"의 5).
- Scene을 로드하지 않으므로 카메라 오류(`MissingReferenceException`), 재등록 문제, 싱글톤 교체 순서 문제가 생기지 않는다.

**되돌리는 것:** HP/MP, 장착 무기(맨손), 위치(스폰 위치, 속도 0), 몸 방향(스폰 방향), 필드 아이템(무기 Pickup 처음 배치. ProtoField는 2026-12-26부터 처음 배치가 없어 필드를 비움). 장착 무기와 필드 아이템은 무기 작업 쪽 요청으로 추가했다. 위치는 사용자 결정("위치만 초기화, 방향은 카메라 담당에게 요청")으로 추가했다.

- **몸 방향 (2026-12-24, Play 모드 미확인):** 서버의 `Movement.ApplyRotation`이 매 `FixedUpdate`마다 몸을 오너 카메라의 yaw(`lookYaw`)로 돌리므로 `Teleport`의 회전만으로는 덮어써진다. 카메라 담당이 만든 `PlayerCameraController.ServerResetYaw(yaw)`를 `PlayerSpawner.MoveToSpawnPoint`가 위치를 옮긴 직후 호출해, 오너 카메라 yaw를 스폰 방향으로 바꾼다(`EntrySystem.md`의 "8. 재시작 시 위치 초기화"). 카메라 컨트롤러를 찾지 못하면 경고를 남기고 위치만 되돌린다.

## 3-2. 라운드 시간과 카운트다운 (2026-12-26, 사용자 결정)

1. **카운트다운 = 매치 (재)시작 (사용자 결정, 2026-12-26):** `StartCountdown`이 먼저 `ResetPlayersAndField()`로 HP/MP, 무기(맨손), 위치·방향(스폰), 필드 아이템을 되돌린다. **첫 판도 같다**(대기 중에 돌아다니거나 주운 무기도 되돌아간다). 그다음 `endReason`을 `None`으로, `phaseEndTime`을 지금 + `countdownDuration`으로 정한 뒤 `Countdown`으로 바꾼다. 로그 `[Match] 카운트다운 시작 (3초)`.
   - 첫 판에서 필드 아이템 `ResetAll`이 처음 배치보다 먼저 불리는 일은 없다. 2명이 준비 완료되려면 Client의 초기화 RPC 왕복이 필요해, Host의 `LoadComplete`(처음 배치)가 항상 먼저 끝난다.
2. **라운드 시작:** 서버 `Update`가 `phaseEndTime`이 지난 것을 보면 `StartRound`가 `phaseEndTime`을 지금 + `roundDuration`으로 정하고 `InProgress`로 바꾼다. 로그 `[Match] 라운드 시작 (120초)`.
3. **시간 종료:** `InProgress`에서 `phaseEndTime`이 지나면 `EndByTimeUp`(위 "2. 우승 판정").
4. **남은 시간은 보내지 않는다:** 서버는 끝나는 시각 하나만 동기화하고, 각 화면이 NGO 서버 시간(`NetworkManager.ServerTime.Time`)으로 남은 시간을 계산한다(`PhaseRemaining`). 매초 값을 보내지 않아 네트워크 사용이 거의 없고, 숫자가 끊기지 않으며, 늦게 동기화된 Client도 같은 값을 본다.
5. **카운트다운 중 규칙:** 공격은 `InProgress`에서만 되므로 막힌다(`PlayerCombat` 검사 그대로). HP 0 판정은 `InProgress`에서만 한다.
   - **움직임 잠금 (사용자 결정, 2026-12-26):** 이동, 점프, 몸 회전, 상호작용을 막는다. 카메라 둘러보기는 허용하고, 몸 방향은 스폰 방향으로 고정한다. Ruler는 `IsActionLocked`(카운트다운 중 true)만 공개하고, 실제로 막는 것은 Player 담당의 `PlayerActionGate`가 한다. **Player 쪽은 요청 중**(`claude/MatchActionLockRequest.md`, 사용자 결정: Player 담당이 알고 작업하도록 인계). 처리 전까지는 카운트다운 중에도 움직일 수 있다.
6. **UI 데이터:** `GameClient`가 `RoundTimeRemaining`, `IsRoundTimerRunning`, `RoundDuration`, `IsCountingDown`, `CountdownRemaining`과 이벤트 `CountdownStarted(초)`, `MatchWaiting`을 공개한다. 연결 안내는 `claude/MatchTimerUIRequest.md`.

## 3-3. 라운드와 매치 종료 (2026-12-29, 사용자 결정)

| 규칙 | 내용 |
|---|---|
| 판 수 | Room에서 Host가 1 / 3 / 5 중 고른다(기본 3). 필요한 승수 = 판 수 / 2 + 1(1, 2, 3승) |
| 자리 | 점수는 ClientId가 아니라 자리(`PlayerSpawner`의 스폰 위치 번호 0, 1)로 센다. 등록 때 `AssignSeat`가 정한다 |
| 무승부 라운드 | 점수는 없고 라운드 번호만 오른다 |
| 최대 판 수 | 판 수 + `extraRounds`(2). 닿으면 승수가 많은 쪽 매치 승리, 같으면 매치 무승부 |
| 라운드 사이 | 라운드 결과 3초(`restartDelay`) 뒤 다음 카운트다운. 라운드 번호는 이때 +1 |
| 매치 종료 | `MatchOver`. 자동으로 다시 시작하지 않는다 |
| 결과 화면 버튼 (2026-12-29 바뀜) | **Restart:** 두 사람이 각자 누른다(토글, 다시 누르면 취소). 둘 다 누르면 `restartVoteDelay`(3초) 뒤 재시작, 그 사이 취소하면 멈춘다. **Room:** 누구든 누르면 바로 둘 다 Room. **Title:** 누구나. 한쪽이 Title로 가면 상대는 "상대 이탈" 결과 뒤 Title |
| 상대 이탈 | 카운트다운·라운드·라운드 사이·결과 화면 어디서든 남은 쪽 승리로 `MatchOver`(`PlayerLeft`). 남은 화면도 결과 3초 뒤 Title (Host 포함). 대기로 돌아가지 않는다 |
| 점수 초기화 | 매치 시작(2명 준비), 재시작, 대기로 돌아갈 때 0 : 0, 라운드 1 |

1. `EndMatch(winner, reason)`가 이긴 자리에 1승을 더하고 `winnerClientId`, `endReason`을 쓴다. 승수가 필요 승수에 닿았거나 라운드 번호가 최대 판 수에 닿았으면 `matchWinnerClientId`를 정하고 `MatchOver`, 아니면 `Ended` → `restartDelay` 뒤 `RestartMatch`(라운드 +1 → `StartCountdown`).
2. 결과 화면(`MatchOver`, `CanChooseNext`가 true)에서 (2026-12-29 바뀜, `claude/MatchRestartVoteRequest.md`):
   - **Restart:** `RequestToggleRestart()` → 서버 RPC → 보낸 사람의 자리 투표(`restartVote0/1`)를 뒤집는다. 둘 다 켜지면 `restartAt` = 지금 + 3초, 하나가 꺼지면 0. 서버 `Update`가 시각이 지나면 점수 0 : 0, 라운드 1 → `StartCountdown`(초기화 포함). 공개 값 `IsRestartRequested(seat)`, `RestartCountdownRemaining`.
   - **Room:** `RequestReturnToRoom()`(누구나) → 서버 RPC → NGO `LoadScene("Room")`. Player는 `destroyWithScene`으로 Scene과 함께 사라지고, Room의 `RoomSession`이 이전 맵·판 수·색을 `MatchSettings`에서 다시 읽고 새 접속을 받는다(`claude/RoomSystem.md`).
   - 상대가 나가면 투표와 재시작 시각을 지운다.
3. **Title:** `GameClient.RequestLeaveToTitle()` → `SessionExit.LeaveToTitle()`. 상대 쪽은 아래 이탈 처리로 Title에 간다.
4. **상대 이탈:** 서버(`HandleClientDisconnect`)가 남은 쪽을 매치 우승자로 하고 `MatchOver` + `PlayerLeft`. 이미 `MatchOver`였으면 상태가 바뀌지 않아 Host의 `GameClient`에 직접 알린다. `GameClient`는 `PlayerLeft` 최종 결과를 받으면 `returnToTitleDelay`(3초) 뒤 Title로 간다(문구 `Your opponent left the match.`). Host가 나간 Client 쪽은 기존 "5. Host 이탈" 흐름이며, 이제 라운드 사이와 카운트다운 중에도 승리 결과를 보여 준다.

## 4. 시작과 결과 전달 (모든 클라이언트)

1. `matchState.OnValueChanged`가 모든 인스턴스에서 발생하고, 상태 변경을 로그로 남긴다.
2. 클라이언트 인스턴스(`IsClient`, Host 포함)이면 `GameClient`에 알린다. `GameClient`가 없으면 경고 로그를 남긴다.
   - `Countdown` (2026-12-26): `GameClient.NotifyCountdownStarted()`. `[Match] 카운트다운 3초` 로그와 `CountdownStarted` 이벤트.
   - `InProgress`: `GameClient.NotifyMatchStarted()`. `GameClient`가 "매치 진행 중"을 기억하고 `[Match] 매치 시작` 로그를 남긴다.
   - (2026-12-29) `Ended`는 `NotifyMatchResult(winner, reason, false)`(라운드 결과), `MatchOver`는 `NotifyMatchResult(winner, reason, true)`(최종 결과). `MatchResultInfo`에 `IsFinal`, `MatchOutcome`(매치 결과, 로컬 기준), `Round`, `Seat0Wins`, `Seat1Wins`가 더해졌다. 기존 생성자로 만든 값은 `IsFinal` true. "매치 진행 중"은 카운트다운부터 켜지고 최종 결과에서 꺼진다(라운드 사이 포함). 아래 줄은 이전 동작 기록이다.
   - `Ended`: `GameClient.NotifyMatchResult(winnerClientId, endReason)`. "매치 진행 중"을 끄고, 로컬 ClientId와 비교해 `[Match Result] Win` / `[Match Result] Lose`(우승자가 없으면 `우승자 없음`)를 로그로 남긴다. 시간 종료면 뒤에 ` (시간 종료)`가 붙고 `MatchResultInfo.Reason`은 `TimeUp`이다. 끝난 순간의 남은 라운드 시간을 기억해 `RoundTimeRemaining`이 멈춘 값을 돌려준다.
   - `WaitingForPlayers` (2026-12-26): `GameClient.NotifyWaitingForPlayers()`. "매치 진행 중"을 끄고 `MatchWaiting` 이벤트.

## 5. Host 이탈 (Host가 아닌 클라이언트)

Host가 나가면 서버가 사라져 결과를 보낼 수 없으므로, Client가 스스로 판정한다.

1. `GameClient`가 `Start`에서 `NetworkManager.OnClientDisconnectCallback`을 구독하고, `OnDestroy`에서 해제한다. NetworkManager는 Scene 재로드 후에도 남지만 이전 `GameClient`가 해제하므로 중복 구독은 생기지 않는다.
2. 콜백이 오면 아래를 모두 만족할 때만 `[Match Result] Win (상대 이탈)` 로그를 남긴다.
   - 로컬이 서버(Host)가 아니다. Host 자신의 종료 콜백은 `IsServer`가 true인 상태로 오므로 여기서 걸러진다.
   - 로컬이 스스로 종료하는 중(`ShutdownInProgress`)이 아니다. Client가 Play를 멈추거나 직접 나간 경우를 제외한다.
   - 콜백의 ClientId가 로컬 ClientId 또는 서버 ID(`NetworkManager.ServerClientId`)이다. NGO 2.14는 Client 쪽에서 항상 로컬 ClientId로 바꿔 호출한다(패키지 소스 확인). 서버 ID도 받는 것은 다른 버전 대비이다.
   - "매치 진행 중"이다(시작을 받았고 결과를 아직 받지 않았다). 이미 결과를 받았으면 다시 출력하지 않는다.
   - (나가기 작업) 로컬이 메뉴로 직접 나가는 중(`SessionExit.IsLeaving`)이 아니다.
3. (나가기 작업, 사용자 결정) Host와 끊긴 Client는 결과 출력 여부와 관계없이 `returnToTitleDelay`(3초) 뒤 `SessionExit.LeaveToTitle()`로 Title에 돌아간다. 상대 탈주로 이긴 것을 볼 수 있게 결과 뒤에 기다린다. 상세는 `EntrySystem.md`의 "9. 나가기 / 게임 종료".

Client가 나간 경우는 서버(Host)가 판정해 결과를 보낸다(2. 우승 판정의 연결 끊김). 메뉴로 직접 나간 Client도 같다.

## 6. 공격 차단 (서버)

1. `PlayerCombat.AttackEvent`의 "1. 공격 가능 여부 검사" 자리에서 Ruler가 있고 상태가 `InProgress`가 아니면 로그(`Attack ignored. Match state: ...`)를 남기고 반환한다.
2. 서버가 `PlayAttack`을 호출하지 않으므로 Animator Trigger, 무기 트래킹이 일어나지 않는다. 모든 화면에서 공격이 나가지 않는다.
3. Ruler가 없는 Scene(현재 SampleScene)에서는 매치 상태 검사를 건너뛰어 항상 공격할 수 있다.
4. 공격 차단은 `Countdown`을 포함해 `InProgress`가 아닌 모든 상태에 적용된다. 이동·점프는 대기와 종료 중에는 막지 않는다. **카운트다운 중에는 이동, 점프, 몸 회전, 상호작용도 막는다**(사용자 결정, 2026-12-26). 이것은 `IsActionLocked` → `PlayerActionGate`로 처리하며 Player 담당에게 요청했다("3-2"의 5, `claude/MatchActionLockRequest.md`).

## 실행 위치

| 처리 | 서버 | 클라이언트 |
|---|---|---|
| 참가 등록, HP 구독 | O | X |
| 우승 판정, 연결 끊김 처리 | O | X |
| 상태/우승자 쓰기, 재시작(HP/MP, 무기, 위치, 필드 아이템 초기화) | O | X |
| 카운트다운·라운드 시간 판정 (`Update`, 2026-12-26) | O | X |
| 남은 시간 계산 (`PhaseRemaining`, 표시용, 2026-12-26) | O | O |
| 움직임 잠금 값 (`IsActionLocked`, 2026-12-26) | O (Gate가 읽음) | O (읽기 가능) |
| 공격 차단 (`AttackEvent`) | O | X |
| 상태 변경 로그 | O | O |
| `GameClient`에 시작/결과 전달 | Host만 (`IsClient`) | O |
| Host 이탈 판정 (`GameClient`) | X | O (Host 아닌 Client만) |

---

# 설계 결정

## 3번째 접속은 접속 단계에서 막는다

- **발생한 문제:** 처음에는 Ruler가 3번째 Player의 매치 참가만 무시했다. 그래서 그 Player가 Scene에 생성되어 이동, 무기 줍기, 공격을 모두 할 수 있었다. 마지막 매치 종료 후 3번째 Player가 공격한 것도 확인되었다(사용자 확인).
- **해결:** Connection Approval로 접속 자체를 거부해 Player가 생성되지 않게 한다. 이동, 줍기, 공격 문제가 한 번에 사라진다.
- **처음에 Ruler에 둔 이유 (SampleScene 시절):** 인원 기준(`requiredPlayerCount`)을 한곳에서 관리하기 위해서였다. 콜백은 `StartHost` 전에 등록되어야 하므로 Ruler가 Spawn되는 `OnNetworkSpawn`이 아니라 `Start`에서 등록했다.
- **ConnectionApprover로 옮긴 이유 (입장 시스템):** 접속이 Ruler가 없는 Title에서 일어나기 때문이다. 승인 콜백은 접속하는 시점의 NetworkManager에 있어야 하고, NetworkManager는 Scene이 바뀌어도 유지되므로 NetworkManager 오브젝트의 `ConnectionApprover`가 맡는다(`EntrySystem.md`).
- **한계:** 승인 처리 중인 접속은 아직 접속 수에 들어가지 않는다. 그래서 정확히 동시에 접속을 시도한 두 Client는 둘 다 승인될 수 있다. 1:1 테스트 환경에서는 거의 일어나지 않아 처리하지 않았다.

## Ruler는 UI를 모른다

Ruler는 상태와 우승자를 NetworkVariable로 공개하고, 결과를 `GameClient`에 알리기만 한다. 결과를 어떤 UI로 보여줄지는 `GameClient`가 정한다. `GameClient`는 로컬 Player가 접속했을 때 Client 측 시스템에 연결해 주는 진입점이며, 결과 화면도 같은 원칙(`UISystem.md`)을 따른다.

## 접속 완료는 Player가 알린다 (Push)

접속 완료 기준이 "HP 초기화 완료"이고, 그 시점은 Player 내부의 `isDataInitialized`만 안다. NGO의 접속 콜백(`OnClientConnectedCallback`)은 초기화보다 먼저 오므로 기준으로 쓸 수 없다. 그래서 기존 서버 RPC 끝에서 Player가 Ruler에 한 번 알리는 방식을 택했다. `GameClient` 등록과 같은 방식이다.

## Spawn 전 참가 요청은 Ruler가 보관한다

- **발생한 문제:** 처음 구현은 `RegisterReadyPlayer`가 `IsServer`가 아니면 로그 없이 반환했다. Host 등록은 Ruler Spawn 전(`IsServer`가 아직 false)에 오므로 조용히 버려졌다. 두 Player가 들어와도 `Client 1 준비 완료 (1/2)`에서 멈추고, 공격이 `Attack ignored. Match state: WaitingForPlayers`로 막혔다(사용자가 Play 모드에서 발견).
- **해결:** Spawn 전 요청은 대기 목록에 보관하고 `OnNetworkSpawn`에서 처리한다. Ruler 안에서만 고치므로 Player 코드는 바뀌지 않는다.
- **다른 방법을 택하지 않은 이유:** Ruler가 Spawn될 때 이미 있는 Player를 찾아 등록할 수도 있지만, 그러려면 Player의 비공개 값 `isDataInitialized`를 밖에 노출해야 해서 Player를 다시 고쳐야 한다.
- **원칙:** 참가 요청을 무시할 때는 반드시 로그를 남긴다. 조용한 반환 때문에 원인을 찾기 어려웠다.

## 사망 판정은 Ruler가 HP 변화를 보고 한다

"HP 0 = 패배"는 매치 룰이므로 Player가 아니라 Ruler가 판단한다. Player에 사망 이벤트를 새로 만들지 않고 기존 `RegisterHealthChanged`를 사용해 Player 변경을 최소화했다. 사망 연출이나 부활처럼 Player 쪽 사망 처리가 필요해지면 그때 Player의 사망 이벤트로 바꾸는 것을 검토한다.

## 상태는 4개를 둔다 (2026-12-26 갱신)

처음에는 대기, 진행, 종료 3개였고 "카운트다운이 필요하면 값을 추가한다"고 정해 두었다. 카운트다운(사용자 결정)으로 `Countdown`을 뒤에 붙였다. 3판 2선승처럼 라운드를 묶게 되면 판 사이 상태(예: 라운드 종료와 매치 종료 구분)를 그때 추가한다.

## 남은 시간 대신 끝나는 시각을 동기화한다 (2026-12-26)

- 남은 초를 NetworkVariable로 매초 쓰면 모든 Client에 1초마다 메시지가 가고, 지연만큼 숫자가 늦게 바뀐다.
- 끝나는 서버 시각 하나만 보내면 각 화면이 NGO의 서버 시간으로 같은 값을 계산한다. 단계가 바뀔 때만 값이 바뀐다.
- 판정(시간 종료)은 서버 `Update`만 한다. Client의 계산 값은 표시용이다.

## 시간 종료는 HP를 비교한다 (사용자 결정, 2026-12-26)

- 가장 많은 HP가 이기고, 같으면 무승부(`NoWinner`)이다. 두 Player의 최대 HP가 같아 절대값으로 비교한다. 최대 HP가 달라지면 비율 비교로 바꿀지 다시 정한다.
- 서든데스, 항상 무승부 안도 검토했다.

## winnerClientId를 matchState보다 먼저 선언한다

클라이언트가 `Ended`를 받았을 때 우승자 값이 이미 반영되어 있어야 한다. 같은 NetworkBehaviour의 NetworkVariable은 선언 순서대로 직렬화되므로, `winnerClientId`를 먼저 선언하고 서버에서도 먼저 쓴다. 이 순서를 바꾸면 안 된다.

## 재시작은 Scene 재로드 없이 상태만 되돌린다

- **이유:** NGO는 Scene을 다시 로드해도 Player를 유지한다(확인된 사항). 재로드하면 Player는 남고 Scene 오브젝트(Main Camera, Ruler, GameClient)만 새로 생겨, 카메라 오류, 재등록 누락, HP 잔존이 생긴다. 같은 Scene에서 상태만 되돌리면 이 문제가 모두 없다.
- **대기 상태를 거치지 않는 이유:** 두 Player는 이미 초기화되어 등록된 상태라 재등록 절차가 필요 없다. 인원이 부족할 때만 대기 상태로 돌아간다.
- **HP를 상태보다 먼저 되돌리는 이유:** `InProgress` 직후 HP 0이 남아 있는 순간이 없게 한다. 되돌리는 시점은 `Ended`라 0 → 최대값 변화는 패배 판정에 쓰이지 않는다.
- **HP 초기화를 Player 메서드로 둔 이유:** 최대 HP는 Player의 비공개 DataSet 값이라 Ruler가 알 수 없다. 기존 `SetHealth`(증감 방식)로 맞추는 것보다 `ResetRuntimeData()`가 의도가 분명하다. 기존 초기화(`RequestInitialDataRpc`)와 같은 방식으로 값을 넣는다.
- **나중에 바꿀 때:** 사용자가 "지금은 재시작으로 구현하고 나중에 변경 시 바꾼다"고 정했다. 종료 방식을 바꾸면 `RestartAfterDelay`/`RestartMatch`만 교체하면 된다.
- **무기 초기화는 Ruler가 Holder를 직접 호출한다:** 무기 작업 쪽 요청 방식 그대로이며 Player 코드를 고치지 않는다. Ruler는 "초기화해"만 말하고 Player가 HP·무기를 스스로 되돌리는 방식이 책임 분리로는 더 깔끔하지만, Player를 다시 고쳐야 하고 무기 작업과 파일이 겹친다. Player 참조 구조를 정리할 때 옮기는 것을 검토한다. 무기를 바꾸는 시점은 이미 3초간 공격이 막혀 있었던 뒤라 공격 모션 도중 교체될 가능성은 낮다.
- **필드 아이템은 별도 Spawner가 맡는다 (사용자 결정):** Ruler의 책임은 매치 룰이고, 필드에 무엇이 어디에 생기는지는 필드 아이템의 책임이다. 이후 내구도에 따른 주기적인 생성도 Spawner에서 처리한다. 재시작 순서 안에서 처리해야 하므로 Ruler가 `ResetAll()`을 직접 호출한다(`FieldItemSpawner.md`). (2026-12-26) 주기 생성은 별도 `FieldItemSpawnScheduler`로 구현했다. 스케줄러가 Ruler의 `State`를 읽는 방향이라 Ruler는 스케줄러를 모르고, Ruler 코드는 바뀌지 않았다.
- **위치 초기화도 같은 방식으로 나눈다:** Ruler는 "언제" 되돌릴지만 정하고, 스폰 위치를 가진 `PlayerSpawner`가 "어디로, 어떻게" 옮길지 정한다. Ruler는 Player의 Transform이나 Rigidbody를 직접 건드리지 않는다.

## 무승부는 따로 처리하지 않는다

서버는 피해를 순서대로 처리하므로 먼저 HP가 0이 된 쪽이 패배한다. 이후의 HP 변화는 `Ended`라서 무시된다.

## Host 이탈은 GameClient가 판정한다

- **Client가 판정하는 이유:** Host가 나가면 서버가 사라져 RPC를 보낼 수 없다. Host가 나가기 전에 RPC를 보내는 방식은 창을 닫거나 Play를 멈추면 보내지 못하므로 택하지 않았다.
- **Ruler가 아니라 GameClient인 이유:** 연결이 끊기면 NGO가 Client의 Ruler를 Despawn한다. Despawn과 연결 끊김 콜백의 순서가 보장되지 않으므로, Despawn되지 않는 `GameClient`가 "매치 진행 중" 여부를 직접 들고 판정한다.
- **참고:** 이전 프로토타입 `GameControllerTest`는 Client가 나간 경우만 처리했다(서버가 남은 쪽에 RPC로 Win 전달). Host 이탈은 처리하지 않았다.

## 공격 차단은 Combat의 서버 검사 단계에서 한다

- 공격 판정이 서버 권위이므로 막는 곳도 서버이다. Client에서만 막으면 우회할 수 있다.
- `AttackEvent`의 "공격 가능 여부 검사"는 원래 비어 있던 자리이며, 나중에 Animator 조건도 이 자리에 추가할 예정이다. 공격 조건이 한곳에 모인다.
- Combat이 Ruler의 상태를 읽기만 한다. Player는 이미 Ruler에 등록하고 있어 새 의존 방향이 생기지 않는다. Ruler가 Player에 "공격 가능"을 알려 주는 방식은 상태가 두 곳에 생겨 택하지 않았다.
- 처음에는 사용자 요청에 따라 공격만 막고 이동과 점프는 막지 않았다. (2026-12-26) 카운트다운 중에는 움직임도 막기로 했다(사용자 결정). 같은 원칙으로 Ruler는 "언제"(`IsActionLocked`)만 공개하고, Player의 `PlayerActionGate`가 읽어서 막는다. 공격 차단을 Gate의 `CanAttack`으로 합치는 것은 Player 담당이 정한다.

## Player 쪽 수정은 이제 일반 편집으로 한다 (이전 기록)

리팩토링 전 원본 `DummyPlayer.cs`, `DummyPlayerVer2Combat.cs`는 UTF-8이 아닌 인코딩이라, 한글 주석이 깨지지 않게 기존 바이트를 두고 ASCII 코드만 끼워 넣어 수정했다(Ruler 연결 로그와 주석이 영어인 이유). 새 파일(`Player.cs`, `PlayerCombat.cs`)은 UTF-8이고 원본은 지워졌으므로 이 방식은 더 필요 없다(`claude/PlayerRefactor.md`).

---

# 확인된 사항

SampleScene에서 Host + Client(Multiplayer Play Mode)로 사용자가 확인했다.

- **매치 시작:** Host 콘솔에 `Ruler Spawn 전이라 Client 0의 참가를 대기 목록에 넣습니다` → `Client 0 준비 완료 (1/2)` → `Client 1 준비 완료 (2/2)` → `상태 변경: WaitingForPlayers -> InProgress` → `매치 시작` 순서로 출력된다. 대기 목록 수정이 의도대로 동작한다.
- **HP 0 판정과 결과 출력:** Client 0(Host)의 HP가 0이 되자 `InProgress -> Ended`, 우승 Client 1로 판정되었다. Host에 `[Match Result] Lose`, Client에 `[Match Result] Win`이 출력되어, 각 Client에 자신의 결과가 출력된다.
- **Scene 재로드 시 Player가 유지된다 (문제 확인):** 매치 종료 3초 뒤 Scene이 다시 로드되자 `PlayerCameraController.LateUpdate`(96행)에서 `MissingReferenceException`(파괴된 `Camera`)이 발생했다. Main Camera(Scene 오브젝트)는 재로드로 파괴되었는데 Player와 그 안의 카메라 컨트롤러는 살아 있다는 뜻이다. 아래 미검증 항목에 적었던 "재로드 후 Player 유지" 추정이 사실로 확인되었다.
  - 카메라 오류의 책임 구분: 오류가 난 코드는 ClientCamera 쪽(`Camera.main`을 `Initialize`에서 한 번만 저장하고 파괴 여부를 확인하지 않음)이고, 오류를 일으킨 동작은 Ruler의 임시 재로드이다. 사용자가 카메라 담당 에이전트에게 전달하기로 했다.
  - SampleScene 한정 문제가 아니다. Player가 있는 동안 Scene을 로드하면 어느 Scene(ProtoField 포함)에서든 같은 문제가 생긴다.
  - 재시작 방식으로 바꾼 뒤에는 Scene을 로드하지 않으므로 이 오류가 더 이상 나지 않는다(아래 "재시작" 확인 시 콘솔 오류 0건).
- **대기 중 공격 차단:** Client 접속 전(Host 1/2 상태)에 Host가 공격하자 서버 콘솔에 `Attack ignored. Match state: WaitingForPlayers`가 출력되고 공격이 나가지 않았다.
- **재시작과 두 번째 매치:** 첫 매치 종료(Host 패배) 3초 뒤 `상태 변경: Ended -> InProgress` → `매치 시작` → `매치 재시작 (2/2)`가 출력되었다. 양쪽 로그 창에 시작과 결과가 출력되었고, 두 번째 매치에서 Client 1의 HP가 0이 되자 우승 Client 0으로 판정되어 Host에 `[Match Result] Win`이 출력되었다. Scene 재로드 없이 같은 Scene에서 매치가 반복되며, 콘솔 오류는 없었다.
  - 두 번째 매치에서 HP 0 판정이 다시 일어났으므로 `ResetRuntimeData()`로 HP가 되돌아간 것도 확인되었다.
  - **HP Bar:** 재시작 후 화면의 HP Bar가 최대값으로 돌아온다. HP 변경 이벤트로 갱신되는 기존 구조 그대로 동작하며, UI 코드 변경은 필요 없었다.
  - **종료 후 공격 차단:** 매치 종료 후 재시작 전까지(`Ended`, 3초) 공격이 막힌다. 대기 중 차단과 같은 검사 코드이다.
  - 로그 순서 참고: 서버에서 `matchState`를 쓰는 순간 `OnValueChanged`가 바로 실행되므로, `상태 변경`과 `매치 시작` 로그가 `RestartMatch`의 `매치 재시작 (2/2)` 로그보다 먼저 찍힌다. 동작에는 문제가 없다.
- **재시작 시 필드 아이템 복구:** Spawner가 생성한 Pickup이 Host와 Client 화면 모두에 보이고, 주우면 양쪽에서 사라지며, 재시작 로그 `[FieldItemSpawner] 처음 배치로 되돌렸습니다. (2개)`가 출력된다. 재시작 후 범위 밖에서는 Pickup이 활성화되지 않는다(`PlayerInteraction` 수정 확인). 재시작 후 범위 안에서 다시 주울 수 있다. 상세는 `FieldItemSpawner.md`.
- **재시작 시 무기 초기화:** 재시작 후 양쪽 Player가 맨손으로 돌아간다.
- **3번째 접속 차단:** 3번째 Client의 접속이 거부된다. (당시에는 Ruler가 승인했다. 지금은 `ConnectionApprover`가 맡는다.)
- **매치 중 Client 이탈:** Client가 나가면 Host에 `Win`이 출력된다.
- **Host 이탈:** Host가 나가면 Client에 결과가 출력된다. Host 프로세스를 강제로 끈 경우에는 Transport 시간 초과(약 30초) 뒤에 출력된다.
- **종료 중 이탈 후 재시작:** `Ended` 동안 한쪽이 나가면 재시작 시 `WaitingForPlayers`로 돌아가고, 다시 들어온 Player로 매치가 시작된다.
- **다시 접속한 Client의 필드 배치:** 다시 들어온 Client가 현재 Pickup 배치를 받는다(`FieldItemSpawner.md`).

위 항목은 모두 Ruler를 ProtoField로 옮기기 전(SampleScene)에 확인한 것이다.

입장 Scene → ProtoField 흐름에서 사용자가 확인했다(`EntrySystem.md`).

- **함께 입장 후 매치 시작:** Title에서 기다리던 Client와 함께 입장하면 `준비 완료 (1/2)` → `(2/2)`가 출력되고 매치가 시작된다. Host의 Player가 `PlayerSpawner`로 생성되어도 대기 목록 또는 바로 등록으로 누락 없이 등록된다.
- **늦게 참가 후 매치 시작:** Host가 먼저 ProtoField에 들어간 뒤 Client가 참가해도 매치가 시작된다.
- **3번째 접속 거부:** `ConnectionApprover`가 3번째 접속을 거부하고 `The room is full.`이 표시된다.

- **ProtoField에서의 판정과 재시작:** HP 0 승패, 재시작 시 HP·무기·필드 아이템 복구가 SampleScene 때와 같이 동작한다.
- **재시작 시 위치 초기화:** 재시작 후 두 Player가 미끄러지지 않고 `SpawnPoint_1`/`SpawnPoint_2`로 바로 이동한다.
- **나가기 후 Host 이탈 처리:** Host가 메뉴로 나가면 Client에 `Win (상대 이탈)`이 바로 출력되고(30초 시간 초과 없음) 3초 뒤 Title로 돌아간다. 나간 Host 쪽에는 결과가 출력되지 않는다.

---

# 미검증 항목

아래는 컴파일까지만 확인했고, Play 모드(Host + Client)에서 동작을 확인하지 않았다. 확인되면 이 섹션에서 지우거나 "확인된 사항"으로 옮긴다.

- **라운드와 매치 종료 (2026-12-29): Play 모드 확인됨 (2026-12-30, 사용자).** Room → 입장 → 라운드 진행·점수 → 최종 결과 → 결과 화면(Restart 투표, Room 복귀, Title) → 매치 중 이탈 시 둘 다 Title까지 확인. 카운트다운 잠금, 라운드 시간, 필드 무기·아이템 등장도 함께 확인됨. 남은 미확인: 매치 중 세 번째 접속 거절(`The match has already started.`).
- **카운트다운 시작 시 초기화와 움직임 잠금 (2026-12-26):** 초기화는 컴파일 오류 0건, Play 미확인. 첫 판 카운트다운 때 두 Player가 스폰 위치·방향으로 옮겨지고, 대기 중에 주운 무기가 맨손으로 돌아가는지 확인한다. 움직임 잠금은 Player 담당 처리 후 확인한다(`claude/MatchActionLockRequest.md`).
- **라운드 시간과 카운트다운 (2026-12-26):** 컴파일 오류 0건. Play 모드에서는 확인하지 않았다. 확인할 것: 카운트다운 3초 동안 공격이 막히는지, 120초 뒤 HP 비교로 끝나는지(무승부 포함), 재시작 후 다시 카운트다운부터 시작하는지, 카운트다운 중 Client가 나가면 대기로 돌아가는지. 시간 UI는 UI 담당 작업 전이라 콘솔 로그로 확인한다.
- **필드 무기 주기 생성과 매치 상태 (2026-12-26):** 컴파일 오류 0건, Play 미확인. 카운트다운 동안 필드가 비어 있고 `InProgress` 30초 뒤 무기가 나오는지, 재시작 때 필드가 비고 스케줄러가 처음부터 다시 도는지 확인한다(`FieldItemSpawner.md`의 "미검증 항목").
- **재시작 직전 공격:** 재시작 직전에 시작한 공격의 트래킹이 재시작 후까지 이어지면, 새 매치 시작 직후 피해가 들어갈 수 있다. 확률이 낮아 처리하지 않았다.
- HP 구독 해제 없음: `RegisterHealthChanged`가 해제 함수를 제공하지 않아 Ruler가 람다로 구독하고 해제하지 않는다. 재시작 방식에서는 Ruler와 Player가 함께 유지되므로 문제가 없다. Player가 Ruler보다 오래 살아남는 경우(Scene 전환)에 대비해 `OnPlayerHealthChanged` 첫 줄에서 `this == null`(파괴됨)이면 무시한다. 근본 해결은 `IMatchPlayer`(`Player`)에 구독 해제 함수를 추가하고 Ruler가 `OnNetworkDespawn`에서 해제하는 것이다.
- 종료 직전 공격: 매치 종료 직전에 시작한 공격은 트래킹이 끝까지 진행되어 HP가 줄 수 있다. 종료 후라 결과에는 영향이 없다.
- Host 이탈 참고 (Client에 결과가 출력되는 것은 "확인된 사항"으로 옮김): `UnityTransport`의 `Disconnect Timeout MS`가 30000(30초)이라, Host 프로세스가 바로 꺼지면 Client는 30초 뒤에야 끊김을 안다. NGO 2.14 소스 기준으로는 아래와 같다.
  - Host가 정상 종료(Shutdown)하면 서버가 종료 메시지를 보내 Client 콜백이 바로 온다.
  - Host 프로세스가 강제로 꺼져 종료 메시지를 못 보내면, Client는 Transport 시간 초과(UTP 기본 약 30초) 뒤에야 끊김을 알고 결과를 출력한다.
  - 콜백은 Client의 Ruler Despawn보다 먼저 온다. `GameClient`가 자체 상태로 판정하므로 순서가 바뀌어도 영향이 없다.
- 결과를 이미 받았으면 Host 이탈 결과는 다시 출력되지 않는다(코드 확인).
- **Scene 전환 시 싱글톤 교체 순서 (재시작 방식에서는 해당 없음):** `GameClient`와 `GameMatchRuler`는 `Awake`에서 기존 `Instance`가 있으면 아무것도 하지 않는다. 새 Scene의 `Awake`가 이전 Scene 오브젝트의 `OnDestroy`보다 먼저 실행되면, 새 인스턴스가 등록되지 않고 이전 인스턴스가 `Instance`를 비워 싱글톤이 없어진다. 나중에 Scene 전환(예: SampleScene → ProtoField를 접속 상태로 이동)을 도입하면 확인한다. Title에는 `GameClient`와 Ruler가 없으므로 Title → ProtoField 입장에서는 교체할 이전 인스턴스가 없다.
- `InProgress` 알림 시점에 `GameClient`가 없으면 `NotifyMatchStarted`가 생략되고(경고 로그), 그 Client에서는 Host 이탈 판정이 동작하지 않는다.
- **Client 자신의 연결 끊김도 Win으로 보인다:** Client의 네트워크가 끊겨도 같은 콜백이 오므로 `Win (상대 이탈)`이 출력되고, 3초 뒤 Title로 돌아간다. 지금은 두 경우를 확실히 구분할 방법이 없다. 메뉴로 직접 나간 경우는 `SessionExit.IsLeaving`으로 제외한다(나가기 작업, 확인됨).
- Host 쪽 결과: Host가 직접 나갈 때 Host 화면에는 결과가 출력되지 않는다(Shutdown 중에는 처리하지 않음).


---

# 남은 작업 (다른 에이전트용)

## 결과 UI 표시 (데이터 준비됨, 화면은 UI 담당)

- **데이터 (2026-12-24, 매치 담당):** 결과 출력은 `GameClient.ShowMatchResult(MatchResultInfo)` 한곳에 모여 있다. 일반 결과(`NotifyMatchResult`, 우승자 없음 포함)와 Host 이탈 결과가 모두 여기를 거치며, 로그를 남긴 뒤 `MatchResultReceived`를 발행한다. 매치 시작에는 `MatchStarted`, Host 이탈 후 귀환에는 `ReturningToTitle(초)`를 발행한다. Ruler는 수정하지 않았다.
- **UI 연결 안내:** `claude/MatchResultUIRequest.md`(이벤트 표, 흐름별 이벤트 순서, 구독 예, 주의점). UI는 `GameClient.Instance`로 구독하면 된다.
- **이벤트 방식으로 한 이유:** 메뉴(`MenuUI`)와 같은 방식으로, `GameClient`는 결과 UI의 모양이나 존재를 몰라도 된다. 결과 UI가 아직 없어도 구독자가 없을 뿐 동작은 같다. 이전 안("GameClient → UIManager로 전달")보다 UI 쪽이 필드를 늘리지 않아도 된다.
- **참고:** 이전 프로토타입의 결과 표시 `GameOverUITest`(`Canvas/Result`)는 UI 리팩토링 때 지웠다(사용자 결정, 2026-12-24, `UISystem.md`). 결과 UI는 `ClientUI` Prefab 안에 새로 만드는 것을 권장한다. 결과는 매치 도중에만 오므로 UIManager 초기화 전에 결과가 오는 경우는 생각하지 않아도 된다.

## 3번째 접속 차단 (완료)

- Virtual Player를 늘려 3인 접속을 시험할 수 있게 되었고, 3번째 Player가 들어와 줍기와 공격까지 되는 것이 확인되어 구현했다(사용자 결정). 흐름은 "0. 접속 승인", 이유는 설계 결정 "3번째 접속은 접속 단계에서 막는다"를 참고한다.
- **ConnectionApprover로 이동:** 입장 시스템 작업에서 승인 처리를 Ruler에서 `ConnectionApprover`(Title의 `NetworkManager` 오브젝트)로 옮겼다. 거부 사유는 `"Room is full"`로 바뀌었다(`EntrySystem.md`).
- **남은 것:** 거부 사유를 접속 화면(UI)에 표시할지는 UI 작업에서 정한다. 지금은 Title의 상태 텍스트와 로그로만 보인다.
- **승인 설정 위치:** 승인은 이제 Title의 `NetworkManager` 오브젝트에서 한다. Ruler를 어느 Scene에 두든 Ruler 쪽에서 설정할 것은 없다. 그 NetworkManager의 `Connection Approval`이 꺼져 있으면 인원 제한이 적용되지 않는다(`ConnectionApprover`가 경고 로그를 남김).

## 매치 종료 후 동작

- **현재:** **재시작**으로 구현했고, 두 번째 매치까지 동작을 확인했다(사용자 결정, Scene 재로드 없음). 흐름은 "3-1. 재시작"을 참고한다. 이전의 임시 Scene 재로드는 제거했다. 나중에 종료 방식을 바꿀 때 다시 정한다.
- **위치 초기화 (완료, 사용자 결정 "위치만 초기화, 방향은 카메라 담당에게 요청"):** `RestartMatch`의 HP·무기 초기화와 같은 반복에서 `PlayerSpawner.MoveToSpawnPoint(clientId)`를 호출한다("3-1. 재시작"). Spawner가 Rigidbody 속도를 0으로 만들고 `NetworkTransform.Teleport`로 옮긴다(`EntrySystem.md`). ProtoField에서 확인되었다("확인된 사항").
  - **몸 방향 (2026-12-24, Play 모드 미확인):** 카메라 담당의 `ServerResetYaw`를 `MoveToSpawnPoint`에서 호출하도록 연결했다("3-1. 재시작"의 "되돌리는 것").
- **장착 무기 초기화 (무기 작업 요청, 완료):** 무기 쪽 `PlayerWeaponHolder.ResetToDefault()`를 `RestartMatch`에서 HP 초기화와 같은 단계에 호출하도록 연결했다("3-1. 재시작"). Play 모드(SampleScene)에서 확인되었다("확인된 사항").
- **필드 무기(Pickup) 복구 (무기 작업 요청, 완료):** 사용자 결정으로 별도 Spawner(`FieldItemSpawner`, 서버 쪽 Object Pool)를 만들어 맡겼다. SampleScene의 두 Pickup은 Spawner의 생성 마커로 바꿨고, 재시작 시 Ruler가 `ResetAll()`을 호출한다. 주운 Pickup은 파괴하지 않고 Pool로 반납된다. 이에 따라 `WeaponPickup`(반납 처리)과 `PlayerInteraction`(꺼진 대상을 후보에서 제외)도 함께 수정했다. 상세는 `FieldItemSpawner.md`, `InteractionSystem.md`를 참고한다. Play 모드에서 확인되었다("확인된 사항").
  - **(2026-12-26) 주기 생성:** ProtoField는 시작 배치를 없애고 `FieldItemSpawnScheduler`가 `InProgress` 동안 무기를 내도록 바꿨다(씬 담당, 사용자 요청). Ruler 쪽 연결(`ResetAll` 호출)은 그대로이다.
- **Scene 전환 (완료, 입장 시스템):** 입장 Scene(당시 ProtoTitle, 현재 Title)에서 방을 만들거나 방 코드로 접속한 뒤 ProtoField로 이동한다. Title에서는 Player를 만들지 않고, ProtoField의 `PlayerSpawner`가 Player를 생성한다(사용자 결정). Player가 Scene 전환을 넘어가지 않으므로 Player 유지 문제(카메라, Ruler 재등록, UI, 싱글톤)가 생기지 않는다. 상세는 `EntrySystem.md`를 참고한다. 함께 입장과 늦게 참가 모두 매치가 시작되는 것을 Play 모드에서 확인했다.
- **매치 시작 연출 (처리함, 2026-12-26):** 매 판 시작 전 3초 카운트다운을 추가했다("3-2. 라운드 시간과 카운트다운"). 화면 표시는 UI 담당(`claude/MatchTimerUIRequest.md`).
- **나가기 (완료, Play 확인됨):** 메뉴의 `LEAVE MATCH`/`QUIT GAME`과 Host 이탈 후 자동 귀환은 `SessionExit`가 맡는다. Ruler는 수정하지 않았다(`EntrySystem.md`의 "9. 나가기 / 게임 종료").
- **다른 선택지 (나중에 바꿀 때 참고):**
  - 세션 종료: Shutdown 후 접속 화면으로 돌아간다. Player도 사라지므로 재로드 문제가 생기지 않는다. `SessionExit.LeaveToTitle()`을 쓸 수 있다.
  - 재로드 유지: 카메라 쪽 수정, Player 재등록, HP 재초기화, 싱글톤 교체 순서 확인이 모두 필요하다.

---

# 확장 시 고려사항

아래는 현재 구현에 포함되지 않으며, 필요해질 때 별도 작업으로 검토한다.

- **이동 제한 (2026-12-26 갱신):** 카운트다운 중에만 이동, 점프, 몸 회전, 상호작용을 막는다(사용자 결정, Player 담당 요청 중). 대기·종료 중에는 막지 않는다. 막는 때를 늘리려면 Ruler의 `IsActionLocked`만 바꾸면 된다(Player 쪽은 다시 고치지 않는다).
- **공격 Client 측 차단:** 지금은 Client가 공격 RPC를 보내고 서버가 무시한다. RPC 자체를 줄이려면 Client 쪽에서도 상태를 확인할 수 있지만, 1:1 규모에서는 필요 없다.
- **스폰 위치:** ProtoField에서는 `PlayerSpawner`가 Player를 SpawnPoint에 생성한다(`EntrySystem.md`). 재시작 시에도 `MoveToSpawnPoint`로 같은 SpawnPoint 위치와 방향으로 되돌린다(위 "남은 작업"의 위치 초기화).
- **Ruler가 있는 Scene:** Ruler는 ProtoField에 배치되어 있다. SampleScene에는 Ruler가 없으며, Player가 `GameMatchRuler not found in scene. Skip match registration.` 경고 로그를 남기고 진행한다. 동작에는 문제가 없어 이 로그는 의도적으로 남겨 둔다(사용자 결정).
- **여러 라운드 방식 — 구현함 (2026-12-29):** "3-3. 라운드와 매치 종료". 아래 "개발 방향"은 당시 메모로 남긴다(규칙 표는 3-3에서 모두 정해졌다. 무기·필드 아이템은 판마다 되돌린다).
- **결과 화면 중 이동 (2026-12-29, 사용자 결정):** `MatchOver` 동안 `IsActionLocked`가 true(카운트다운과 같은 잠금). 라운드 사이(`Ended`)에는 공격만 막히고 이동은 된다. 커서는 Player 담당(`claude/ResultScreenCursorRequest.md`).

## 여러 라운드 방식 개발 방향 (2026-12-26 메모, 2026-12-29 구현됨)

구현 전에 남긴 메모이다. 실제 구현은 "3-3".

### 왜 커지는가

지금은 "판 = 매치"라 `Ended` 하나로 처리한다. 여러 라운드에서는 판(라운드)과 매치가 다른 단위가 되어 상태, 동기화 데이터, 규칙, UI가 모두 두 겹이 된다.

### 먼저 정할 규칙 (사용자 결정 필요)

| # | 규칙 | 정할 내용 (선택지 예) |
|---|---|---|
| 1 | 승리 조건 | 몇 승이면 매치 승리인가 (예: 2승 = 3판 2선승) |
| 2 | 무승부 판 | 시간 종료 때 HP가 같으면: 아무도 점수 없음 / 판 다시 하기 / 둘 다 1점 |
| 3 | 최대 판 수 | 무승부가 이어질 때 몇 판에서 멈추고, 그때 결과를 어떻게 정하는가 (점수 많은 쪽 / 무승부) |
| 4 | 판 사이 초기화 | HP·위치·몸 방향은 되돌린다. 무기와 필드 아이템(Pickup)도 되돌리는가 |
| 5 | 매치 중 이탈 | 점수와 관계없이 남은 쪽이 바로 최종 승리하는가 |
| 6 | 판 사이 대기 시간 | 라운드 결과 표시 시간(지금 `restartDelay` 3초)과 최종 결과 표시 시간을 따로 두는가 |
| 7 | 매치가 끝난 뒤 | 바로 새 매치(0:0) / Title로 이동 / 다시 하기를 묻기 |
| 8 | 늦게 들어온 Player | 매치 중에는 참가를 막는다(지금 규칙: 대기 상태에서만 등록). 상대가 나가 대기로 돌아가면 점수를 0:0으로 되돌린다 |

### 개발 순서 (권장)

1. **규칙 확정:** 위 표를 정한다.
2. **점수 동기화 (Ruler):** Player별 라운드 승리 수와 현재 판 번호를 NetworkVariable로 공개한다. ClientId는 0, 1로 정해져 있지 않으므로 자리 기준(예: `PlayerSpawner`의 스폰 위치 번호)으로 점수를 묶는다.
3. **상태 분리 (Ruler):** 라운드 종료와 매치 종료를 나눈다. `MatchState`에 값을 뒤에 붙인다(예: `RoundEnded`). `EndMatch` 뒤에서 "승리 조건을 채웠는가"로 분기해, 아니면 라운드 초기화 → 카운트다운, 맞으면 매치 종료로 간다.
4. **결과 전달 (GameClient):** 라운드 결과와 최종 결과를 나눈다. `MatchResultInfo`에 "라운드인지 최종인지", 점수, 판 번호를 넣거나 이벤트를 나눈다(예: `RoundResultReceived`, `MatchResultReceived`).
5. **UI 요청 문서:** 라운드 번호와 점수 표시(예: ●●○), 짧은 라운드 결과, 큰 최종 결과를 새 요청 문서로 넘긴다(이벤트 → 데이터 → 구독할 곳 방식).

### 지금 구조에서 그대로 쓰는 것

- **판 초기화:** `RestartMatch`(HP/MP, 무기, 위치, 필드 아이템)를 라운드 사이 초기화로 쓴다. 규칙 4에 따라 무기·필드 아이템 초기화만 켜고 끈다.
- **카운트다운과 120초:** "3-2. 라운드 시간과 카운트다운"을 라운드마다 그대로 쓴다.
- **바뀌는 곳:** Ruler의 판이 끝난 뒤 부분(`EndMatch` → `RestartAfterDelay`/`RestartMatch`), `GameClient`의 결과 전달, `MatchResultInfo`, UI. Player, 무기, 입장 코드는 바뀌지 않는다.
- **Ruler의 Player 참조 (해결, 리팩토링):** 이전에는 `DummyPlayer` 구체 클래스를 직접 참조했다. 지금은 `IMatchPlayer` 인터페이스만 참조하고, Test namespace 참조도 없다.
- **HP 구독 해제:** `IMatchPlayer.RegisterHealthChanged`에 해제 함수가 없는 점은 그대로이다("미검증 항목"). 리팩토링 3단계에서 "외부 코드용 인터페이스는 필요해질 때 만든다"고 정했으므로(사용자 결정, `claude/PlayerRefactor.md`), Player가 Ruler보다 오래 남는 흐름이 생기면 그때 해제 함수를 넣는다.
- **필드 무기 주기 생성 (2026-12-26):** `FieldItemSpawnScheduler`는 `InProgress`마다 처음부터 다시 돈다. 라운드를 묶을 때 판 사이에 SpawnPoint를 이어 갈지 정한다(지금은 판마다 0).
