# ClientCamera

> 이 문서는 오너 클라이언트의 카메라와 캐릭터 정면 회전을 기록한 문서이다.
> `Player.md`에서 분리했다. Player 전체 구조는 `Player.md`를 참고한다.

---

# 개요

- **CameraRig:** Client의 Main Camera가 Player 뒤에서 따라다닐 포인트(Transform)이다.
- **목표:** 마우스 움직임에 따라 캐릭터의 정면(forward) 회전이 돌아간다. 참고 게임은 마블 라이벌즈(오른쪽 어깨 뒤 3인칭 카메라)이다.
- **카메라 방식:** 캐릭터 목 높이의 한 점을 중심으로 도는 궤도(Orbit) 카메라이다. 포트나이트(언리얼 엔진의 스프링 암 구조, 포트나이트 크리에이티브의 Orbit Camera 장치)와 같은 방식을 참고했다.
- **카메라 충돌:** 궤도 중심과 카메라 사이가 벽(`Wall`)이나 바닥(`Ground`)에 막히면 카메라를 궤도 중심 쪽으로 당겨, 벽 너머를 비추지 않는다. 상대 캐릭터는 카메라를 막지 않는다(통과). `CameraPassThrough`가 붙은 낮은 엄폐물도 막지 않는다(2026-12-31, 아래 "낮은 엄폐물은 카메라를 당기지 않는다").
- **이동 기준:** Player는 항상 정면을 보고, 입력 키 축에 따라 정면 기준 좌우/앞뒤로 움직인다.
- **스크립트 위치:** `Assets/Scripts/Player/Test/DummyPlayerVer.2/Claude/PlayerCameraController.cs`
- **namespace:** `ClaudeTest`. ProtoPlayer 한정 예외로 사용자가 지정했다.

---

# 구조

## Hierarchy

```
DummyPlayerBlendVer1 (Root)
└─ CameraRig            : PlayerCameraController (yaw)
    └─ CameraTarget     (로컬 (0, 1.5, 0), 목 높이, 궤도 중심, pitch)
        └─ CameraPivot  (로컬 (0.25, 0.7, -2), 카메라 위치, Main Camera가 따라가는 지점. 2026-12-30 X 0.5 → 0.25)
```

수평을 볼 때 카메라 위치는 (0.25, 2.2, -2)로, 오른쪽 어깨 뒤이다.

**카메라 X 0.5 → 0.25 (2026-12-30, 사용자 결정):** 캐릭터를 화면 중앙(조준점)과 이전 위치의 가운데쯤으로 옮겼다. 근접 공격과 투사체가 조준점 가까이에서 나가 시차가 줄어든다. 대신 내 몸이 조준점 근처를 조금 더 가린다. 서버 조준 계산(`PlayerProjectileLauncher.GetAimRay`)은 `CameraPivot.localPosition`을 읽으므로 따로 맞출 것이 없다. 카메라 충돌 계산 예시(아래)는 이전 값(0.5) 기준이다. Play 모드 미확인.

## PlayerCameraController 필드

| 필드 | 연결 대상 / 값 |
|---|---|
| `currentPlayerInput` | Root의 `PlayerInput` |
| `lookInputAction` | `DummplayerInputAction`의 `DummyPlayer/Look` |
| `cameraRig` | `CameraRig` |
| `pitchPivot` | `CameraRig/CameraTarget` (궤도 중심) |
| `cameraPivot` | `CameraRig/CameraTarget/CameraPivot` (카메라 위치) |
| `movementBridge` | NetworkBridge의 `DummyPlayerVer2MovementNetworkBridge` |
| `lookSensitivity` | 0.1 (기본 감도. 실제 감도는 × 설정 창 배율 `GameSettings.MouseSensitivity`, 2026-12-27) |
| `minPitch` / `maxPitch` | -40 / 70 |
| `collisionMask` | `Wall` + `Ground` (값 136). `Player`는 넣지 않아 상대 캐릭터는 통과 |
| `collisionRadius` | 0.35 (Near Clip 0.3, FOV 60 기준으로 카메라 앞면이 벽을 뚫지 않는 크기) |
| `minDistance` | 0.1 (궤도 중심에서 카메라까지의 최소 거리) |
| `returnSpeed` | 5 m/s (원래 거리로 돌아가는 속도) |

`PlayerCameraController`는 `DummyInputAbstract`(SettingTest)를 상속해 `PlayerInput` 인스턴스의 액션을 사용한다.

