using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ClaudeScript
{
    /// <summary>
    /// Title의 Join 펼치기. Join을 누르면 방 코드 입력 칸과 Enter 버튼을 펼치고, 다시 누르면 접는다.
    /// 실제 접속은 Enter(TitleConnectionUI.joinButton)가 한다. 입력 칸에서 키보드 Enter도 같은 동작.
    /// Cancel 버튼은 하나를 같이 쓰므로, 마지막으로 누른 쪽(Create / Enter) 옆으로 옮긴다.
    /// TitleConnectionUI 코드는 바꾸지 않는다(UISystem.md "Title UI").
    /// </summary>
    public class TitleJoinToggleUI : MonoBehaviour
    {
        [SerializeField] private Button joinButton;            // 펼치기/접기
        [SerializeField] private GameObject[] joinArea;        // 입력 칸, Enter 버튼
        [SerializeField] private TMP_InputField roomCodeInput;
        [SerializeField] private Button enterButton;           // 접속 (TitleConnectionUI.joinButton)
        [SerializeField] private Button createButton;          // 방 만들기 중이면 펼치지 않는다

        [Header("Cancel position")]
        [SerializeField] private RectTransform cancelButton;
        [SerializeField] private Vector2 hostCancelPosition = new Vector2(-170f, -95f);   // Create Room 옆
        [SerializeField] private Vector2 clientCancelPosition = new Vector2(610f, -275f); // Enter 옆

        [Header("Sound (claude/UISoundRequest.md)")]
        [SerializeField] private SoundCue openSound;   // 펼칠 때. Join은 클릭 소리 대신 이것만 낸다
        [SerializeField] private SoundCue closeSound;  // 접을 때

        private bool open;

        private void Awake()
        {
            if (joinButton != null) joinButton.onClick.AddListener(Toggle);
            if (createButton != null) createButton.onClick.AddListener(() => MoveCancel(hostCancelPosition));
            if (enterButton != null) enterButton.onClick.AddListener(() => MoveCancel(clientCancelPosition));
            if (roomCodeInput != null) roomCodeInput.onSubmit.AddListener(OnSubmit);
            SetOpen(false);
        }

        private void Toggle()
        {
            // 방을 만드는 중이거나 접속 중(Enter가 막힘)에는 그대로 둔다
            if (createButton != null && !createButton.interactable) return;
            if (open && enterButton != null && !enterButton.interactable) return;
            SetOpen(!open);
            UIClickSound.Play(open ? openSound : closeSound);
            if (open && roomCodeInput != null) roomCodeInput.ActivateInputField();
        }

        private void SetOpen(bool value)
        {
            open = value;
            if (joinArea == null) return;
            foreach (var go in joinArea)
            {
                if (go != null) go.SetActive(value);
            }
        }

        private void OnSubmit(string text)
        {
            if (enterButton != null && enterButton.interactable && enterButton.gameObject.activeInHierarchy)
            {
                enterButton.onClick.Invoke();
            }
        }

        private void MoveCancel(Vector2 position)
        {
            if (cancelButton != null) cancelButton.anchoredPosition = position;
        }
    }
}
