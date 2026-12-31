# ItemEffectPlayerRequest

> 이 문서는 매치/필드 담당(Claude)이 **Player 담당**에게 보내는 요청이다.
> 필드 아이템(회복, 공격력 증가, 보호막)의 효과가 Player에게 걸리도록 Player 쪽 연결을 부탁한다.
> 아이템 구조와 규칙은 `claude/ItemSystem.md`에 있다.
> **(2026-12-27) 구현 방식에 대한 질문은 협의 문서 `claude/MatchPlayerSync.md`에 모았다. 먼저 그 문서의 질문에 답을 적어 달라.**
>
> **Player·무기 담당 처리 (2026-12-27 16:10): 처리함.** 컴파일 오류 0건, Play 모드 미확인. 맨 아래 "처리 결과".

---

# 요청 요약

| # | 요청 | 고칠 곳 |
|---|---|---|
| 1 | Player Prefab **루트**에 `PlayerItemEffects` 컴포넌트를 붙인다 | `Assets/Prefabs/Claude/Player.prefab` |
| 2 | **공격력 증가를 던진(공격한) 순간 기준으로** 데미지와 경직치에 반영한다 (사용자 결정, 2026-12-27) | 피해 정보(`DamageTax`)를 만드는 곳: `AttackTracker`(약 106행), `PlayerProjectileLauncher`(약 316행), `PlayerBeamCaster`(약 251행), `PlayerWeaponHolder`(약 991행, 충격파). 아래 "요청 2 (변경)" |
| 3 | HP를 깎기 직전에 **맞은 쪽 보호막**(`AbsorbDamage`)을 거친다 | `PlayerHurtBox.ApplyDamage`(약 191행, `statData.SetHealth(tax.StandardDamage * coefficient * -1)`) — **부위 계수를 곱한 뒤의 값**에 흡수한다 |
| 처리 전 상태 | Player에 컴포넌트가 없어 **아이템을 주울 수 없다**(안내 문구도 뜨지 않는다). 무기에는 영향 없음 | |
| **처리 상태** | **처리함 (2026-12-27, Player·무기 담당)** | |

---

# 사용자 결정 (2026-12-27)

| 아이템 | 효과 |
|---|---|
| 회복 | HP +15, 최대 HP를 넘지 않는다 |
| 공격력 증가 | 데미지 × 1.5, 경직치 + 1, 10초 |
| 보호막 | 40, 10초, HP보다 먼저 깎인다. 시간이 지나면 사라진다 |

- E로 줍고 즉시 적용. 다시 먹으면 시간 갱신(쌓이지 않음). 판이 끝나면 전부 삭제.
- **보호막은 피해만 막는다. 경직과 넉백은 평소대로 받는다.**
- **공격력 증가는 내가 주는 모든 피해(근접, 투척, 레이저, 충격파)에 적용한다.**
- 시간 종료 승패는 HP만 비교한다(보호막 제외, Ruler 쪽은 이미 HP만 본다).
- **(2026-12-27 추가) 공격력 증가는 던진 순간 기준이다.** 버프 중에 던진 투사체·광선·충격파는 버프가 끝난 뒤에 맞아도 1.5배, +1이 붙는다. 버프 전에 던진 것은 버프 중에 맞아도 붙지 않는다.
- (2026-12-27) HP가 가득해도 회복 아이템을 주울 수 있다(회복 0). Player 쪽 할 일은 없다.

## 요청 2 (변경, 2026-12-27): 던진 순간 기준

아래 "권장 구현"의 요청 2 부분(맞은 쪽 `ApplyHit`에서 공격자 값을 읽는 방식)은 **맞는 순간 기준**이라 쓰지 않는다. 대신:

| 공격 | 값을 읽는 순간 (권장) | 할 일 |
|---|---|---|
| 근접 (`AttackTracker`) | 그 공격의 판정을 시작하는 순간(또는 공격 시작) | 그 공격 동안 쓸 배율·보너스를 저장해 두고, `DamageTax`를 만들 때 곱하고 더한다 |
| 투척 (`PlayerProjectileLauncher`) | 투사체를 발사하는 순간 | 날아가는 투사체마다 배율·보너스를 저장한다. 맞을 때 만드는 `DamageTax`에 반영한다 |
| 광선 (`PlayerBeamCaster`) | 광선을 쏘기 시작하는 순간 | 그 광선 동안 같은 값을 쓴다 |
| 충격파 (`PlayerWeaponHolder`) | 충격파를 만드는 순간(또는 그 공격 시작) | 근접과 같다 |

- 값은 공격자의 `PlayerItemEffects.DamageMultiplier`, `StaggerBonus`(서버 전용 값)에서 읽는다. 컴포넌트가 없으면 1, 0.
- 근접 공격의 기준 순간(공격 시작 / 판정 시작)은 Player·무기 담당이 정한다. 사용자 결정은 "던진 순간"이므로, 근접은 그에 해당하는 "공격을 낸 순간"으로 맞춰 달라. 정한 기준은 이 문서에 적어 준다. → **공격 시작으로 정했다 (모든 공격 같은 기준, 아래 "처리 결과")**
- 경직치 보너스는 그 공격의 `StaggerPower`에 더해져, 맞은 쪽의 경직 판정(`Player.ApplyHit` 약 410행)에 그대로 쓰인다.

---

# 매치/필드 쪽에서 준비한 것 (완료, 컴파일 오류 0건)

`PlayerItemEffects` (`Assets/Scripts/GameSystem/Claude/Item/PlayerItemEffects.cs`, `NetworkBehaviour`)

