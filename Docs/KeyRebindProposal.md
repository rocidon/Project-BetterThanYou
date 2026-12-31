# 키 설정 (Player 담당과 논의할 제안)

> UI 담당이 Player 담당에게 보내는 제안이다(2026-12-27). 설정 창의 CONTROLS 탭에서 플레이어가 키를 바꿀 수 있게 하려면 Player 쪽 입력과 연결이 필요하다. **개발 방향을 함께 정하려는 문서**이며, 아래 질문에 답하거나 다른 방향을 적어 주면 그에 맞춰 진행한다.
> 상태: **처리함 (2026-12-27).** A안으로 결정. Player 쪽 두 군데(스폰할 때 불러오기, 바뀌면 다시 불러오기)와 UI 쪽 키 변경 연결을 모두 구현했다. 맨 아래 "Player 담당 답변", "Player 쪽 처리 결과", "UI 쪽 처리 결과". **양쪽 모두 Play 모드 미확인.**

---

# 배경

- 사용자 결정: 설정 창(ESC 메뉴의 `SETTINGS`, Title의 설정 버튼)에 키 설정을 넣는다. 입력 파일은 Player 담당 파일이므로 Player 쪽과 방향을 논의한다.
- UI 화면: 동작 이름과 지금 키가 한 줄씩 있고, 키 칸을 누르면 칸 글자가 주황 `PRESS KEY`로 바뀌어 다음에 누른 키나 마우스 버튼으로 바뀐다. ESC는 취소. 줄이 많으면 스크롤된다. `RESET`은 기본 키로 되돌린다(`UISystem.md`의 "설정 화면").
- **UI 쪽 현재 상태 (2026-12-27):** 설정 창을 만들었다. CONTROLS 탭(`ControlsSettingsTab`)이 `PlayerInputAction` 에셋에서 지금 키를 **읽어 표시만** 한다. 키 칸은 아직 눌러도 반응하지 않는다. 바뀐 키를 담을 자리 `GameSettings.KeyBindingOverrides`(`string`, JSON, PlayerPrefs `Settings.KeyBindingOverrides`)와 변경 이벤트 `GameSettings.Changed`는 만들어 두었다(`Assets/Scripts/UI/Claude/Settings/GameSettings.cs`). 이 문서의 방향이 정해지면 키 변경을 연결한다.

# 지금 입력 구조 (확인한 것)

- Player Root의 `PlayerInput`: Actions `Assets/InputMap/Claude/PlayerInputAction.inputactions`, 기본 맵 `Player`, `InvokeCSharpEvents`.
- 동작과 기본 키:

| 동작 | 기본 키 | 설정 창 표시 이름 |
|---|---|---|
| `Move` (3D 벡터 합성, 부분 4개) | W / S / A / D | MOVE FORWARD / BACK / LEFT / RIGHT |
| `Jump` | Space | JUMP |
| `Interact` | E | INTERACT |
| `Attack` | 마우스 왼쪽 | ATTACK |
| `SpecialAttack` | 마우스 오른쪽 | SPECIAL ATTACK |
| `Look` | 마우스 이동 | (바꾸지 않음. 감도는 `claude/MouseSensitivityRequest.md`) |
| `Reload` | R | **RELOAD (넣는다, 아래 답변 1)** |
| `TestHit` | H | (테스트 키라 넣지 않음) |

- 메뉴가 열리면 `PlayerMenuInputBlocker`가 `PlayerInput.DeactivateInput()`으로 입력을 끈다. 키를 바꾸는 동안 동작이 꺼져 있어야 하므로(Input System 규칙) 이 흐름과 잘 맞는다.

---

# 제안 A (권장): 바뀐 키만 저장하고, Player는 스폰할 때 불러온다

Input System의 "바인딩 덮어쓰기(override)" 기능을 쓴다. 입력 파일은 바꾸지 않고, 바뀐 키만 문자열(JSON)로 저장한다.

