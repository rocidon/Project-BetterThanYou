# Title 인트로 연출

> 상태: **만듦 (2026-12-28).** 인트로 A(플라잉킥) 1개. 컴파일 오류 0건. Play 모드에서 처음부터 끝까지 재생되는 것을 화면 캡처로 확인했다. **Skip 입력과 BGM은 직접 확인하지 않았다**(아래 "확인할 것").
> 담당: 연출 담당(Claude). 기준 문서: `연출/연출.md`

---

# 요청과 결정 (사용자, 2026-12-28)

- Title에서 3D 애니메이션 연출을 먼저 보여 준 뒤 지금 Title 화면 배치가 나온다.
- **연출을 여러 개 만들어 두고 실행할 때 하나를 무작위로 재생한다.** 지금은 인트로 A(이 문서)와 인트로 B(홈런, `연출/TitleIntroB.md`, 2026-12-29) 두 개.
- **되돌림 (2026-12-29 01:50, 사용자 완료 사인):** 01:24부터 인트로 B만 나오게 해 둔 임시 상태를 풀었다. `Intro_A_FlyingKick` 오브젝트를 다시 켜고 `TitleIntroDirector.intros`를 A, B 두 개로 되돌렸다. 실행할 때마다 둘 중 하나가 무작위로 나온다(Play 한 번에서 A가 뽑히고 B는 꺼지는 것, 콘솔 오류 0건 확인).
- **수정 (2026-12-29):** 인트로 A 화면에 회색 네모가 보이던 문제. 원인은 인트로 B의 별을 만들 때 실행한 편집 코드가 중간에 오류로 멈추면서, 임시로 만든 Quad 오브젝트가 지워지지 않고 Title Scene 루트(원점 = OtherPlayer 발밑)에 남은 것. 그 Quad를 지웠고, Scene에 같은 종류의 남은 임시 오브젝트가 없는 것도 확인했다. 연출 코드와 Timeline 문제는 아니다.
- 등장 인물 `Player`, `OtherPlayer`는 Prefab을 따로 둔다.
- 게임을 켠 뒤 **처음 한 번만** 재생. 매치에서 돌아오면 **직전 인트로의 마지막 장면**으로 바로 시작.
- Skip: **아무 키**(마우스 버튼, 게임패드 A/Start 포함). 안내 문구 `Press any key to skip`.
- BGM: **`I'M` 로고가 뜨는 순간** 시작.
- 컷 1은 달리기 대신 **걷기**. 컷 3은 앉기 대신 **옆으로 와서 서서 내려다보기**, 컷 4는 **숙여서 얼굴 들이대기**(들이대기·Idle 클립은 연출 담당이 만듦).
- Cinemachine: 사용자가 설치(3.1.8).
- **수정 (2026-12-28 22:50~22:53, 사용자):** 걷기 컷은 **다리만**, **옆에서**, **카메라가 느리게 따라가게**.
- **수정 (2026-12-28 22:58, 사용자):** 킥 장면 카메라를 고정하고, 그다음 **바로 Player가 서서 내려다보는 OtherPlayer 시점**으로 넘어간다. 22:53에 넣었던 "쓰러지는 도중 전환 + 돌아서 걸어오기"는 뺐다.
- **수정 (2026-12-29 00:55, 사용자):** 사용자가 `Mixamo/Running`(`Assets/Animation/Mixamo/Y Bot@Running (1).fbx`)을 넣고 걷기를 달리기로 바꿔 달라고 함 → 적용(아래 "달리기 클립 가공").
- **수정 (2026-12-28 23:00, 사용자):** 다 누울 때까지 기다리지 않고 **쓰러지는 순간(바닥에 닿는 4.1초)에 바로 전환**. 전체 길이 12.3 → 11.8초.

```
① 애니메이션 연출 ──▶ ② UI 등장 + ③ BGM ──▶ ④ UI 연출(배경음 펄스) ──▶ ⑤ 방 생성 / 입장 가능
   (아무 키로 Skip → 바로 ⑤의 모습)
```

---

# 인트로 A: 플라잉킥 (만든 결과)

