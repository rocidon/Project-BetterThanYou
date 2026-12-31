# ItemSystem

> 이 문서는 필드에 나오는 **무기가 아닌 아이템**(회복, 공격력 증가, 보호막)을 기록한 문서이다.
> 아이템을 추가하거나 효과 규칙을 바꿀 때 현재 구조와 확인 상태를 확인하는 용도로 사용한다.
> 스폰(언제, 어디에, 무엇을)은 무기와 같은 `FieldItemSpawnScheduler`가 맡는다(`FieldItemSpawner.md`의 "주기 생성").

---

# 개요

- **목적:** 고정 지점에서 아이템이 나오고, E로 주우면 그 Player에게 효과가 바로 걸린다.
- **스폰 (사용자 결정, 2026-12-27):** 스폰 방식은 무기와 같다. 고정 지점에서 나오며, **나오는 시간과 무엇을 보낼지는 시스템이 정한다**(스케줄러의 간격, 후보 랜덤). 무기와 지점을 공유하지 않는다.
- **권한 구조:** 서버 권위. 효과 적용, 흡수, 배율 계산은 서버에서만 한다. 효과 상태는 NetworkVariable로 모든 화면에 공개한다(UI용).
- **담당:** 매치/필드 담당(Claude). Player 쪽 연결은 Player 담당(`claude/ItemEffectPlayerRequest.md`), 화면은 UI 담당(`claude/ItemEffectUIRequest.md`), 모델은 모델 담당(`claude/ItemModelRequest.md`).
- **namespace:** `ClaudeScript`

---

# 아이템 (사용자 결정, 2026-12-27)

| 아이템 | 효과 | 값 | 유지 시간 |
|---|---|---|---|
| 회복 (`Heal`) | HP 회복. **최대 HP를 넘지 않는다** | +15 | 즉시 |
| 공격력 증가 (`Power`) | 내가 주는 **데미지 × 1.5**, **경직치 + 1** | ×1.5, +1 | 10초 |
| 보호막 (`Shield`) | 받는 피해를 **HP보다 먼저** 막는다. 시간이 지나면 남은 양과 관계없이 사라진다 | 40 | 10초 |

## 효과 규칙 (사용자 결정)

| 규칙 | 내용 |
|---|---|
| 줍기 | **E로 상호작용.** 먹는 즉시 효과가 나타난다(가지고 다니지 않는다) |
| 다시 먹으면 | **시간 갱신.** 값과 시간이 처음부터 다시 시작한다. 쌓이지 않는다(보호막도 40으로 돌아간다) |
| 판이 끝나면 | 효과를 **전부 지운다**(카운트다운 초기화 때, `GameMatchRuler.ResetPlayersAndField`) |
| 보호막과 경직·넉백 | 보호막은 **피해만** 막는다. 경직과 넉백은 평소대로 받는다 |
| 시간 종료 승패 | **HP만 비교한다.** 보호막은 넣지 않는다 |
| 공격력 증가 범위 | 내가 주는 **모든 피해**(근접, 투척, 레이저, 충격파)와 그 경직치 |
| 공격력 증가 기준 시점 (2026-12-27) | **던진(공격한) 순간 기준.** 버프 중에 던진 투사체·광선·충격파는 버프가 끝난 뒤에 맞아도 1.5배, +1이 붙는다. 버프 전에 던진 것은 버프 중에 맞아도 붙지 않는다. 구현은 Player·무기 담당(`claude/ItemEffectPlayerRequest.md`) |
| HP가 가득할 때 회복 (2026-12-27) | **주울 수 있다.** 회복량은 0이고 아이템은 사라진다 |
| 한 번에 나오는 수 (2026-12-27) | **매번 1개.** 아이템 스케줄러 `spawnPointPerTick` 1, `spawnPointCap` 2 |

---

# 구조

## 구성요소