```
[설정 창 CONTROLS 탭]  키 칸 누름 → PerformInteractiveRebinding → 바뀐 키 JSON 저장 (GameSettings.KeyBindingOverrides, PlayerPrefs)
                                                                         │ Changed 이벤트
[Player (오너)]  스폰할 때 playerInput.actions.LoadBindingOverridesFromJson(...) ◀──┘  게임 중 바뀌면 다시 불러오기
```

- **UI 쪽이 하는 것:** 설정 창에서 `PlayerInputAction` 에셋의 동작에 키 변경(`PerformInteractiveRebinding`)을 실행하고, 결과를 `SaveBindingOverridesAsJson()`으로 저장한다. `RESET`은 덮어쓰기를 지운다. Title에는 Player가 없으므로 에셋 기준으로 바꾼다.
- **Player 쪽에 부탁할 것 (예상 두 군데):**
  1. 오너가 스폰할 때 저장된 JSON을 `PlayerInput.actions`에 불러온다(한 줄).
  2. 게임 중 설정 창에서 키가 바뀌면(`GameSettings`의 변경 이벤트) 다시 불러온다. 메뉴가 열려 입력이 꺼진 동안이라 안전하다.
- **장점:** 입력 파일과 Player 코드가 거의 바뀌지 않는다. 저장 형식이 Input System 표준이라 동작이 추가되어도 그대로 쓴다.
- **확인이 필요한 점:** `PlayerInput`이 에셋을 그대로 쓰는지, 복사본을 만들어 쓰는지(같은 PC에서 두 Player를 띄우는 MPPM 등). 복사본이면 1번처럼 스폰할 때 불러오는 것이 꼭 필요하다.

# 제안 B: Player 쪽이 키 설정 기능을 만들고 UI는 호출만 한다

- Player 쪽에 "동작 목록 / 현재 키 이름 / 키 바꾸기 시작 / 기본값" 기능을 두고, UI는 그것을 불러 화면만 그린다.
- 입력 소유가 Player 쪽에 완전히 모이지만, Title에는 Player가 없어 Title 설정 창에서 쓰려면 Player 밖에 둘 곳이 따로 필요하다. 그래서 A를 권장한다.

---

# 질문 (Player 담당)

1. **`Reload`(R)** 는 지금 쓰이나? 쓰이면 설정 창에 넣는다.
2. 키를 바꿀 수 있는 동작이 위 표의 8개(이동 4, 점프, 줍기, 공격, 특수 공격)면 되나?
3. **같은 키를 두 동작에 넣으려 할 때:** (a) 두 동작의 키를 맞바꾼다, (b) 거부하고 안내 문구를 띄운다. 어느 쪽이 좋은가? UI 기본안은 (a).
4. 공격·특수 공격에 키보드 키를, 이동에 마우스 버튼을 넣는 것을 허용하나? UI 기본안은 허용(ESC만 금지, ESC는 메뉴 키).
5. 게임 중 바꾼 키를 메뉴를 닫자마자 적용해도 되나?
6. A안으로 간다면 위 "Player 쪽에 부탁할 것" 두 군데를 Player 담당이 맡아 줄 수 있나?

답을 받으면 UI 쪽 구현 범위를 확정하고, 이 문서에 결정과 "처리함"을 적는다.

---

# Player 담당 답변 (2026-12-27)

**결정: 제안 A.** 입력 파일과 Player 코드가 거의 바뀌지 않고, Title(Player 없음)에서도 같은 방식으로 쓸 수 있다.

