# MatchResultUIRequest

> 이 문서는 매치/입장 담당(Claude)이 UI 담당에게 보내는 **결과 UI 연결 안내**이다.
> 매치 결과 화면과 "Title로 돌아갑니다" 안내를 만들 때 쓸 데이터를 정리한다.
> UI 담당이 스크립트(.cs)를 읽지 않아도 되도록, "어떤 일이 일어나면 어떤 데이터가 어디서 오는지"만 적는다.
> 판정 흐름은 `GameMatchRuler.md`, Host 이탈 후 귀환은 `EntrySystem.md`의 "9. 나가기 / 게임 종료"에 있다.

---

# 요청 요약

| 항목 | 내용 |
|---|---|
| 요청 | 매치 결과 화면(승리 / 패배 / 우승자 없음)과 Host 이탈 시 귀환 안내 디자인 |
| 대상 Scene | `ProtoField` (매치가 진행되는 Scene). UI는 `ClientUI` Prefab 안에 두는 것을 권장한다(`UISystem.md`) |
| 데이터 | **준비됨 (2026-12-24).** `GameClient`가 이벤트를 발행한다. UI는 구독만 하면 된다 |
| 지금 표시 | 콘솔 로그만 있다(`[Match Result] Win` 등). 화면에 보이는 것은 없다 |
| 추가로 필요한 데이터 | 아래 "UI 담당 → 매치 담당 요청"에 적는다 |
| **처리 상태** | **처리함 (2026-12-24, UI 담당, 컴파일 오류 0건, Play 미확인).** 아래 "처리 결과" |
| **추가 (2026-12-26)** | 라운드 시간과 카운트다운이 생겼다. `Reason`에 `TimeUp`이 추가되고, 재시작 순서가 결과 → `CountdownStarted` → `MatchStarted`로 바뀌었다. 상세와 요청은 `claude/MatchTimerUIRequest.md`. **처리함 (2026-12-26, UI 담당):** `MatchResultUI`가 `CountdownStarted`에서 결과 화면을 닫고, `TimeUp`이면 아랫줄 `TIME UP`, 시간 종료 무승부는 `DRAW`로 표시한다 |

---

# 처리 결과 (UI 담당, 2026-12-24)

- **위치:** `ClientUI` Prefab에 `ResultCanvas`를 추가했다(Sort Order 5: HUD 위, 메뉴 아래. 클릭을 받지 않음). Prefab이라 ProtoField와 SampleScene에 함께 들어갔다.
- **스크립트:** `MatchResultUI`(`Assets/Scripts/UI/Claude/`)가 `GameClient.Instance`의 세 이벤트를 `Start`에서 구독하고 `OnDestroy`에서 해제한다. `GameClient`는 고치지 않았다.
- **표시:** 화면 가운데 띠에 결과를 띄운다. 디자인은 초안이며 나중에 모양만 바꾼다(사용자 결정).

| 받은 것 | 화면 |
|---|---|
| `MatchResultReceived(Win/Lose/NoWinner, Normal)` | `VICTORY`(청록) / `DEFEAT`(주황) / `NO CONTEST`(흰색) |
| `MatchResultReceived(…, OpponentLeft)` | 위 결과 + `CONNECTION TO HOST LOST` (요청서 "주의할 점"대로 두 경우 모두 맞는 문구) |
| `ReturningToTitle(seconds)` | `Returning to title in 3` → 2 → 1 (실제 시간 기준). 결과 없이 이것만 오면 `CONNECTION TO HOST LOST`와 카운트다운만 |
| `MatchStarted` | 결과 화면을 닫는다 |

- Client가 나가 Host 화면에 `VICTORY`가 뜬 경우, 다음 상대가 들어와 `MatchStarted`가 올 때까지 결과가 남는다. "상대 대기 중" 표시는 지금은 요청하지 않았다.
- 결과 화면 중 입력 차단은 하지 않았다.
- 상세 배치와 필드는 `UISystem.md`의 "매치 결과 화면".

---

# 이벤트와 데이터 (연결 안내)

모두 `GameClient.Instance`(Scene 싱글톤, `Assets/Scripts/GameSystem/Claude/Client/GameClient.cs`)에서 구독한다. 로컬 Client 기준이며, Host도 Client로서 같은 이벤트를 받는다.

| 이벤트 | 언제 | 넘어오는 데이터 | UI가 할 일 (예) |
|---|---|---|---|
| `MatchStarted` | 매치가 시작될 때, **재시작될 때마다** | 없음 | 결과 화면을 닫는다 |
| `MatchResultReceived` | 결과가 나왔을 때 | `MatchResultInfo` (아래) | 결과 화면을 연다 |
| `ReturningToTitle` | Host와 연결이 끊겨 Title로 돌아가기 시작할 때 | `float` 남은 시간(초, 기본 3) | "Returning to title in 3s" 같은 안내와 카운트다운 |

