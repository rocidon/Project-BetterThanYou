# 연출

> 이 문서는 게임 연출 작업의 기준 문서이다. 연출 담당(Claude)이 관리한다.
> 연출 작업은 **작업마다 문서 하나**를 만들어 이 `연출/` 폴더에 둔다. 아래 "연출 작업 목록"에 모든 작업 문서를 적는다.

---

# 연출 담당의 작업 규칙 (사용자 결정, 2026-12-28)

1. 작업 전에 관련 시스템 문서(아래 "엮일 만한 문서")를 프로젝트의 최신본으로 먼저 읽는다.
2. 설계안(무엇을, 어디에 연결, 영향 범위)을 제시하고 승인을 받은 뒤 구현한다.
3. **이미 구현된 다른 담당 시스템을 바꿔야 하면** 직접 고치지 않는다. 담당자에게 전달할 요청서를 요청별로 따로 만들어 프로젝트에 올린다. 요청서에는 "어떤 이벤트가 생기면 어떤 데이터가 어디로 오니 받아서 연결하면 된다"는 연결 안내를 적는다.
4. **연출에 필요한 새 시스템은 연출 담당이 만든다.** 만들면 반드시 문서로 정리해 이 폴더에 올린다.
5. 새 파일은 기능 폴더 안의 `Claude` 폴더에 두고 `namespace ClaudeScript`를 쓴다. 연출 스크립트는 `Assets/Scripts/Direction/Claude/`, 연출 Prefab은 `Assets/Prefabs/Claude/Title/`, Timeline은 `Assets/Timeline/Claude/`, 연출 클립은 `Assets/Animation/Claude/Title/`.
6. 연출 확인용 캡처는 프로젝트 폴더의 별도 캡처 폴더(Assets 밖)에 둔다.
7. 연출 인물 Prefab(`TitlePlayer`, `TitleOtherPlayer`)은 게임 Player 모델(`Assets/Model/Player/Y Bot (1).fbx`)을 쓴다. 게임 모델이 바뀌면 함께 바꾼다.

---

# 연출 작업 목록

| 작업 | 문서 | 상태 |
|---|---|---|
| Title 인트로 연출 (3D 애니메이션 → UI 등장 → BGM → UI 연출) | `연출/TitleIntro.md` | **만듦 (2026-12-28).** 인트로 A(플라잉킥). Skip·BGM은 사용자 확인 대기. 알림: `연출/TitleIntroUINotice.md`(UI), `연출/TitleIntroSoundNotice.md`(사운드), `연출/TitleIntroEntryNotice.md`(입장) |
| Title 인트로 B: 홈런 (배트) | `연출/TitleIntroB.md` | **확정 (2026-12-29).** A/B 무작위 |
| Title UI 배경음 맞춤 펄스 (스피커 울림) | `연출/TitleMusicPulse.md` | Title 인트로의 ④로 만듦 (`MusicPulse`, A안). 곡이 없어 움직임 미확인 |
| Title Join 펼침 연출 (입력 칸·Enter가 Join에서 나오고 빨려 들어감) | `연출/TitleJoinReveal.md` | **만듦 (2026-12-29).** 나오기 동작함. 접히기는 UI 담당 변경 대기: `연출/TitleJoinRevealUIRequest.md` |

---

# 엮일 만한 문서

연출 작업이 기대거나 요청을 보낼 수 있는 시스템이다. 작업마다 해당 문서를 다시 읽고 시작한다.

## 화면·카메라

| 문서 | 담당 | 연출과 엮이는 것 |
|---|---|---|
| `ClientCamera.md` | 카메라 담당 | 화면 흔들림, 줌, 매치 시작·승리 카메라, 재시작 시 시점 |
| `UISystem.md` | UI 담당 | 모든 UI 구조. Title UI 배치, HUD, 결과 화면, 카운트다운. "확장 시 고려사항"에 Title Cinemachine 연출(보류), DOTween 검토 메모가 있다 |
| `EntrySystem.md` | 입장 담당 | Title 화면 구성과 입장 흐름. Title 오브젝트를 건드리는 연출은 `TitleConnectionUI`가 켜고 끄는 오브젝트(`SetActive`)를 피해야 한다 |
| `SceneBuild.md` | 씬 담당 | Scene 목록, 빌드 순서, 필드 규칙 |

## 매치 흐름 (시작·종료·승패 연출)

