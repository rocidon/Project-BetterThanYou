using TMPro;
using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// 필드 아이템 등장 알림(화면 오른쪽 위). GameClient의 FieldItemsAppeared를 구독해
    /// 무기가 주울 수 있게 된 순간 문구와 지금 필드에 있는 무기의 총 수를 잠깐 보여 준다.
    /// (claude/FieldItemAppearUIRequest.md)
    /// </summary>
    public class FieldItemNoticeUI : MonoBehaviour
    {
        [Header("UI")]
        [SerializeField] private GameObject visualRoot; // 바탕 상자. 켜고 끄는 단위
        [SerializeField] private TMP_Text noticeText;

        [Header("Text")]
        [SerializeField] private string weaponMessage = "WEAPON APPEARED";
        [SerializeField] private Color messageColor = new Color(0.61f, 1f, 0.34f); // 연두 (사용자 결정)
        [SerializeField] private Color countColor = Color.white;
        [SerializeField] private float showDuration = 2f; // 표시 시간(초, 실제 시간)

        private GameClient client;
        private float hideTime = -1f; // 0 이상이면 표시 중
        private string countColorHex;

        private void Awake()
        {
            countColorHex = ColorUtility.ToHtmlStringRGB(countColor);
            Hide();
        }

        private void Start()
        {
            client = GameClient.Instance;
            if (client == null) return;
            client.FieldItemsAppeared += OnAppeared;
        }

        private void OnDestroy()
        {
            if (client == null) return;
            client.FieldItemsAppeared -= OnAppeared;
        }

        private void Update()
        {
            if (hideTime >= 0f && Time.unscaledTime >= hideTime) Hide();
        }

        private void OnAppeared(FieldItemAppearInfo info)
        {
            if (info.Category != FieldItemCategory.Weapon) return; // 지금은 무기만 알린다

            // 보이는 중에 또 오면 숫자를 바꾸고 표시 시간을 다시 센다.
            noticeText.color = messageColor;
            noticeText.text = string.Format("{0}  <color=#{1}>{2}</color>", weaponMessage, countColorHex, info.FieldTotal);
            visualRoot.SetActive(true);
            hideTime = Time.unscaledTime + showDuration;
        }

        private void Hide()
        {
            hideTime = -1f;
            if (visualRoot != null) visualRoot.SetActive(false);
        }
    }
}