## 캐릭터 회전 관련 필드 (`DummyPlayerVer2Movement`, GamePlay)

| 필드 | 값 | 내용 |
|---|---|---|
| `recoverTurnSpeed` | 720 (°/s) | 회전 고정(공격, 피격 경직, 사망)이 풀린 뒤 카메라 yaw로 돌아가는 속도. 180° 회전에 0.25초 |
| `recoverEndAngle` | 1 (°) | 카메라 yaw와의 차이가 이 각도 안으로 들어오면 그 방향으로 맞추고, 다시 즉시 따라가기로 돌아간다 |

## 관련 변경

| 대상 | 내용 |
|---|---|
| 입력 에셋 | `DummplayerInputAction`의 `DummyPlayer` 맵에 `Look` 액션 추가 (Value, Vector2, `<Mouse>/delta`) |
| `DummyPlayerVer2MovementNetworkBridge` | `lookYaw`(`NetworkVariable<float>`, 읽기 Everyone, 쓰기 Owner), `LookYaw` 프로퍼티, `SubmitLookYaw`(오너만, 값이 같으면 쓰지 않음) |
| `DummyPlayerVer2Movement` | `ApplyRotation`(서버 `FixedUpdate`에서 `UpdateGrounded` 다음, `Rigidbody.MoveRotation`으로 yaw 적용), `ApplyMovement`에서 로컬 입력 방향을 yaw 기준 월드 방향으로 변환. 이후 회전 고정 후 복귀 회전(`recoverTurnSpeed`, `recoverEndAngle`, `isRecoveringRotation`) 추가 |
| `DummyPlayer` | `playerCameraController` 필드 추가, `InitalizeComponent`에서 `playerCameraController?.Initialize()` 호출 |
| `PlayerCameraController` | (2026-12-22) 카메라가 파괴되면 다시 가져오는 처리 추가, Main Camera가 없어도 초기화를 멈추지 않게 변경 (아래 "알려진 문제"). 이후 메뉴용 `SetMenuOpen(bool)`(커서, 시점 정지)과 재시작용 `ServerResetYaw(float)`(서버 → 오너 RPC) 추가 (아래 "다른 작업에서의 요청"). (2026-12-27) 감도에 설정 창 배율 `GameSettings.MouseSensitivity`를 곱함 |

> 참고 (2026-12-27): 위 이름(`DummyPlayer`, `DummyPlayerVer2Movement`, `DummplayerInputAction` 등)은 리팩토링 전 이름이다. 지금은 `Player`, `PlayerMovement`, `PlayerMovementNetworkBridge`, `PlayerInputAction`, 스크립트 위치 `Assets/Scripts/Player/Claude/`, namespace `ClaudeScript`이다(`claude/PlayerRefactor.md`의 대응표).

---

# 흐름

## 초기화

1. `DummyPlayer.InitalizeComponent`가 `PlayerCameraController.Initialize`를 호출한다. 오너에서만 동작한다.
2. `Look` 액션 인스턴스를 연결하고 `Camera.main`을 가져온다. Main Camera가 없으면 경고(`Main Camera를 찾지 못했습니다. 찾을 때까지 매 프레임 다시 찾습니다.`)를 남기고 **초기화는 계속한다.** 카메라는 `LateUpdate`에서 찾을 때까지 다시 찾는다.
   - 이전에는 Main Camera가 없으면 초기화를 중단했고, `Camera.main`을 이때 한 번만 저장한 뒤 다시 가져오지 않았다. 이 때문에 생긴 문제와 해결은 아래 "알려진 문제"를 참고한다.
3. yaw를 캐릭터의 현재 Y 회전으로, pitch를 0으로 둔다.
4. 커서를 잠그고 숨긴다.
5. 현재 yaw를 Bridge로 보낸다.

## 매 프레임 (오너)

