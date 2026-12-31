using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ClaudeScript
{
    /// <summary>
    /// Room 화면 (2026-12-29, claude/RoomSystem.md). 동작 확인용 기본 화면이며 디자인은 UI 담당이 바꾼다(claude/RoomUIRequest.md).
    /// RoomSession의 값을 읽어 보여 주고, 버튼은 RoomSession의 Request~ 함수만 부른다.
    /// 칸이 비어 있어도 동작한다(그 칸만 표시하지 않는다).
    /// </summary>
    public class RoomUI : MonoBehaviour
    {
        [Header("Room code")]
        [SerializeField] private TMP_Text roomCodeText;
        [SerializeField] private Button copyCodeButton;

        [Header("Players")]
        [SerializeField] private TMP_Text playerCountText;
        [SerializeField] private TMP_Text guestStateText;

        [Header("Map (Host만 바꾼다)")]
        [SerializeField] private TMP_Text mapNameText;
        [SerializeField] private Image mapPreviewImage;
        [SerializeField] private Button previousMapButton;
        [SerializeField] private Button nextMapButton;

        [Header("Actions")]
        [SerializeField] private Button readyButton;     // Client
        [SerializeField] private TMP_Text readyButtonText;
        [SerializeField] private Button enterButton;     // Host
        [SerializeField] private Button leaveButton;

        [Header("Notice")]
        [SerializeField] private TMP_Text noticeText;
        [SerializeField] private float noticeDuration = 2.5f;

        private RoomSession session;
        private float noticeHideTime;
        private bool wasBound;   // 한 번이라도 방에 연결됐는지
        private bool wasHost;

        private void Awake()
        {
            if (copyCodeButton != null) copyCodeButton.onClick.AddListener(OnCopy);
            if (previousMapButton != null) previousMapButton.onClick.AddListener(() => { if (session != null) session.RequestChangeMap(-1); });
            if (nextMapButton != null) nextMapButton.onClick.AddListener(() => { if (session != null) session.RequestChangeMap(1); });
            if (readyButton != null) readyButton.onClick.AddListener(OnReady);
            if (enterButton != null) enterButton.onClick.AddListener(() => { if (session != null) session.RequestEnter(); });
            if (leaveButton != null) leaveButton.onClick.AddListener(() => { if (session != null) session.Leave(); else SessionExit.LeaveToTitle(); });
            if (noticeText != null) noticeText.text = string.Empty;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void Update()
        {
            // Client는 Room Scene을 불러온 뒤 RoomSession이 Spawn될 때까지 조금 기다린다
            if (session == null && RoomSession.Instance != null)
            {
                session = RoomSession.Instance;
                wasBound = true;
                wasHost = session.IsLocalHost;
                session.Changed += Refresh;
                session.Notice += ShowNotice;
                Refresh();
            }
            // 대비: 끊김 콜백을 놓쳐도 네트워크가 꺼져 있으면 Title로 돌아간다
            if (wasBound && !SessionExit.IsLeaving)
            {
                var nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || (!nm.IsListening && !nm.ShutdownInProgress))
                {
                    SessionExit.LeaveToTitle(wasHost ? "Connection lost." : RoomSession.HostClosedMessage, TitleStatusKind.Error);
                    return;
                }
            }
            if (noticeText != null && noticeText.text.Length > 0 && Time.unscaledTime >= noticeHideTime)
            {
                noticeText.text = string.Empty;
            }
        }

        private void Unbind()
        {
            if (session != null)
            {
                session.Changed -= Refresh;
                session.Notice -= ShowNotice;
                session = null;
            }
        }

        private void Refresh()
        {
            if (session == null) return;
            bool host = session.IsLocalHost;
            bool entering = session.IsEntering;

            SetText(roomCodeText, string.IsNullOrEmpty(session.RoomCode) ? "-" : session.RoomCode);
            SetText(playerCountText, session.PlayerCount + " / " + session.MaxPlayers);
            string guest = !session.IsFull ? "Waiting for a player..." : (session.IsGuestReady ? "Opponent: READY" : "Opponent: NOT READY");
            SetText(guestStateText, entering ? "Entering the field..." : guest);

            var map = session.CurrentMap;
            SetText(mapNameText, map != null ? map.DisplayName : "No map");
            if (mapPreviewImage != null)
            {
                mapPreviewImage.sprite = map != null ? map.preview : null;
                mapPreviewImage.enabled = mapPreviewImage.sprite != null;
            }

            SetVisible(previousMapButton, host, !entering);
            SetVisible(nextMapButton, host, !entering);
            SetVisible(enterButton, host, session.CanEnter);
            SetVisible(readyButton, !host, !entering);
            SetText(readyButtonText, session.IsGuestReady ? "Cancel Ready" : "Ready");
            if (leaveButton != null) leaveButton.interactable = !entering;
        }

        private void OnReady()
        {
            if (session != null) session.RequestSetReady(!session.IsGuestReady);
        }

        private void OnCopy()
        {
            if (session == null || string.IsNullOrEmpty(session.RoomCode)) return;
            GUIUtility.systemCopyBuffer = session.RoomCode;
            ShowNotice("Code copied.");
        }

        private void ShowNotice(string message)
        {
            if (noticeText == null) return;
            noticeText.text = message;
            noticeHideTime = Time.unscaledTime + noticeDuration;
        }

        private static void SetVisible(Button button, bool visible, bool interactable)
        {
            if (button == null) return;
            button.gameObject.SetActive(visible);
            button.interactable = interactable;
        }

        private static void SetText(TMP_Text text, string value)
        {
            if (text != null) text.text = value;
        }
    }
}