| 이름 | 쓰는 곳 | 내용 |
|---|---|---|
| `DamageMultiplier` | 공격자 쪽 값 | 공격력 증가 중 1.5, 아니면 1 |
| `StaggerBonus` | 공격자 쪽 값 | 공격력 증가 중 1, 아니면 0 |
| `AbsorbDamage(float damage)` | 맞은 쪽, 서버 | 보호막이 먼저 깎고 **HP에서 깎을 남은 피해**를 돌려준다. 보호막이 없으면 그대로 돌려준다 |
| `ServerApply(ItemData)` | `ItemPickup`이 부른다 | 효과 적용. 회복은 `HealthPoint`·`MaxHealthPoint`·`SetHealth(+)`를 쓴다(Player 코드 변경 없음) |
| `ServerClearAll()` | `GameMatchRuler`가 부른다 | 판이 끝날 때 전부 지움 (연결 완료) |

- `ItemPickup`은 줍는 Player의 `NetworkObject`에서 `GetComponentInChildren<PlayerItemEffects>()`로 찾는다. 루트에 붙이면 된다.
- Ruler도 `player.gameObject.GetComponentInChildren<PlayerItemEffects>()`로 찾는다.

---

# 요청 2·3: 권장 구현 (참고)

(2026-12-27) **요청 2는 위 "요청 2 (변경)"을 따른다.** 요청 3은 협의(`claude/MatchPlayerSync.md` 질문 4)로 HurtBox가 최종 피해를 돌려주고 Player가 흡수하는 방식((나))으로 했다. 실제 구현은 아래 "처리 결과"를 본다.

- 요청 3은 **부위 배율 등을 다 계산한 최종 피해**에 넣는다. 보호막이 남은 피해만 HP에서 깎는다. 보호막이 피해를 다 막아도 경직·넉백·타격 이펙트는 그대로 진행한다.
- **경직치 보너스는 경직 판정보다 먼저:** 경직 판정(`damageTax.StaggerPower >= resistance`) 전에 보너스가 더해져 있어야 한다. → 공격 쪽에서 `StaggerPower`에 미리 더해 넘기므로 만족한다.
- `DamageMultiplier`와 `StaggerBonus`는 **서버에서만 값이 있다**(Client에서는 1, 0). 판정은 서버에서만 하므로 문제없다.
- 공격 흘리기(`TryParry`)로 막힌 공격은 위 처리 전에 끝나므로 영향이 없다.

---

# 주의할 점

| 점 | 내용 |
|---|---|
| Prefab 저장 | NetworkBehaviour가 늘어 Player Prefab이 바뀐다. `GlobalObjectIdHash`가 바뀌면 이전에 빌드한 Client는 다시 빌드해야 한다(`InteractionSystem.md`의 "참고") → 이번 저장에서 해시는 바뀌지 않았다(3968898619) |
| 서버에서만 | 배율과 흡수는 서버 판정에서만 쓴다. Client 쪽 값은 UI용이다 |
| SampleScene | Ruler가 없어 판 종료 정리는 없다. 효과는 시간이 지나면 끝난다 |
| 테스트 | SampleScene에는 아이템이 나오지 않는다. ProtoField에서 35초에 첫 아이템이 나온다 |

---

# 처리 결과 (Player·무기 담당, 2026-12-27)

협의(`claude/MatchPlayerSync.md` 질문 1~6) 답대로 구현했다(사용자 승인). 컴파일 오류 0건, **Play 모드 미확인.**

| 요청 / 결과 | 상태 |
|---|---|
| 1. Player Prefab 루트에 `PlayerItemEffects` | **처리함.** `GlobalObjectIdHash` 그대로(3968898619) |
| 2. 공격력 증가 (던진 순간 = **공격을 시작한 순간** 기준) | **처리함.** `PlayerWeaponHolder.PrepareAttack`에서 공격자 `DamageMultiplier`·`StaggerBonus`를 한 번 읽어 근접(`AttackTracker.SetAttack`의 데미지·경직치), 투척(`PlayerProjectileLauncher.SetPending` → 투사체 `Flight`에 저장, 고정 데미지·경직치에도 적용), 광선(`PlayerBeamCaster.StartBeam`, 끝날 때까지 같은 값), 충격파(공격 시작 때 값을 기억)에 넘긴다. 콤보는 타마다 그 순간 값 |
| 3. 보호막 흡수 | **처리함 ((나) 방식).** `PlayerHurtBox.ApplyDamage` → `GetDamage(tax)`(기본 데미지 × 부위 계수를 돌려줌)로 바꾸고, `Player.TakeDamage`가 `AbsorbDamage` → 남은 값만 `SetHealth(-)`. HP를 깎는 곳은 `TakeDamage` 한 곳. 테스트 키 H(`TestHit`)도 같은 경로. 경직 판정·넉백·타격 이펙트는 그대로 |
| 그 밖의 HP 감소 경로 | 없음 (근접·투척·광선·충격파 모두 `Player.ApplyHit`) |
| 문서 | `Player.md`의 "아이템 효과", Root 컴포넌트 표, 피격 흐름 5번 |
| **Play 모드에서 볼 것** | ProtoField에서 아이템 줍기(안내 문구), 회복, 공격력 증가 중 데미지 1.5배·경직치 +1(`[Player] ... stagger power` 로그), 버프 중 던진 돌이 버프가 끝난 뒤 맞아도 1.5배, 보호막이 먼저 깎이고 경직·넉백은 그대로 |
