using System;
using System.Collections;
using Unity.Netcode;
using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// 로컬 클라이언트의 진입점.
    /// 로컬 Player의 데이터가 준비되면 Client 측 시스템(UI)을 초기화하고,
    /// 매치 시작과 결과를 받아 Client 측에 전달한다.
    /// </summary>
    public class GameClient : MonoBehaviour
    {
        public static GameClient Instance { get; private set; }

        /// <summary>상대가 나가 Title로 돌아왔을 때 Title에 보여 줄 문구.</summary>
        public const string OpponentLeftMessage = "Your opponent left the match.";

        [Header("Client Systems")]
        [SerializeField] private UIManager uiManager;

        [Header("Leave")]
        [Tooltip("Host가 나간 뒤 결과를 보여 주고 Title로 돌아가기까지 기다리는 시간(초)")]
        [SerializeField] private float returnToTitleDelay = 3f;

        // 결과 UI용 이벤트 (claude/MatchResultUIRequest.md). UI는 GameClient.Instance로 구독한다.
        /// <summary>매치가 시작(재시작 포함)될 때. 결과 화면을 닫는 데 쓴다.</summary>
        public event Action MatchStarted;

        /// <summary>로컬 기준 결과가 나왔을 때.</summary>
        public event Action<MatchResultInfo> MatchResultReceived;

        /// <summary>상대(Host 또는 Client)가 나가 Title로 돌아가기 시작할 때. 인자는 남은 시간(초). (2026-12-29: Host 화면에도 온다)</summary>
        public event Action<float> ReturningToTitle;

        // 라운드 시간 UI용 (claude/MatchTimerUIRequest.md, 2026-12-26)
        /// <summary>라운드 시작 전 카운트다운이 시작될 때(재시작 포함). 인자는 카운트다운 길이(초).</summary>
        public event Action<float> CountdownStarted;

        /// <summary>카운트다운 중 상대가 나가는 등으로 인원이 부족해 대기 상태로 돌아갈 때.</summary>
        public event Action MatchWaiting;

        // 필드 아이템 등장 알림 UI용 (claude/FieldItemAppearUIRequest.md, 2026-12-26)
        /// <summary>필드 아이템이 등장 연출을 마치고 주울 수 있게 된 순간. 줍기에는 오지 않는다.</summary>
        public event Action<FieldItemAppearInfo> FieldItemsAppeared;

        // ───── 라운드 (2026-12-29, GameMatchRuler.md "라운드", claude/ScoreBoardUIRequest.md) ─────
        // 자리(seat)는 스폰 위치 번호 0, 1. 점수판은 자리 0을 항상 왼쪽에 둔다.

        /// <summary>자리 0, 1의 이긴 판 수.</summary>
        public int GetRoundWins(int seat) { var ruler = Ruler; return ruler != null ? ruler.GetRoundWins(seat) : 0; }
        /// <summary>현재(또는 방금 끝난) 라운드 번호. 1부터. 다음 카운트다운이 시작될 때 1 늘어난다.</summary>
        public int RoundNumber { get { var ruler = Ruler; return ruler != null ? ruler.RoundNumber : 1; } }
        /// <summary>로컬 Player의 자리. 아직 모르면 -1.</summary>
        public int LocalSeat { get { var ruler = Ruler; return ruler != null && NetworkManager.Singleton != null ? ruler.GetSeatOf(NetworkManager.Singleton.LocalClientId) : -1; } }
        /// <summary>판 수(1, 3, 5).</summary>
        public int BestOf { get { var ruler = Ruler; return ruler != null ? ruler.BestOf : MatchSettings.DefaultBestOf; } }
        /// <summary>매치 승리에 필요한 승수.</summary>
        public int WinsToWin { get { var ruler = Ruler; return ruler != null ? ruler.WinsToWin : MatchSettings.DefaultBestOf / 2 + 1; } }
        /// <summary>매치(여러 라운드)가 끝나 결과 화면에 있는지.</summary>
        public bool IsMatchOver { get { var ruler = Ruler; return ruler != null && ruler.State == MatchState.MatchOver; } }
        /// <summary>로컬이 Host인지.</summary>
        public bool IsLocalHost { get { return NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost; } }
        /// <summary>결과 화면에서 Restart / Room을 누를 수 있는 상태인지(매치 종료, 상대가 남아 있음). 두 화면 같은 값.</summary>
        public bool CanChooseNext { get { var ruler = Ruler; return ruler != null && ruler.CanChooseNext; } }

        /// <summary>결과 화면 Restart 버튼. 누구나. 누르면 켜지고 다시 누르면 취소. 두 사람이 모두 누르면 3초 뒤 재시작(같은 맵, 0 : 0). (2026-12-29)</summary>
        public void RequestRestart() { var ruler = Ruler; if (ruler != null) ruler.RequestToggleRestart(); }
        /// <summary>그 자리가 Restart를 눌렀는지(표 표시용).</summary>
        public bool IsRestartRequested(int seat) { var ruler = Ruler; return ruler != null && ruler.IsRestartRequested(seat); }
        /// <summary>두 사람이 모두 누른 뒤 재시작까지 남은 초(3 → 0). 아니면 0.</summary>
        public float RestartCountdownRemaining { get { var ruler = Ruler; return ruler != null ? ruler.RestartCountdownRemaining : 0f; } }
        /// <summary>결과 화면 Room 버튼. 누구나. 누르면 바로 두 사람 모두 Room으로.</summary>
        public void RequestReturnToRoom() { var ruler = Ruler; if (ruler != null) ruler.RequestReturnToRoom(); }
        /// <summary>결과 화면 Title 버튼. 누구나. 한쪽이 나가면 상대도 결과(상대 이탈) 뒤 Title로 간다.</summary>
        public void RequestLeaveToTitle() { SessionExit.LeaveToTitle(); }

        /// <summary>카운트다운 중인지. 남은 시간은 CountdownRemaining.</summary>
        public bool IsCountingDown { get { var ruler = Ruler; return ruler != null && ruler.State == MatchState.Countdown; } }

        /// <summary>카운트다운 남은 시간(초). 카운트다운이 아니면 0.</summary>
        public float CountdownRemaining { get { return IsCountingDown ? Ruler.PhaseRemaining : 0f; } }

        /// <summary>라운드 시간이 흐르는 중인지(InProgress).</summary>
        public bool IsRoundTimerRunning { get { var ruler = Ruler; return ruler != null && ruler.State == MatchState.InProgress; } }

        /// <summary>라운드 제한 시간(초). Ruler가 없으면 0.</summary>
        public float RoundDuration { get { var ruler = Ruler; return ruler != null ? ruler.RoundDuration : 0f; } }

        /// <summary>
        /// 라운드 남은 시간(초). 진행 중에는 매 프레임 줄어든다.
        /// 대기·카운트다운 중에는 RoundDuration(꽉 찬 시간), 매치가 끝나면 끝난 순간의 값(시간 종료면 0)이다.
        /// </summary>
        public float RoundTimeRemaining
        {
            get
            {
                var ruler = Ruler;
                if (ruler == null)
                {
                    return 0f;
                }
                switch (ruler.State)
                {
                    case MatchState.InProgress: return ruler.PhaseRemaining;
                    case MatchState.Ended:
                    case MatchState.MatchOver: return roundTimeAtEnd;
                    default: return ruler.RoundDuration;
                }
            }
        }

        private static GameMatchRuler Ruler
        {
            get { var ruler = GameMatchRuler.Instance; return ruler != null && ruler.IsSpawned ? ruler : null; }
        }

        private float roundTimeAtEnd = 0f;

        // Host가 나가면 Ruler가 먼저 사라지므로 마지막으로 본 점수를 남겨 둔다
        private int roundCached = 1, seat0Cached = 0, seat1Cached = 0;

        private void LateUpdate()
        {
            var ruler = Ruler;
            if (ruler == null) return;
            roundCached = ruler.RoundNumber;
            seat0Cached = ruler.GetRoundWins(0);
            seat1Cached = ruler.GetRoundWins(1);
        }

        private MenuUI menu;
        private bool isReturningToTitle = false;

        // 매치(카운트다운 ~ 라운드 사이)가 진행 중이고 매치 결과는 아직인 상태. Host 이탈 시 승리 판정에 쓴다. (2026-12-29: 라운드 사이 포함)
        private bool isMatchInProgress = false;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning($"GameClient가 이미 존재합니다. 중복된 {name}은(는) 무시됩니다.");
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            if (Instance != this || NetworkManager.Singleton == null)
            {
                return;
            }
            NetworkManager.Singleton.OnClientDisconnectCallback += HandleClientDisconnect;

            // 게임 내 메뉴 버튼 연결 (UISystem.md "데이터 연결 인계 → 게임 내 메뉴").
            // 나가기 전에 메뉴를 닫지 않는다. 닫으면 OpenStateChanged(false)로 커서가 다시 잠길 수 있고, 메뉴는 Scene과 함께 사라진다.
            menu = uiManager != null ? uiManager.Menu : null;
            if (menu != null)
            {
                menu.LeaveRequested += SessionExit.LeaveToTitle;
                menu.QuitRequested += SessionExit.QuitGame;
            }
        }

        private void OnDestroy()
        {
            if (Instance != this)
            {
                return;
            }

            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientDisconnectCallback -= HandleClientDisconnect;
            }
            if (menu != null)
            {
                menu.LeaveRequested -= SessionExit.LeaveToTitle;
                menu.QuitRequested -= SessionExit.QuitGame;
            }
            Instance = null;
        }

        /// <summary>
        /// 로컬(Owner) Player가 데이터 초기화를 마친 뒤 호출한다.
        /// </summary>
        public void RegisterLocalPlayer(IReadOnlyRuntimeData playerData)
        {
            // 상호작용 안내 문구용. PlayerInteraction은 등록한 Player와 같은 오브젝트(Root)에 있다.
            var playerComponent = playerData as Component;
            var interaction = playerComponent != null ? playerComponent.GetComponent<PlayerInteraction>() : null;
            if (interaction == null)
            {
                Debug.LogWarning("로컬 Player에서 PlayerInteraction을 찾지 못해 상호작용 안내 문구를 연결하지 않습니다.");
            }

            // 무기 정보 UI용. PlayerWeaponHolder는 Root가 아니라 자식(GamePlay)에 있다.
            var weaponData = playerComponent != null ? playerComponent.GetComponentInChildren<IReadOnlyWeaponDisplayData>() : null;
            if (weaponData == null)
            {
                Debug.LogWarning("로컬 Player에서 IReadOnlyWeaponDisplayData를 찾지 못해 무기 정보 UI를 연결하지 않습니다.");
            }

            uiManager.Initialize(playerData, interaction, weaponData);
        }

        /// <summary>
        /// GameMatchRuler가 카운트다운 시작 시 호출한다.
        /// </summary>
        public void NotifyCountdownStarted()
        {
            float duration = Ruler != null ? Ruler.CountdownDuration : 0f;
            isMatchInProgress = true;
            Debug.Log($"[Match] 카운트다운 {duration}초 (라운드 {RoundNumber})");
            CountdownStarted?.Invoke(duration);
        }

        /// <summary>
        /// FieldItemSpawnScheduler가 등장 알림 RPC를 받았을 때 호출한다(모든 Client, Host 포함).
        /// </summary>
        public void NotifyFieldItemsAppeared(FieldItemAppearInfo info)
        {
            Debug.Log($"[Field] 등장: {info}");
            FieldItemsAppeared?.Invoke(info);
        }

        /// <summary>
        /// GameMatchRuler가 대기 상태로 돌아갈 때 호출한다.
        /// </summary>
        public void NotifyWaitingForPlayers()
        {
            isMatchInProgress = false;
            MatchWaiting?.Invoke();
        }

        /// <summary>
        /// GameMatchRuler가 매치(라운드) 시작 시 호출한다.
        /// </summary>
        public void NotifyMatchStarted()
        {
            isMatchInProgress = true;
            Debug.Log("[Match] 매치 시작");
            MatchStarted?.Invoke();
        }

        /// <summary>
        /// GameMatchRuler가 라운드 종료(isFinal false) 또는 매치 종료(isFinal true) 시 호출한다. (2026-12-29)
        /// 상대 이탈(PlayerLeft)로 끝난 매치는 결과를 보여 준 뒤 Title로 돌아간다(사용자 결정: 둘 다 Title).
        /// </summary>
        public void NotifyMatchResult(ulong winnerClientId, MatchEndReason endReason, bool isFinal)
        {
            var ruler = Ruler;
            if (endReason != MatchEndReason.PlayerLeft)
            {
                roundTimeAtEnd = endReason == MatchEndReason.TimeUp || ruler == null || NetworkManager.Singleton == null
                    ? 0f
                    : Mathf.Clamp((float)(ruler.PhaseEndTime - NetworkManager.Singleton.ServerTime.Time), 0f, ruler.RoundDuration);
            }

            MatchOutcome outcome = ToOutcome(winnerClientId);
            MatchOutcome matchOutcome = isFinal && ruler != null ? ToOutcome(ruler.MatchWinnerClientId) : outcome;
            MatchResultReason reason = endReason == MatchEndReason.TimeUp ? MatchResultReason.TimeUp
                : endReason == MatchEndReason.PlayerLeft ? MatchResultReason.OpponentLeft
                : endReason == MatchEndReason.Fall ? MatchResultReason.Fall : MatchResultReason.Normal;
            int round = ruler != null ? ruler.RoundNumber : 1;

            if (isFinal)
            {
                isMatchInProgress = false;
            }
            ShowMatchResult(new MatchResultInfo(outcome, reason, isFinal, matchOutcome, round, GetRoundWins(0), GetRoundWins(1)));

            if (isFinal && endReason == MatchEndReason.PlayerLeft)
            {
                BeginReturnToTitle();
            }
        }

        /// <summary>이전 호출 방식. 라운드 결과로 처리한다.</summary>
        public void NotifyMatchResult(ulong winnerClientId, MatchEndReason endReason)
        {
            NotifyMatchResult(winnerClientId, endReason, false);
        }

        private MatchOutcome ToOutcome(ulong winnerClientId)
        {
            if (winnerClientId == GameMatchRuler.NoWinner || NetworkManager.Singleton == null)
            {
                return MatchOutcome.NoWinner;
            }
            return winnerClientId == NetworkManager.Singleton.LocalClientId ? MatchOutcome.Win : MatchOutcome.Lose;
        }

        private void BeginReturnToTitle()
        {
            if (isReturningToTitle)
            {
                return;
            }
            isReturningToTitle = true;
            StartCoroutine(ReturnToTitleAfterDelay());
        }

        // Client(Host 아님)가 매치 중에 서버와 끊기면 Host가 나간 것으로 보고 승리로 처리한다.
        // 서버가 사라져 결과를 받을 수 없으므로 Client가 스스로 판정한다. (GameMatchRuler.md 참고)
        private void HandleClientDisconnect(ulong clientId)
        {
            var networkManager = NetworkManager.Singleton;
            if (networkManager == null || networkManager.IsServer)
            {
                return;
            }

            // 로컬이 스스로 종료하는 중이면(Play 정지, 나가기) 상대 이탈이 아니다.
            if (networkManager.ShutdownInProgress || SessionExit.IsLeaving)
            {
                return;
            }

            // NGO 버전에 따라 Client 쪽에서는 자신의 ID 또는 서버 ID로 호출된다.
            if (clientId != networkManager.LocalClientId && clientId != NetworkManager.ServerClientId)
            {
                return;
            }

            // 접속이 거부되었거나(인원 초과 등) 서버가 사유를 보낸 경우 사유를 남긴다.
            if (!string.IsNullOrEmpty(networkManager.DisconnectReason))
            {
                Debug.Log($"[Match] 접속 종료 사유: {networkManager.DisconnectReason}");
            }

            // 서버가 없어져 이 Scene에서 할 수 있는 일이 없으므로, 매치 중이면 결과를 보여 준 뒤 Title로 돌아간다.
            if (isMatchInProgress)
            {
                isMatchInProgress = false;
                ShowMatchResult(new MatchResultInfo(MatchOutcome.Win, MatchResultReason.OpponentLeft, true, MatchOutcome.Win, roundCached, seat0Cached, seat1Cached));
            }

            BeginReturnToTitle();
        }

        private IEnumerator ReturnToTitleAfterDelay()
        {
            Debug.Log($"[Match] 상대가 나가 {returnToTitleDelay}초 뒤 Title로 돌아갑니다.");
            ReturningToTitle?.Invoke(returnToTitleDelay);
            yield return new WaitForSecondsRealtime(returnToTitleDelay);
            SessionExit.LeaveToTitle(OpponentLeftMessage, TitleStatusKind.Info);
        }

        // 결과 출력은 여기 한곳에 모은다. 결과 UI는 MatchResultReceived를 구독해 표시한다. (claude/MatchResultUIRequest.md)
        private void ShowMatchResult(MatchResultInfo info)
        {
            // 로그 문구는 이전과 같게 유지한다(문서와 확인 기록이 이 문구를 쓴다).
            string result = info.Outcome == MatchOutcome.NoWinner ? "우승자 없음" : info.Outcome.ToString();
            string suffix = info.Reason == MatchResultReason.OpponentLeft ? " (상대 이탈)"
                : info.Reason == MatchResultReason.TimeUp ? " (시간 종료)" : "";
            Debug.Log($"[Match Result] {result}{suffix}");
            MatchResultReceived?.Invoke(info);
        }
    }
}