1. `Update`에서 마우스 delta × 감도로 yaw(0~360 순환)와 pitch(-40~70 제한)를 갱신하고, yaw를 `SubmitLookYaw`로 보낸다. 감도는 `lookSensitivity × GameSettings.MouseSensitivity(설정 창 배율) × 광선 배율`이다(2026-12-27). 게임 내 메뉴가 열려 있으면(`SetMenuOpen(true)`) 건너뛴다.
2. `LateUpdate` 처음에 저장한 카메라가 없거나 파괴되었으면(Unity null 비교, `mainCamera == null`) `Camera.main`을 다시 가져온다. 다시 가져와도 없으면 그 프레임은 건너뛴다.
3. `CameraRig`의 월드 회전을 yaw로 덮어쓴다(캐릭터 회전과 무관). 궤도 중심(`CameraTarget`)의 로컬 회전을 pitch로 둔다. 그래서 카메라(`CameraPivot`)가 캐릭터 주위를 돌며, pitch가 바뀌어도 캐릭터가 화면의 같은 자리에 남는다.
4. 카메라 충돌을 처리한다(`ResolveCameraCollision`). 궤도 중심(`CameraTarget`)에서 `CameraPivot`까지 반지름 `collisionRadius`의 구(SphereCast)와 두께 없는 선(Raycast)을 같은 경로로 쏜다(`collisionMask`, 트리거 무시). SphereCast가 맞으면 맞은 거리, Raycast가 맞으면 (맞은 거리 − `collisionRadius`) 중 작은 값을 쓰고, 최소 `minDistance`로 제한해 그 거리까지 당긴다. 당길 때는 즉시, 원래 거리로 돌아갈 때는 `returnSpeed`로 부드럽게 바뀐다.
5. Main Camera는 계산된 위치와 `CameraPivot`의 회전을 따른다. `CameraPivot` 자체는 원래(원하는) 위치를 유지한다.

## 서버

1. `Movement.FixedUpdate`에서 `LookYaw`로 캐릭터를 회전한다(`ApplyRotation`).
   - **평소:** 카메라 yaw로 바로 맞춘다.
   - **회전 고정 중**(`PlayerActionGate.CanRotate`가 false: 공격 중, 피격 경직 중, 사망 중): 회전하지 않고, 고정이 풀리면 복귀 회전을 하도록 표시(`isRecoveringRotation`)해 둔다.
   - **고정이 풀린 직후(복귀 회전):** `Quaternion.RotateTowards`로 초당 `recoverTurnSpeed`(720°)씩 카메라 yaw를 향해 돈다. 차이가 `recoverEndAngle`(1°) 안으로 들어오면 카메라 yaw로 맞추고 평소 방식으로 돌아간다.
2. 입력 방향(x 좌우, z 앞뒤의 로컬 축)을 yaw 기준 월드 방향으로 변환해 수평 속도를 설정한다. 회전 고정 중이거나 복귀 회전 중이면 카메라 yaw 대신 몸의 현재 yaw를 기준으로 한다.
3. `NetworkTransform`이 회전을 다른 클라이언트에 동기화한다.

Animator의 `MoveX`/`MoveY`는 로컬 입력을 그대로 써서, 정면 기준 좌우/앞뒤 블렌드와 맞는다.

---

# 설계 결정

## 카메라는 오너가 즉시 회전, 캐릭터 회전은 서버 권위

카메라가 서버의 캐릭터 회전을 따르면 조작이 늦게 느껴지므로, 카메라는 오너가 즉시 회전한다. 캐릭터 회전은 서버가 처리해 공격 궤적과 HurtBox 판정이 서버 회전 기준으로 일관된다. 트레이드오프로 내 캐릭터 몸이 카메라보다 왕복 지연만큼 늦게 돈다.

## yaw 전달은 NetworkVariable

yaw는 최신 값만 중요하므로, 변경이 있을 때 tick마다 보내면 충분하다. 네트워크 전달은 Bridge가 맡는 기존 책임 분리를 따라 `DummyPlayerVer2MovementNetworkBridge`에 둔다.

## pitch는 카메라에만 적용

캐릭터 몸은 기울이지 않는다. 상체 조준은 나중 작업으로 둔다.

## 회전 고정 후 복귀만 부드럽게, 평소 회전은 즉시

공격이 끝난 뒤 몸이 카메라 방향으로 한 번에 돌아가 이질감이 있었다(사용자 지적). 그래서 회전 고정(공격, 피격 경직, 사망)이 풀린 직후에만 일정 속도로 돌아가게 했다(사용자 승인).

