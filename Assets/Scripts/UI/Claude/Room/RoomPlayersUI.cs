using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ClaudeScript
{
    /// <summary>
    /// Room의 두 Player 칸. 왼쪽은 항상 나, 오른쪽은 상대.
    /// 이름, 상태(HOST / READY / NOT READY / 대기), 캐릭터 화면(RenderTexture)을 그린다.
    /// RoomSession의 공개 값만 읽는다(claude/RoomUIRequest.md). 버튼과 방 코드·맵·알림은 RoomUI가 맡는다.
    /// </summary>
    public class RoomPlayersUI : MonoBehaviour
    {
        [System.Serializable]
        public class Slot
        {
            public TMP_Text nameText;
            public TMP_Text stateText;
            public RawImage view;          // 캐릭터 화면
            public Graphic frame;          // 캐릭터 칸 틀 (빈 자리면 흐리게)
            public GameObject emptyLabel;  // 빈 자리 글자
        }

        [SerializeField] private Slot left;   // 나
        [SerializeField] private Slot right;  // 상대

        [Header("Character view")]
        [SerializeField] private Texture hostView;
        [SerializeField] private Texture guestView;

        [Header("Entering")]
        [SerializeField] private GameObject enteringLabel; // Enter 뒤 이동 중 문구

        [Header("Text")]
        [SerializeField] private string hostName = "PLAYER 1";
        [SerializeField] private string guestName = "PLAYER 2";
        [SerializeField] private string emptyName = "- - -";
        [SerializeField] private string hostState = "HOST";
        [SerializeField] private string readyState = "READY";
        [SerializeField] private string notReadyState = "NOT READY";
        [SerializeField] private string waitingState = "WAITING FOR A PLAYER...";

        [Header("Color")]
        [SerializeField] private Color nameColor = new Color(0.91f, 0.93f, 0.96f);
        [SerializeField] private Color emptyColor = new Color(0.62f, 0.72f, 0.8f);
        [SerializeField] private Color hostColor = new Color(0.35f, 0.9f, 1f);
        [SerializeField] private Color readyColor = new Color(0.61f, 1f, 0.34f);
        [SerializeField] private Color notReadyColor = new Color(0.62f, 0.72f, 0.8f);
        [SerializeField] private float emptyFrameAlpha = 0.35f;

        private RoomSession session;

        private void Start()
        {
            Refresh();
        }

        private void Update()
        {
            // Client는 Room을 불러온 뒤 RoomSession이 Spawn될 때까지 잠깐 null이다
            if (session == null && RoomSession.Instance != null)
            {
                session = RoomSession.Instance;
                session.Changed += Refresh;
                Refresh();
            }
        }

        private void OnDestroy()
        {
            if (session != null) session.Changed -= Refresh;
        }

        private void Refresh()
        {
            bool localHost = session == null || session.IsLocalHost;
            bool guestHere = session != null && session.PlayerCount >= 2;
            bool guestReady = session != null && session.IsGuestReady;

            // 왼쪽 = 나, 오른쪽 = 상대
            DrawSlot(left, localHost, localHost || guestHere, guestReady);
            DrawSlot(right, !localHost, !localHost || guestHere, guestReady);

            if (enteringLabel != null) enteringLabel.SetActive(session != null && session.IsEntering);
        }

        private void DrawSlot(Slot slot, bool isHostSlot, bool present, bool guestReady)
        {
            if (slot == null) return;

            if (slot.nameText != null)
            {
                slot.nameText.text = !present ? emptyName : (isHostSlot ? hostName : guestName);
                slot.nameText.color = present ? nameColor : emptyColor;
            }
            if (slot.stateText != null)
            {
                if (!present) { slot.stateText.text = waitingState; slot.stateText.color = emptyColor; }
                else if (isHostSlot) { slot.stateText.text = hostState; slot.stateText.color = hostColor; }
                else { slot.stateText.text = guestReady ? readyState : notReadyState; slot.stateText.color = guestReady ? readyColor : notReadyColor; }
            }
            if (slot.view != null)
            {
                slot.view.texture = isHostSlot ? hostView : guestView;
                slot.view.enabled = present && slot.view.texture != null;
            }
            if (slot.frame != null)
            {
                var c = slot.frame.color;
                c.a = present ? 1f : emptyFrameAlpha;
                slot.frame.color = c;
            }
            if (slot.emptyLabel != null) slot.emptyLabel.SetActive(!present);
        }
    }
}