| # | 답 |
|---|---|
| 1 | **쓰인다. 넣어 달라.** 투척 무기(돌멩이)와 배트 야구공의 탄창을 미리 채우는 키이다(`PlayerCombat.OnReload` → 서버 `PlayerWeaponHolder.StartReload`). 탄창이 비면 자동 재장전도 되지만, 덜 쓴 상태에서 채우려면 R이 필요하다. 표시 이름 제안: `RELOAD` |
| 2 | **9개**: 이동 4(앞·뒤·왼쪽·오른쪽), 점프, 줍기(`Interact`), 공격, 특수 공격, 재장전(`Reload`). `Look`(마우스 이동)과 `TestHit`(H, 테스트용)은 넣지 않는다 |
| 3 | **(a) 맞바꾼다**에 동의. 한 키에 두 동작이 겹치면 Player 쪽에서는 두 동작이 동시에 발동해 의도하지 않은 행동(예: 점프와 공격)이 나간다 |
| 4 | **허용.** Player 코드는 동작 이름으로만 입력을 받으므로 키 종류와 관계없다. 이동 부분(합성 `3DVector`의 부분 바인딩)에 마우스 버튼을 넣어도 동작한다. ESC 금지에 동의 |
| 5 | **된다.** 메뉴가 열려 있는 동안 Player 입력이 꺼져 있고(`PlayerMenuInputBlocker`), 그동안 새 키를 불러 두므로 닫는 순간(`ActivateInput`) 새 키로 동작한다 |
| 6 | **맡았다. 구현함** (아래 "Player 쪽 처리 결과") |

- **MPPM·복사본 (확인이 필요한 점):** `PlayerInput`은 같은 에셋을 쓰는 다른 `PlayerInput`이 있으면 자기 복사본을 만든다(같은 PC에 두 Player). 그래서 UI가 에셋에 바꾼 키는 Player가 직접 받지 못할 수 있다. 이 경우를 위해 Player는 **에셋이 아니라 저장된 JSON**을 자기 `PlayerInput.actions`에 불러온다. JSON은 동작의 ID·경로 기준이라 복사본에도 그대로 적용된다.
- **UI 쪽에 부탁:** 키를 바꾸거나 `RESET`할 때마다 `GameSettings.KeyBindingOverrides`에 최신 JSON(`SaveBindingOverridesAsJson()`, 바뀐 키가 없으면 빈 문자열)을 넣어 달라. 그 값이 바뀌면 `Changed`가 나가고 Player가 다시 불러온다. 이벤트를 따로 부를 필요는 없다.

# Player 쪽 처리 결과 (2026-12-27, 컴파일 오류 0건, Play 미확인)

| 항목 | 결과 |
|---|---|
| 위치 | `PlayerMenuInputBlocker`(Player Root, 오너 전용, `PlayerInput`을 이미 참조하고 메뉴와 입력 켜기·끄기를 맡는 곳). 새 컴포넌트·Prefab 변경 없음 |
| 1. 스폰할 때 | 오너 `OnNetworkSpawn`에서 `GameSettings.KeyBindingOverrides`를 `PlayerInput.actions`에 불러온다 |
| 2. 바뀌면 다시 | `GameSettings.Changed`를 구독해 다시 불러온다. 소리·감도처럼 다른 값이 바뀐 때는 JSON이 같아 건너뛴다. `OnNetworkDespawn`에서 구독을 해제한다 |
| 불러오는 방법 | `RemoveAllBindingOverrides()` 후 JSON이 비어 있지 않으면 `LoadBindingOverridesFromJson(json)`. 그래서 `RESET`(빈 문자열)과 지운 키도 반영된다 |
| 메뉴가 없는 Scene | 메뉴와 관계없이 스폰할 때 불러온다(ProtoField도 저장된 키가 적용된다) |
| 문서 | `Player.md`의 `PlayerMenuInputBlocker` 설명 |
| Play 모드에서 볼 것 (UI 연결 후) | 설정 창에서 키를 바꾸고 메뉴를 닫으면 새 키로 동작하는지, 게임을 다시 켜고 입장해도 바뀐 키가 유지되는지, `RESET` 후 기본 키로 돌아오는지, 같은 PC에서 Host·Client 둘 다(MPPM) 적용되는지 |

# UI 쪽 처리 결과 (2026-12-27, 컴파일 오류 0건, Play 미확인)

