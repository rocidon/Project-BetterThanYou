using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ClaudeScript
{
    /// <summary>
    /// 보호막 표시. HP 바 위에 겹쳐 그린다(보호막은 HP가 아니므로 HP 바 최대값은 바꾸지 않는다).
    /// 보호막 중: HP 바 전체에 반투명 흰 바탕, 그 위에 남은 양만큼 밝은 회색 칸, HP 숫자 옆에 +남은 양.
    /// 막으면 회색 칸이 번쩍이고 깎인 부분이 검은 잔상으로 남았다가 따라 줄어든다.
    /// 데이터는 Player의 PlayerItemEffects에서 읽기만 한다. (claude/ShieldUIRequest.md)
    /// </summary>
    public class ShieldBarUI : MonoBehaviour
    {
        [Header("UI")]
        [SerializeField] private CanvasGroup group;   // 보호막 표시 전체. 켜고 끌 때 투명도로 흐리게 한다
        [SerializeField] private Image fillImage;     // 밝은 회색 칸 (남은 양 / 먹었을 때의 양)
        [SerializeField] private Image trailImage;    // 검은 잔상
        [SerializeField] private TMP_Text amountText; // +남은 양
        [SerializeField] private Image iconImage;     // 선택. 아이템 아이콘이 있으면 보인다
        [SerializeField] private TMP_Text hpNumbers;  // HP 숫자. +남은 양을 그 바로 오른쪽에 둔다

        [Header("Color")]
        [SerializeField] private Color fillColor = new Color(0.8f, 0.82f, 0.85f, 0.6f); // 밝은 회색 60% (사용자 결정)
        [SerializeField] private Color flashColor = new Color(1f, 1f, 1f, 0.95f);       // 막았을 때 번쩍임

        [Header("Timing")]
        [SerializeField] private float fadeSpeed = 6f;      // 초당 투명도 변화
        [SerializeField] private float gainSpeed = 4f;      // 얻을 때 차오르는 속도(초당 채움)
        [SerializeField] private float followDelay = 0.4f;  // 검은 잔상이 따라가기 시작할 때까지
        [SerializeField] private float followSpeed = 1f;    // 검은 잔상이 따라가는 속도(초당 채움)
        [SerializeField] private float flashDuration = 0.12f;
        [SerializeField] private float textGap = 12f;       // HP 숫자와 +남은 양 사이

        private PlayerItemEffects effects;
        private float followStartTime;
        private float flashEndTime = -1f;
        private float lastBlockTime = -10f;

        private void Awake()
        {
            ResetView();
        }

        /// <summary>UIManager가 초기화 때 호출한다. null이면 표시하지 않는다.</summary>
        public void Bind(PlayerItemEffects target)
        {
            Unbind();
            effects = target;
            ResetView();
            if (effects == null) return;
            effects.ShieldBlocked += OnShieldBlocked;
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void Unbind()
        {
            if (effects != null) effects.ShieldBlocked -= OnShieldBlocked;
            effects = null;
        }

        private void ResetView()
        {
            if (group != null) group.alpha = 0f;
            if (fillImage != null) { fillImage.fillAmount = 0f; fillImage.color = fillColor; }
            if (trailImage != null) trailImage.fillAmount = 0f;
        }

        private void OnShieldBlocked(ItemData data)
        {
            lastBlockTime = Time.unscaledTime;
            flashEndTime = Time.unscaledTime + flashDuration;
        }

        private void Update()
        {
            if (effects == null) return;

            float now = Time.unscaledTime;
            bool active = effects.IsShieldActive;
            float target = active && effects.ShieldMax > 0f ? Mathf.Clamp01(effects.ShieldAmount / effects.ShieldMax) : 0f;

            // 회색 칸: 줄면 바로, 늘면(얻음·다시 얻음) 차오른다.
            if (target < fillImage.fillAmount)
            {
                bool blocked = now - lastBlockTime < 0.5f; // 막아서 줄었을 때만 검은 잔상을 남긴다(시간 끝은 그냥 흐려짐)
                if (blocked)
                {
                    if (trailImage.fillAmount < fillImage.fillAmount) trailImage.fillAmount = fillImage.fillAmount;
                    followStartTime = now + followDelay;
                }
                fillImage.fillAmount = target;
            }
            else if (target > fillImage.fillAmount)
            {
                fillImage.fillAmount = Mathf.MoveTowards(fillImage.fillAmount, target, gainSpeed * Time.unscaledDeltaTime);
            }

            // 검은 잔상: 대기 뒤 따라 줄어든다. 잔상은 회색 칸보다 짧을 수 없다.
            if (trailImage.fillAmount < fillImage.fillAmount) trailImage.fillAmount = fillImage.fillAmount;
            else if (now >= followStartTime)
                trailImage.fillAmount = Mathf.MoveTowards(trailImage.fillAmount, fillImage.fillAmount, followSpeed * Time.unscaledDeltaTime);

            // 번쩍임
            fillImage.color = now < flashEndTime ? flashColor : fillColor;

            // 보이기: 보호막이 있거나 검은 잔상이 남아 있는 동안
            bool visible = active || trailImage.fillAmount > 0.001f;
            group.alpha = Mathf.MoveTowards(group.alpha, visible ? 1f : 0f, fadeSpeed * Time.unscaledDeltaTime);
            if (group.alpha <= 0f && !visible) { fillImage.fillAmount = 0f; trailImage.fillAmount = 0f; return; }

            // +남은 양과 아이콘 (값은 늦게 도착할 수 있어 매번 읽는다)
            amountText.text = active ? "+" + Mathf.CeilToInt(effects.ShieldAmount) : "+0"; // 깨지면 +0으로 흐려진다
            if (iconImage != null)
            {
                ItemData data = effects.ActiveShieldData;
                Sprite icon = data != null ? data.Icon : null;
                if (icon != null) iconImage.sprite = icon;
                iconImage.enabled = icon != null && active;
            }
            PlaceText();
        }

        // HP 숫자 길이가 바뀌어도(250 / 250, 25 / 250) 바로 오른쪽에 붙인다.
        private void PlaceText()
        {
            if (hpNumbers == null) return;
            var rt = (RectTransform)amountText.transform;
            // HP 숫자는 Auto Size라 preferredWidth가 실제보다 크다. 실제로 그려진 너비(renderedWidth)를 쓴다.
            float x = hpNumbers.rectTransform.offsetMin.x + hpNumbers.renderedWidth + textGap;
            rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
            if (iconImage != null)
            {
                var ir = iconImage.rectTransform;
                ir.anchoredPosition = new Vector2(x + amountText.renderedWidth + 6f, ir.anchoredPosition.y);
            }
        }
    }
}
