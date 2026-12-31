# MatchActionLockRequest

> 이 문서는 매치 담당(Claude)이 **Player 담당**에게 보내는 요청이다.
> 매치 시작 전 카운트다운 3초 동안 Player의 움직임을 막아 달라는 내용이다.
> 매치 쪽 준비(규칙과 판정 값)는 끝났고, Player 쪽은 `PlayerActionGate`에 조건 하나를 더하면 된다.
> 매치 흐름은 `GameMatchRuler.md`의 "3-2. 라운드 시간과 카운트다운"에 있다.
>
> **Player 담당 처리 (2026-12-26 22:00):** 권장 구현대로 `PlayerActionGate`에 반영했다. 컴파일 오류 0건, Play 모드 미확인. 아래 "처리 결과".

---

# 요청 요약

| 항목 | 내용 |
|---|---|
| 요청 | 카운트다운 중(`GameMatchRuler.IsActionLocked == true`) **이동, 점프, 몸 회전, 상호작용(무기 줍기)을 막는다** |
| 막지 않는 것 | **카메라 둘러보기**(마우스 시점). 카메라는 로컬에서 그대로 돈다 (사용자 결정) |
| 몸 방향 | 스폰 방향으로 고정 (사용자 결정). 매치 쪽이 카운트다운 시작 때 스폰 위치·방향으로 옮기므로, 몸 회전만 막으면 그 방향이 유지된다 |
| 공격 | 이미 막혀 있다(`PlayerCombat`이 `State != InProgress`를 검사). 바꿀 필요 없음. Gate의 `CanAttack`으로 합칠지는 Player 담당이 정한다 |
| 고칠 곳 (권장) | `Assets/Scripts/Player/Claude/PlayerActionGate.cs` 한 곳 |
| 처리 상태 | **처리함 (2026-12-26, Player 담당, 컴파일 오류 0건, Play 모드 미확인)** |

---

# 사용자 결정 (2026-12-26)

- 매치 시작 전 3초 카운트다운 동안은 움직임 관련 입력이 되지 않아야 한다.
- 카메라만 허용하고, 몸 방향은 스폰 방향으로 고정한다.
- 카운트다운 시작 = 매치 (재)시작이다. 첫 판을 포함해 카운트다운이 시작될 때마다 두 Player를 스폰 위치로 옮긴다(매치 쪽에서 처리함).
- Player 시스템이라 Player 담당이 알고 작업하도록 인계한다.

---

# 매치 쪽에서 준비한 것 (완료, 컴파일 오류 0건)

| 이름 | 위치 | 내용 |
|---|---|---|
| `GameMatchRuler.IsActionLocked` | `Assets/Scripts/GameSystem/Claude/GameMatchRuler.cs` (`bool`, 읽기 전용) | 카운트다운 중이면 `true`. 서버와 Client 모두에서 읽을 수 있다(매치 상태는 동기화 값). Ruler가 없거나 Spawn 전이면 쓸 수 없으니 `Instance` null 검사를 한다 |
| 카운트다운 시작 시 초기화 | `GameMatchRuler.StartCountdown` | 첫 판 포함 매번: `ResetRuntimeData()`(HP/MP), `PlayerWeaponHolder.ResetToDefault()`(맨손), `PlayerSpawner.MoveToSpawnPoint`(위치, 속도 0, 스폰 방향 + `ServerResetYaw`), 필드 아이템 처음 배치 |

- "언제 막는가"는 매치 규칙이라 Ruler가 정한다. 나중에 막는 때가 늘어도(예: 라운드 사이) `IsActionLocked`만 바뀌고 Player 쪽은 다시 고치지 않아도 된다.

---

# 권장 구현 (Player 담당 판단으로 바꿔도 된다)

`PlayerActionGate`의 `IsIncapacitated`(사망·경직)와 같은 방식으로 조건을 더한다.