| 시각 (초) | 컷 | 내용 | 카메라 |
|---|---|---|---|
| 0 ~ 3.0 | 1 | Player가 **달려온다** (`Running (1)`, 약 4.6m/s, z -15.95 → -2.15). **다리만** 보인다 | `CM_Cut1_Run`(이전 이름 `CM_Cut1_Walk`): Player 옆(오른쪽 2.1m, 높이 0.42m), FOV 30. `CinemachineFollow`(월드 기준, 위치 Damping 0.8/0.5/0.8)로 한 박자 늦게 따라감, Composer는 허리 아래(높이 0.5m)를 봄 |
| 2.95 ~ 4.1 | 2 | 플라잉킥 (`Flying Kick`) 후 착지. OtherPlayer는 3.4초부터 쓰러짐 (`HumanM@CombatDeath01`, 앞 0.25초 자름, 누운 자세 유지) | `CM_Cut2_Kick`: 옆 대각선 **고정** (3.0 ~ 4.1, 바닥에 닿을 때까지) |
| 4.1 ~ 5.6 | 3 | **바로 전환:** Player가 이미 OtherPlayer 머리 옆에 서서 내려다봄 (`TitleLookDown`). 전환 직후 0.1초 정도 카메라가 마저 바닥에 닿으며 살짝 움직인다 | `CM_Cut3_POV`: OtherPlayer 머리 뼈의 자식 `TitlePOVAnchor`(얼굴 앞 0.1m)에 Hard Lock, Player 머리를 봄 (끝까지) |
| 5.6 ~ 6.15 | 4 | 한 걸음 다가오며 몸을 숙여 얼굴을 들이댐 (`TitleLeanIdle`로 0.55초 섞임) | 〃 |
| 6.3 | 5 | `I'M` 로고 + **BGM 시작** (`uiStartTime` 6.3) | 〃 |
| 7.3 | 6 | `Better than You` 로고 | 〃 |
| 8.1 ~ 9.1 | 7 | 버튼이 옆·아래에서 차례로 날아옴 | 〃 |
| 9.1 ~ | 8 | 배경음 펄스 켜짐, 버튼 입력 가능. Player는 숙인 자세로 숨쉬듯 반복 | 〃 |
| 9.8 ~ 11.8 반복 | 8 | Timeline 끝(11.8)에 닿으면 9.8(`loopStartTime`)로 돌아가 계속 반복 | 〃 |

- 등장 시각(로고, 버튼)은 Timeline이 아니라 `TitleUIFlyIn` Inspector 값이다(모든 인트로가 같은 UI 등장을 쓴다). 인트로마다 다른 것은 "UI를 언제 시작할지"(`uiStartTime`)뿐이다.
- 컷 8의 3D 장면이 UI 뒤 배경으로 남는다. Player는 로고 아래 가운데에 오도록 `CM_Cut3_POV`의 Composer 화면 위치를 (0, 0.18), FOV 65로 맞췄다.

---

# 구조

```
Title Scene
├─ Main Camera            + CinemachineBrain (추가)
├─ Canvas/TitlePanel      + CanvasGroup (추가). 연출이 alpha·interactable·blocksRaycasts를 바꾼다
├─ SceneMusic             컴포넌트를 Scene에서 꺼 둠. 연출이 ③에서 켠다
└─ TitleIntro             TitleIntroDirector, TitleUIFlyIn, MusicPulse(꺼 둠)
    ├─ Intro_A_FlyingKick  PlayableDirector(Intro_A.playable) + TitleIntroSequence
    │   ├─ Stage/Floor
    │   ├─ TitlePlayer        (Prefab, 시작 위치 = Timeline이 정함)
    │   ├─ TitleOtherPlayer   (Prefab, 원점, Y 180)
    │   └─ Cameras/CM_Cut1_Walk, CM_Cut2_Kick, CM_Cut3_POV
    └─ SkipHintCanvas/SkipHint   (Overlay, Sort Order 20, 오른쪽 아래)
```

## 파일

| 파일 | 위치 | 내용 |
|---|---|---|
| `TitleIntroDirector.cs` | `Assets/Scripts/Direction/Claude/` | 흐름 관리: 인트로 뽑기, ①~⑤ 진행, Skip, 처음 한 번만 |
| `TitleIntroSequence.cs` | 같은 폴더 | 인트로 하나: Timeline 재생, `uiStartTime`, `loopStartTime`, 마지막 구간 반복 |
| `TitleUIFlyIn.cs` | 같은 폴더 | UI 등장: `I'M` 팝 → 로고 팝 → 버튼 날아오기. 위치·크기만 바꾸고 끝나면 원래 값 |
| `MusicPulse.cs` | 같은 폴더 | ④ 배경음 펄스. `AudioListener` 저음(40~150Hz) 세기로 로고 크기 최대 6% (`연출/TitleMusicPulse.md`) |
| `DirectionAnimationEventSink.cs` | 같은 폴더 | 연출 인물이 게임 공격 클립(`Flying Kick`)의 판정 이벤트를 받아 무시 (없으면 콘솔 오류) |
| `TitlePlayer.prefab`, `TitleOtherPlayer.prefab` | `Assets/Prefabs/Claude/Title/` | 루트(이동용 Animator) → `Model`(Y Bot, Humanoid Animator, Controller 없음, Root Motion 끔, Event Sink) |
| 재질 4개, `TitleStage_Floor.mat` | `Assets/Prefabs/Claude/Title/Materials/` | Player 청록 (0.35, 0.9, 1), OtherPlayer 주황 (1, 0.54, 0.24) — HUD의 승리·패배 색 |
| `TitleLookDown.anim`, `TitleLeanIdle.anim` | `Assets/Animation/Claude/Title/` | **새로 만든 클립** (아래) |
| `Intro_A.playable`, `Intro_A_PlayerMove.anim` | `Assets/Timeline/Claude/Title/` | Timeline, Player 이동 경로 |

