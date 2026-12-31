# SoundSystem

> 이 문서는 사운드 시스템의 현재 상태와, 다른 담당(UI 등)과 주고받을 요청을 모아 두는 문서이다.
> **(2026-12-27) 사운드 시스템(재생부)을 만들었다.** 담당: 사운드 시스템 담당(Claude, 매치/필드 담당과 같은 대화). 컴파일 오류 0건, **Play 모드 미확인.** 소리 파일은 아직 없다.

---

# 현재 상태 (2026-12-28 갱신)

| 항목 | 상태 |
|---|---|
| 재생부 `SoundManager`, 소리 데이터 `SoundCue`, Scene BGM `SceneMusic` | **만듦** (아래 "구조") |
| 볼륨 설정 연결 (설정 창 SOUND 탭) | **처리함** (아래 "1. 볼륨 설정 연결") |
| Title BGM | `Title` Scene에 `SceneMusic` 배치, Cue `SC_Music_Title` 연결. **곡 2개 연결함 (2026-12-28, UI 담당)**: `Title_Pop_Rock`(1:40), `Title_Pop_Rock_and_Metal`(2:20), `Assets/SoundAssets/BGM/TitleBGM/`. Title에 들어올 때 둘 중 하나를 무작위로 골라 반복한다(사용자 결정, 지금 `PickClip` + `loop` 동작 그대로, 코드 변경 없음). **Play 모드 미확인** |
| 무기 효과음 (Cue 30개, 클립 25개) | **Import됨 (2026-12-28, 사용자).** 등록 안내 `claude/SoundDeliveryRequest.md`, 목록 `SoundEffect/WeaponSoundEffectList.md` |
| 무기 공격음·타격음 연결 (칸 추가, 재생) | **처리함 (2026-12-28, Player·무기 담당).** `PlayerEffectSpawner`가 `PlaySfxAt`으로 재생. 칸 `attackSound`, `hitSound`, `chargeSound`, `wallStunSound`, `parrySound`, `ShockwaveData.sound`, `ProjectileData.launchSound`, `PlayerWeaponHolder.breakSound`. 새 Rpc는 망치 벽 충돌(`WallStunRpc`) 하나. 상세 `claude/WeaponSoundRequest.md`, `WeaponSystem.md`의 "무기 효과음". **Play 모드 미확인** |
| 승리·패배 곡, 시간 경고음 소리 파일 | 사운드 에셋 담당 **미처리** (음악·경고음 없음) |
| UI 소리 (클릭, 열기, 닫기) (2026-12-30) | **Import됨, 사운드 시스템 담당 확인.** `SC_UI_Click`, `SC_UI_Open`, `SC_UI_Close` (Effects, 2D). 연결은 UI 담당 **미처리** (`claude/UISoundRequest.md`) |
| 시간 경고음, 승리·패배 곡 연결 | UI 담당 **미처리** (`claude/MatchSoundUIRequest.md`, 시점은 사용자가 정함) |
| 전투 BGM | 보류 (사용자 고민 중). 필요하면 ProtoField에 `SceneMusic`을 하나 두면 된다 |
| 효과음 멈추기 (2026-12-30) | **처리함.** `StopSfx(cue, fade = 0.2)` (`claude/SfxStopRequest.md`, 시간 경고음을 라운드가 끝날 때 멈추는 용도. UI 연결은 UI 담당) |
| 효과음 따라가기 | **검토 항목** (아래 "검토 항목", 사용자 결정 2026-12-28: 소리를 들어 본 뒤 정함) |

---

# 역할 (사용자 결정, 2026-12-27)

- **사운드 시스템은 "요청을 받아 재생"만 한다.** 언제 울릴지는 부르는 쪽(무기, UI, Scene)이 정한다.
- **네트워크와 관계없다.** 각 화면이 자기 화면에서 `SoundManager`를 부른다. 공격(애니메이션 이벤트), 타격(서버 타격 RPC → `Player.HitEffectRequested`), 매치 결과(`GameClient` 이벤트)는 이미 모든 화면에 신호가 오므로, 그 자리에서 부르면 **사운드용 Rpc를 따로 만들지 않아도 된다.** 다른 기능이 Rpc를 보내고 받은 화면에서 부르는 것도 된다.
- **BGM은 한 번에 하나.** 새 곡을 부르면 이전 곡과 바꾼다(페이드). 짧은 곡(승리·패배)이 끝난 뒤 이전 곡으로 돌아갈지는 부르는 쪽이 다시 부른다.

---

# 구조

```
SoundManager (게임 전체에 하나, 처음 Instance를 부를 때 스스로 생김, DontDestroyOnLoad)
├─ Music_A, Music_B   BGM 재생기 2개 (곡을 바꿀 때 서로 페이드)
└─ Sfx_0 ~ Sfx_31     효과음 재생기 (필요할 때 늘어남, 최대 32개. 다 쓰면 새 소리를 버림)

SoundCue (ScriptableObject) = 소리 하나의 등록 데이터. 부르는 쪽이 칸에 넣어 넘긴다
```

