using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ClaudeScript
{
    /// <summary>
    /// 라운드 남은 시간(화면 위 가운데)과 시작 전 카운트다운(화면 가운데)을 표시한다.
    /// 남은 시간은 GameClient의 값을 매 프레임 읽고, 카운트다운 표시는 GameClient 이벤트로 켜고 끈다.
    /// (claude/MatchTimerUIRequest.md)
    /// </summary>
    public class MatchTimerUI : MonoBehaviour
    {
        [Header("Timer")]
        [SerializeField] private GameObject timerRoot;   // 남은 시간 묶음. 매치 규칙이 없는 Scene에서는 숨긴다
        [SerializeField] private TMP_Text timeText;
        [SerializeField] private Graphic[] timerLines;   // 남은 시간 틀 선. 글자와 같은 색으로 물들인다
        [SerializeField] private float lowTimeThreshold = 10f; // 이 초 이하이면 경고 색

        [Header("Countdown")]
        [SerializeField] private TMP_Text countdownText;
        [SerializeField] private string fightText = "FIGHT";
        [SerializeField] private float fightDuration = 1f; // FIGHT 표시 시간(초, 실제 시간)

        [Header("Sound (claude/CountdownSoundUIRequest.md)")]
        [SerializeField] private SoundCue countdownSound; // SC_UI_Countdown: 숫자가 바뀌어 보일 때마다
        [SerializeField] private SoundCue goSound;        // SC_UI_CountdownGo: FIGHT
        [SerializeField] private SoundCue timeWarningSound; // SC_UI_TimeWarning (약 10초짜리 하나): 남은 시간이 경고 색으로 바뀌는 순간 한 번 (claude/MatchSoundUIRequest.md)

        [Header("Color")]
        [SerializeField] private Color normalColor = Color.white;
        [SerializeField] private Color lineColor = new Color(0.35f, 0.9f, 1f);
        [SerializeField] private Color lowTimeColor = new Color(1f, 0.54f, 0.24f);
        [SerializeField] private Color countdownColor = Color.white;
        [SerializeField] private Color fightColor = new Color(0.35f, 0.9f, 1f);

        private GameClient client;
        private bool countingDown;
        private float fightEndTime = -1f; // 0 이상이면 FIGHT 표시 중
        private int shownSeconds = -1;
        private int shownCountdown = -1; // 지금 보이는 카운트다운 숫자. 바뀔 때만 소리
        private bool shownLow;
        private bool roundWasRunning; // 라운드 진행이 멈추는 순간 경고음을 끄려고 (claude/SfxStopRequest.md)

        private void Awake()
        {
            HideCountdown();
        }

        private void Start()
        {
            client = GameClient.Instance;
            if (client == null)
            {
                SetTimerVisible(false);
                return;
            }

            client.CountdownStarted += OnCountdownStarted;
            client.MatchStarted += OnRoundStarted;
            client.MatchWaiting += HideCountdown;

            // 늦게 구독한 경우(이미 카운트다운 중) 바로 표시한다.
            if (client.IsCountingDown) OnCountdownStarted(client.CountdownRemaining);
        }

        private void OnDestroy()
        {
            StopTimeWarning(); // 경고음 중에 Scene을 떠나도 다음 Scene까지 이어지지 않게
            if (client == null) return;

            client.CountdownStarted -= OnCountdownStarted;
            client.MatchStarted -= OnRoundStarted;
            client.MatchWaiting -= HideCountdown;
        }

        private void Update()
        {
            if (client == null) return;

            // 라운드가 끝나는 순간(HP 0, 시간 종료, 낙사, 상대 이탈) 시간 경고음을 멈춘다
            bool running = client.IsRoundTimerRunning;
            if (roundWasRunning && !running) StopTimeWarning();
            roundWasRunning = running;

            UpdateTimer();

            if (countingDown) UpdateCountdown();
            else if (fightEndTime >= 0f && Time.unscaledTime >= fightEndTime) HideCountdown();
        }

        // ---- 남은 시간 ----

        private void UpdateTimer()
        {
            bool hasRuler = client.RoundDuration > 0f; // 0이면 매치 규칙(Ruler)이 없는 Scene
            SetTimerVisible(hasRuler);
            if (!hasRuler) return;

            int seconds = Mathf.Max(0, Mathf.CeilToInt(client.RoundTimeRemaining));
            bool low = seconds <= lowTimeThreshold;
            if (seconds == shownSeconds && low == shownLow) return;

            // 진행 중에 경고 색으로 바뀌는 순간만(시간 종료 0초, 대기·카운트다운 제외)
            if (low && !shownLow && seconds > 0 && client.IsRoundTimerRunning) UIClickSound.Play(timeWarningSound);

            shownSeconds = seconds;
            shownLow = low;
            timeText.text = string.Format("{0}:{1:00}", seconds / 60, seconds % 60);
            timeText.color = low ? lowTimeColor : normalColor;
            SetLineColor(low ? lowTimeColor : lineColor);
        }

        private void StopTimeWarning()
        {
            var sm = SoundManager.Existing; // 없으면 만들지 않는다
            if (sm != null && timeWarningSound != null) sm.StopSfx(timeWarningSound);
        }

        private void SetTimerVisible(bool visible)
        {
            if (timerRoot != null && timerRoot.activeSelf != visible) timerRoot.SetActive(visible);
        }

        private void SetLineColor(Color color)
        {
            if (timerLines == null) return;
            foreach (var line in timerLines)
            {
                if (line != null) line.color = color;
            }
        }

        // ---- 카운트다운 ----

        private void OnCountdownStarted(float seconds)
        {
            countingDown = true;
            fightEndTime = -1f;
            shownCountdown = -1;
            countdownText.color = countdownColor;
            countdownText.text = "";
            countdownText.gameObject.SetActive(true);
            UpdateCountdown();
        }

        private void UpdateCountdown()
        {
            // 시작 직후 Client에 남은 시간이 아직 오지 않으면(0) 그리지 않는다. 잘못된 '1'과 그 소리를 막는다.
            float raw = client.CountdownRemaining;
            if (raw <= 0f) return;

            int remaining = Mathf.Max(1, Mathf.CeilToInt(raw));
            if (remaining == shownCountdown) return;
            shownCountdown = remaining;
            countdownText.text = remaining.ToString();
            UIClickSound.Play(countdownSound);
        }

        private void OnRoundStarted()
        {
            countingDown = false;
            countdownText.text = fightText;
            countdownText.color = fightColor;
            countdownText.gameObject.SetActive(true);
            fightEndTime = Time.unscaledTime + fightDuration;
            UIClickSound.Play(goSound);
        }

        private void HideCountdown()
        {
            countingDown = false;
            fightEndTime = -1f;
            if (countdownText != null) countdownText.gameObject.SetActive(false);
        }
    }
}