- **평소 마우스 회전은 즉시 따라간다:** 회전을 항상 부드럽게 하면 마우스를 돌릴 때도 몸이 늦게 따라와 조준이 굼떠진다. 공격 궤적과 HurtBox 판정이 몸 방향 기준이라 늦게 돌면 노린 방향과 맞는 방향이 어긋난다.
- **각속도 방식(`RotateTowards`):** 회전량에 비례한 시간이 걸린다(180°에 0.25초, 45°에 약 0.06초). 보간 비율(Slerp) 방식은 끝으로 갈수록 느려져 끝나는 시점이 불분명하다.
- **복귀 중 이동 방향은 몸 정면 기준:** 이동 방향을 카메라 yaw로 바꾸면 걷기 모션(`MoveX`/`MoveY`, 몸 기준)과 실제 이동 방향이 어긋난다. 공격 중 방향 고정 때와 같은 이유이다.
- **피격 경직과 사망에도 같이 적용된다:** 세 경우 모두 `CanRotate`로 고정되므로 따로 처리하지 않는다.

## 궤도 카메라

처음에는 카메라가 캐릭터 뒤 2.2m 높이의 한 점에서 제자리 회전했다. 이 방식은 수평을 볼 때 이미 머리가 화면 중심보다 약 11~17° 아래에 있어, 위로 약 10°만 올려도 캐릭터가 화면 밖으로 나갔다. 역동적인 동작이 많은 게임에서 이 제한은 불편함이 되므로, 캐릭터 목 높이를 중심으로 도는 궤도 방식으로 바꿨다. 포트나이트 등 언리얼 엔진 기반 3인칭 게임의 스프링 암 구조와 같은 방식이다.

- pitch 범위(-40~70)는 "캐릭터가 보이는가"가 아니라 카메라가 지면 가까이 내려가지 않는 선으로 정했다. 위로 -40°에서 카메라 높이는 약 0.75m, 아래로 70°에서는 캐릭터 거의 바로 위(높이 약 3.6m)이다.
- Prefab 기준 계산으로 -40°, 0°, 70° 모두 머리가 화면 중심 아래 약 16~19°(세로 시야 ±30° 안)에 남는다.

## 카메라 충돌은 궤도 중심 쪽으로 당기기

벽에 막혔을 때 카메라를 캐릭터 위로 올리는 방식과, 궤도 중심 쪽으로 당기는 방식을 비교해 당기는 방식을 택했다(사용자 승인).

- 궤도 중심은 항상 캐릭터 안(벽 이쪽)에 있으므로, 궤도 중심에서 카메라까지 구간만 비어 있으면 벽 너머가 보이지 않는다. 위로 올리는 방식은 올라간 위치도 다시 검사해야 하고, 천장이 낮으면 또 막히며, 오른쪽 어깨 쪽 벽에는 효과가 없다.
- 당겨도 보는 방향은 그대로라 조준 감각이 바뀌지 않는다. 위로 올리면 내려다보는 구도로 크게 바뀐다.
- 당길 때는 즉시 당긴다. 늦게 당기면 그 순간 벽 너머가 보이기 때문이다. 돌아갈 때는 부드럽게 돌아가 기둥 등을 지날 때 카메라가 튀지 않게 한다.
- 카메라를 막는 레이어는 `Wall`과 `Ground`이다. 벽에는 사용자가 `Wall` 레이어를 붙여 두었다(SampleScene의 `Wall`). `Default`는 넣지 않았으므로, `Default` 레이어 오브젝트는 카메라를 막지 않는다. 상대 캐릭터(`Player`)는 통과하게 했다(사용자 결정).
- `minDistance`는 처음 제안한 0.3이 아니라 0.1로 정했다. 벽에 바짝 붙었을 때 최소 거리를 크게 잡으면 카메라가 오히려 벽 쪽으로 밀려 들어가 벽 너머가 비칠 수 있기 때문이다.
- **벽에 기댄 경우는 Raycast로 보완한다:** Unity의 SphereCast는 시작 위치에서 이미 겹친 Collider를 감지하지 않는다. Player 캡슐 반지름(0.35)과 충돌 구 반지름(0.35)이 같아, 벽에 기대면 궤도 중심의 구가 시작부터 벽과 겹쳐 벽을 놓치고 카메라가 벽 뒤에 남았다(Player [Wall] Camera 배치, 사용자 지적). 궤도 중심은 Player 캡슐 안이라 벽 안에 있을 수 없으므로, 두께 없는 Raycast로 한 번 더 확인해 이 경우를 막는다. 충돌 구 반지름을 줄이는 방법은 Near Clip도 함께 낮춰야 해서 택하지 않았다.
- 계산 예시(Prefab 기준, pitch 0): 원래 거리는 약 2.18m이다. 캐릭터 뒤 1m에 벽이 있으면 약 0.71m까지 당겨져 카메라 위치는 (0.16, 1.73, -0.65)가 된다(벽에서 0.35m 앞).
- **낮은 담장:** 담장이 궤도 중심과 카메라를 잇는 선보다 낮으면 카메라는 담장 너머에서 담장 위로 Player를 본다. 시야가 막히지 않은 상태이므로 벽을 뚫고 보는 것이 아니며 의도된 동작이다. 하체는 담장에 가려질 수 있다.