| 구성 | 위치/파일 | 역할 |
|---|---|---|
| `ItemData` | `Assets/Scripts/GameSystem/Claude/Item/ItemData.cs` (ScriptableObject, `Create > Claude > Item Data`) | 아이템 하나의 값. `itemName`(안내 문구), `kind`(`Heal`/`AttackBuff`/`Shield`), `amount`(회복량·보호막 양), `damageMultiplier`, `staggerBonus`, `duration`, `icon`. 이펙트 칸 `activeEffect`, `blockEffect`, `applyEffect`(Player 담당 추가, 아래 "버프 이펙트"). 아이템을 추가할 때 이 에셋을 하나 더 만든다 |
| `PlayerItemEffects` | `Assets/Scripts/GameSystem/Claude/Item/PlayerItemEffects.cs` (`NetworkBehaviour`, **Player Prefab 루트**) | 효과 상태. 서버 `ServerApply(ItemData)`, `AbsorbDamage(피해)`, `ServerClearAll()`. 읽기: `DamageMultiplier`, `StaggerBonus`, `IsAttackBuffActive`, `AttackBuffRemaining`, `ShieldAmount`, `ShieldMax`, `IsShieldActive`, `ShieldRemaining`, `ActiveAttackBuffData`, `ActiveShieldData`, 이벤트 `EffectsChanged`, `ShieldBlocked`, `ItemApplied`. **Player Prefab 루트에 부착됨** (2026-12-27, Player 담당). 이펙트용 아이템 목록 `itemCatalog`는 Player Prefab에서 설정 |
| `ItemPickup` | `Assets/Scripts/GameSystem/Claude/Item/ItemPickup.cs` (`IInteractable`, `IFieldItem`) | 필드의 아이템. `WeaponPickup`과 같은 방식: 등장 중에는 주울 수 없고(`FieldItemAppear`), 주우면 Pool로 반납. 서버 `Interact`에서 줍는 Player의 `PlayerItemEffects.ServerApply` 호출. 안내 문구 `Pick Heal` 등 |
| `GameMatchRuler` (수정) | `ResetPlayersAndField()` | Player마다 `PlayerItemEffects.ServerClearAll()`을 부른다(HP 초기화 전) |

## 에셋 (2026-12-27)

| 에셋 | 경로 | 값 |
|---|---|---|
| `Heal_ItemData` | `Assets/Prefabs/Claude/Pickup/Item/Data/` | `Heal`, amount 15 |
| `Power_ItemData` | 같은 폴더 | `AttackBuff`, ×1.5, +1, 10초 |
| `Shield_ItemData` | 같은 폴더 | `Shield`, amount 40, 10초 |
| `HealItemPickup`, `PowerItemPickup`, `ShieldItemPickup` | `Assets/Prefabs/Claude/Pickup/Item/` | 아래 Prefab 구조. `DefaultNetworkPrefabs`에 등록(목록 10개) |
| 머티리얼 `M_HealItem`(초록), `M_PowerItem`(빨강), `M_ShieldItem`(파랑) | `.../Item/Materials/` | URP Lit, 자리표시 모델용 |

## Prefab 구조 (무기 Pickup과 같다)

```
HealItemPickup (Root) : NetworkObject, ItemPickup, SphereCollider (Trigger, 반지름 1.5, 중심 (0, 0.5, 0)), FieldItemAppear
└─ Visual (0, 0.6, 0), 기울기 0 : PickupSpinner (tilt (0,0,0), 90°/s), DissolveDriver (M_DissolveAppear), FieldItemAppearDissolve
   └─ ModelOffset (공격력 증가만 (0, -0.18, 0))
      └─ Model : 모델 Prefab (회복 Heart, 공격력 증가 검 + 화살표, 보호막 Shield), Collider 없음
```

- Dissolve 등장 연출 컴포넌트는 이펙트 담당이 무기 Pickup에 붙인 것과 같은 설정이다(템플릿 머티리얼 `M_DissolveAppear`).
- **모델 교체됨 (2026-12-27 18:45, 사용자 지시로 Player·무기 담당이 교체).** 기울기 0(똑바로 선 채 회전, 사용자 요청). 상세는 `claude/ItemModelRequest.md`의 "교체 결과". 렌더러는 `Visual/ModelOffset` 아래에 둔다(Dissolve가 찾는다).

## ProtoField 배치 (2026-12-27)

| 항목 | 값 |
|---|---|
| 스케줄러 | `FieldItemSpawner` 오브젝트의 두 번째 `FieldItemSpawnScheduler`(`category` Item) |
| 지점 | `ItemSpawnPoint_1` (-1.49, 1, -2.69), `ItemSpawnPoint_2` (1.51, 1, -2.69). 무기 지점(z 2.69)의 맞은편. 지점 수는 Inspector로 늘린다(N개) |
| 간격 (사용자 결정) | **첫 스폰 라운드 시작 35초 뒤, 그다음도 매번 정확히 35초**(`firstSpawnDelay` 35, `intervalMin` = `intervalMax` = 35) |
| 필드 상한 | 2 (테스트 값, N개) |
| 증가량·상한 규칙 (2026-12-27 변경) | **+1, `% 2`** (사용자 결정 "매번 1개"). 빈 자리가 있으면 35초마다 1개. 필드가 차서 못 내면 값이 1 → 0 → 1로 감기므로(정한 `%` 규칙), 자리가 비어도 최대 한 번(35초) 더 기다릴 수 있다. 이전 값 +1.3, `% 3`은 1 → 1 → 1 → 2개처럼 섞여 나왔다 |
| 후보 | `HealItemPickup`, `PowerItemPickup`, `ShieldItemPickup` (균등 랜덤, 중복 가능) |

