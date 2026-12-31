using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ClaudeScript
{
    /// <summary>
    /// 받은 버프를 체력 바 오른쪽에 받은 순서대로 칸으로 보여 준다(사용자 결정).
    /// 효과가 끝나면 그 칸이 빠지고 뒤 칸이 앞으로 당겨진다(HorizontalLayoutGroup).
    /// 같은 버프를 다시 받으면 칸을 늘리지 않고 원래 칸이 번쩍인다.
    /// 남은 시간은 칸이 시계 방향으로 어두워지는 것으로 보여 준다(사용자 결정, claude/BuffIconTimerUIRequest.md).
    /// 데이터는 Player의 PlayerItemEffects에서 읽기만 한다. (claude/ItemEffectUIRequest.md)
    /// </summary>
    public class BuffIconsUI : MonoBehaviour
    {
        private enum BuffKind { Shield, AttackBuff }

        private class Slot
        {
            public BuffKind kind;
            public GameObject root;
            public Image background;
            public Image icon;
            public Image sweep;        // 지나간 시간만큼 어두워지는 원형 채움
            public float lastValue;    // 다시 받음 판단용(보호막 양 / 공격력 남은 시간)
            public float flashEndTime;
        }

        [Header("UI")]
        [SerializeField] private Transform row;         // HorizontalLayoutGroup이 붙은 줄
        [SerializeField] private GameObject slotTemplate; // 꺼 둔 칸 원본. 자식 "Icon"(Image)

        [Header("Color")]
        [SerializeField] private Color backgroundColor = new Color(0.03f, 0.04f, 0.06f, 0.6f);
        [SerializeField] private Color flashColor = new Color(1f, 1f, 1f, 0.8f);
        [SerializeField] private float flashDuration = 0.15f;

        private PlayerItemEffects effects;
        private readonly List<Slot> slots = new List<Slot>(); // 받은 순서

        private void Awake()
        {
            if (slotTemplate != null) slotTemplate.SetActive(false);
        }

        /// <summary>UIManager가 초기화 때 호출한다. null이면 표시하지 않는다.</summary>
        public void Bind(PlayerItemEffects target)
        {
            effects = target;
            for (int i = slots.Count - 1; i >= 0; i--) RemoveAt(i);
        }

        private void Update()
        {
            if (effects == null) return;

            UpdateBuff(BuffKind.Shield, effects.IsShieldActive, effects.ShieldAmount, effects.ShieldRemaining, effects.ActiveShieldData);
            UpdateBuff(BuffKind.AttackBuff, effects.IsAttackBuffActive, effects.AttackBuffRemaining, effects.AttackBuffRemaining, effects.ActiveAttackBuffData);

            float now = Time.unscaledTime;
            foreach (var slot in slots)
                slot.background.color = now < slot.flashEndTime ? flashColor : backgroundColor;
        }

        // value: 다시 받음 판단용 값, remaining: 남은 시간(초)
        private void UpdateBuff(BuffKind kind, bool active, float value, float remaining, ItemData data)
        {
            int index = slots.FindIndex(s => s.kind == kind);

            if (!active)
            {
                if (index >= 0) RemoveAt(index); // 뒤 칸이 앞으로 당겨진다
                return;
            }

            Slot slot;
            if (index < 0)
            {
                slot = CreateSlot(kind); // 받은 순서대로 맨 뒤에 붙는다
                slot.lastValue = value;
            }
            else
            {
                slot = slots[index];
                if (value > slot.lastValue + 0.01f) slot.flashEndTime = Time.unscaledTime + flashDuration; // 다시 받음
                slot.lastValue = value;
            }

            // 아이콘은 늦게 도착할 수 있어 매번 읽는다. 없으면 빈 칸.
            Sprite sprite = data != null ? data.Icon : null;
            slot.icon.sprite = sprite;
            slot.icon.enabled = sprite != null;

            // 남은 시간: 지나간 비율만큼 어두워진다. 아이템 데이터가 아직 안 왔으면 숨긴다.
            if (slot.sweep != null)
            {
                bool hasTime = data != null && data.Duration > 0f;
                slot.sweep.enabled = hasTime;
                if (hasTime) slot.sweep.fillAmount = 1f - Mathf.Clamp01(remaining / data.Duration);
            }
        }

        private Slot CreateSlot(BuffKind kind)
        {
            var go = Instantiate(slotTemplate, row);
            go.name = kind.ToString();
            go.SetActive(true);
            go.transform.SetAsLastSibling();
            var slot = new Slot
            {
                kind = kind,
                root = go,
                background = go.GetComponent<Image>(),
                icon = go.transform.Find("Icon").GetComponent<Image>(),
                sweep = FindImage(go.transform, "Sweep"),
                flashEndTime = Time.unscaledTime + flashDuration, // 얻을 때도 한 번 번쩍
            };
            slots.Add(slot);
            return slot;
        }

        private static Image FindImage(Transform parent, string name)
        {
            var t = parent.Find(name);
            return t != null ? t.GetComponent<Image>() : null;
        }

        private void RemoveAt(int index)
        {
            if (slots[index].root != null) Destroy(slots[index].root);
            slots.RemoveAt(index);
        }
    }
}