## 낮은 엄폐물은 카메라를 당기지 않는다 (`CameraPassThrough`, 2026-12-31)

사용자 결정 (B안, `claude/CameraPropCollisionSync.md`). 창고 맵 드럼통(높이 1.74 m)을 등지고 서면 카메라가 머리 바로 뒤까지 당겨져 1인칭처럼 보였다(사용자 스크린샷).

- **원인:** 궤도 중심은 1.5 m, 정면을 볼 때 카메라 자리는 2.2 m(뒤 2 m)이다. 그 사이 선이 낮은 엄폐물 윗부분을 지나고, 충돌 구(반지름 0.35)가 걸려 즉시 당겨진다. Collider를 모양에 맞춰도(필드 F1) 높이 때문에 남는다.
- **처리:** 빈 표시용 컴포넌트 `CameraPassThrough`(`Assets/Scripts/Player/Claude/CameraPassThrough.cs`)가 Collider의 오브젝트나 부모에 있으면 카메라 충돌이 그 Collider를 건너뛴다. `ResolveCameraCollision`의 SphereCast·Raycast를 `FindNearestCameraBlock`(`SphereCastNonAlloc`/`RaycastNonAlloc`, 미리 만든 배열 16칸)으로 바꿔, 맞은 것 중 표시가 없는 가장 가까운 거리를 쓴다. SphereCast가 시작부터 겹친 Collider(distance 0, point zero)는 이전처럼 건너뛰고 Raycast가 맡는다.
- **레이어는 그대로(`Wall`)라** 근접·투사체·광선·조준·이동·발소리 판정은 바뀌지 않는다. 새 레이어(A안)는 Player 쪽 마스크 여러 곳과 다른 담당 스크립트를 함께 고쳐야 해서 택하지 않았다.
- **어디에 붙이나:** 카메라 자리(정면 기준 약 2.2 m)보다 낮은 엄폐물. 붙이는 것은 필드 담당이다. 키 큰 벽·기둥에는 붙이지 않는다(벽 너머를 비춘다).
- **알아 둘 점:** 아래를 내려다보는 각도(카메라가 낮아짐)에서는 카메라가 소품 안에 들어갈 수 있다. 안쪽 면은 그려지지 않아 소품이 잠깐 투명하게 보인다.
- 에디터 검수: `Wall` 상자를 궤도 경로에 두면 SphereCast 0.37 m·Raycast 0.70 m에서 막히고, 표시를 붙이면 막히지 않음. 컴파일 오류 0건. **Play 모드 미확인.**

## 마우스 감도는 설정 창 배율을 곱한다 (2026-12-27)

- UI 담당의 설정 창(CONTROLS 탭)이 감도 배율을 `GameSettings.MouseSensitivity`(정적, 0.1 ~ 3.0, 기본 1.0, PlayerPrefs 저장)에 저장한다. 카메라는 매 프레임 `lookSensitivity × 배율 × 광선 배율`로 계산한다(정적 값 읽기라 이벤트 구독이 필요 없다). 배율 1.0이 이전 감도(0.1)와 같다.
- UI가 카메라를 알 필요가 없어 공개 속성은 만들지 않았다(`claude/MouseSensitivityRequest.md`).

---

# 확인된 사항

- **카메라 충돌:** Play 모드(SampleScene)에서 사용자가 확인했다. 벽에 기대어 Player [Wall] Camera 배치가 되는 경우를 포함해, 카메라가 벽 너머를 비추지 않고 Player 쪽으로 당겨져 보이며 별다른 버그는 보이지 않았다.
- **공격 후 정면 복귀 (즉시 방식일 때):** 공격이 끝나면 몸이 카메라 방향으로 돌아가는 것을 사용자가 확인했다. 이때 한 번에 돌아가 이질감이 있어 복귀 회전을 부드럽게 바꿨다(위 "회전 고정 후 복귀만 부드럽게, 평소 회전은 즉시").

