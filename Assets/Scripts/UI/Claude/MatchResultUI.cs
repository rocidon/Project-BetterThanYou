using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ClaudeScript
{
    /// <summary>
    /// 매치 결과 화면. GameClient의 CountdownStarted, MatchStarted, MatchResultReceived, ReturningToTitle을 구독해
    /// 결과(승리 / 패배 / 무승부 / 우승자 없음)와 Title 귀환 안내를 표시한다.
    /// (claude/MatchResultUIRequest.md, claude/MatchTimerUIRequest.md)
    /// </summary>
    public class MatchResultUI : MonoBehaviour
    {
        [Header("UI")]
        [SerializeField] private GameObject visualRoot;
        [SerializeField] private TMP_Text outcomeText;
        [SerializeField] private TMP_Text reasonText;
        [SerializeField] private TMP_Text returningText;
        [SerializeField] private TMP_Text scoreText;     // 점수 (자리 0 - 자리 1). 비어 있으면 표시하지 않는다 (2026-12-29)
        [SerializeField] private Graphic[] frameLines; // 흰색 틀 선. 결과 색으로 물들인다

        [Header("Round / final (2026-12-29, claude/MatchOverUIRequest.md)")]
        [SerializeField] private MatchResultScreenUI resultScreen; // 최종 결과 연출 뒤 여는 결과 화면
        [SerializeField] private float finalHoldSeconds = 2.5f;     // 최종 결과 연출 시간 (실제 시간)
        [SerializeField] private float roundOutcomeSize = 120f;
        [SerializeField] private float finalOutcomeSize = 160f;
        [SerializeField] private string roundFormat = "ROUND {0}";
        [SerializeField] private string roundWinText = "WIN";
        [SerializeField] private string roundLoseText = "LOSE";
        [SerializeField] private string scoreFormat = "{0} - {1}";

        [Header("Sound (claude/MatchSoundUIRequest.md, 2026-12-30)")]
        [SerializeField] private SoundCue roundResultSound; // SC_UI_RoundResult (Effects): 라운드 결과 띠를 열 때
        [SerializeField] private SoundCue winMusic;         // SC_Music_Win (Music): 결과 화면 열 때 승리·무승부, 상대 이탈 판정승 띠
        [SerializeField] private SoundCue loseMusic;        // SC_Music_Lose (Music): 결과 화면 열 때 패배

        [Header("Text")]
        [SerializeField] private string winText = "VICTORY";
        [SerializeField] private string loseText = "DEFEAT";
        [SerializeField] private string noWinnerText = "NO CONTEST";
        [SerializeField] private string drawText = "DRAW"; // 시간 종료 때 HP가 같은 무승부
        [SerializeField] private string timeUpText = "TIME UP";
        [SerializeField] private string ringOutText = "RING OUT"; // 낙사로 끝난 라운드 (claude/RingOutUIRequest.md, 2026-12-30)
        [SerializeField] private string opponentLeftText = "YOUR OPPONENT LEFT THE MATCH"; // 2026-12-29: Host에게도 온다
        [SerializeField] private string returningFormat = "Returning to title in {0}";

        [Header("Color")]
        [SerializeField] private Color winColor = new Color(0.35f, 0.9f, 1f);
        [SerializeField] private Color loseColor = new Color(1f, 0.54f, 0.24f);
        [SerializeField] private Color noWinnerColor = new Color(0.91f, 0.93f, 0.96f);

        private GameClient client;
        private float returnEndTime = -1f; // 0 이상이면 귀환 카운트다운 중
        private float screenOpenTime = -1f; // 0 이상이면 그 시각에 결과 화면을 연다
        private MatchResultInfo pendingFinal;

        private void Awake()
        {
            Hide();
        }

        private void Start()
        {
            client = GameClient.Instance;
            if (client == null) return;

            client.CountdownStarted += OnCountdownStarted; // 다음 판 카운트다운이 시작되면 닫는다
            client.MatchStarted += Hide;
            client.MatchResultReceived += ShowResult;
            client.ReturningToTitle += ShowReturning;
        }

        private void OnDestroy()
        {
            if (client == null) return;

            client.CountdownStarted -= OnCountdownStarted;
            client.MatchStarted -= Hide;
            client.MatchResultReceived -= ShowResult;
            client.ReturningToTitle -= ShowReturning;
        }

        private void Update()
        {
            if (returnEndTime >= 0f) UpdateCountdown();
            if (screenOpenTime >= 0f && Time.unscaledTime >= screenOpenTime)
            {
                screenOpenTime = -1f;
                if (visualRoot != null) visualRoot.SetActive(false);
                if (resultScreen != null) resultScreen.Show(pendingFinal);
                PlayMusic(pendingFinal.MatchOutcome == MatchOutcome.Lose ? loseMusic : winMusic);
            }
        }

        private void OnCountdownStarted(float seconds)
        {
            Hide();
        }

        private void Hide()
        {
            returnEndTime = -1f;
            screenOpenTime = -1f;
            if (visualRoot != null) visualRoot.SetActive(false);
            if (resultScreen != null) resultScreen.Hide();
        }

        private void ShowResult(MatchResultInfo info)
        {
            bool opponentLeft = info.Reason == MatchResultReason.OpponentLeft;
            bool final = info.IsFinal || opponentLeft;
            var outcome = info.IsFinal ? info.MatchOutcome : info.Outcome;

            // 위 큰 글자: 라운드는 WIN / LOSE / DRAW, 최종은 VICTORY / DEFEAT / DRAW
            switch (outcome)
            {
                case MatchOutcome.Win: SetText(outcomeText, final ? winText : roundWinText, winColor); break;
                case MatchOutcome.Lose: SetText(outcomeText, final ? loseText : roundLoseText, loseColor); break;
                default:
                    bool draw = info.IsFinal || info.Reason == MatchResultReason.TimeUp;
                    SetText(outcomeText, draw ? drawText : noWinnerText, noWinnerColor);
                    break;
            }
            outcomeText.fontSize = final ? finalOutcomeSize : roundOutcomeSize;
            SetFrameColor(outcomeText.color);

            // 가운데 줄: 라운드 번호(+ TIME UP) / 상대 이탈 안내
            string reason = null;
            if (opponentLeft) reason = opponentLeftText;
            else
            {
                string tag = info.Reason == MatchResultReason.TimeUp ? timeUpText
                           : info.Reason == MatchResultReason.Fall ? ringOutText
                           : null;
                if (!info.IsFinal) reason = string.Format(roundFormat, info.Round) + (tag != null ? "  ·  " + tag : "");
                else reason = tag;
            }
            if (reason != null) reasonText.text = reason;
            reasonText.gameObject.SetActive(reason != null);

            if (scoreText != null)
            {
                scoreText.text = string.Format(scoreFormat, info.Seat0Wins, info.Seat1Wins);
                scoreText.gameObject.SetActive(!opponentLeft);
            }

            returningText.gameObject.SetActive(returnEndTime >= 0f);
            if (resultScreen != null) resultScreen.Hide();
            visualRoot.SetActive(true);

            // 소리: 라운드 결과는 효과음, 상대 이탈 판정승은 승리 곡. 일반 최종 결과의 곡은 결과 화면을 열 때(Update)
            if (opponentLeft) PlayMusic(winMusic);
            else if (!info.IsFinal) UIClickSound.Play(roundResultSound);

            // 최종 결과(상대 이탈 제외)는 연출 뒤 결과 화면으로 넘어간다
            screenOpenTime = -1f;
            if (info.IsFinal && !opponentLeft && resultScreen != null)
            {
                pendingFinal = info;
                screenOpenTime = Time.unscaledTime + finalHoldSeconds;
            }
        }

        // 결과 없이 이것만 오면(대기 중 Host 이탈) 큰 글자 없이 안내만 표시한다.
        private void ShowReturning(float seconds)
        {
            returnEndTime = Time.unscaledTime + seconds;

            screenOpenTime = -1f;
            if (resultScreen != null && resultScreen.IsOpen) { resultScreen.Hide(); visualRoot.SetActive(false); }
            if (!visualRoot.activeSelf)
            {
                outcomeText.gameObject.SetActive(false);
                if (scoreText != null) scoreText.gameObject.SetActive(false);
                SetFrameColor(noWinnerColor);
                reasonText.text = opponentLeftText;
                reasonText.gameObject.SetActive(true);
            }
            returningText.gameObject.SetActive(true);
            visualRoot.SetActive(true);
            UpdateCountdown();
        }

        private void UpdateCountdown()
        {
            int remaining = Mathf.Max(0, Mathf.CeilToInt(returnEndTime - Time.unscaledTime));
            returningText.text = string.Format(returningFormat, remaining);
        }

        private static void PlayMusic(SoundCue cue)
        {
            if (cue == null) return;
            var sm = SoundManager.Instance;
            if (sm != null) sm.PlayMusic(cue);
        }

        private void SetFrameColor(Color color)
        {
            if (frameLines == null) return;
            foreach (var line in frameLines)
            {
                if (line != null) line.color = color;
            }
        }

        private static void SetText(TMP_Text target, string text, Color color)
        {
            target.text = text;
            target.color = color;
            target.gameObject.SetActive(true);
        }
    }
}
