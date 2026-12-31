# Title 인트로 B: 홈런 (배트)

> 상태: **확정 (2026-12-29 01:50, 사용자 완료 사인).** 수정 1 ~ 5를 반영한 지금 모습으로 정했다. 인트로 A와 함께 무작위로 나온다. 아래 "만든 결과" 표는 수정 1 기준 값이고, 이후 바뀐 것은 각 "수정" 절에 있다.
> 담당: 연출 담당(Claude). 기준 문서: `연출/연출.md`. 흐름 관리·UI 등장·Skip·BGM은 인트로 A와 같다(`연출/TitleIntro.md`). **코드 변경 없음.** `TitleIntroDirector.intros`에 넣어 A/B 중 무작위로 나온다.

---

# 스토리보드와 결정 (사용자, 2026-12-29)

| 컷 | 그림 | 결정 |
|---|---|---|
| 1 | 배트를 어깨 위로 든 자세 | 타석 준비 자세 |
| 2 | 배트 클로즈업, 휘두르는 선 | 배트가 휘둘러지는 순간을 크게 |
| 3 | 휘두른 뒤 자세, OtherPlayer가 위로 날아감 | **OtherPlayer는 맞는 순간 화면에 들어온다** |
| 4 | 배트를 든 자세, 하늘에 별 | 그림은 **휘두르고 뒤로 도는 것**. 휘두른 뒤 **배트를 어깨에 걸친다** |
| 5 | Player 뒤통수, OtherPlayer가 위에서 떨어짐 | Player 뒤에서 잡은 구도 |
| 6 | Player 얼굴 클로즈업, 옆에 OtherPlayer | OtherPlayer는 **옆에 떨어져 눕는다**. **포인트: 어깨 너머로 OtherPlayer가 보인다** |
| 7 | UI 연출 | 인트로 A와 같음 |
| 8 | 동일 | 컷 6 장면이 UI 뒤 배경으로 남고 반복 |

---

# 수정 1 (사용자, 2026-12-29 01:29)

| 요청 | 반영 |
|---|---|
| 배트를 오른손이 아닌 **왼손**에 쥐면 휘두르는 모션이 더 자연스럽다 | 배트 슬롯을 왼손 뼈로 옮김. 위치·회전은 Player Prefab의 `LWeaponSlot`과 같다(왼손 뼈 기준 (0, 0.09, 0.04), Z 270°). 어깨에 걸치는 자세(`TitleBatShoulder`)도 **왼팔**로 다시 만듦 |
| 날아오른 뒤 반짝 → 뒤로 돌기가 아니라, **날아오를 때 Player가 돌면서 반짝** | 날아가는 동안(2.25초~) 바로 돌아선 Player 앞 카메라로 넘어가고, 2.3 ~ 2.9초에 돌면서 2.75 ~ 3.5초에 별이 반짝. 따라 올려다보는 카메라(`CM_B3b_Fly`)는 뺐다(꺼 둠) |
| **UI가 나오는 구도로 바꾼 뒤**, OtherPlayer가 **떨어지면서 UI 연출** | 별 다음(3.5초) 바로 마지막 구도(`CM_B6_Close`)로 넘어가고, 3.6 ~ 4.15초에 OtherPlayer가 위에서 떨어져 어깨 너머에 눕는다. UI는 3.7초부터(떨어지는 중에 `I'M`). 뒤에서 잡던 컷(`CM_B5_Behind`)은 뺐다(꺼 둠) |

전체 길이 11.5 → **9.0초**.

# 수정 2 (사용자, 2026-12-29 01:34)

| 요청 | 반영 |
|---|---|
| 마지막 구도에서 **Player 손만** 조절 (배트가 손에 얹힌 모양) | 원인: 대기 자세(`HumanM@Idle01`)의 손가락이 펴져 있어 배트가 손바닥 위에 놓인 것처럼 보였다. `TitleBatShoulder`, `TitleTurnLead`의 **왼손 손가락을 말아 쥐게** 했다(손가락 굽힘 -0.95, 엄지 -0.4, 벌림 0). 왼팔 근육값도 다시 찾아 손은 어깨 앞 아래, 배트는 어깨 위를 지나 뒤로 가게 맞췄다(배트 몸통이 어깨 위 점을 지나는 조건 추가) |
| 돌아설 때 **상체가 먼저** 돌게 | 새 자세 클립 `TitleTurnLead`(배트 걸친 자세 + 허리·가슴·윗가슴 비틀기 1.0, 목·고개 돌리기 0.8, 도는 방향으로)를 2.25 ~ 3.0초에 넣어, 휘두른 끝 자세 → 비튼 자세(0.42초 섞임) → 걸친 자세(0.25초 섞임)로 이어지게 했다. 몸 전체(루트) 회전은 2.45 ~ 3.05초로 0.15초 늦췄다. 잰 값: 2.65초에 어깨선 80° / 골반 -17°, 2.8초에 145° / 57° → 상체가 약 90° 앞서 돈다 |

# 수정 3 (사용자, 2026-12-29 01:39)