## `MatchResultInfo` (`Assets/Scripts/GameSystem/Claude/MatchResultInfo.cs`)

| 필드 | 값 | 뜻 |
|---|---|---|
| `Outcome` | `Win` / `Lose` / `NoWinner` | 로컬 Player 기준 결과. `NoWinner`는 상대를 찾지 못한 드문 경우이다 |
| `Reason` | `Normal` / `OpponentLeft` / `TimeUp` | `Normal`: 서버(Ruler)가 판정한 결과(HP 0, Client 이탈 포함). `OpponentLeft`: Host가 나가 Client가 스스로 판정한 결과. `TimeUp`(2026-12-26): 라운드 시간 종료, HP 비교 결과. HP가 같으면 `Outcome`은 `NoWinner`(무승부) |

## 구독 예

```csharp
private void Start()
{
    var client = GameClient.Instance;
    if (client == null) return;
    client.MatchStarted += HideResult;
    client.MatchResultReceived += ShowResult;   // void ShowResult(MatchResultInfo info)
    client.ReturningToTitle += ShowReturning;   // void ShowReturning(float seconds)
}

private void OnDestroy()
{
    var client = GameClient.Instance;
    if (client == null) return;
    client.MatchStarted -= HideResult;
    client.MatchResultReceived -= ShowResult;
    client.ReturningToTitle -= ShowReturning;
}
```

- `GameClient.Instance`는 `Awake`에서 정해진다. UI 쪽은 `Start` 이후에 구독하면 된다.
- 구독 해제(`OnDestroy`)는 UI가 맡는다. `GameClient`와 UI는 같은 Scene에서 함께 사라진다.

---

# 흐름별로 오는 순서

| 상황 | 이벤트 순서 | 비고 |
|---|---|---|
| HP 0으로 매치 종료 | `MatchResultReceived(Win 또는 Lose, Normal)` → (3초 뒤 Ruler 재시작) → `CountdownStarted` → (3초) → `MatchStarted` | 2026-12-26부터 카운트다운이 끼어든다. 결과 화면은 `CountdownStarted`에서 닫는 것을 권장한다(`claude/MatchTimerUIRequest.md`) |
| 매치 중 Client가 나감 (Host 화면) | `MatchResultReceived(Win, Normal)` → 상대가 없어 대기 상태로 돌아간다(`MatchStarted`는 다음 상대가 들어와야 온다) | Ruler는 이탈 이유를 보내지 않아 `Normal`로 온다. 결과 화면을 "상대 대기 중"으로 바꾸고 싶으면 요청란에 적는다 |
| 매치 중 Host가 나감 (Client 화면) | `MatchResultReceived(Win, OpponentLeft)` → `ReturningToTitle(3)` → 3초 뒤 Title로 이동 | **3초 안에 Scene이 바뀐다.** 결과와 안내를 한 화면에 같이 보여 주는 것을 권장한다 |
| 대기 중 Host가 나감 (Client 화면) | `ReturningToTitle(3)`만 온다 | 매치 전이라 결과가 없다 |
| 내가 메뉴로 나감 | 아무것도 오지 않는다 | 바로 Title로 이동한다 |

---

# 주의할 점

- **Client 자신의 네트워크가 끊긴 경우도 `Win, OpponentLeft`로 온다.** 지금은 Host 이탈과 구분할 수 없는 알려진 한계이다(`GameMatchRuler.md`). 문구를 "Opponent left"처럼 단정하기보다 "Connection to host lost"처럼 두 경우 모두 맞는 문구를 고르는 것도 방법이다.
- `MatchStarted`는 Host 이탈 판정의 시작점이기도 하다. UI가 이 이벤트를 받는다고 해서 다른 동작이 바뀌지는 않는다.
- 결과 화면이 떠 있는 동안 게임 입력을 막을지(커서 해제 등)는 UI만의 일이 아니다. 필요하면 요청란에 적어 주면 Player·카메라 담당과 맞춘다(게임 내 메뉴의 `OpenStateChanged`와 같은 방식 검토).
- 문구는 영어만 쓴다(한글 TMP 폰트 없음, `UISystem.md`).
- 이 이벤트들은 SampleScene에서는 오지 않는다(Ruler가 없다). Host 이탈 귀환(`ReturningToTitle`)만 SampleScene에서도 온다.

---

# UI 담당 → 매치 담당 요청

UI 작업 중 연결점이 더 필요하면 여기에 적는다. 매치 담당이 처리한 뒤 결과를 적는다.

| 요청 | 상태 |
|---|---|
| (없음. 이번 작업에서 새로 필요한 데이터는 없었다) | - |
