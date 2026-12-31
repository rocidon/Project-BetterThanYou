using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ClaudeScript
{
    /// <summary>
    /// 내 Player의 HP를 Bar와 숫자로 보여준다. 데이터는 IReadOnlyRuntimeData에서 읽기만 한다.
    /// 초기화는 UIManager가 호출한다.
    /// 잔상(Trail): 피해를 받으면 채움이 바로 줄고 줄어든 부분이 붉은 연홍으로 남았다가 따라 줄어든다.
    /// 회복하면 회복된 부분이 연두로 먼저 차고 채움이 따라 차오른다. (UISystem.md "HP 잔상")
    /// </summary>
    public class HealthBarUI : MonoBehaviour
    {
        [Header("UI")]
        [SerializeField] private Image filledImage;
        [SerializeField] private Image emptyImage; // 배경 칸. 코드에서 바꾸지 않는다
        [SerializeField] private TextMeshProUGUI textUI;
        [SerializeField] private Image trailImage; // 선택. 비어 있으면 잔상 없이 바로 바뀐다

        [Header("Trail")]
        [SerializeField] private Color damageColor = new Color(1f, 0.32f, 0.38f, 0.95f); // 붉은 연홍 (사용자 결정)
        [SerializeField] private Color healColor = new Color(0.61f, 1f, 0.34f, 0.95f);    // 연두 (사용자 결정)
        [SerializeField] private float followDelay = 0.4f; // 잔상이 따라가기 시작할 때까지(초, 실제 시간)
        [SerializeField] private float followSpeed = 1f;   // 초당 채움 비율

        private IReadOnlyRuntimeData playerData;
        private float target;        // 실제 HP 비율
        private float followStartTime;
        private bool hasValue;

        public void Initialize(IReadOnlyRuntimeData playerData)
        {
            this.playerData = playerData;
            playerData.RegisterHealthChanged(OnHealthChanged);
            Apply(playerData.HealthPoint);
        }

        private void OnHealthChanged(float previous, float current)
        {
            Apply(current);
        }

        private void Apply(float current)
        {
            float max = playerData.MaxHealthPoint;
            target = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            textUI.text = $"{current} / {max}";

            // 잔상이 없거나 처음 값이면 바로 맞춘다.
            if (trailImage == null || !hasValue)
            {
                hasValue = true;
                filledImage.fillAmount = target;
                if (trailImage != null) trailImage.fillAmount = target;
                return;
            }

            if (target <= filledImage.fillAmount)
            {
                // 피해: 채움은 바로 줄고, 잔상은 남아 있다가 따라 줄어든다.
                filledImage.fillAmount = target;
                trailImage.color = damageColor;
            }
            else
            {
                // 회복: 잔상이 먼저 차고, 채움이 따라 차오른다.
                trailImage.fillAmount = target;
                trailImage.color = healColor;
            }
            followStartTime = Time.unscaledTime + followDelay; // 연속으로 바뀌면 대기를 다시 센다
        }

        private void Update()
        {
            if (trailImage == null || !hasValue || Time.unscaledTime < followStartTime) return;

            float step = followSpeed * Time.unscaledDeltaTime;
            if (trailImage.fillAmount > target)
                trailImage.fillAmount = Mathf.MoveTowards(trailImage.fillAmount, target, step);
            if (filledImage.fillAmount < target)
                filledImage.fillAmount = Mathf.MoveTowards(filledImage.fillAmount, target, step);
        }
    }
}