## Timeline 트랙 (`Intro_A.playable`, 13.5초 고정)

| 트랙 | 대상 | 내용 |
|---|---|---|
| Player Move | `TitlePlayer` 루트 Animator | 이동 경로 클립 하나. 트랙 시작 위치 (0, 0, -15.95) 기준의 상대 이동 |
| Player Body | `TitlePlayer/Model` | 달리기 → 플라잉킥 → 대기 → 내려다보기 → 들이대기(반복) |
| OtherPlayer Body | `TitleOtherPlayer/Model` | 대기 → 쓰러짐(끝 자세 유지) |
| Camera (Cinemachine) | Main Camera의 Brain | Cut1 0~3.0, Cut2 3.0~4.1, Cut3 4.1~11.8 |

- Timeline 길이 11.8초 고정.
- 플라잉킥 클립은 몸이 약 2m 앞으로 나가는 클립이라, 끝나는 4.0초에 이동 경로가 그만큼 한 번에 앞으로 옮겨 이어지게 했다.
- 4.1초 컷 전환 순간 Player를 OtherPlayer 머리 옆 (1.41, -1.35)으로 옮긴다(컷에 가려 보이지 않음).
- 직접 만든 두 클립은 Timeline에서 **Foot IK를 껐다**(발 목표 곡선이 없어 켜면 발이 뜬다).

## 달리기 클립 가공 (2026-12-29)

- 파일: `Assets/Animation/Mixamo/Y Bot@Running (1).fbx` (사용자가 넣음). 원래 Import 설정(.meta)은 프로젝트 폴더 백업 폴더에 백업했다.
- 바꾼 것: Animation Type **Generic → Humanoid**, Avatar **Copy From Other (`Assets/Model/Player/Y Bot (1).fbx`)**, **Loop Time 켬**. 다른 Mixamo 클립과 같은 방식(`claude/WeaponLocomotionClipRequest.md`).
- 자르지 않았다: 0~19프레임(0.633초)의 첫 프레임과 마지막 프레임 자세가 같아 그대로 반복된다. 제자리 클립(평균 속도 0)이라 이동은 이동 경로 트랙이 맡는다.
- 발 속도로 잰 달리기 속도 약 4.4~4.9m/s → 3초 동안 13.8m를 달리도록 시작 위치를 z -15.95로 옮겼다. 바닥(60m)은 그대로 충분하다.
- 게임 쪽에서 쓰지 않는 클립이라 Player Animator에는 영향이 없다.

## 새로 만든 클립

- **`TitleLookDown`** (2초 반복): `HumanM@Idle01` 첫 자세에서 고개·목을 숙인 자세, 숨쉬기 정도의 작은 움직임.
- **`TitleLeanIdle`** (2초 반복): 허리를 90° 숙이고 다리를 펴 몸을 지탱, 양손은 허리(엉덩이 옆)에, 얼굴은 아래(카메라)를 봄. 숨쉬듯 3° 정도 오르내림. 두 발은 서 있던 자리 그대로.
- 만드는 방법: Humanoid 근육값으로 자세를 만들고(`HumanPoseHandler`) 근육 곡선 클립으로 저장했다. 클립 설정은 Root Transform "Original + Bake Into Pose"(자세 그대로 재생).

## 흐름 (`TitleIntroDirector`)

