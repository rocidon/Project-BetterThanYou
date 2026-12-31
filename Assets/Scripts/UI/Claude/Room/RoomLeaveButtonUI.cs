using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ClaudeScript
{
    /// <summary>
    /// Room 나가기 버튼. Host에게는 CLOSE ROOM(확인 창을 거쳐 방을 닫는다), Client에게는 LEAVE(바로 나간다).
    /// RoomSession.IsLocalHost / IsEntering을 읽고 Leave()만 부른다(claude/RoomUIRequest.md).
    /// </summary>
    public class RoomLeaveButtonUI : MonoBehaviour
    {
        [SerializeField] private Button leaveButton;
        [SerializeField] private TMP_Text label;
        [SerializeField] private string hostLabel = "CLOSE ROOM";
        [SerializeField] private string guestLabel = "LEAVE";

        [Header("Host confirm")]
        [SerializeField] private GameObject confirmRoot;
        [SerializeField] private Button confirmButton;
        [SerializeField] private Button cancelButton;

        [Header("Sound (claude/UISoundRequest.md)")]
        [SerializeField] private SoundCue clickSound;  // Client LEAVE (바로 나감), 확인 창 Close
        [SerializeField] private SoundCue openSound;   // Host CLOSE ROOM → 확인 창 열기
        [SerializeField] private SoundCue closeSound;  // 확인 창 Cancel / ESC

        private RoomSession session;

        private void Awake()
        {
            if (leaveButton != null) leaveButton.onClick.AddListener(OnLeave);
            if (confirmButton != null) confirmButton.onClick.AddListener(OnConfirm);
            if (cancelButton != null) cancelButton.onClick.AddListener(CancelConfirm);
            HideConfirm();
        }

        private void Update()
        {
            if (session == null) session = RoomSession.Instance;

            bool host = session == null || session.IsLocalHost;
            bool entering = session != null && session.IsEntering;
            if (label != null) label.text = host ? hostLabel : guestLabel;
            if (leaveButton != null) leaveButton.interactable = !entering;

            if (IsConfirmOpen && (entering || (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)))
            {
                CancelConfirm();
            }
        }

        public bool IsConfirmOpen { get { return confirmRoot != null && confirmRoot.activeSelf; } }

        private void OnLeave()
        {
            if (session == null) { UIClickSound.Play(clickSound); SessionExit.LeaveToTitle(); return; }
            if (session.IsEntering) return;
            if (session.IsLocalHost && confirmRoot != null) { confirmRoot.SetActive(true); UIClickSound.Play(openSound); return; }
            UIClickSound.Play(clickSound);
            session.Leave();
        }

        private void OnConfirm()
        {
            UIClickSound.Play(clickSound);
            HideConfirm();
            if (session != null) session.Leave();
        }

        // Cancel / ESC / 입장 시작으로 닫힐 때. 열려 있던 경우만 닫기 소리
        private void CancelConfirm()
        {
            if (IsConfirmOpen) UIClickSound.Play(closeSound);
            HideConfirm();
        }

        private void HideConfirm()
        {
            if (confirmRoot != null) confirmRoot.SetActive(false);
        }
    }
}