- 120초 라운드에서는 35, 70, 105초에 울리고 매번 1개씩 나온다(필드 상한 2).

---

# 흐름

## 줍기 (서버)

1. 아이템 스케줄러가 빈 아이템 지점에 Pickup을 낸다. 등장 연출 1초 동안 보이지만 주울 수 없다.
2. Player가 E → `PlayerInteraction`이 서버에 요청 → `PlayerActionGate.CanInteract`(사망·공격 중·카운트다운 중이면 막힘) → `ItemPickup.CanInteract`(등장 끝, 아직 안 주워짐, 줍는 쪽에 `PlayerItemEffects`가 있음) → `Interact`.
3. `PlayerItemEffects.ServerApply(itemData)`로 효과를 바로 적용한다. Pickup은 Pool로 반납된다.
4. 로그 `[ItemPickup] Client N picked up Heal`, `[Item] Client N 회복 +15 (HP 85/100)` 등.

## 효과 (서버)

| 효과 | 처리 |
|---|---|
| 회복 | `min(15, 최대 HP − 현재 HP)`만큼 `Player.SetHealth(+)`. HP가 0이면(사망) 하지 않는다. HP가 가득해도 주울 수 있고 회복량은 0이다(사용자 결정) |
| 공격력 증가 | 배율·보너스 값(서버 전용, 동기화 안 함)과 끝나는 시각(동기화)을 저장한다. 끝나기 전까지 `DamageMultiplier` 1.5, `StaggerBonus` 1, 그 뒤에는 1, 0. Client에서는 배율이 항상 1로 보인다(판정은 서버만 한다, 코드 검토 반영) |
| 보호막 | 양 40(= `ShieldMax`)과 끝나는 시각을 저장한다. `AbsorbDamage(d)`가 `min(남은 양, d)`를 깎고 나머지를 돌려준다. 시간이 지나면 서버 `Update`가 양을 0으로 만든다 |
| 정리 | `ServerClearAll()`이 모든 값을 처음으로 되돌린다 |

- 남은 시간은 보내지 않는다. 끝나는 서버 시각만 동기화하고 각 화면이 NGO 서버 시간으로 계산한다(라운드 시간과 같은 방식).

## 데미지 계산 연결 (처리함, 2026-12-27, Player·무기 담당)

협의 문서 `claude/MatchPlayerSync.md` 질문 1~6의 답대로 구현됐다.

1. **공격력 증가 (던진 순간 = 공격을 시작한 순간):** 서버 `PlayerWeaponHolder.PrepareAttack`(공격 입력이 받아들여진 순간)에서 공격자의 `DamageMultiplier`, `StaggerBonus`를 한 번 읽어 근접(`AttackTracker.SetAttack`), 투척(`PlayerProjectileLauncher.SetPending` → 투사체 `Flight`에 저장, 야구공 고정 데미지·경직치 포함), 광선(`PlayerBeamCaster.StartBeam`, 끝날 때까지 같은 값), 충격파(공격 시작 때 기억)에 넘긴다. 콤보는 타마다 그 순간 값이다.
2. 경직치 보너스는 공격 쪽에서 `StaggerPower`에 미리 더해지므로 경직 판정에 그대로 쓰인다.
3. **보호막:** `PlayerHurtBox.GetDamage(tax)`가 최종 피해(기본 데미지 × 부위 계수)를 돌려주고, `Player.TakeDamage`가 `AbsorbDamage` → 남은 값만 `SetHealth(-)`. HP를 깎는 곳은 `TakeDamage` 한 곳이며 테스트 키 H도 같은 경로다. 경직·넉백·타격 이펙트는 그대로.
4. 그 밖의 HP 감소 경로는 없다(근접·투척·광선·충격파 모두 `Player.ApplyHit`).