1. **Awake:** `SceneMusic`, `MusicPulse`를 끈다. 인트로를 뽑아(처음이면 무작위, 이미 봤으면 직전 것) 그것만 켜고 나머지는 끈다.
2. **처음:** `TitlePanel` 투명·클릭 불가, 로고 크기 0, 버튼 화면 밖, Skip 안내 표시, Timeline 재생.
3. **`uiStartTime`(8.0초) 도달:** 패널 보이기, `SceneMusic` 켬(BGM), UI 등장 시작.
4. **UI 등장 끝:** `MusicPulse` 켬, Skip 안내 끔, **한 프레임 뒤** 버튼 입력 허용.
5. **Skip (끝나기 전 아무 때나):** Timeline을 `loopStartTime`으로, UI 모두 제자리, BGM·펄스 켬, 한 프레임 뒤 입력 허용. Skip을 누른 순간에는 패널이 클릭을 받지 않아 버튼이 같이 눌리지 않는다.
6. **두 번째부터(매치에서 돌아옴):** 바로 5와 같은 마지막 모습.
- 게임을 켠 동안만 기억한다(정적 값). 에디터 Play마다 처음 상태로 돌아간다(Domain Reload를 꺼도 초기화됨).
- 버튼의 `SetActive`는 건드리지 않는다. `Copy`/`Start`/`Cancel`은 `TitleConnectionUI`가 그대로 켜고 끈다.

## UI 등장 값 (`TitleUIFlyIn`)

| 항목 | 값 |
|---|---|
| `I'M` (`TitleText`) | 팝 0.35초 (크기 0 → 살짝 넘침 → 1) |
| 로고 (`TitleLogo`) | `I'M` 1.0초 뒤 팝 (Timeline 7.3초) |
| 버튼 | 로고 0.8초 뒤 시작, 항목마다 0.4초 동안 1400px 밖에서 날아옴 |
| 순서 (지연 초) | Create Room 왼쪽 0 → 코드 입력 오른쪽 0.12 → 방 코드 글자 왼쪽 0.2 → Copy/Start 줄 왼쪽 0.24 → Join 오른쪽 0.24 → Cancel 아래 0.36 → 상태 상자·문구 아래 0.44 → 설정 버튼 오른쪽 0.56 |

---

# 새 인트로를 더하는 방법

1. `TitleIntro` 아래에 `Intro_A_FlyingKick`과 같은 모양의 묶음을 만든다(PlayableDirector + `TitleIntroSequence`, 무대, 인물 Prefab, 카메라).
2. Timeline의 Camera 트랙을 Main Camera의 Brain에 연결한다.
3. `TitleIntroSequence`의 `uiStartTime`(UI 시작), `loopStartTime`(마지막 반복 시작, 카메라가 고정된 구간)을 정한다.
4. `TitleIntroDirector.intros` 목록에 넣는다. 코드는 바뀌지 않는다.

---

# 확인한 것 / 확인할 것

**확인함 (2026-12-28):** Play 모드에서 컷 1~8이 순서대로 재생되고 마지막에 Title UI가 모두 제자리에 오는 것(화면 캡처 9장). 수정 후(22:53) 다시 Play 캡처 13장으로 옆 걷기·쓰러지는 도중 전환·돌아서 걸어오기를 확인. 그 뒤 걷기 컷 Composer Damping을 1.2/0.6 → 0.45/0.3으로 줄였다(처음 0.6초에 다리가 화면 오른쪽 끝으로 밀려 나가서). 이 마지막 조정은 다시 캡처하지 않았다. 22:58 수정 후 다시 Play 캡처 12장으로 "킥 카메라 고정 → 바로 내려다보기 시점"을 확인했다. 23:00 수정 후 Play 캡처 8장으로 바닥에 닿는 순간 전환되는 것을 확인했다. 컴파일 오류 0건. 코드 검토(서브 에이전트): Scene 연결 정상, UI 연출 중 Skip 시 남는 코루틴 문제를 찾아 고침(`StopAllCoroutines`).

**확인할 것 (사용자):**
- 아무 키·마우스로 Skip되는지, Skip에 쓴 클릭이 버튼을 누르지 않는지.
- BGM: `SC_Music_Title`에 소리 파일이 없어 아직 소리가 나지 않고 펄스도 움직이지 않는다. 곡이 들어오면 8초에 시작하는지, 로고가 울리는지.
- 매치에서 Title로 돌아오면 인트로 없이 마지막 장면으로 시작하는지.
- 동작·구도 느낌(킥이 얼굴 높이에 맞는 점, 컷 3 내려다보는 구도, 숙인 자세).

# 알려진 점

- 게임 Player 모델이 바뀌면 `TitlePlayer`, `TitleOtherPlayer`의 모델도 바꿔야 한다.
- 3D 무대는 바닥 하나와 기존 Directional Light뿐이다. 배경은 카메라 단색.
- OtherPlayer는 옆으로 쓰러진다(쓰러지는 클립의 방향). 맞은 방향으로 날아가는 클립이 필요하면 새 클립이 필요하다.