| 파일 | 위치 | 내용 |
|---|---|---|
| `SoundCue` | `Assets/Scripts/Sound/Claude/SoundCue.cs` (`Create > Claude > Sound Cue`) | 아래 "SoundCue 칸" |
| `SoundManager` | `Assets/Scripts/Sound/Claude/SoundManager.cs` | 아래 "API" |
| `SceneMusic` | `Assets/Scripts/Sound/Claude/SceneMusic.cs` | Scene 시작 시 `music`을 `PlayMusic`. Scene이 사라질 때 그 곡이 아직 BGM이면 멈춤(`stopOnDestroy`, 기본 켜짐) |
| Cue 에셋 폴더 | `Assets/GameData/Claude/Sound/` | `SC_Music_Title` (Music, 반복, 클립 2개 — 무작위 하나) |

namespace는 모두 `ClaudeScript`.

## API (`SoundManager`)

| 멤버 | 내용 |
|---|---|
| `SoundManager.Instance` | 없으면 만든다. 게임 종료 중에는 null |
| `SoundManager.Existing` | 이미 있으면 그것, 없으면 null(만들지 않음). `OnDestroy` 같은 정리 코드에서 쓴다 |
| `PlayMusic(cue, fade = 0.5)` | BGM 재생. 같은 곡이 이미 재생 중이면 그대로. 다른 곡이면 fade초 동안 바꿈 |
| `StopMusic(fade = 0.5)` | BGM 멈춤 |
| `StopMusicIf(cue, fade)` | 그 곡이 지금 BGM일 때만 멈춤 |
| `CurrentMusic` | 지금 BGM Cue (없으면 null) |
| `PlaySfx(cue)` | 화면 전체음(2D). 경고음, UI 소리 |
| `PlaySfxAt(cue, 위치)` | 그 위치에서 재생. Cue의 `spatial`이 켜져 있으면 공간음(3D), 꺼져 있으면 2D |
| `StopSfx(cue, fade = 0.2)` (2026-12-30) | 그 Cue로 재생 중인 효과음만 fade초 동안 작아진 뒤 멈춘다. 없으면 아무 일도 없다. `fade <= 0`이면 바로 |

- `cue`가 비어 있거나 클립이 없으면 **아무 일도 하지 않는다**(오류 없음). 그래서 칸과 Cue를 먼저 만들어 두고 소리 파일은 나중에 넣어도 된다.
- Music 채널 Cue를 `PlaySfx`로 부르면 경고 후 무시한다.
- 효과음은 반복하지 않는다. 중간에 멈추려면 `StopSfx`(2026-12-30). 반복 효과음이 필요해지면 그때 API를 더한다.
- 페이드는 실제 시간 기준이라 일시정지(`timeScale` 0)와 관계없다.

```csharp
// 예: 맞은 위치에서 타격음
[SerializeField] private SoundCue hitSound;
void OnHit(Vector3 point) { var sm = SoundManager.Instance; if (sm != null) sm.PlaySfxAt(hitSound, point); }
```

## SoundCue 칸

| 칸 | 기본 | 내용 |
|---|---|---|
| `clips` | 비어 있음 | 재생할 클립. 여러 개면 재생마다 랜덤 |
| `channel` | `Effects` | `Effects` = 효과음(EFFECTS 볼륨), `Music` = BGM(MUSIC 볼륨) |
| `volume` | 1 | 0 ~ 1. 소리마다 크기 맞춤 |
| `pitchMin` / `pitchMax` | 1 / 1 | 재생마다 이 사이에서 피치. 같은 소리 반복이 덜 기계적이다(예 0.95 / 1.05) |
| `loop` | 꺼짐 | BGM용. 효과음에는 쓰지 않는다 |
| `spatial` | 켜짐 | 공간음 여부 (`PlaySfxAt`에서만 의미) |
| `minDistance` / `maxDistance` | 2 / 30 m | 이 거리까지는 줄지 않음 / 이 거리에서 가장 작음 |
| `cooldown` | 0 | 같은 소리 최소 간격(초). 광선처럼 0.2초마다 맞는 소리에 쓴다 |
| `maxInstances` | 0 | 같은 소리 동시 재생 수 제한. 0 = 제한 없음 |

## 볼륨 계산

- BGM = `cue.volume` × MASTER × MUSIC × 페이드, 효과음 = `cue.volume` × MASTER × EFFECTS.
- 슬라이더 값(0~100)은 **제곱 곡선**으로 바꾼다(`(값/100)²`). 비례로 넣으면 50에서도 거의 줄지 않은 것처럼 들린다.
- `GameSettings.Changed`를 구독해, 재생 중인 소리에도 바로 적용한다.