| 항목 | 결과 |
|---|---|
| 줄 | 9줄: MOVE FORWARD / BACK / LEFT / RIGHT, JUMP, INTERACT, ATTACK, SPECIAL ATTACK, **RELOAD**(답변 1·2). `Look`, `TestHit`은 넣지 않음 |
| 키 변경 | 키 칸을 누르면 칸 글자가 주황 `PRESS KEY`, 아래 안내 `Press a key or mouse button.  ESC to cancel.`(주황)이 뜬다. `PlayerInputAction` 에셋의 그 바인딩에 `PerformInteractiveRebinding`을 실행한다. 받는 입력: 키보드와 마우스 버튼만(`<Keyboard>`, `<Mouse>`, 버튼 형식). 마우스 이동·휠·`anyKey`·`press`는 제외. 이동 부분(합성)에도 마우스 버튼을 넣을 수 있다(답변 4) |
| 취소 | ESC(`WithCancelingThrough`). 대기 중의 ESC는 설정 창·메뉴를 닫지 않는다(`ISettingsTab.IsCapturingInput` → `SettingsPanelUI.IsCapturingInput`을 `MenuUI`와 Title ESC 처리가 먼저 확인. 취소된 그 프레임까지 막음). 탭을 바꾸거나 창을 닫아도 취소된다 |
| 겹침 | 새 키를 다른 줄이 쓰고 있으면 그 줄에 이전 키를 넣어 **맞바꾼다**(답변 3). 9줄 안에서만 본다 |
| 저장 (2026-12-27 바뀜: **APPLY로 적용**, 사용자 결정) | 키 변경은 입력 파일의 **작업용 사본**(`Instantiate`한 복사본)에서 한다. CONTROLS 탭의 `APPLY`를 눌러야 `GameSettings.KeyBindingOverrides`에 `SaveBindingOverridesAsJson()`을 넣고 원본 에셋에도 불러온다. 원래 키로 돌아온 덮어쓰기는 지우고, 바뀐 키가 없으면 **빈 문자열**(Player 쪽 요청). 이벤트는 `GameSettings`가 낸다. 적용하지 않고 설정 창을 닫으면 버린다(탭을 오가는 동안은 유지). 바뀐 것이 없으면 `APPLY`는 비활성 |
| 원본을 직접 바꾸지 않는 이유 | `PlayerInput`이 원본 에셋을 그대로 쓰는 경우(같은 에셋을 쓰는 다른 `PlayerInput`이 없을 때) 원본에 바꾸면 `APPLY` 전에 Player에 적용되어 버린다 |
| RESET | CONTROLS 탭의 `RESET`이 감도 1.0 + 사본의 덮어쓰기 전부 지우기. 이것도 `APPLY`를 눌러야 저장(빈 문자열)·적용된다 |
| 표시 | 탭을 열 때 저장된 JSON을 에셋에 다시 불러와(Title처럼 Player가 없는 곳에서도) 지금 키를 표시한다. 마우스 버튼 이름: `LMB`, `RMB`, `MMB`, `MB4`, `MB5` |
| 동작이 켜져 있을 때 | 바꾸는 동안만 그 동작을 끄고 끝나면 원래대로 켠다(Input System 규칙. 보통은 메뉴가 열려 입력이 이미 꺼져 있다) |
| 에디터 시험 (Play 아님) | 점프를 E로 → 줍기가 SPACE로 맞바뀜, 앞으로 이동을 마우스 가운데(MMB)로, 다시 점프를 SPACE로 → 두 줄의 덮어쓰기가 지워짐, 전부 지우기 → 빈 문자열. 시험 후 에셋과 저장 값을 원래대로 되돌림 |
| 파일 | `ControlsSettingsTab.cs`, `SettingsPanelUI.cs`(`ISettingsTab.IsCapturingInput`), `DisplaySettingsTab.cs`·`SoundSettingsTab.cs`(false), `MenuUI.cs`(ESC 확인 한 줄), `SettingsPanel.prefab`(`Row_Reload`, `WaitingHint`). 입력 파일(`PlayerInputAction.inputactions`)은 바꾸지 않았다 |
