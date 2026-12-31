using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ClaudeScript
{
    /// <summary>
    /// 공격 쿨타임 표시(무기 정보 창 위). 쿨타임 중인 공격 칸만 버프 칸과 같은 모양으로 보여 주고,
    /// 어두운 부분이 시계 방향으로 줄어들어 다 밝아지면 사라진다(사용자 결정).
    /// 칸에는 공격 종류 아이콘과 그 아래 작은 글자(GROUND, AIR 등)를 넣는다(사용자 결정, 2026-12-27).
    /// 키 글자(LMB/RMB)는 키 설정으로 바뀔 수 있어 쓰지 않는다. 데이터는 IReadOnlyWeaponDisplayData에서 읽기만 한다.
    /// (claude/CooldownUIRequest.md)
    /// </summary>
    public class CooldownIconsUI : MonoBehaviour
    {
        [Header("UI")]
        [SerializeField] private Transform row;           // HorizontalLayoutGroup이 붙은 줄
        [SerializeField] private GameObject slotTemplate; // 꺼 둔 칸 원본. 자식 "Icon"(Image), "Sweep"(Image), "Label"(TMP_Text)

        [Header("Label")]
        [SerializeField] private string groundLeftLabel = "GROUND";      // Combo1~3 (지상 일반 공격)
        [SerializeField] private string groundRightLabel = "GROUND SP";  // Special (지상 특수 공격)
        [SerializeField] private string airLeftLabel = "AIR";            // JumpAttack (공중 공격)
        [SerializeField] private string airRightLabel = "AIR SP";        // JumpSpecial (공중 특수 공격)

        [Header("Icon")]
        [SerializeField] private Sprite groundLeftIcon;   // NormalAttackIcon_Clean
        [SerializeField] private Sprite groundRightIcon;  // SpecialAttackIcon_Clean
        [SerializeField] private Sprite airLeftIcon;      // JumpAttackIcon_Clean
        [SerializeField] private Sprite airRightIcon;     // SpecialJumpAttackIcon_Clean

        private static readonly AttackSlot[] Slots = (AttackSlot[])Enum.GetValues(typeof(AttackSlot));

        private IReadOnlyWeaponDisplayData weapon;
        private GameObject[] views;
        private Image[] sweeps;

        private void Awake()
        {
            if (slotTemplate != null) slotTemplate.SetActive(false);
            views = new GameObject[Slots.Length];
            sweeps = new Image[Slots.Length];
        }

        /// <summary>UIManager가 초기화 때 호출한다. null이면 표시하지 않는다.</summary>
        public void Initialize(IReadOnlyWeaponDisplayData weaponData)
        {
            weapon = weaponData;
            for (int i = 0; i < Slots.Length; i++) Hide(i);
        }

        private void Update()
        {
            if (weapon == null) return;

            for (int i = 0; i < Slots.Length; i++)
            {
                float duration = weapon.GetCooldownDuration(Slots[i]);
                float remaining = weapon.GetCooldownRemaining(Slots[i]);
                if (duration <= 0f || remaining <= 0f) { Hide(i); continue; } // 쿨타임 중에만 보인다

                if (views[i] == null) Show(i);
                sweeps[i].fillAmount = Mathf.Clamp01(remaining / duration); // 어두운 부분이 줄어든다
            }
        }

        private void Show(int i)
        {
            var go = Instantiate(slotTemplate, row);
            go.name = Slots[i].ToString();
            go.SetActive(true);
            sweeps[i] = go.transform.Find("Sweep").GetComponent<Image>();
            sweeps[i].enabled = true;
            go.transform.Find("Label").GetComponent<TMP_Text>().text = LabelOf(Slots[i]);
            var icon = go.transform.Find("Icon");
            if (icon != null)
            {
                var iconImage = icon.GetComponent<Image>();
                iconImage.sprite = IconOf(Slots[i]);
                iconImage.enabled = iconImage.sprite != null; // 아이콘이 비어 있으면 글자만 보인다
            }
            views[i] = go;

            // 칸 순서를 AttackSlot 순서로 맞춘다(쿨타임이 여러 개일 때 자리가 섞이지 않게).
            int order = 1; // 0번은 꺼 둔 원본
            for (int j = 0; j < i; j++) if (views[j] != null) order++;
            go.transform.SetSiblingIndex(order);
        }

        private void Hide(int i)
        {
            if (views == null || views[i] == null) return;
            Destroy(views[i]);
            views[i] = null;
            sweeps[i] = null;
        }

        private Sprite IconOf(AttackSlot slot)
        {
            switch (slot)
            {
                case AttackSlot.Special: return groundRightIcon;
                case AttackSlot.JumpAttack: return airLeftIcon;
                case AttackSlot.JumpSpecial: return airRightIcon;
                default: return groundLeftIcon; // Combo1~3
            }
        }

        private string LabelOf(AttackSlot slot)
        {
            switch (slot)
            {
                case AttackSlot.Special: return groundRightLabel;
                case AttackSlot.JumpAttack: return airLeftLabel;
                case AttackSlot.JumpSpecial: return airRightLabel;
                default: return groundLeftLabel; // Combo1~3
            }
        }
    }
}