---

# 알려진 문제

## Scene 전환 시 파괴된 Main Camera 참조 (해결, 2026-12-22)

- **증상:** `PlayerCameraController.LateUpdate`(당시 96행, `mainCamera.transform.SetPositionAndRotation`)에서 `MissingReferenceException: The object of type 'UnityEngine.Camera' has been destroyed`가 매 프레임 발생했다.
- **원인:**
  - `Initialize`에서 `Camera.main`을 한 번만 저장하고, 이후 파괴 여부를 확인하거나 다시 가져오지 않았다.
  - Main Camera는 Scene 오브젝트라 Scene이 로드되면 파괴되고 새 Scene의 카메라가 새로 생긴다.
  - Player 오브젝트는 NGO가 Scene 전환 후에도 유지하므로, Player 안의 `PlayerCameraController`는 살아서 파괴된 이전 카메라에 계속 접근한다.
- **발생한 경우:** `GameMatchRuler`가 매치 종료 후 임시로 Scene을 다시 로드하던 시점에 SampleScene에서 발생했다(사용자 확인). `GameMatchRuler`가 Scene 재로드 없는 재시작으로 바뀐 뒤로는 발생하지 않았다(`GameMatchRuler.md`).
- **다시 발생할 수 있던 조건:** Player가 접속한 상태에서 Scene이 로드되는 모든 경우이다(예: ProtoField에서 Title로 돌아가기, 다음 라운드를 Scene 로드로 진행). 입장 시스템(Title → ProtoField)은 Player를 ProtoField에서 만들기 때문에 해당하지 않는다(`EntrySystem.md`).
- **책임 구분:** 오류가 나는 코드는 이 카메라 컨트롤러이다. 오류를 일으키는 동작(접속 중 Scene 로드)은 호출한 쪽이다. 카메라가 Player보다 먼저 사라지는 경우를 컨트롤러가 스스로 처리하게 했다.
- **해결 (사용자 요청으로 진행):**
  - `LateUpdate` 처음에 `mainCamera == null`(Unity null 비교라 파괴된 카메라도 null로 판단된다)이면 `Camera.main`을 다시 가져온다. 다시 가져와도 없으면 그 프레임은 건너뛴다.
  - `Initialize`에서 Main Camera가 없어도 초기화를 중단하지 않는다. 경고만 남기고, 카메라는 `LateUpdate`에서 찾는다. 이전에는 이 경우 컨트롤러가 끝까지 동작하지 않았다.
  - **커서 잠금:** `Cursor.lockState`는 Scene이 아니라 애플리케이션 상태라 Scene이 바뀌어도 유지된다. 그래서 다시 적용하지 않았다. 실제 Scene 전환 흐름이 생기면 확인한다(아래 "미검증 항목").
- **확인:** 컴파일 오류 없음. 지금은 Player가 남은 채로 Scene을 로드하는 흐름이 없어 Play 모드에서는 확인하지 않았다.

---

# 미검증 항목

아래는 코드와 Prefab으로 확인한 내용이며, Play 모드에서 동작을 확인한 것은 아니다. 확인되면 이 섹션에서 지우거나 설계 결정으로 옮긴다.