| 문서 | 담당 | 연출과 엮이는 것 |
|---|---|---|
| `GameMatchRuler.md` | 매치 담당 | 매치 상태(대기 → 카운트다운 → 진행 → 종료), 라운드 시간, 재시작 |
| `claude/MatchResultUIRequest.md` | UI/매치 | `GameClient`의 `MatchStarted`, `MatchResultReceived`, `ReturningToTitle` 이벤트 |
| `claude/MatchTimerUIRequest.md` | UI/매치 | `CountdownStarted`, 남은 시간 데이터 |
| `claude/MatchActionLockRequest.md` | 매치/Player | 카운트다운·종료 중 행동 잠금 |
| `claude/MatchPlayerSync.md` | 매치 | Player 동기화 |

## 타격감·전투

| 문서 | 담당 | 연출과 엮이는 것 |
|---|---|---|
| `WeaponSystem.md` | 무기 담당 | 공격 요청과 타격 처리 흐름, `Player.HitEffectRequested` 같은 타격 신호 |
| `Player.md` | Player 담당 | Player 구조, 피격·상태 이벤트 |
| `WeaponDesign.md` | 기획 | 무기별 의도(연출의 강약 기준) |
| `claude/HitStunMotionRequest.md` | Player/Animator | 피격 경직 모션 |
| `PlayerBlendTree.md` | Animator | 이동·공격 애니메이션 |

## 이펙트

| 문서 | 담당 | 연출과 엮이는 것 |
|---|---|---|
| `claude/EffectWork.md` | 이펙트 담당 | 이펙트 작업 현황 |
| `claude/WeaponEffect.md` | 이펙트 담당 | 무기 이펙트 등록 방법 |
| `claude/EffectRegistrationRequest.md` | 이펙트 | 이펙트 등록 요청 |
| `claude/AttackEffectAnchorRequest.md` | 이펙트/무기 | 공격 이펙트 위치 기준점 |
| `claude/ShockwaveEffectRequest.md` | 이펙트 | 충격파 이펙트 |
| `claude/GloveStepAfterimageProposal.md` | 이펙트/무기 | 글러브 스텝 잔상 |
| `claude/WeaponBreakDissolveRequest.md` | 이펙트/무기 | 무기 파괴 디졸브 |
| `claude/ItemBuffEffectNotice.md` | 아이템 | 버프 이펙트 |

## 필드 아이템

| 문서 | 담당 | 연출과 엮이는 것 |
|---|---|---|
| `FieldItemSpawner.md` | 스폰 담당 | 무기·아이템 등장 흐름 |
| `claude/FieldItemAppearEffectRequest.md` | 이펙트/스폰 | 등장 이펙트 |
| `claude/FieldItemAppearPickupRequest.md` | 스폰/상호작용 | 등장·줍기 |
| `claude/ItemSystem.md` | 아이템 담당 | 회복·보호막·공격력 아이템 |
| `InteractionSystem.md` | 상호작용 담당 | 줍기 대상의 연출(대상이 자기 연출을 가진다는 원칙) |

## 사운드

| 문서 | 담당 | 연출과 엮이는 것 |
|---|---|---|
| `claude/SoundSystem.md` | 사운드 담당 | `SoundManager`(BGM 2채널 페이드, 효과음), `SoundCue`, `SceneMusic`, 볼륨 설정. Title BGM `SC_Music_Title`은 **클립이 아직 없다** |
| `claude/SoundAssetRequest.md` | 사운드 에셋 | 소리 파일 준비 |
| `claude/WeaponSoundRequest.md` | 무기/사운드 | 공격음·타격음 |
| `claude/MatchSoundUIRequest.md` | UI/사운드 | 경고음, 승리·패배 곡 |

---

# 연출 공통 원칙

- **연출은 보이는 것만 바꾼다.** 판정, 네트워크, 데이터에는 손대지 않는다. 연출이 꺼져도 게임은 똑같이 동작해야 한다.
- **네트워크 신호를 새로 만들지 않는다.** 모든 화면에 이미 오는 신호(매치 이벤트, 타격 RPC, 애니메이션 이벤트)를 받아 각 화면에서 연출한다(사운드 시스템과 같은 방식).
- **다른 시스템의 값을 덮어쓰지 않는다.** 같은 오브젝트의 위치·크기·`SetActive`를 다른 코드가 쓰고 있으면, 그 위에 덧붙이는 방식(자식 오브젝트, 곱하기)을 쓴다.
- 일시정지(`timeScale`)와 관계없게 실제 시간(`unscaledDeltaTime`)으로 움직인다. 멀티플레이라 게임이 멈추지는 않지만 결과 화면 등 실제 시간 기준 UI와 맞춘다.
