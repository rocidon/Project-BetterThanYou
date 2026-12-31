using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ClaudeScript
{
    /// <summary>
    /// 매치 결과 화면 (최종 결과 연출 뒤). 이름·점수·판 수와 Restart / Room / Title 버튼.
    /// Restart는 두 사람 투표(토글): 누른 자리의 표가 Restart 버튼 뒤에서 미끄러져 나오고,
    /// 둘 다 누르면 RESTARTING... N. (claude/MatchOverUIRequest.md, claude/MatchRestartVoteRequest.md)
    /// 여닫기는 MatchResultUI가 한다.
    /// </summary>
    public class MatchResultScreenUI : MonoBehaviour
    {
        [Header("UI")]
        [SerializeField] private GameObject visualRoot;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text nameLeft;   // 자리 0
        [SerializeField] private TMP_Text nameRight;  // 자리 1
        [SerializeField] private TMP_Text scoreText;
        [SerializeField] private TMP_Text bestOfText;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private Graphic[] frameLines;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button roomButton;
        [SerializeField] private Button titleButton;
        [SerializeField] private ScoreBoardUI scoreBoard; // 자리 이름을 점수판과 같게 쓴다

        [Header("Restart tags (자리 0, 1)")]
        [SerializeField] private RectTransform[] seatTags;
        [SerializeField] private TMP_Text[] seatTagTexts;
        [SerializeField] private float tagHiddenX = 150f; // 버튼 뒤
        [SerializeField] private float tagShownX = 0f;
        [SerializeField] private float tagSlideSpeed = 1200f;

        [Header("Text")]
        [SerializeField] private string winText = "VICTORY";
        [SerializeField] private string loseText = "DEFEAT";
        [SerializeField] private string drawText = "DRAW";
        [SerializeField] private string scoreFormat = "{0} - {1}";
        [SerializeField] private string bestOfFormat = "BEST OF {0}";
        [SerializeField] private string idleStatus = "PRESS RESTART TO PLAY AGAIN";
        [SerializeField] private string waitingFormat = "WAITING FOR {0}...";
        [SerializeField] private string restartingFormat = "RESTARTING... {0}";

        [Header("Color")]
        [SerializeField] private Color winColor = new Color(0.35f, 0.9f, 1f);
        [SerializeField] private Color loseColor = new Color(1f, 0.54f, 0.24f);
        [SerializeField] private Color drawColor = new Color(0.91f, 0.93f, 0.96f);
        [SerializeField] private Color nameColor = new Color(0.91f, 0.93f, 0.96f);
        [SerializeField] private Color localNameColor = new Color(0.35f, 0.9f, 1f);
        [SerializeField] private Color statusColor = new Color(0.91f, 0.93f, 0.96f);
        [SerializeField] private Color restartingColor = new Color(0.61f, 1f, 0.34f);

        private GameClient client;
        private string shownStatus;

        public bool IsOpen { get { return visualRoot != null && visualRoot.activeSelf; } }

        /// <summary>결과 화면이 열리고 닫힐 때 (true = 열림). 커서를 풀고 잠그는 쪽(Player 담당)이 구독한다. MenuUI.OpenStateChanged와 같은 모양.</summary>
        public event System.Action<bool> OpenStateChanged;

        private void Awake()
        {
            if (restartButton != null) restartButton.onClick.AddListener(OnRestart);
            if (roomButton != null) roomButton.onClick.AddListener(OnRoom);
            if (titleButton != null) titleButton.onClick.AddListener(OnTitle);
            Hide();
        }

        public void Show(MatchResultInfo info)
        {
            client = GameClient.Instance;

            switch (info.MatchOutcome)
            {
                case MatchOutcome.Win: titleText.text = winText; titleText.color = winColor; break;
                case MatchOutcome.Lose: titleText.text = loseText; titleText.color = loseColor; break;
                default: titleText.text = drawText; titleText.color = drawColor; break;
            }
            if (frameLines != null) foreach (var line in frameLines) if (line != null) line.color = titleText.color;

            int localSeat = client != null ? client.LocalSeat : -1;
            SetName(nameLeft, 0, localSeat);
            SetName(nameRight, 1, localSeat);
            if (scoreText != null) scoreText.text = string.Format(scoreFormat, info.Seat0Wins, info.Seat1Wins);
            if (bestOfText != null) bestOfText.text = string.Format(bestOfFormat, client != null ? client.BestOf : MatchSettings.DefaultBestOf);

            for (int i = 0; seatTags != null && i < seatTags.Length; i++)
            {
                if (seatTagTexts != null && i < seatTagTexts.Length && seatTagTexts[i] != null) seatTagTexts[i].text = SeatName(i);
                SetTagX(i, tagHiddenX);
            }

            shownStatus = null;
            bool wasOpen = IsOpen;
            visualRoot.SetActive(true);
            Refresh(true);
            if (!wasOpen && OpenStateChanged != null) OpenStateChanged(true);
        }

        public void Hide()
        {
            bool wasOpen = IsOpen;
            if (visualRoot != null) visualRoot.SetActive(false);
            if (wasOpen && OpenStateChanged != null) OpenStateChanged(false);
        }

        private void Update()
        {
            if (IsOpen) Refresh(false);
        }

        private void Refresh(bool snap)
        {
            bool can = client != null && client.CanChooseNext;
            if (restartButton != null) restartButton.interactable = can;
            if (roomButton != null) roomButton.interactable = can;

            bool r0 = can && client.IsRestartRequested(0);
            bool r1 = can && client.IsRestartRequested(1);
            MoveTag(0, r0, snap);
            MoveTag(1, r1, snap);

            string status;
            Color color = statusColor;
            if (!can) status = "";
            else if (r0 && r1)
            {
                status = string.Format(restartingFormat, Mathf.Max(1, Mathf.CeilToInt(client.RestartCountdownRemaining)));
                color = restartingColor;
            }
            else if (r0) status = string.Format(waitingFormat, SeatName(1));
            else if (r1) status = string.Format(waitingFormat, SeatName(0));
            else status = idleStatus;

            if (statusText != null && status != shownStatus)
            {
                shownStatus = status;
                statusText.text = status;
                statusText.color = color;
            }
        }

        private void MoveTag(int seat, bool shown, bool snap)
        {
            if (seatTags == null || seat >= seatTags.Length || seatTags[seat] == null) return;
            float target = shown ? tagShownX : tagHiddenX;
            float x = snap ? target : Mathf.MoveTowards(seatTags[seat].anchoredPosition.x, target, tagSlideSpeed * Time.unscaledDeltaTime);
            SetTagX(seat, x);
        }

        private void SetTagX(int seat, float x)
        {
            if (seatTags == null || seat >= seatTags.Length || seatTags[seat] == null) return;
            var p = seatTags[seat].anchoredPosition;
            p.x = x;
            seatTags[seat].anchoredPosition = p;
        }

        private void SetName(TMP_Text target, int seat, int localSeat)
        {
            if (target == null) return;
            target.text = SeatName(seat);
            target.color = seat == localSeat ? localNameColor : nameColor;
        }

        private string SeatName(int seat)
        {
            return scoreBoard != null ? scoreBoard.GetSeatName(seat) : "PLAYER " + (seat + 1);
        }

        private void OnRestart() { if (client != null && client.CanChooseNext) client.RequestRestart(); }
        private void OnRoom() { if (client != null && client.CanChooseNext) client.RequestReturnToRoom(); }
        private void OnTitle() { if (client != null) client.RequestLeaveToTitle(); else SessionExit.LeaveToTitle(); }
    }
}
