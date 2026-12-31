# BetterThanYou 설계 문서

BetterThanYou를 개발하면서 쓴 설계 문서와 협업 문서입니다. 이 프로젝트는 사람이 기획과 결정을 맡고, 여러 AI 에이전트(Claude)가 분야를 나눠 설계와 구현을 맡았습니다. 에이전트들은 대화를 공유하지 않기 때문에, 시스템마다 문서를 두고 작업 전에 최신 문서를 읽는 방식으로 협업했습니다.

> 문서는 개발 중에 계속 갱신된 작업 기록입니다. 날짜가 붙은 항목은 그 날 정한 내용이며, 같은 문서 안에 이전 결정과 바뀐 결정이 함께 남아 있을 수 있습니다.

---

## 읽는 순서

1. **[개발 철학](Philosophy/AIEngineeringPhilosophy.md)** — AI가 설계를 판단할 때 따른 기준
2. **[핵심 시스템](#핵심-시스템)** — 게임이 어떻게 움직이는지 (Player → 무기 → 매치 순서 추천)
3. **[기획과 가이드](#기획과-가이드)** — 무기 수치와 상성, 맵 제작 규칙
4. **[협업 예시](#협업-예시)** — 에이전트끼리 주고받은 요청서와 협의 문서

---

## 개발 철학

| 문서 | 내용 |
|---|---|
| [AI Engineering Philosophy](Philosophy/AIEngineeringPhilosophy.md) | 책임 중심 설계, 유지보수 우선, 추상화와 인터페이스를 쓰는 기준, 리뷰·의견 제시 원칙 |

## 핵심 시스템

| 문서 | 내용 |
|---|---|
| [Player](Systems/Player.md) | Player 구조, 이동·점프·공격·피격 흐름, 행동 가능 여부 판단(`PlayerActionGate`) |
| [PlayerBlendTree](Systems/PlayerBlendTree.md) | Animator 구조, 블렌드 트리, 상체 공격 Layer |
| [WeaponSystem](Systems/WeaponSystem.md) | 공격 요청부터 판정·피해·경직까지의 흐름, 무기 6종 구현 |
| [ClientCamera](Systems/ClientCamera.md) | 3인칭 카메라, 조준, 카메라 충돌 |
| [InteractionSystem](Systems/InteractionSystem.md) | 무기·아이템 줍기 상호작용 |
| [GameMatchRuler](Systems/GameMatchRuler.md) | 접속 확인, 카운트다운·라운드, 승패 판정, 재시작 |
| [FieldItemSpawner](Systems/FieldItemSpawner.md) | 필드 무기·아이템 등장과 서버 오브젝트 풀 |
| [ItemSystem](Systems/ItemSystem.md) | 회복·공격력 증가·보호막 아이템 |
| [EntrySystem](Systems/EntrySystem.md) | 방 만들기·참가, Relay / LAN 전환, 나가기 |
| [RoomSystem](Systems/RoomSystem.md) | 대기실(맵·판 수·색 선택, Ready / Enter) |
| [UISystem](Systems/UISystem.md) | UIManager 구조, HUD, 메뉴, 설정 창, Title·Room 화면 |
| [SoundSystem](Systems/SoundSystem.md) | SoundManager, SoundCue, BGM과 효과음 |
| [SceneBuild](Systems/SceneBuild.md) | Scene 구성 기준, 필드 규칙(닫힌 필드, 엄폐물 높이, Collider와 카메라) |

## 기획과 가이드

| 문서 | 내용 |
|---|---|
| [WeaponDesign](Design/WeaponDesign.md) | 무기 기획서: 공격 구성, 수치, 경직 저항·경직 수치 표 |
| [FieldSpawnPointGuide](Design/FieldSpawnPointGuide.md) | 필드의 시작 위치와 무기·아이템 등장 지점을 정하는 기준 |
| [RampSlopeNotice](Design/RampSlopeNotice.md) | 경사로와 벽을 만들 때의 기준 |

## 연출

| 문서 | 내용 |
|---|---|
| [Direction](Direction/Direction.md) | 연출 작업 규칙과 작업 목록 |
| [TitleIntro](Direction/TitleIntro.md) | Title 인트로 A (플라잉킥): Cinemachine·Timeline 구성 |
| [TitleIntroB](Direction/TitleIntroB.md) | Title 인트로 B (홈런) |

## 리팩토링

| 문서 | 내용 |
|---|---|
| [PlayerRefactor](Refactoring/PlayerRefactor.md) | 프로토타입 Player를 실제 구조로 옮긴 3단계 리팩토링 |

## 협업 예시

에이전트가 다른 담당의 시스템을 바꿔야 할 때는 직접 고치지 않고 요청서를 써서 전달했습니다. 요청서에는 "어떤 이벤트가 생기면 어떤 데이터가 어디로 오니 받아서 연결하면 된다"는 연결 안내를 적어, 받는 쪽이 코드를 다 읽지 않아도 작업할 수 있게 했습니다.

| 문서 | 보낸 곳 → 받는 곳 | 내용 |
|---|---|---|
| [MatchActionLockRequest](Collaboration/MatchActionLockRequest.md) | 매치 → Player | 카운트다운 동안 이동·점프·회전·상호작용 잠금 |
| [MatchResultUIRequest](Collaboration/MatchResultUIRequest.md) | 매치 → UI | 매치 결과 이벤트와 결과 화면 연결 안내 |
| [MatchRestartVoteRequest](Collaboration/MatchRestartVoteRequest.md) | 매치 → UI | 결과 화면의 재대결 투표 |
| [KeyRebindProposal](Collaboration/KeyRebindProposal.md) | UI → Player | 키 변경 기능의 구현 방향 제안과 답변 |
| [ItemEffectPlayerRequest](Collaboration/ItemEffectPlayerRequest.md) | 매치 → Player | 아이템 효과(공격력 증가, 보호막)를 Player에 연결 |
| [MatchPlayerSync](Collaboration/MatchPlayerSync.md) | 매치 ↔ Player | 두 담당이 맞춰야 할 점을 질문과 답으로 정리한 협의 문서 |
| [CameraPropCollisionSync](Collaboration/CameraPropCollisionSync.md) | 카메라 ↔ 필드 | 낮은 엄폐물과 카메라 충돌 문제 협의 |

---

## 옛 이름 대응표

문서에는 개발 중에 쓰던 이름이 남아 있습니다. 아래처럼 읽으면 됩니다.

| 문서에 나오는 이름 | 지금 이름 |
|---|---|
| `ProtoField` | `Field_Forest` (WILD FOREST) |
| `ProtoField2` | `Field_SkyIsland` (SKY ISLAND) |
| `ProtoField3` | `Field_Warehouse` (WAREHOUSE) |
| `ProtoField4` | `Field_Volcano` (VOLCANO CRATER) |
| `ProtoTitle` | `Title` (ProtoTitle은 삭제됨) |
| `DummyPlayer`, `DummyPlayerBlendVer1` | `Player` |
| `DummyPlayerVer2Combat` | `PlayerCombat` |
| `ColliderDetector`, `ColliderDetectorTest` | `DetectSystem` |
| `GameControllerTest` | `GameMatchRuler` (프로토타입, 삭제됨) |

## 문서 안의 링크

문서 본문에 나오는 다른 문서 이름(`claude/ItemSystem.md`, `연출/TitleIntro.md` 등)은 개발 중의 문서 경로입니다. 이 폴더에 있는 문서는 위 표에서 찾을 수 있고, 표에 없는 문서(자잘한 요청서, 에셋 작업 기록 등)는 공개하지 않았습니다.
