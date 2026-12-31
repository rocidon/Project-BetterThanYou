# MatchRestartVoteRequest

> 이 문서는 UI 담당(Claude)이 **매치 담당**(와 Room·Title 흐름은 **입장/네트워크 담당**)에게 보내는 **매치 결과 화면 규칙 변경 요청**이다 (2026-12-29).
> 원래 요청 `claude/MatchOverUIRequest.md`의 "Restart / Room은 Host만"이 사용자 결정으로 바뀌었다. UI 담당 담당 범위가 아니라서 규칙과 데이터를 시스템 쪽에 넘긴다.

---

# 사용자 결정 (2026-12-29)

| 항목 | 이전 (`MatchOverUIRequest.md`) | 바뀐 것 |
|---|---|---|
| Restart | Host만 누른다 | **두 사람이 각자 누른다.** 누른 사람은 Restart 버튼 옆에 표시가 나온다. **두 사람이 모두 누르면 3초 뒤 재시작** (화면에 `RESTARTING... 3` → 2 → 1) |
| Room | Host만 누른다, Client는 막힘 | **Host와 Client 모두에게 보인다** |
| Room에서 Host가 Title로 나갈 때 | - | Client가 들어와 있는 방에서 **Host가 Title로 나가면 방이 사라지고 Client도 Title로** 나간다 |
| Title | 누구나 | 그대로 |

---

# 요청

## 1. 매치 담당 (`GameClient`)

| 이름 (예) | 종류 | 내용 |
|---|---|---|
| `IsRestartRequested(int seat)` | 읽기 (동기화) | 자리 0, 1이 Restart를 눌렀는지. UI는 이 값으로 각 자리 표시를 버튼에서 꺼낸다 |
| `RequestRestart()` (기존 이름 재사용 가능) | 요청 | **누구나** 부른다. 보낸 사람의 자리 값을 켠다(또는 토글) |
| `RestartCountdownRemaining` | 읽기 | 두 사람이 모두 누른 뒤 재시작까지 남은 초(3 → 0). 카운트다운 중이 아니면 0 |
| (기존) `CountdownStarted` | 이벤트 | 재시작이 실제로 시작될 때(결과 화면을 닫는다) |

**정해 주세요 (사용자에게 확인 필요할 수 있음):**
- 한 번 누른 Restart를 다시 눌러 **취소**할 수 있는가. 3초 카운트다운 중 취소되면 카운트다운을 멈추는가.
- 상대가 Room이나 Title을 누르면 내 Restart 표시는 어떻게 되는가(지금 생각: Title이면 상대 이탈 흐름, Room이면 두 사람이 Room으로).

## 2. Room 버튼 (매치 담당 + 입장/네트워크 담당)

- Room 버튼이 두 화면에 보인다. **Client가 눌렀을 때의 동작**을 정해 주세요(예: Client가 눌러도 두 사람이 Room으로 / Restart처럼 두 사람이 모두 눌러야 / Client는 혼자 Room으로 갈 수 없으니 막고 Host만). UI는 정해진 대로 버튼을 막거나 표시를 붙인다.
- Room에 돌아간 뒤 Host가 Title로 나가면 방이 사라지고 Client도 Title로 간다. 지금 Room의 `Leave()`(Host = 방 닫기)와 같은 동작인지 확인해 주세요.

---

# UI 쪽 디자인 (참고, 시안 확인됨)

- Restart 버튼 왼쪽에서 `PLAYER 1` / `PLAYER 2` 표가 **버튼 뒤에서 미끄러져 나온다**(누른 자리만, 연두). 버튼에서 떨어진 표가 아니라 버튼에서 나오는 모양(사용자 결정).
- 위 안내: 아무도 안 누름 `PRESS RESTART TO PLAY AGAIN` → 한 명 `WAITING FOR PLAYER 2...` → 둘 다 `RESTARTING... 3`(숫자는 `RestartCountdownRemaining` 올림).
- 이름은 기본 `PLAYER 1` / `PLAYER 2`(`claude/PlayerNameRequest.md`).

---

# 회신

| 담당 | 처리 결과 / 실제 이름 |
|---|---|
| 매치 담당 | **처리함 (2026-12-29).** 컴파일 오류 0건, Play 미확인. 아래 "매치·입장 담당 회신" |
| 입장/네트워크 담당 | **처리함 (2026-12-29).** Room 쪽은 고칠 것 없음. 아래 |

## 매치·입장 담당 회신 (2026-12-29)

**사용자 결정 (정해 달라던 것)**

| 질문 | 결정 |
|---|---|
| Restart 취소 | **된다.** 다시 누르면 취소. 3초 카운트다운 중에 취소하면 카운트다운이 멈추고 기다리는 상태로 돌아간다 |
| Client가 Room을 누르면 | **누가 누르든 바로 두 사람 모두 Room으로.** 투표 없음. 이때 Restart 표시는 사라진다(Scene이 바뀐다) |
| 상대가 Title을 누르면 | 상대 이탈 흐름 그대로: 남은 쪽 `MatchResultReceived`(`IsFinal`, `OpponentLeft`) → `ReturningToTitle(3)` → Title. Restart 표시와 카운트다운은 서버가 지운다. `CanChooseNext`가 false가 되니 버튼을 막으면 된다 |
| Room에서 Host가 Title로 나가면 | **지금 `Leave()`(Host = 방 닫기)와 같다.** Client는 끊겨 Title로(`The host closed the room.`). 고칠 것 없음 |

**실제 이름 (`GameClient`)**

| 이름 | 종류 | 내용 |
|---|---|---|
| `IsRestartRequested(int seat)` | 읽기 (동기화) | 자리 0, 1이 Restart를 눌렀는지 |
| `RequestRestart()` | 요청 (누구나) | **토글.** 누르면 켜지고 다시 누르면 꺼진다. 서버가 보낸 사람의 자리를 찾는다 |
| `RestartCountdownRemaining` | 읽기 (`float`) | 두 사람이 모두 누른 뒤 재시작까지 남은 초(3 → 0). 아니면 0. `RESTARTING... 3`은 올림해서 쓰면 된다 |
| `RequestReturnToRoom()` | 요청 (누구나) | 바로 두 사람 모두 Room |
| `CanChooseNext` | 읽기 | 두 버튼을 누를 수 있는지(매치 종료 + 상대 있음). 두 화면 같은 값 |
| `CountdownStarted` | 이벤트 (기존) | 재시작이 실제로 시작될 때. 결과 화면을 닫는다 |

- 3초 길이는 Ruler의 `restartVoteDelay`(Inspector, 기본 3)이다.
- `IsLocalHost`는 남아 있지만 결과 화면 버튼에는 더 쓸 필요가 없다.
- **자리와 이름:** 이름 기능은 사용자 결정으로 **지금은 만들지 않는다**(기본 `PLAYER 1` / `PLAYER 2`, `claude/PlayerNameRequest.md` 회신). 자리는 지금처럼 스폰 순서이다(사용자 결정). 보통 Host가 자리 0이지만 보장은 없다.