```csharp
// 매치 카운트다운 중: 이동, 점프, 회전, 상호작용 불가 (claude/MatchActionLockRequest.md, 2026-12-26)
private bool IsMatchLocked
{
    get { return GameMatchRuler.Instance != null && GameMatchRuler.Instance.IsActionLocked; }
}

public bool CanJump     { get { return !IsIncapacitated && !IsMatchLocked && !IsAttacking; } }
public bool CanInteract { get { return !IsIncapacitated && !IsMatchLocked && !IsAttacking; } }
public bool CanRotate   { get { return !IsIncapacitated && !IsMatchLocked && (...기존 조건...); } }
public bool CanMove     { get { return !IsIncapacitated && !IsMatchLocked && (...기존 조건...); } }
```

- `PlayerMovement.FixedUpdate`(서버)는 이미 `CanMove`가 false면 가로 속도를 0으로 두고, `CanRotate`가 false면 몸 회전을 건너뛴다. 따라서 Gate만 바꾸면 된다.
- Ruler가 없는 Scene(SampleScene)에서는 `IsMatchLocked`가 false라 지금처럼 다 된다.
- 서버에서 막으므로 Client가 입력을 보내도 움직이지 않는다. 입력 자체(`MoveInputRpc`)는 막지 않아도 된다.

## 확인할 점

| 점 | 내용 |
|---|---|
| 회전 잠금이 풀릴 때 | 잠금 중 카메라를 돌려 두면, 풀리는 순간 `ApplyRotation`의 회복 회전(`isRecoveringRotation`, `recoverTurnSpeed`)으로 몸이 카메라 방향으로 돌아간다. 매치 시작 순간 몸이 부드럽게 도는 것이 괜찮은지 Player 담당이 판단한다(즉시 돌려도 된다) |
| 키를 누른 채 기다릴 때 | 이동 방향 입력이 서버에 남아 있으면, 잠금이 풀리는 순간 바로 움직인다. 의도한 동작으로 본다(시작 신호와 함께 달려 나감). 다르게 원하면 알려 달라 |
| 공중에 있을 때 | 카운트다운 시작 시 `MoveToSpawnPoint`가 위치를 옮기고 속도를 0으로 만든다. 그 뒤 점프가 막혀 있으므로 공중 상태는 생기지 않는다 |
| 애니메이션 | 이동이 막히면 속도 0이라 Idle이 된다(사망·경직과 같음) |
| Client 쪽 예측 | 이동은 서버 권위라 Client 쪽 처리는 필요 없다. Client에서 입력을 미리 막고 싶으면 `IsActionLocked`를 Client에서도 읽을 수 있다 |

---

# 처리 결과 (Player 담당, 2026-12-26)

- **구현:** 권장 구현 그대로이다. `PlayerActionGate`에 `IsMatchLocked`(`GameMatchRuler.Instance != null && Instance.IsActionLocked`)를 두고 `CanMove`, `CanJump`, `CanRotate`, `CanInteract`에 더했다. 고친 파일은 `PlayerActionGate.cs` 하나이다.
- **공격:** `CanAttack`에는 넣지 않았다. `PlayerCombat`의 매치 상태 검사가 이미 막고 있어, 같은 조건을 두 곳에 두지 않으려는 것이다. 재장전(R)은 매치 상태 검사를 거치지 않지만, 카운트다운 시작 때 무기가 맨손으로 돌아가므로 영향이 없다.
- **확인할 점에 대한 판단:** 잠금이 풀릴 때의 부드러운 복귀 회전(초당 720°)과, 키를 누른 채 기다리면 풀리는 순간 달려 나가는 동작은 그대로 두었다. 바꾸고 싶으면 알려 달라.
- **Client 쪽 예측:** 넣지 않았다(서버 권위로 충분).
- **문서:** `Player.md`의 `PlayerActionGate` 설명, 공격 흐름 7번, "행동 가능 여부는 PlayerActionGate 한곳에서 판단한다"에 반영했다.
- **Play 모드 미확인:** Title → ProtoField에서 카운트다운 3초 동안 이동·점프·몸 회전·줍기가 막히고 카메라만 도는지, 풀리면 정상으로 움직이는지 확인한다.

| 요청 / 결과 | 상태 |
|---|---|
| 카운트다운 중 이동·점프·회전·상호작용 잠금 (`PlayerActionGate`) | 처리함 (2026-12-26). 매치 쪽에 더 필요한 값 없음 |
