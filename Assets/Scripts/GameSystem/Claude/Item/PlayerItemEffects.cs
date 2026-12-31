using System;
using Unity.Netcode;
using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// Player가 먹은 아이템 효과의 상태. Player Prefab 루트에 붙인다(Player 담당 연결, claude/ItemEffectPlayerRequest.md). (2026-12-27)
    /// - 회복: 먹는 순간 HP + amount (최대 HP까지).
    /// - 공격력 증가: duration 동안 DamageMultiplier(데미지 배율), StaggerBonus(경직치 +)를 돌려준다. 공격한 쪽의 값을 맞은 쪽 계산에서 쓴다.
    /// - 보호막: duration 동안 ShieldAmount만큼 피해를 먼저 막는다(AbsorbDamage). 시간이 지나면 남은 양과 관계없이 사라진다.
    /// - 같은 효과를 다시 먹으면 값과 시간이 처음부터 다시 시작한다(갱신, 쌓이지 않는다).
    /// - 판이 끝나면 GameMatchRuler가 ServerClearAll로 모두 지운다(카운트다운 초기화).
    /// 끝나는 서버 시각만 동기화하고 남은 시간은 각 화면이 NGO 서버 시간으로 계산한다. 판정(배율, 흡수)은 서버에서만 쓴다.
    /// </summary>
    public class PlayerItemEffects : NetworkBehaviour
    {
        private readonly NetworkVariable<double> attackEndTime = new NetworkVariable<double>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        // 배율과 보너스는 서버 판정에만 쓰므로 동기화하지 않는다. 화면은 attackEndTime(효과 중인지, 남은 시간)만 본다 (코드 검토 반영)
        private float damageMultiplier = 1f;
        private float staggerBonus = 0f;
        private readonly NetworkVariable<double> shieldEndTime = new NetworkVariable<double>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<float> shieldAmount = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<float> shieldMax = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        // 화면에 이펙트를 보이려고, 지금 걸린 아이템이 무엇인지 목록 번호로 동기화한다 (Player 담당, 2026-12-27). -1 = 없음
        [Tooltip("이펙트 표시용 아이템 목록. 효과가 있는 ItemData를 모두 넣는다(목록에 없으면 효과는 걸리지만 이펙트가 보이지 않는다)")]
        [SerializeField] private ItemData[] itemCatalog;
        private readonly NetworkVariable<int> attackItemIndex = new NetworkVariable<int>(-1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> shieldItemIndex = new NetworkVariable<int>(-1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private Player player;

        /// <summary>보호막이 피해를 막았을 때(모든 화면). 인자는 그 보호막의 ItemData(목록에 없으면 null). 이펙트 표시용 (2026-12-27)</summary>
        public event Action<ItemData> ShieldBlocked;

        // 모든 화면: 아이템 효과가 적용된 순간 (2026-12-28, Player 담당 추가). PlayerEffectSpawner가 ItemData.ApplyEffect를 한 번 낸다
        public event Action<ItemData> ItemApplied;

        /// <summary>지금 걸린 공격력 증가 아이템(모든 화면). 없거나 목록에 없으면 null</summary>
        public ItemData ActiveAttackBuffData { get { return IsAttackBuffActive ? GetCatalogItem(attackItemIndex.Value) : null; } }
        /// <summary>지금 걸린 보호막 아이템(모든 화면). 없거나 목록에 없으면 null</summary>
        public ItemData ActiveShieldData { get { return IsShieldActive ? GetCatalogItem(shieldItemIndex.Value) : null; } }

        private ItemData GetCatalogItem(int index)
        {
            return itemCatalog != null && index >= 0 && index < itemCatalog.Length ? itemCatalog[index] : null;
        }

        private int GetCatalogIndex(ItemData data)
        {
            int index = itemCatalog != null ? Array.IndexOf(itemCatalog, data) : -1;
            if (index < 0)
            {
                Debug.LogWarning($"[Item] {data.name}이(가) PlayerItemEffects.itemCatalog에 없어 이펙트가 보이지 않습니다.");
            }
            return index;
        }

        /// <summary>효과 값이 바뀔 때(모든 화면). UI가 다시 그릴 때 쓴다. 남은 시간은 매 프레임 속성으로 읽는다.</summary>
        public event Action EffectsChanged;

        private double Now { get { return NetworkManager != null ? NetworkManager.ServerTime.Time : 0; } }

        public bool IsAttackBuffActive { get { return IsSpawned && Now < attackEndTime.Value; } }
        /// <summary>공격한 쪽의 데미지 배율. 효과가 없으면 1. 서버 판정용(Client에서는 항상 1).</summary>
        public float DamageMultiplier { get { return IsAttackBuffActive ? damageMultiplier : 1f; } }
        /// <summary>공격한 쪽의 경직치 보너스. 효과가 없으면 0. 서버 판정용(Client에서는 항상 0).</summary>
        public float StaggerBonus { get { return IsAttackBuffActive ? staggerBonus : 0f; } }
        public float AttackBuffRemaining { get { return IsAttackBuffActive ? (float)(attackEndTime.Value - Now) : 0f; } }

        public bool IsShieldActive { get { return IsSpawned && Now < shieldEndTime.Value && shieldAmount.Value > 0f; } }
        /// <summary>남은 보호막 양. 효과가 없거나 시간이 지나면 0.</summary>
        public float ShieldAmount { get { return IsShieldActive ? shieldAmount.Value : 0f; } }
        /// <summary>먹었을 때의 보호막 양(UI 막대의 최대값).</summary>
        public float ShieldMax { get { return shieldMax.Value; } }
        public float ShieldRemaining { get { return IsShieldActive ? (float)(shieldEndTime.Value - Now) : 0f; } }

        private void Awake()
        {
            player = GetComponentInParent<Player>();
            if (player == null)
            {
                Debug.LogError($"[Item] {name}: Player를 찾지 못했습니다. PlayerItemEffects는 Player Prefab 루트(또는 그 아래)에 붙여야 회복이 동작합니다.");
            }
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            attackEndTime.OnValueChanged += OnDoubleChanged;
            shieldEndTime.OnValueChanged += OnDoubleChanged;
            shieldAmount.OnValueChanged += OnFloatChanged;
            shieldMax.OnValueChanged += OnFloatChanged;
        }

        public override void OnNetworkDespawn()
        {
            attackEndTime.OnValueChanged -= OnDoubleChanged;
            shieldEndTime.OnValueChanged -= OnDoubleChanged;
            shieldAmount.OnValueChanged -= OnFloatChanged;
            shieldMax.OnValueChanged -= OnFloatChanged;
            base.OnNetworkDespawn();
        }

        private void OnDoubleChanged(double previous, double current) { EffectsChanged?.Invoke(); }
        private void OnFloatChanged(float previous, float current) { EffectsChanged?.Invoke(); }

        // 서버: 시간이 지난 효과를 지워 값과 화면을 맞춘다(속성은 시간으로도 판단하므로 판정에는 영향 없음)
        private void Update()
        {
            if (!IsServer || !IsSpawned)
            {
                return;
            }
            double now = Now;
            if (shieldAmount.Value > 0f && now >= shieldEndTime.Value)
            {
                shieldAmount.Value = 0f;
            }
            if (attackEndTime.Value > 0 && now >= attackEndTime.Value)
            {
                attackEndTime.Value = 0;
            }
        }

        /// <summary>서버 전용. 아이템 효과를 바로 적용한다. ItemPickup이 줍기에서 부른다.</summary>
        public void ServerApply(ItemData data)
        {
            if (!IsServer || data == null)
            {
                return;
            }

            switch (data.Kind)
            {
                case ItemEffectKind.Heal:
                    if (player == null)
                    {
                        Debug.LogError($"[Item] Client {OwnerClientId}: Player가 없어 회복하지 못했습니다.");
                        break;
                    }
                    if (player.HealthPoint <= 0f)
                    {
                        break;
                    }
                    float heal = Mathf.Min(data.Amount, player.MaxHealthPoint - player.HealthPoint); // 최대 HP를 넘지 않는다
                    if (heal > 0f)
                    {
                        player.SetHealth(heal);
                    }
                    Debug.Log($"[Item] Client {OwnerClientId} 회복 +{heal} (HP {player.HealthPoint}/{player.MaxHealthPoint})");
                    break;

                case ItemEffectKind.AttackBuff:
                    damageMultiplier = data.DamageMultiplier;
                    attackItemIndex.Value = GetCatalogIndex(data);
                    staggerBonus = data.StaggerBonus;
                    attackEndTime.Value = Now + data.Duration; // 다시 먹으면 갱신
                    Debug.Log($"[Item] Client {OwnerClientId} 공격력 증가 x{data.DamageMultiplier}, 경직치 +{data.StaggerBonus}, {data.Duration}초");
                    break;

                case ItemEffectKind.Shield:
                    shieldItemIndex.Value = GetCatalogIndex(data);
                    shieldMax.Value = data.Amount;
                    shieldAmount.Value = data.Amount; // 다시 먹으면 처음 양으로 (쌓이지 않음)
                    shieldEndTime.Value = Now + data.Duration;
                    Debug.Log($"[Item] Client {OwnerClientId} 보호막 {data.Amount}, {data.Duration}초");
                    break;
            }

            // 모든 화면에 적용 순간을 알린다 (2026-12-28). 죽은 상태의 회복은 적용되지 않아 알리지 않는다
            if (data.Kind != ItemEffectKind.Heal || (player != null && player.HealthPoint > 0f))
            {
                ItemAppliedRpc(GetCatalogIndex(data));
            }
        }

        [Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Reliable)]
        private void ItemAppliedRpc(int itemIndex)
        {
            ItemApplied?.Invoke(GetCatalogItem(itemIndex));
        }

        /// <summary>
        /// 서버 전용. 받을 피해를 보호막이 먼저 막고, HP에서 깎을 남은 피해를 돌려준다.
        /// 피해만 막는다. 경직과 넉백은 평소대로 받는다(사용자 결정).
        /// </summary>
        public float AbsorbDamage(float damage)
        {
            if (!IsServer || damage <= 0f || !IsShieldActive)
            {
                return damage;
            }
            float absorbed = Mathf.Min(shieldAmount.Value, damage);
            shieldAmount.Value -= absorbed;
            if (absorbed > 0f)
            {
                ShieldBlockedRpc(shieldItemIndex.Value);
            }
            return damage - absorbed;
        }

        // 보호막이 깨지는 마지막 한 대도 이펙트가 나오도록 아이템 번호를 함께 보낸다 (2026-12-27)
        [Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Reliable)]
        private void ShieldBlockedRpc(int itemIndex)
        {
            ShieldBlocked?.Invoke(GetCatalogItem(itemIndex));
        }

        /// <summary>서버 전용. 모든 효과를 지운다. 판이 끝날 때(카운트다운 초기화) GameMatchRuler가 부른다.</summary>
        public void ServerClearAll()
        {
            if (!IsServer)
            {
                return;
            }
            attackEndTime.Value = 0;
            attackItemIndex.Value = -1;
            shieldItemIndex.Value = -1;
            damageMultiplier = 1f;
            staggerBonus = 0f;
            shieldEndTime.Value = 0;
            shieldAmount.Value = 0f;
            shieldMax.Value = 0f;
        }
    }
}