| 문제 | 원인과 반영 |
|---|---|
| 번쩍 연출 중 화면 위쪽에 OtherPlayer로 보이는 붉은 점 | 2.9 ~ 3.6초에 OtherPlayer를 멀리 보내 숨겼는데, 보낸 자리(경로 값 (2.5, 60, 120))가 `CM_B4_Turn` 화면 위쪽 안에 들어와 작은 점으로 보였다. `Intro_B_OtherMove`의 숨김 자리를 바닥 아래 (2.5, -100, 0)으로 바꿔 `CM_B4_Turn`, `CM_B6_Close` 어느 화면에도 들어오지 않게 했다(카메라 시야 계산과 렌더로 확인) |

# 수정 4 (사용자, 2026-12-29 01:42)

| 요청 | 반영 |
|---|---|
| 맨 앞에 1초 정도 **걷는 연출** | 0 ~ 1.3초 `HumanM@Walk01_Forward`(반복)로 걸어 들어온다. 루트는 0 ~ 1.15초에 z -1.3 → 0으로 이동(Player Move 트랙 시작 위치를 (0, 0, -1.3)으로 맞춤). 걷기 끝에서 0.55초 섞어 타석 자세로 들어간다: `Stance Hold`(`Baseball Hit` 첫 자세, 0.75 ~ 1.5, 속도 0.01로 사실상 정지) → `Baseball Hit` 1.5초부터 |
| 그 뒤 | **이후 모든 시각이 1초씩 늦어졌다.** 길이 9.0 → **10.0초**, `uiStartTime` 3.7 → **4.7**, `loopStartTime` 7.0 → **8.0**. `CM_B1_Stance`는 0 ~ 2.6초. 아래 "만든 결과" 표의 시각은 수정 4 이전 값이므로 1초를 더해 읽는다 |

백업: 백업 폴더 (`Intro_B.playable`, `Intro_B_PlayerMove.anim`).

# 수정 5 (사용자, 2026-12-29 01:47)

| 요청 | 반영 |
|---|---|
| 뒤돌 때 카메라가 Player의 **허리 밑을 보여주지 않게** | `CM_B4_Turn`(3.25 ~ 4.5초)을 Player 쪽으로 당기고 올렸다: 위치 (40.2, 1.0, -3.2) → **(40.1, 1.4, -1.6)**, 기울기 X 344.4° → **347°**(Y 7.1°, FOV 50 그대로). 컷 전체에서 골반 뼈가 화면 아래 밖(뷰포트 y ≤ -0.04)에 있고, 머리는 0.32 ~ 0.37, 별은 0.57, 날아가는 OtherPlayer는 화면 안에 남는다 |

# 만든 결과 (Timeline `Intro_B.playable`, 9.0초, 수정 1 반영 — 수정 4 이후는 각 시각 +1초)

| 시각 (초) | 컷 | 내용 | 카메라 |
|---|---|---|---|
| 0 ~ 1.6 | 1 | 타석 준비 자세(`Baseball Hit` 첫 자세를 0.5초 유지한 뒤 재생 시작). 배트는 **왼손** | `CM_B1_Stance`: 옆 앞쪽, FOV 38, 고정 |
| 1.6 ~ 1.88 | 2 | 배트를 휘두름 | `CM_B2_Bat`: 배트 가까이, FOV 40, 고정 |
| 1.75 ~ 1.92 | 3 | OtherPlayer가 오른쪽에서 뛰어들어 1.92초(클립 치는 순간 1.42초)에 배트에 맞음 | `CM_B3_Hit`: 앞 대각선, FOV 48, 고정 (1.88 ~ 2.25) |
| 1.92 ~ 3.05 | 4 | OtherPlayer가 회전하며 하늘로 날아감. **동시에** Player가 상체부터 돌며(2.25 ~ 3.0 `TitleTurnLead`) 몸 전체가 2.45 ~ 3.05초에 180° 돌고, 배트를 어깨에 걸침(`TitleBatShoulder` 2.75초부터) | `CM_B4_Turn`: 돌아선 Player 앞 아래에서 하늘 쪽, FOV 50, 고정 (2.25 ~ 3.5) |
| 2.75 ~ 3.5 | 4 | OtherPlayer가 닿은 하늘 자리에서 별이 반짝(2.95초 가장 큼). 2.9초에 OtherPlayer는 바닥 아래로 옮겨 숨김(수정 3) | 〃 |
| 3.5 ~ | 6 | 바로 마지막 구도: 어깨에 배트를 걸친 Player를 위에서 잡음 | `CM_B6_Close`: Player 앞 위 (-0.2, 1.9, -1.3)에서 (-0.9, 0.9, 1.2)를 봄, FOV 50, 고정 (끝까지) |
| 3.6 ~ 4.15 | 6~7 | OtherPlayer가 위에서 떨어져 **어깨 너머 바닥에 눕는다**(`HumanM@CombatDeath01` 1.0초부터, 끝 자세 유지) | 〃 |
| 3.7 | 7 | 떨어지는 중에 `I'M` 로고 + BGM (`uiStartTime` 3.7) → 4.7 로고 → 5.5 ~ 6.5 버튼 | 〃 |
| 7.0 ~ 9.0 반복 | 8 | `loopStartTime` 7.0 | 〃 |