## 설계 결정

- **AudioMixer를 쓰지 않았다.** 볼륨 3단계는 `AudioSource.volume` 계산으로 충분하다. Mixer 에셋은 스크립트로 만들 공개 방법이 없고 에셋이 하나 늘어난다. 덕킹(효과음이 날 때 BGM 줄이기)이나 리버브 같은 효과가 필요해지면 그때 Mixer를 더하고 재생기의 출력만 연결한다(부르는 쪽 코드는 바뀌지 않는다). UI 담당 권장 방법(아래 1)과 다르지만 UI 쪽 변경은 없다.
- **한 개만, 스스로 생김:** Scene마다 두면 Scene이 바뀔 때 BGM이 끊기고, 어느 Scene에서 Play해도(SampleScene, ItemPreview) 동작해야 한다.
- **Scene BGM 끄기:** `SoundManager`는 Scene이 바뀌어도 남으므로, Title BGM은 `SceneMusic`이 Title이 사라질 때 끈다(ProtoField 입장, 게임 종료).

## 검토 항목 (2026-12-28, 사용자 결정: 지금은 하지 않음)

소리를 넣고 Play로 들어 본 뒤 거슬리면 추가한다. 추가해도 기존 `PlaySfx` / `PlaySfxAt` 호출은 바뀌지 않는다.

| 문제 | 예 | 지금 동작 |
|---|---|---|
| ~~효과음을 멈출 수 없다~~ → `StopSfx`로 풀림 (2026-12-30) | 레이저 광선 소리(1.5초)는 광선이 일찍 끝나도 끝까지 나온다(`SoundEffect/WeaponSoundEffectList.md` 레이저 항목). 광선이 끝날 때 `StopSfx`를 부르면 된다(Player·무기 담당이 원하면 연결) | `StopSfx`를 부르는 쪽이 없으면 끝까지 |
| **소리가 움직이는 Player를 따라가지 않는다** | 망치 돌진 `SC_Atk_Hammer_Special`(0.4초 동안 약 3 m), 배트 차지 `SC_Bat_SpecialCharge`(1.3초), 망치 공중 차지, 레이저 차지·광선 | 재생을 시작한 자리에서 난다. 1:1 근거리라 크게 티 나지 않을 수 있다 |

- **풀 방법 (안):** 두 문제를 기능 하나로 같이 푼다. `PlaySfxAttached(cue, 따라갈 Transform)`이 재생기를 그 대상 위치에 매 프레임 맞추고, 멈춤 핸들을 돌려준다(`handle.Stop(fade)`). 대상이 사라지면 그 자리에서 끝까지 나온다.
- **부르는 쪽 변경:** Player·무기 담당이 해당 소리만 `PlaySfxAttached`로 바꾸고, 광선이 끝날 때 `Stop`을 부른다. 나머지 소리는 그대로.
- **진행 조건:** Import와 등록 뒤 Play에서 들어 보고, 사용자가 거슬린다고 정하면 설계를 다시 확인하고 진행한다.

## Play 모드에서 확인할 것 (소리 파일이 들어온 뒤)

- Title BGM이 나오고, ProtoField에 들어가면 꺼지는지. 매치를 떠나 Title로 돌아오면 다시 나오는지.
- 설정 창 MASTER / MUSIC 슬라이더가 바로 적용되는지.
- 공간음: 상대 쪽에서 들리는지(카메라의 `AudioListener` 기준).

---

# UI 담당이 준비하는 것 (설정 창의 SOUND 탭)

UI 담당이 설정 창을 만들었다(2026-12-27, `UISystem.md`의 "설정 화면"). 게임 중 ESC 메뉴의 `SETTINGS`와 Title의 설정 버튼에서 같은 창이 열린다.

| 항목 | 값 | 동작 |
|---|---|---|
| `MASTER` | 0 ~ 100 (기본 100) | 전체 소리 크기 |
| `MUSIC` | 0 ~ 100 (기본 100) | 배경 음악 크기 |
| `EFFECTS` | 0 ~ 100 (기본 100) | 효과음 크기 |

- 슬라이더를 움직이면 **바로 적용**되고 저장된다(`APPLY` 버튼 없음). 게임을 다시 켜도 유지된다.
- 사운드 시스템이 생기기 전까지는 **값을 저장만 한다.** 소리가 없으므로 바뀌는 것이 없다.
- 값을 저장하고 알리는 곳은 `GameSettings`(`ClaudeScript`, `Assets/Scripts/UI/Claude/Settings/GameSettings.cs`)이다. 설정 값을 담는 작은 정적 클래스이며, 값이 바뀌면 이벤트를 낸다. 사운드 쪽은 이것만 알면 되고 설정 창 UI는 몰라도 된다.