상세는 `claude/ItemEffectPlayerRequest.md`의 "처리 결과", `Player.md`의 "아이템 효과".

## 버프 이펙트 (2026-12-27 ~ 28, Player·무기 담당, 사용자 승인)

Player·무기 담당이 이 시스템의 두 파일(`ItemData.cs`, `PlayerItemEffects.cs`)에 칸과 동기화 값을 더했다(알림 `claude/ItemBuffEffectNotice.md`). **매치/필드 담당이 확인하고 받아들였다(2026-12-28).** 기존 동작(효과 적용, 흡수, 배율, 정리)은 바뀌지 않았다.

| 추가 | 내용 |
|---|---|
| `ItemData.activeEffect` | 효과가 남아 있는 동안 Player 몸(BodySlot)에 붙는 반복 이펙트(공격력 증가, 보호막) |
| `ItemData.blockEffect` | 보호막이 피해를 막을 때마다 한 번 |
| `ItemData.applyEffect` | 먹은 순간 한 번(지금은 회복) |
| `PlayerItemEffects.itemCatalog` | 이펙트 표시용 아이템 목록(Player Prefab에 3개). **새 아이템을 만들면 여기에도 넣는다**(없으면 효과는 걸리고 이펙트만 안 보이며, 서버에 경고가 남는다) |
| `attackItemIndex`, `shieldItemIndex` (NetworkVariable) | 지금 걸린 아이템의 목록 번호. `ServerClearAll`에서 -1 |
| `ShieldBlockedRpc`, `ItemAppliedRpc` (Reliable) | 막은 순간·먹은 순간을 모든 화면에 알림. 죽은 상태에서 먹은 회복은 알리지 않는다 |

| 에셋 | `activeEffect` | `blockEffect` | `applyEffect` |
|---|---|---|---|
| `Power_ItemData` | `FX_Buff_Power` | - | - |
| `Shield_ItemData` | `FX_Buff_ShieldActive` | `FX_Buff_ShieldBlock` | - |
| `Heal_ItemData` | - | - | `FX_Buff_Heal_Green` |

- 표시는 Player 쪽 `PlayerEffectSpawner`가 모든 화면에서 한다. 이펙트 Prefab은 `Assets/Claude/ProtoEffect/Buff/`.
- 매치 담당 확인(2026-12-28): 컴파일 오류 0건. 목록에 없는 아이템이면 `GetCatalogIndex`가 한 번 먹을 때 경고를 두 번 남긴다(로그만, 동작 영향 없음).

---

# 설계 결정

## 아이템 값은 ScriptableObject로

아이템마다 다른 것은 값뿐이고 동작(회복, 버프, 보호막)은 세 가지로 정해져 있다. 효과마다 클래스를 만들지 않고 `kind` + 값으로 둔다. 새 효과 종류가 생기면 `ItemEffectKind`와 `ServerApply`에 한 갈래를 더한다.

## 효과 상태는 Player 쪽 컴포넌트 하나에

- 공격력 증가는 공격하는 쪽, 보호막은 맞는 쪽의 상태라 Player에 붙어 있어야 한다. 효과를 한 컴포넌트에 모아 "판이 끝나면 전부 삭제"를 한 줄(`ServerClearAll`)로 처리한다.
- 코드는 매치/필드 담당이 만들고, Player Prefab에 붙이고 데미지 계산에 넣는 일은 Player 담당이 한다(다른 담당 시스템은 직접 고치지 않는다).

## 회복은 Player의 기존 공개 기능만 쓴다

`HealthPoint`, `MaxHealthPoint`, `SetHealth(증감)`로 최대 HP를 넘지 않게 맞춘다. Player 코드를 고치지 않는다.

## 보호막은 따로 값으로 둔다 (HP에 더하지 않는다)

HP에 40을 더하면 최대 HP를 넘고, 시간 종료 판정(HP만 비교, 사용자 결정)과 HP Bar가 틀어진다. 그래서 별도 양으로 두고 피해를 먼저 깎는다.

---

# 확인 상태