## 구조

```
TitleIntro/Intro_B_HomeRun  (월드 (40, 0, 0), PlayableDirector + TitleIntroSequence)
├─ Stage/Floor
├─ TitlePlayer           (Prefab 인스턴스, 원점, 왼손 뼈 아래 TitleBatSlot/Bat 추가)
├─ TitleOtherPlayer      (Prefab 인스턴스, 시작 (6, 1, -2) = 화면 밖)
├─ Cameras/CM_B1_Stance, CM_B2_Bat, CM_B3_Hit, CM_B4_Turn, CM_B6_Close  (CM_B3b_Fly, CM_B5_Behind는 수정 1에서 빼고 꺼 둠)
└─ StarAnchor/Star       (B4 카메라를 향한 Quad + Animator)
```

- 인트로 A와 겹치지 않게 x 40에 두었다(편집할 때 보기 편하게). 뽑히지 않은 인트로는 꺼진다.
- 배트는 게임 배트 무기와 같은 메시 `baseball_bat_001`과 재질을 썼다. 붙는 자리는 Player Prefab의 `LWeaponSlot`과 같다(왼손 뼈 기준 (0, 0.09, 0.04), Z 270°, 수정 1). 게임 무기 Prefab은 바꾸지 않았다.

## 트랙

| 트랙 | 대상 | 내용 |
|---|---|---|
| Player Move | `TitlePlayer` 루트 | 방향만: 2.45 ~ 3.05초 0° → 180° (수정 2) |
| Player Body | `TitlePlayer/Model` | `Baseball Hit` 0.5 ~ 2.67(앞은 첫 자세 유지) → `TitleTurnLead` 2.25 ~ 3.0(0.42초 섞임) → `TitleBatShoulder` 2.75 ~ 끝(0.25초 섞임, 반복) |
| OtherPlayer Move | `TitleOtherPlayer` 루트 | 위치·회전 경로 `Intro_B_OtherMove.anim`. **트랙 시작 위치 (6, 1, -2), 회전 Y -90°**(경로가 처음 값 기준 상대값이라 맞춰 둠) |
| OtherPlayer Body | `TitleOtherPlayer/Model` | `HumanM@Fall01` 0 ~ 4.2(반복) → `HumanM@CombatDeath01` 4.1부터(1.0초부터, 끝 자세 유지) |
| Star | `StarAnchor/Star` | 크기·Z 회전 `Intro_B_Star.anim` (2.75 ~ 3.5초만 보임) |
| Camera | Main Camera의 Brain | 위 표 |

## 새 파일

| 파일 | 내용 |
|---|---|
| `Assets/Animation/Claude/Title/TitleBatShoulder.anim` | 배트를 **왼쪽** 어깨에 걸친 자세(2초 반복, 숨쉬기). `HumanM@Idle01` 첫 자세 + 왼팔 근육값(손이 어깨 앞, 배트 끝이 어깨 뒤 위로 가게 찾음). 고개 조금 기울임. 수정 1에서 오른팔 → 왼팔로 다시 만듦 |
| `Assets/Animation/Claude/Title/TitleTurnLead.anim` (수정 2) | 돌아서는 동안 상체가 먼저 돌게 하는 자세. `TitleBatShoulder`와 같은 팔·손 + 허리·가슴 비틀기, 목·고개 돌리기 |
| `Assets/Timeline/Claude/Title/Intro_B.playable`, `Intro_B_PlayerMove.anim`, `Intro_B_OtherMove.anim`, `Intro_B_Star.anim` | Timeline과 경로 |
| `Assets/Prefabs/Claude/Title/Textures/TitleStar.png` | 4갈래 별 + 빛 번짐 그림(256px, 코드로 만듦) |
| `Assets/Prefabs/Claude/Title/Materials/TitleStar.mat` | URP Unlit, 투명·더하기(Additive), 노란빛 |
| `DirectionAnimationEventSink.cs` (수정) | `Baseball Hit`의 `OnSwapWeaponToLeftHand` 이벤트를 받는 빈 함수 추가(없으면 콘솔 오류) |

---

# 확인

**확인함 (2026-12-29):** 처음 버전을 Play 모드 캡처 12장으로 확인했고, 별이 일찍 거꾸로 보이던 곡선 문제를 고쳤다. 수정 1 뒤 다시 Play 캡처 12장으로 왼손 배트, 날아가며 돌기·별, 마지막 구도에서 떨어지며 UI가 나오는 것을 확인했다. 컴파일 오류 0건.

**사용자가 볼 것:**
- 왼손으로 쥔 타석 자세와 휘두르기.
- 배트를 쥔 손(수정 2에서 손가락을 말아 쥠). 마지막 구도에서는 배트가 거의 세워져 보인다(위에서 보는 각도라).
- 돌아설 때 상체가 앞서 도는 정도(지금 약 90°).
- 마지막 장면에서 UI(`Create Room`, 상태 상자)가 누운 OtherPlayer를 일부 가린다.