```
설정 창 (SOUND 탭)  ──값 저장──▶  GameSettings  ──Changed 이벤트──▶  사운드 시스템 (예정)
                                  MasterVolume / MusicVolume / EffectsVolume (0~100)
```

**`GameSettings`에서 사운드가 쓰는 것 (확정, 2026-12-27):**

| 멤버 | 형태 | 내용 |
|---|---|---|
| `GameSettings.MasterVolume` | `float` (0~100) | 전체 |
| `GameSettings.MusicVolume` | `float` (0~100) | 배경 음악 |
| `GameSettings.EffectsVolume` | `float` (0~100) | 효과음 |
| `GameSettings.DefaultVolume` | `const float` 100 | 기본값 |
| `GameSettings.Changed` | `static event Action` | 어떤 설정 값이든 바뀌면 발행. 받은 쪽은 볼륨 세 값을 다시 읽는다. **구독 해제는 구독한 쪽이 한다**(정적 이벤트라 오브젝트가 사라져도 남는다) |

- 값은 PlayerPrefs(`Settings.MasterVolume` 등)에 저장된다. 처음 읽을 때 불러오므로 시작 순서를 신경 쓰지 않아도 된다.

```csharp
// 예: 사운드 쪽 오브젝트
void OnEnable()  { GameSettings.Changed += ApplyVolumes; ApplyVolumes(); }
void OnDisable() { GameSettings.Changed -= ApplyVolumes; }
void ApplyVolumes() { mixer.SetFloat("MasterVolume", ToDb(GameSettings.MasterVolume)); /* Music, Effects도 같게 */ }
```

---

# 사운드 담당에게 요청 (사운드 시스템을 만들 때)

## 1. 볼륨 설정 연결

- **할 일:** 소리 출력 경로를 `MASTER` / `MUSIC` / `EFFECTS` 세 단계로 나누고, `GameSettings`의 값을 적용한다.
- **권장 방법:** `AudioMixer` 하나에 그룹 `Master` ← `Music`, `Effects`를 만들고, 각 그룹의 Volume을 Exposed Parameter로 열어 둔다. 배경 음악 `AudioSource`는 `Music` 그룹, 효과음은 `Effects` 그룹으로 보낸다.
- **값 변환:** 슬라이더 값(0~100)을 데시벨로 바꿔 넣는다. 예: `dB = 값 > 0 ? 20 * log10(값 / 100) : -80`. 그냥 비례로 넣으면 작은 값에서 소리가 거의 안 줄어드는 것처럼 들린다.
- **언제 읽나:** 시작할 때 한 번 읽고, `GameSettings`의 변경 이벤트를 구독해 바뀔 때마다 다시 넣는다. 설정 창은 Title과 게임 중 모두에서 열리므로 사운드 쪽 오브젝트가 Scene이 바뀌어도 값을 다시 읽어야 한다.
- **UI 쪽 변경:** 없다. 연결이 끝나면 이 항목에 "처리함"을 적는다.
- **처리함 (2026-12-27, 사운드 시스템 담당):** `SoundManager`가 `GameSettings.Changed`를 구독해 세 값을 적용한다. AudioMixer 대신 `AudioSource.volume` 계산으로 했고, 값 변환은 제곱 곡선이다(위 "볼륨 계산", "설계 결정"). UI 쪽 변경 없음.

## 2. 사운드 기능이 생기면 필요한 UI를 여기에 적는다

사운드 기능을 만들다가 화면에 무언가가 필요해지면 아래 표에 적는다. UI 담당이 이 표를 보고 설정 창이나 HUD에 추가한다.

| 요청 | 어떤 기능 때문인가 | UI에 필요한 것 | 데이터가 오는 곳 (이벤트/값) | 상태 |
|---|---|---|---|---|
| (예) 음소거 토글 | 전체 음소거 | SOUND 탭에 켜기/끄기 칸 | `GameSettings.Muted` | 미정 |
| (예) 채널 추가 | 음성 채널(VOICE) 추가 | SOUND 탭에 슬라이더 한 줄 | `GameSettings.VoiceVolume` | 미정 |

- 설정 창의 SOUND 탭은 항목이 많아지면 스크롤된다(설정 창 공통 규칙). 줄 수 제한은 없다.
- 요청할 때 "어떤 이벤트가 발생하면 어떤 데이터가 어디로 오는지"를 함께 적는다. UI는 데이터를 받아 보여 주는 것까지만 맡는다.

---

# 관련 문서

- `UISystem.md`: 설정 창 구조와 디자인
- `claude/KeyRebindProposal.md`: 키 설정(Player 쪽 논의)
- `claude/MouseSensitivityRequest.md`: 마우스 감도(카메라 쪽 요청)
