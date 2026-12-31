using TMPro;
using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// 라운드 시간 창 아래의 점수판. 위 줄 Player 이름(좌우), 가운데 줄 점수, 아래 줄 현재 라운드.
    /// GameClient의 GetRoundWins(seat), RoundNumber, LocalSeat를 매 프레임 읽어 바뀔 때만 다시 그린다
    /// (claude/ScoreBoardUIRequest.md). 자리 0이 항상 왼쪽.
    /// </summary>
    public class ScoreBoardUI : MonoBehaviour
    {
        [SerializeField] private GameObject visualRoot;   // 매치 규칙이 없는 Scene에서는 숨긴다

        [Header("Text")]
        [SerializeField] private TMP_Text nameLeft;
        [SerializeField] private TMP_Text nameRight;
        [SerializeField] private TMP_Text scoreLeft;
        [SerializeField] private TMP_Text scoreRight;
        [SerializeField] private TMP_Text roundText;

        [Header("Format")]
        [SerializeField] private string[] seatNames = { "PLAYER 1", "PLAYER 2" }; // 자리 0, 1의 기본 이름 (이름 데이터는 보류, claude/PlayerNameRequest.md)
        [SerializeField] private string roundFormat = "ROUND {0}";
        [SerializeField] private bool localAlwaysLeft;              // true: 내 자리를 항상 왼쪽에. false: 자리 0이 항상 왼쪽

        [Header("Color")]
        [SerializeField] private Color nameColor = new Color(0.62f, 0.72f, 0.8f);
        [SerializeField] private Color localNameColor = new Color(0.35f, 0.9f, 1f);

        private GameClient client;
        private int shownW0 = -1, shownW1 = -1, shownRound = -1, shownSeat = -2;

        private void Start()
        {
            client = GameClient.Instance;
            Display(0, 0, 1, -1);
        }

        private void Update()
        {
            bool hasRuler = client != null && client.RoundDuration > 0f; // 시간 창과 같은 기준
            if (visualRoot != null && visualRoot.activeSelf != hasRuler) visualRoot.SetActive(hasRuler);
            if (!hasRuler) return;

            int w0 = client.GetRoundWins(0), w1 = client.GetRoundWins(1), round = client.RoundNumber, seat = client.LocalSeat;
            if (w0 == shownW0 && w1 == shownW1 && round == shownRound && seat == shownSeat) return;
            shownW0 = w0; shownW1 = w1; shownRound = round; shownSeat = seat;
            Display(w0, w1, round, seat);
        }

        /// <summary>자리의 표시 이름. 결과 화면도 같은 이름을 쓴다.</summary>
        public string GetSeatName(int seat)
        {
            return seatNames != null && seat >= 0 && seat < seatNames.Length ? seatNames[seat] : "PLAYER " + (seat + 1);
        }

        /// <summary>
        /// 점수판을 그린다. seat 0, 1의 승리 수, 현재 라운드(1부터), 내 자리(-1이면 모름).
        /// </summary>
        public void Display(int seat0Wins, int seat1Wins, int round, int localSeat)
        {
            int leftSeat = (localAlwaysLeft && localSeat == 1) ? 1 : 0;
            int rightSeat = 1 - leftSeat;

            SetName(nameLeft, leftSeat, localSeat);
            SetName(nameRight, rightSeat, localSeat);
            if (scoreLeft != null) scoreLeft.text = (leftSeat == 0 ? seat0Wins : seat1Wins).ToString();
            if (scoreRight != null) scoreRight.text = (rightSeat == 0 ? seat0Wins : seat1Wins).ToString();
            if (roundText != null) roundText.text = string.Format(roundFormat, Mathf.Max(1, round));
        }

        private void SetName(TMP_Text text, int seat, int localSeat)
        {
            if (text == null) return;
            text.text = seatNames != null && seat < seatNames.Length ? seatNames[seat] : seat.ToString();
            text.color = seat == localSeat ? localNameColor : nameColor;
        }
    }
}
