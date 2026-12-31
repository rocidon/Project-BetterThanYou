using UnityEngine;

namespace ClaudeScript
{
    /// <summary>아이템 효과 종류. (ItemSystem.md, 2026-12-27)</summary>
    public enum ItemEffectKind
    {
        Heal,       // 회복: HP + amount, 최대 HP를 넘지 않는다
        AttackBuff, // 공격력 증가: 데미지 × damageMultiplier, 경직치 + staggerBonus, duration초
        Shield,     // 보호막: amount만큼 HP보다 먼저 깎인다, duration초가 지나면 사라진다
    }

    /// <summary>
    /// 필드 아이템 하나의 값. 아이템을 추가할 때 이 에셋을 하나 더 만든다(Create > Claude > Item Data).
    /// ItemPickup이 참조하고, 주우면 PlayerItemEffects가 이 값으로 효과를 적용한다.
    /// </summary>
    [CreateAssetMenu(menuName = "Claude/Item Data", fileName = "ItemData")]
    public class ItemData : ScriptableObject
    {
        [SerializeField] private string itemName = "Item"; // 안내 문구 "Pick {itemName}" (영어만, 한글 폰트 없음)
        [SerializeField] private ItemEffectKind kind = ItemEffectKind.Heal;
        [Tooltip("회복량(Heal) 또는 보호막 양(Shield)")]
        [SerializeField] private float amount = 15f;
        [Tooltip("AttackBuff: 데미지 배율")]
        [SerializeField] private float damageMultiplier = 1.5f;
        [Tooltip("AttackBuff: 경직치에 더하는 값")]
        [SerializeField] private float staggerBonus = 1f;
        [Tooltip("AttackBuff, Shield: 유지 시간(초). 같은 효과를 다시 먹으면 처음부터 다시 센다")]
        [SerializeField] private float duration = 10f;
        [SerializeField] private Sprite icon; // UI용 (선택)

        [Header("Effect (Player 담당 표시, 2026-12-27)")]
        [Tooltip("AttackBuff, Shield: 효과가 남아 있는 동안 Player 몸에 붙여 두는 반복 이펙트. 비우면 표시하지 않는다")]
        [SerializeField] private GameObject activeEffect;
        [Tooltip("Shield: 보호막이 피해를 막을 때마다 Player 몸에 한 번 내는 이펙트(막 번쩍임). 비우면 표시하지 않는다")]
        [SerializeField] private GameObject blockEffect;
        [Tooltip("모든 종류: 효과가 적용되는 순간 Player 몸에 한 번 내는 이펙트(회복 빛기둥 등). 2초 뒤 지운다. 비우면 표시하지 않는다 (2026-12-28)")]
        [SerializeField] private GameObject applyEffect;

        [Header("Sound (Player 담당 재생, 2026-12-30)")]
        [Tooltip("모든 종류: 효과가 적용되는 순간(applyEffect와 같은 순간) 먹은 Player 위치에서 한 번 내는 획득음. 비우면 소리 없음 (claude/ItemPickupSoundRequest.md)")]
        [SerializeField] private SoundCue applySound;

        public string ItemName { get { return itemName; } }
        public ItemEffectKind Kind { get { return kind; } }
        public float Amount { get { return Mathf.Max(0f, amount); } }
        public float DamageMultiplier { get { return Mathf.Max(0f, damageMultiplier); } }
        public float StaggerBonus { get { return staggerBonus; } }
        public float Duration { get { return Mathf.Max(0f, duration); } }
        public Sprite Icon { get { return icon; } }
        public GameObject ActiveEffect { get { return activeEffect; } }
        public GameObject BlockEffect { get { return blockEffect; } }
        public GameObject ApplyEffect { get { return applyEffect; } }
        public SoundCue ApplySound { get { return applySound; } }
    }
}