| 항목 | 상태 |
|---|---|
| 코드 | 컴파일 오류 0건 (2026-12-27) |
| Prefab 3종, 데이터 3개, 네트워크 목록 등록 | 완료 (2026-12-27) |
| ProtoField 지점·스케줄러 | 완료. Spawner `GlobalObjectIdHash` 1676235610 그대로 |
| Player 연결 (`PlayerItemEffects` 부착, 데미지 계산) | **처리함** (2026-12-27, Player·무기 담당). 매치 담당 확인: Player Prefab 루트에 컴포넌트 있음, `GlobalObjectIdHash` 3968898619 그대로, 컴파일 오류 없음 |
| UI (보호막·버프 표시) | UI 담당 요청 중 (`claude/ShieldUIRequest.md`, `claude/BuffIconTimerUIRequest.md` 참고) |
| 모델 | **교체됨** (2026-12-27, `claude/ItemModelRequest.md`) |
| 버프 이펙트 | **등록됨** (2026-12-28, 위 "버프 이펙트") |
| Play 모드 | **미확인** |

## 연출 확인 Scene `ItemPreview` (2026-12-27, 사용자 요청)

| 항목 | 내용 |
|---|---|
| Scene | `Assets/Scenes/Claude/ItemPreview.unity`. **네트워크 없음.** 열고 Play만 누르면 된다(Title을 거치지 않는다). 빌드 목록에는 넣지 않았다 |
| 스크립트 | `Assets/Scripts/GameSystem/Claude/Preview/ItemAppearPreview.cs` (namespace `ClaudeScript`, 확인 전용, 게임에서는 쓰지 않음) |
| 배치 | 앞줄 아이템 3종 (x −2, 0, 2 / z 0), 뒷줄 무기 5종 (Bat, Glove, Hammer, LaserHelmet, Stone, x −4 ~ 4 / z 3). 높이 Y 1(스폰 마커와 같음), 바닥 Y 0 |
| 반복 | 등장 Dissolve 1초 → 회전하며 존재 **5초**(사용자 결정) → 숨김 0.5초 → 다시 등장. Inspector `appearDuration`, `holdDuration`, `hiddenDuration` |
| 동작 방식 | Play 때 Pickup Prefab 복사본을 만들고, 루트 스크립트(NetworkObject, Pickup, `FieldItemAppear`)·Collider와 `Visual`의 `FieldItemAppearDissolve`를 끈다(네트워크가 없으면 진행도가 항상 1이라 연출을 꺼 버리기 때문). 대신 `Visual`의 `DissolveDriver`를 직접 움직인다. 회전은 `PickupSpinner` 그대로 |
| 바꾸지 않은 것 | Pickup Prefab, 기존 스크립트 |
| 확인 | 컴파일 오류 0건. 에디터에서 생성 흐름을 돌려 8개 모두 Dissolve 머티리얼로 바뀌고(0.5초) 존재 구간에서 원래대로 돌아오는 것을 확인. **Play 모드 미확인** |
| 볼 수 없는 것 | 줍기, 안내 문구, 원격 화면 동기화, 버프 이펙트(Player 쪽). 이것들은 ProtoField에서 확인한다 |

## Play 모드에서 확인할 것 (이제 확인 가능)

- 35초에 아이템이 나오고, 등장 1초 뒤 E로 주울 수 있는지. 등장 알림 로그 `[Field] 등장: Item +1 (field N)`.
- 회복: HP가 최대를 넘지 않는지. HP가 가득할 때 먹으면 그대로인지.
- 공격력 증가: 10초 동안 데미지 1.5배, 경직치 +1(경직 로그 `stagger power`), 다시 먹으면 10초로 갱신. 버프 중 던진 돌이 버프가 끝난 뒤 맞아도 1.5배인지.
- 보호막: 피해가 HP보다 먼저 깎이는지, 맞아도 경직·넉백은 받는지, 10초 뒤 사라지는지.
- 판이 끝나면 효과가 지워지는지, 시간 종료 판정이 HP만 보는지.

---

# 확장 시 고려사항

- **아이템 추가:** 같은 `kind`면 `ItemData` 에셋과 Pickup Prefab(위 구조 복사)만 만들고 스케줄러 `candidates`에 넣는다. 새 효과 종류면 `ItemEffectKind`, `ServerApply`, 필요하면 Player 쪽 연결을 더한다.
- **후보 가중치:** 지금은 균등 랜덤이다. 아이템마다 확률을 달리하려면 스케줄러에 가중치를 더한다.
- **효과 이펙트:** 등록됨(위 "버프 이펙트").
- **효과 사운드 (없음):** 먹는 소리·보호막 막는 소리는 아직 없다. 넣으려면 `ItemApplied`, `ShieldBlocked`(모든 화면)에서 `SoundManager`를 부르면 된다(`claude/SoundSystem.md`). 소리 파일은 사운드 에셋 담당.