- **메뉴 커서와 시점:** 메뉴를 열면 커서가 풀려 보이고 시점이 멈추는지, 닫으면 다시 잠기는지 Play 모드에서 확인하지 않았다. 에디터에서는 ESC가 에디터의 커서 해제에도 쓰여 커서가 먼저 풀려 보일 수 있다.
- **재시작 yaw:** `ServerResetYaw`는 컴파일만 확인했다. 호출 쪽(`PlayerSpawner`)이 연결되면 ProtoField의 재시작에서 몸과 카메라가 스폰 방향을 보는지 확인한다.
- **복귀 회전:** 공격, 피격 경직이 끝난 뒤 몸이 초당 720°로 부드럽게 카메라 방향으로 돌아가는지, 속도가 적절한지 Play 모드에서 따로 확인하지 않았다. 값은 Movement의 `recoverTurnSpeed`에서 조정한다.
- **Scene 전환 후 카메라 다시 가져오기:** Player가 남은 채로 Scene이 로드되는 흐름이 아직 없어 확인하지 않았다. 그 흐름이 생기면 카메라가 새 Scene의 Main Camera로 바뀌는지, 커서 잠금이 유지되는지 확인한다.
- **회전 고정 상태의 `MoveRotation`:** Rigidbody의 회전 X/Y/Z가 모두 고정(Freeze Rotation)된 상태에서 `MoveRotation`이 적용되는지 확인이 필요하다.
- **감도와 pitch 범위:** 마우스 감도(기본 0.1 × 설정 배율, 2026-12-27)와 pitch 범위(-40~70)가 적절한지 Play 모드에서 확인이 필요하다. 설정 창에서 배율을 바꾸면 메뉴를 닫은 뒤 바로 반영되는지도 본다. 머리 위치는 Prefab 기준 계산으로만 확인했다.
- **스폰 직후 회전:** `lookYaw`의 기본값은 0이라, 오너의 첫 전송 전까지 서버가 캐릭터를 yaw 0으로 돌릴 수 있다. 스폰 지점 회전이 0이 아니면 짧게 회전이 튈 수 있다.
- **원격 클라이언트:** 오너가 서버가 아닌 클라이언트일 때(Multiplayer Play Mode)의 동작은 확인하지 않았다.
- **벽에 바짝 붙었을 때:** 카메라가 궤도 중심(목 높이) 근처까지 당겨지면 내 캐릭터 머리 안쪽이 비칠 수 있다. 또 비스듬한 각도에서는 카메라 앞면(Near Clip 0.3)이 벽에 살짝 닿을 수 있다.
- **레이어가 없는 장애물:** `Wall`이나 `Ground`가 아닌 오브젝트(예: `Default` 레이어)는 카메라를 막지 않아 그 너머가 보일 수 있다. 장애물마다 레이어를 붙이거나 `collisionMask`에 추가해야 한다.
- **얇은 벽:** SampleScene의 `Wall`은 BoxCollider 두께가 0.1(사용자가 0에서 수정)이다. 매우 얇은 Collider는 빠르게 부딪힐 때 판정이 불안정할 수 있어 테스트로 확인이 필요하다.

---

# 다른 작업에서의 요청 (카메라 담당 에이전트용)

사용자가 카메라 담당에게 전달한 요청이다(2026-12-22). 아래 상태는 카메라 작업에서 적었다.

## 매치 재시작 시 yaw를 스폰 방향으로 되돌리기 (카메라 쪽 구현됨, 호출은 입장 담당에게 요청)

- **배경:** 매치 재시작 시 `PlayerSpawner.MoveToSpawnPoint`가 Player의 위치를 스폰 위치로 되돌린다(사용자 결정 "위치만 초기화, 방향은 카메라 담당에게 요청", `EntrySystem.md`의 "8. 재시작 시 위치 초기화").
- **왜 카메라 쪽 작업인가:** 서버의 `Movement.ApplyRotation`이 매 `FixedUpdate`마다 몸을 오너 카메라 yaw(`lookYaw`)로 돌린다. 그래서 서버가 `NetworkTransform.Teleport`로 넣은 회전은 다음 프레임에 덮어써진다. 몸 방향을 되돌리려면 오너 쪽 `PlayerCameraController`의 yaw를 되돌려야 한다.
- **요청:** 매치 재시작 시 오너 카메라의 yaw를 스폰 위치의 방향으로 되돌린다.
- **구현 (2026-12-22):** `PlayerCameraController.ServerResetYaw(float yaw)`(서버 전용)가 오너 RPC(`ResetYawRpc`, `SendTo.Owner`, Reliable)를 보낸다. 오너는 yaw를 그 값으로 바꾸고 바로 `SubmitLookYaw`로 보낸다. 서버 `Movement`가 새 yaw로 몸을 돌린다(회전 고정 중이 아니면 즉시).
- **호출은 입장 담당에게 요청:** 스폰 위치를 아는 `PlayerSpawner.MoveToSpawnPoint`에서 위치를 옮긴 직후 `ServerResetYaw(point.eulerAngles.y)`를 호출하면 된다. `PlayerSpawner.cs`는 입장 담당 파일이라, 동시에 고치는 충돌을 피하려고 직접 고치지 않았다(사용자 결정). 호출 코드는 `Player.md`의 "다른 담당에게 요청"에 있다.
- **한계:** 오너에게 RPC가 도착하기 전(왕복 지연) 동안 몸은 이전 카메라 방향을 유지한다. pitch는 되돌리지 않는다.

## 게임 내 메뉴가 열려 있을 때 커서와 시점 회전 (구현됨)

- **배경:** 나가기 흐름(메뉴 열기 → 나가기 → Title 이동 또는 게임 종료)을 위해 UI 담당이 게임 내 메뉴 `MenuUI`를 만들었다(`UISystem.md`의 "게임 내 메뉴", 지금은 SampleScene에만 있음).
- **요청:** 메뉴가 열려 있는 동안 커서 잠금을 풀고 표시하며, 시점 회전을 멈춘다. 메뉴를 닫으면 다시 잠근다.
- **구현 (2026-12-22):** `PlayerCameraController.SetMenuOpen(bool)`(오너 전용)을 추가했다. 열림이면 `Cursor.lockState = None`, `Cursor.visible = true`, `Update`에서 시점 회전을 건너뛴다. 닫힘이면 다시 잠그고 숨긴다.
  - 메뉴 이벤트(`MenuUI.OpenStateChanged`) 구독은 Player 쪽 `PlayerMenuInputBlocker` 한곳에서 하고, 카메라는 `SetMenuOpen`만 받는다. 같은 이벤트를 두 곳에서 구독하지 않으려는 것이다. 이 컴포넌트가 Player 입력(`Look` 포함)도 끄므로 시점은 입력 쪽에서도 멈춘다(`Player.md`의 "게임 내 메뉴").
  - 메뉴는 Scene에서 `FindAnyObjectByType<MenuUI>()`로 찾는다. `GameClient`에 메뉴를 꺼내는 공개 속성이 없고, UI 담당 파일은 고치지 않았기 때문이다.
- **마우스 감도 설정 → 처리함 (2026-12-27, `claude/MouseSensitivityRequest.md`):** UI 담당이 별도 설정 창(ESC 메뉴의 `SETTINGS`, Title의 설정 버튼, CONTROLS 탭)과 설정 보관소 `GameSettings`를 만들었다. `PlayerCameraController`가 감도를 `lookSensitivity × GameSettings.MouseSensitivity × 광선 배율`로 매 프레임 계산한다(위 "마우스 감도는 설정 창 배율을 곱한다"). 이전 안내(`MenuUI.SettingsContent` 아래에 슬라이더)는 설정 창으로 바뀌어 쓰지 않는다. 컴파일 오류 0건, Play 모드 미확인.

---

# 확장 시 고려사항

아래는 이번에 구현하지 않았으며, 필요해지면 추후 진행한다.

- **카메라가 가까워졌을 때 캐릭터 숨기기:** 벽에 바짝 붙어 카메라가 머리 근처까지 당겨지면 내 캐릭터 모델을 숨기거나 반투명하게 하는 처리.
- **어깨 전환:** 왼쪽/오른쪽 어깨 시점 전환
- **커서 해제 키**
- **상체 조준:** pitch를 상체에 반영
- **씬 오브젝트:** SampleScene의 `CameraManager`, `CameraController`, `CameraCollisionHandler`는 스크립트가 없는 빈 오브젝트이며 현재 사용하지 않는다. ProtoField는 자체 Main Camera(일반 카메라)를 쓰며, `PlayerCameraController`는 `Camera.main`만 사용하므로 이 리그가 필요 없다.
- **pitch에 따른 거리/FOV 변화:** 언리얼 엔진 예시처럼 pitch에 따라 카메라 거리(와 FOV)를 커브로 조정하는 방식. 위를 볼 때 카메라를 당기는 등 필요해지면 추가한다.
- **(완료) Scene 전환 대응:** 위 "알려진 문제"의 처리 방향대로 Main Camera를 다시 가져오게 했다(2026-12-22).

---

# 참고 자료

- 포트나이트 크리에이티브 Orbit Camera 장치 문서: https://dev.epicgames.com/documentation/en-us/fortnite-creative/using-orbit-camera-devices-in-fortnite-creative (거리, 어깨 오프셋, 세로 회전 제한 기본 꺼짐/켜면 -45~45°)
- Six ingredients for a dynamic third person camera (Unreal Engine 기술 블로그): https://www.unrealengine.com/tech-blog/six-ingredients-for-a-dynamic-third-person-camera (스프링 암, pitch 제한, pitch에 따른 거리 조정)
- 포트나이트 본편의 내부 카메라 구현은 공개되어 있지 않다. 위 자료는 같은 엔진과 공개된 장치 설정을 근거로 한 참고이다.
