using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace ClaudeScript
{
    // 값 순서를 바꾸지 않는다(byte로 동기화된다). 새 상태는 뒤에 붙인다.
    public enum MatchState : byte
    {
        WaitingForPlayers,
        InProgress,
        Ended,
        Countdown, // 라운드 시작 전 카운트다운 (2026-12-26). 공격은 InProgress에서만 되므로 이 동안 막힌다
        MatchOver, // 매치(여러 라운드) 종료 (2026-12-29). 결과 화면에서 Host가 재시작 / Room을 고를 때까지 머문다. 공격은 InProgress가 아니므로 막힌다
    }

    /// <summary>매치가 끝난 이유. 서버가 정하고 모든 Client에 동기화한다.</summary>
    public enum MatchEndReason : byte
    {
        None,
        HealthZero,  // 한쪽 HP가 0
        PlayerLeft,  // 매치 중 Client 연결 끊김
        TimeUp,      // 라운드 시간 종료. HP가 많은 쪽이 승리, 같으면 우승자 없음(무승부)
        Fall,        // 낙사 (2026-12-30). 떨어진 쪽이 그 라운드 패배 (claude/FieldGimmickRequest.md)
    }

    /// <summary>
    /// 매치 룰을 판정하는 서버 권위 시스템.
    /// 1. 데이터 초기화(HP 설정)를 마친 Player가 필요한 인원만큼 모이면 HP·무기·위치·필드를 되돌리고 카운트다운(countdownDuration) 뒤 라운드를 시작한다.
    ///    카운트다운 동안은 움직임을 막는다(IsActionLocked → PlayerActionGate).
    /// 2. 라운드는 roundDuration 동안 진행된다. HP 0, 연결 끊김, 시간 종료 중 먼저 일어난 것으로 우승자를 정한다.
    /// 3. 라운드가 끝나면 이긴 자리에 1승을 준다(무승부는 점수 없음). 필요한 승수(판 수의 과반)에 닿거나 최대 판 수(판 수 + extraRounds)에 닿으면 매치 종료(MatchOver),
    ///    아니면 restartDelay 뒤 같은 Scene에서 다음 라운드 카운트다운부터 시작한다. (2026-12-29, GameMatchRuler.md "라운드")
    /// 4. 매치 종료 뒤에는 자동으로 다시 시작하지 않는다. 두 사람이 모두 Restart를 누르면 3초 뒤 재시작(같은 맵, 0 : 0), 누구든 Room을 누르면 둘 다 Room.
    /// 5. 상대가 나가면 남은 쪽 승리로 매치를 끝낸다(MatchOver, PlayerLeft). 두 화면 모두 Title로 가는 것은 GameClient가 한다(사용자 결정).
    /// 상태, 우승자, 끝난 이유, 단계 종료 시각은 NetworkVariable로 공개하고, 결과는 GameClient에 전달한다.
    /// 남은 시간은 보내지 않는다. 각 화면이 단계 종료 시각과 NGO 서버 시간으로 계산한다. (GameMatchRuler.md)
    /// </summary>
    public class GameMatchRuler : NetworkBehaviour
    {
        public const ulong NoWinner = ulong.MaxValue;

        public static GameMatchRuler Instance { get; private set; }

        [Header("Rule")]
        [SerializeField] private int requiredPlayerCount = 2;
        [SerializeField] private float restartDelay = 3.0f;

        [Header("Time")]
        [Tooltip("라운드 시작 전 카운트다운(초)")]
        [SerializeField] private float countdownDuration = 3.0f;
        [Tooltip("라운드 제한 시간(초)")]
        [SerializeField] private float roundDuration = 120.0f;

        [Header("Field")]
        [SerializeField] private FieldItemSpawner fieldItemSpawner; // 비어 있으면 필드 아이템 복구를 건너뛴다

        [Header("Spawn")]
        [SerializeField] private PlayerSpawner playerSpawner; // 비어 있으면 재시작 시 위치 초기화를 건너뛴다

        [Header("Rounds (2026-12-29)")]
        [Tooltip("Room을 거치지 않았을 때의 판 수(1, 3, 5). Room을 거치면 Room에서 고른 값(MatchSettings.BestOf)을 쓴다")]
        [SerializeField] private int defaultBestOf = MatchSettings.DefaultBestOf;
        [Tooltip("무승부가 이어질 때 판 수보다 몇 판 더 할 수 있는지. 닿으면 승수가 많은 쪽 승리, 같으면 매치 무승부")]
        [SerializeField] private int extraRounds = 2;
        [Tooltip("결과 화면에서 두 사람이 모두 Restart를 누른 뒤 재시작까지의 시간(초)")]
        [SerializeField] private float restartVoteDelay = 3.0f;
        [Tooltip("매치 종료 후 Room을 고르면 갈 Scene")]
        [SerializeField] private string roomSceneName = "Room";

        // 선언 순서를 유지한다. 아래 값들이 matchState보다 먼저 동기화되어야
        // 클라이언트가 새 상태를 받았을 때 우승자, 끝난 이유, 단계 종료 시각을 읽을 수 있다.
        private readonly NetworkVariable<ulong> winnerClientId = new NetworkVariable<ulong>(
            NoWinner,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
            );

        private readonly NetworkVariable<MatchEndReason> endReason = new NetworkVariable<MatchEndReason>(
            MatchEndReason.None,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
            );

        // 지금 단계(Countdown 또는 InProgress)가 끝나는 서버 시각(NetworkManager.ServerTime.Time 기준)
        private readonly NetworkVariable<double> phaseEndTime = new NetworkVariable<double>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
            );

        // 라운드 (2026-12-29). 자리(스폰 위치 번호 0, 1) 기준. matchState보다 먼저 선언해 새 상태를 받을 때 함께 읽을 수 있게 한다
        private readonly NetworkVariable<int> bestOf = new NetworkVariable<int>(MatchSettings.DefaultBestOf, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> roundNumber = new NetworkVariable<int>(1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> seat0Wins = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> seat1Wins = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<ulong> seat0Client = new NetworkVariable<ulong>(NoWinner, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<ulong> seat1Client = new NetworkVariable<ulong>(NoWinner, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        // 매치 전체의 우승자. MatchOver일 때만 의미가 있다(winnerClientId는 마지막 라운드의 우승자)
        private readonly NetworkVariable<ulong> matchWinnerClientId = new NetworkVariable<ulong>(NoWinner, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        // 결과 화면 Restart 투표 (2026-12-29 사용자 결정: 두 사람이 각자 누르고, 둘 다 누르면 restartVoteDelay 뒤 재시작. 다시 누르면 취소)
        private readonly NetworkVariable<bool> restartVote0 = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> restartVote1 = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        // 재시작 시각(서버 시간). 0이면 카운트다운 중이 아니다
        private readonly NetworkVariable<double> restartAt = new NetworkVariable<double>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<MatchState> matchState = new NetworkVariable<MatchState>(
            MatchState.WaitingForPlayers,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
            );

        // 서버 전용. 데이터 초기화를 마친 참가 Player (ClientId 기준)
        private readonly Dictionary<ulong, IMatchPlayer> readyPlayers = new Dictionary<ulong, IMatchPlayer>();

        // 서버 전용. Ruler가 Spawn되기 전에 들어온 참가 요청.
        // Host의 Player는 Scene 배치 NetworkObject(Ruler)보다 먼저 Spawn되므로 Host 등록이 여기에 쌓인다.
        private readonly List<IMatchPlayer> pendingPlayers = new List<IMatchPlayer>();

        public MatchState State { get { return matchState.Value; } }
        public ulong WinnerClientId { get { return winnerClientId.Value; } }
        public MatchEndReason EndReason { get { return endReason.Value; } }
        public float CountdownDuration { get { return countdownDuration; } }
        public float RoundDuration { get { return roundDuration; } }

        // 라운드 (2026-12-29)
        /// <summary>판 수(1, 3, 5).</summary>
        public int BestOf { get { return bestOf.Value; } }
        /// <summary>매치 승리에 필요한 승수(판 수의 과반).</summary>
        public int WinsToWin { get { return bestOf.Value / 2 + 1; } }
        /// <summary>최대 판 수(무승부가 이어질 때). 판 수 + extraRounds.</summary>
        public int MaxRounds { get { return bestOf.Value + Mathf.Max(0, extraRounds); } }
        /// <summary>현재(또는 방금 끝난) 라운드 번호. 1부터. 다음 카운트다운이 시작될 때 1 늘어난다.</summary>
        public int RoundNumber { get { return roundNumber.Value; } }
        /// <summary>자리 0, 1의 이긴 판 수. 다른 값이면 0.</summary>
        public int GetRoundWins(int seat) { return seat == 0 ? seat0Wins.Value : seat == 1 ? seat1Wins.Value : 0; }
        /// <summary>자리의 ClientId. 아직 없으면 NoWinner.</summary>
        public ulong GetSeatClient(int seat) { return seat == 0 ? seat0Client.Value : seat == 1 ? seat1Client.Value : NoWinner; }
        /// <summary>그 Client의 자리 번호. 없으면 -1.</summary>
        public int GetSeatOf(ulong clientId)
        {
            if (clientId == NoWinner) return -1;
            return clientId == seat0Client.Value ? 0 : clientId == seat1Client.Value ? 1 : -1;
        }
        /// <summary>매치 전체 우승자(MatchOver일 때). 무승부면 NoWinner.</summary>
        public ulong MatchWinnerClientId { get { return matchWinnerClientId.Value; } }
        /// <summary>결과 화면에서 그 자리가 Restart를 눌렀는지.</summary>
        public bool IsRestartRequested(int seat) { return seat == 0 ? restartVote0.Value : seat == 1 && restartVote1.Value; }
        /// <summary>두 사람이 모두 Restart를 누른 뒤 재시작까지 남은 초. 아니면 0.</summary>
        public float RestartCountdownRemaining
        {
            get
            {
                if (!IsSpawned || restartAt.Value <= 0 || matchState.Value != MatchState.MatchOver) return 0f;
                return Mathf.Max(0f, (float)(restartAt.Value - NetworkManager.ServerTime.Time));
            }
        }

        /// <summary>
        /// 지금 Player의 움직임(이동, 점프, 몸 회전, 상호작용)을 막아야 하는지. 카운트다운 중과 매치 종료(결과 화면) 중에 true. (2026-12-26, 2026-12-29 MatchOver 추가: 사용자 결정)
        /// PlayerActionGate가 서버에서 읽는다(claude/MatchActionLockRequest.md). 공격은 PlayerCombat이 State로 따로 막는다.
        /// </summary>
        public bool IsActionLocked { get { return IsSpawned && (matchState.Value == MatchState.Countdown || matchState.Value == MatchState.MatchOver); } }

        /// <summary>지금(또는 마지막) 단계가 끝나는 서버 시각. 매치가 끝났을 때 남아 있던 시간을 구하는 데 쓴다.</summary>
        public double PhaseEndTime { get { return phaseEndTime.Value; } }

        /// <summary>지금 단계(Countdown, InProgress)의 남은 시간(초). 다른 상태에서는 0.</summary>
        public float PhaseRemaining
        {
            get
            {
                if (!IsSpawned || (matchState.Value != MatchState.Countdown && matchState.Value != MatchState.InProgress))
                {
                    return 0f;
                }
                return Mathf.Max(0f, (float)(phaseEndTime.Value - NetworkManager.ServerTime.Time));
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning($"GameMatchRuler가 이미 존재합니다. 중복된 {name}은(는) 무시됩니다.");
                return;
            }
            Instance = this;
        }

        public override void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            matchState.OnValueChanged += OnMatchStateChanged;

            if (IsServer)
            {
                int chosen = MatchSettings.BestOf;
                bestOf.Value = MatchSettings.IsValidBestOf(chosen) ? chosen : (MatchSettings.IsValidBestOf(defaultBestOf) ? defaultBestOf : MatchSettings.DefaultBestOf);
                Debug.Log($"[Match] 판 수 {bestOf.Value} ({WinsToWin}승), 최대 {MaxRounds}판");
                NetworkManager.OnClientDisconnectCallback += HandleClientDisconnect;
                RegisterPendingPlayers();
            }
            else
            {
                pendingPlayers.Clear();
            }
        }

        // Spawn 전에 쌓인 참가 요청을 처리한다. 그 사이 Despawn된 Player는 건너뛴다.
        private void RegisterPendingPlayers()
        {
            if (pendingPlayers.Count == 0)
            {
                return;
            }

            var pending = new List<IMatchPlayer>(pendingPlayers);
            pendingPlayers.Clear();

            foreach (var player in pending)
            {
                if (player == null || !player.IsSpawned)
                {
                    continue;
                }
                RegisterReadyPlayer(player);
            }
        }

        public override void OnNetworkDespawn()
        {
            matchState.OnValueChanged -= OnMatchStateChanged;

            if (IsServer && NetworkManager != null)
            {
                NetworkManager.OnClientDisconnectCallback -= HandleClientDisconnect;
            }

            base.OnNetworkDespawn();
        }

        // 서버 전용. 단계 시간이 다 되었는지 확인한다.
        private void Update()
        {
            if (!IsSpawned || !IsServer)
            {
                return;
            }

            MatchState state = matchState.Value;
            if (state == MatchState.MatchOver)
            {
                // 투표 재시작 (2026-12-29)
                if (restartAt.Value > 0 && NetworkManager.ServerTime.Time >= restartAt.Value)
                {
                    ServerRestartMatch();
                }
                return;
            }
            if (state != MatchState.Countdown && state != MatchState.InProgress)
            {
                return;
            }
            if (NetworkManager.ServerTime.Time < phaseEndTime.Value)
            {
                return;
            }

            if (state == MatchState.Countdown)
            {
                StartRound();
            }
            else
            {
                EndByTimeUp();
            }
        }

        /// <summary>
        /// 서버 전용. Player가 HP/MP 초기화를 마친 직후 호출한다.
        /// </summary>
        public void RegisterReadyPlayer(IMatchPlayer player)
        {
            if (player == null)
            {
                return;
            }

            // 서버 RPC에서만 호출되므로 호출한 쪽은 서버이다.
            // Ruler가 아직 Spawn 전이면 대기 목록에 넣고 OnNetworkSpawn에서 처리한다.
            if (!IsSpawned)
            {
                if (!pendingPlayers.Contains(player))
                {
                    pendingPlayers.Add(player);
                }
                Debug.Log($"[Match] Ruler Spawn 전이라 Client {player.OwnerClientId}의 참가를 대기 목록에 넣습니다.");
                return;
            }

            if (!IsServer)
            {
                Debug.LogWarning($"[Match] 서버가 아니라 Client {player.OwnerClientId}의 참가를 무시합니다.");
                return;
            }

            if (matchState.Value != MatchState.WaitingForPlayers)
            {
                Debug.LogWarning($"[Match] 대기 상태가 아니라 Client {player.OwnerClientId}의 참가를 무시합니다. (현재: {matchState.Value})");
                return;
            }

            ulong clientId = player.OwnerClientId;
            if (readyPlayers.ContainsKey(clientId))
            {
                return;
            }

            readyPlayers.Add(clientId, player);
            AssignSeat(clientId);
            player.RegisterHealthChanged((previous, current) => OnPlayerHealthChanged(clientId, previous, current));

            Debug.Log($"[Match] Client {clientId} 준비 완료 ({readyPlayers.Count}/{requiredPlayerCount})");

            if (readyPlayers.Count >= requiredPlayerCount)
            {
                ResetScore();
                StartCountdown();
            }
        }

        /// <summary>
        /// 서버 전용. Player가 낙사 구역(FallZone)에 닿았을 때 부른다 (2026-12-30, 사용자 결정: 그 라운드 즉시 패배).
        /// 라운드 중(InProgress)이면 상대 승리로 라운드를 끝낸다. 상태와 관계없이 떨어진 Player는 스폰 위치로 되돌린다.
        /// </summary>
        public void ReportFall(IMatchPlayer player)
        {
            if (!IsSpawned || !IsServer || player == null)
            {
                return;
            }

            ulong clientId = player.OwnerClientId;
            if (matchState.Value == MatchState.InProgress && readyPlayers.ContainsKey(clientId))
            {
                Debug.Log($"[Match] Client {clientId}가 떨어졌습니다.");
                EndMatch(FindOpponent(clientId), MatchEndReason.Fall);
            }

            var movement = player.gameObject.GetComponentInChildren<PlayerMovement>();
            if (movement != null)
            {
                movement.StopAttackMove(); // 진행 중인 공격 이동을 멈춘다
                movement.StopLaunch();     // 점프대 비행을 멈춘다 (claude/JumpPadPlayerSync.md)
            }
            if (playerSpawner != null)
            {
                playerSpawner.MoveToSpawnPoint(clientId);
            }
        }

        // 서버 전용. 자리(스폰 위치 번호)를 정한다. PlayerSpawner가 없거나 번호가 이상하면 빈 자리 순서대로 (2026-12-29)
        private void AssignSeat(ulong clientId)
        {
            int seat = playerSpawner != null ? playerSpawner.GetSeat(clientId) : -1;
            if (seat != 0 && seat != 1)
            {
                seat = seat0Client.Value == NoWinner || seat0Client.Value == clientId ? 0 : 1;
            }
            if (seat == 0) seat0Client.Value = clientId; else seat1Client.Value = clientId;
        }

        // 서버 전용. 0 : 0, 라운드 1로 (매치 시작, 재시작, 대기로 돌아갈 때)
        private void ResetScore()
        {
            seat0Wins.Value = 0;
            seat1Wins.Value = 0;
            roundNumber.Value = 1;
            matchWinnerClientId.Value = NoWinner;
            ClearRestartVotes();
        }

        private void ClearRestartVotes()
        {
            restartVote0.Value = false;
            restartVote1.Value = false;
            restartAt.Value = 0;
        }

        // 서버 전용. 카운트다운 시작 = 매치 (재)시작 (사용자 결정, 2026-12-26).
        // 첫 판도 HP/MP, 무기, 위치·방향, 필드 아이템을 되돌린 뒤 카운트다운한다. 끝나면 Update에서 StartRound로 넘어간다.
        private void StartCountdown()
        {
            ResetPlayersAndField();
            endReason.Value = MatchEndReason.None;
            phaseEndTime.Value = NetworkManager.ServerTime.Time + countdownDuration;
            matchState.Value = MatchState.Countdown;
            Debug.Log($"[Match] 카운트다운 시작 ({countdownDuration}초)");
        }

        // 서버 전용. 라운드를 시작한다.
        private void StartRound()
        {
            phaseEndTime.Value = NetworkManager.ServerTime.Time + roundDuration;
            matchState.Value = MatchState.InProgress;
            Debug.Log($"[Match] 라운드 시작 ({roundDuration}초)");
        }

        // 서버에서 Player의 HP가 바뀔 때 호출된다.
        private void OnPlayerHealthChanged(ulong clientId, float previous, float current)
        {
            // HP 구독은 해제되지 않는다. Player가 Ruler보다 오래 남으면(Scene 재로드 등)
            // 파괴된 Ruler로 호출이 올 수 있으므로 무시한다. (GameMatchRuler.md 미검증 항목 참고)
            if (this == null)
            {
                return;
            }

            if (!IsServer || matchState.Value != MatchState.InProgress)
            {
                return;
            }

            if (previous > 0 && current <= 0)
            {
                Debug.Log($"[Match] Client {clientId}의 HP가 0이 되었습니다.");
                EndMatch(FindOpponent(clientId), MatchEndReason.HealthZero);
            }
        }

        private void HandleClientDisconnect(ulong clientId)
        {
            if (!IsServer || NetworkManager.ShutdownInProgress)
            {
                return;
            }

            if (!readyPlayers.Remove(clientId))
            {
                return;
            }

            Debug.Log($"[Match] Client {clientId}의 연결이 끊겼습니다.");

            if (seat0Client.Value == clientId) seat0Client.Value = NoWinner;
            if (seat1Client.Value == clientId) seat1Client.Value = NoWinner;

            // 매치 중(카운트다운, 라운드, 라운드 사이, 매치 종료 화면) 상대가 나가면 남은 쪽 승리로 매치를 끝낸다.
            // 남은 화면은 GameClient가 결과를 보여 준 뒤 Title로 보낸다(사용자 결정, 2026-12-29). 새 접속은 받지 않으므로 대기로 돌아가지 않는다.
            MatchState state = matchState.Value;
            if (state == MatchState.InProgress || state == MatchState.Countdown || state == MatchState.Ended || state == MatchState.MatchOver)
            {
                StopAllCoroutines(); // 라운드 사이 재시작 대기를 멈춘다
                ClearRestartVotes(); // 결과 화면의 Restart 투표도 멈춘다
                ulong winner = FindOpponent(clientId);
                winnerClientId.Value = winner;
                matchWinnerClientId.Value = winner;
                endReason.Value = MatchEndReason.PlayerLeft;
                if (state == MatchState.MatchOver)
                {
                    // 이미 결과 화면이다. 상태가 같아 OnValueChanged가 오지 않으므로 Host 화면에 직접 알린다
                    if (GameClient.Instance != null) GameClient.Instance.NotifyMatchResult(winner, MatchEndReason.PlayerLeft, true);
                }
                else
                {
                    matchState.Value = MatchState.MatchOver;
                }
                Debug.Log($"[Match] 상대 이탈로 매치 종료. 우승: {(winner == NoWinner ? "없음" : $"Client {winner}")}");
            }
        }

        private ulong FindOpponent(ulong loserClientId)
        {
            foreach (var clientId in readyPlayers.Keys)
            {
                if (clientId != loserClientId)
                {
                    return clientId;
                }
            }
            return NoWinner;
        }

        // 서버 전용. 시간 종료: HP가 가장 많은 Player가 승리한다. 가장 많은 HP가 같으면 우승자 없음(무승부).
        private void EndByTimeUp()
        {
            ulong winner = NoWinner;
            float bestHealth = float.MinValue;
            var log = new System.Text.StringBuilder();

            foreach (var pair in readyPlayers)
            {
                if (pair.Value == null || !pair.Value.IsSpawned)
                {
                    continue;
                }
                float health = pair.Value.HealthPoint;
                log.Append($" Client {pair.Key}={health}");

                if (health > bestHealth)
                {
                    bestHealth = health;
                    winner = pair.Key;
                }
                else if (Mathf.Approximately(health, bestHealth))
                {
                    winner = NoWinner; // 가장 많은 HP가 같다
                }
            }

            Debug.Log($"[Match] 시간 종료. HP:{log}");
            EndMatch(winner, MatchEndReason.TimeUp);
        }

        // 서버 전용. 라운드 종료. 승수를 세고 매치 종료인지 정한다 (2026-12-29)
        private void EndMatch(ulong winner, MatchEndReason reason)
        {
            if (matchState.Value == MatchState.Ended || matchState.Value == MatchState.MatchOver)
            {
                return;
            }

            int seat = GetSeatOf(winner);
            if (seat == 0) seat0Wins.Value++;
            else if (seat == 1) seat1Wins.Value++;

            winnerClientId.Value = winner;
            endReason.Value = reason;

            int need = WinsToWin;
            bool finished = seat0Wins.Value >= need || seat1Wins.Value >= need || roundNumber.Value >= MaxRounds;
            Debug.Log($"[Match] 라운드 {roundNumber.Value} 종료 ({reason}). 우승: {(winner == NoWinner ? "없음" : $"Client {winner}")}. 점수 {seat0Wins.Value} : {seat1Wins.Value}");

            if (finished)
            {
                ulong matchWinner = seat0Wins.Value > seat1Wins.Value ? seat0Client.Value
                    : seat1Wins.Value > seat0Wins.Value ? seat1Client.Value : NoWinner;
                matchWinnerClientId.Value = matchWinner;
                matchState.Value = MatchState.MatchOver;
                Debug.Log($"[Match] 매치 종료. 우승: {(matchWinner == NoWinner ? "무승부" : $"Client {matchWinner}")} ({seat0Wins.Value} : {seat1Wins.Value})");
                return; // 자동으로 다시 시작하지 않는다(Host가 결과 화면에서 고른다)
            }

            matchState.Value = MatchState.Ended;
            StartCoroutine(RestartAfterDelay());
        }

        // 라운드 종료 후 restartDelay 뒤 다음 라운드를 시작한다. (Scene 재로드 없음)
        private IEnumerator RestartAfterDelay()
        {
            yield return new WaitForSeconds(restartDelay);
            RestartMatch();
        }

        // ───── 매치 종료 뒤 Host의 선택 (2026-12-29, 결과 화면 버튼) ─────

        /// <summary>결과 화면에서 Restart / Room을 고를 수 있는지. 상대가 나간 결과면 false(Title로만 간다).</summary>
        public bool CanChooseNext { get { return IsSpawned && matchState.Value == MatchState.MatchOver && endReason.Value != MatchEndReason.PlayerLeft; } }

        /// <summary>누구나: 내 Restart를 누르거나 다시 눌러 취소한다. 두 사람이 모두 누르면 restartVoteDelay 뒤 0 : 0 새 매치. (2026-12-29)</summary>
        public void RequestToggleRestart()
        {
            if (IsSpawned) ToggleRestartRpc();
        }

        /// <summary>누구나: 두 사람 모두 Room으로 돌아간다. Room은 이전 맵·판 수·색을 그대로 보여 준다. (2026-12-29: Client도 누를 수 있다)</summary>
        public void RequestReturnToRoom()
        {
            if (IsSpawned) ReturnToRoomRpc();
        }

        [Rpc(SendTo.Server)]
        private void ToggleRestartRpc(RpcParams rpcParams = default)
        {
            if (!CanChooseNext) return;
            int seat = GetSeatOf(rpcParams.Receive.SenderClientId);
            if (seat == 0) restartVote0.Value = !restartVote0.Value;
            else if (seat == 1) restartVote1.Value = !restartVote1.Value;
            else return;

            bool both = restartVote0.Value && restartVote1.Value;
            if (both && restartAt.Value <= 0)
            {
                restartAt.Value = NetworkManager.ServerTime.Time + restartVoteDelay;
                Debug.Log($"[Match] 두 사람이 Restart를 눌렀습니다. {restartVoteDelay}초 뒤 재시작");
            }
            else if (!both && restartAt.Value > 0)
            {
                restartAt.Value = 0; // 카운트다운 중 취소
                Debug.Log("[Match] Restart가 취소되어 재시작 카운트다운을 멈춥니다");
            }
        }

        // 서버 전용. 투표가 끝나 같은 맵에서 0 : 0 새 매치를 카운트다운부터 시작한다
        private void ServerRestartMatch()
        {
            if (!CanChooseNext || readyPlayers.Count < requiredPlayerCount)
            {
                ClearRestartVotes();
                return;
            }
            Debug.Log("[Match] 재시작 (0 : 0)");
            winnerClientId.Value = NoWinner;
            ResetScore(); // 투표도 지운다
            StartCountdown();
        }

        [Rpc(SendTo.Server)]
        private void ReturnToRoomRpc(RpcParams rpcParams = default)
        {
            if (!CanChooseNext) return;
            if (!Application.CanStreamedLevelBeLoaded(roomSceneName))
            {
                Debug.LogWarning($"[Match] {roomSceneName}이(가) 빌드 목록에 없어 Room으로 갈 수 없습니다.");
                return;
            }
            ClearRestartVotes();
            // Player는 destroyWithScene으로 Scene과 함께 사라진다. Room의 RoomSession이 새 접속을 다시 받는다
            var result = NetworkManager.SceneManager.LoadScene(roomSceneName, UnityEngine.SceneManagement.LoadSceneMode.Single);
            Debug.Log(result == SceneEventProgressStatus.Started ? $"[Match] Client {rpcParams.Receive.SenderClientId}가 Room을 골라 Room으로 돌아갑니다" : $"[Match] Room 로드 실패: {result}");
        }

        // 서버 전용. Despawn된 Player를 정리하고, 인원이 되면 카운트다운(= 초기화 포함)부터 다시 시작한다.
        private void RestartMatch()
        {
            if (!IsServer || matchState.Value != MatchState.Ended)
            {
                return;
            }

            // 그 사이 Despawn된 Player를 정리한다. (연결 끊김은 HandleClientDisconnect에서 이미 빠진다)
            var despawned = new List<ulong>();
            foreach (var pair in readyPlayers)
            {
                if (pair.Value == null || !pair.Value.IsSpawned)
                {
                    despawned.Add(pair.Key);
                }
            }
            foreach (var clientId in despawned)
            {
                readyPlayers.Remove(clientId);
            }

            winnerClientId.Value = NoWinner;

            bool canStart = readyPlayers.Count >= requiredPlayerCount;
            Debug.Log(canStart
                ? $"[Match] 매치 재시작 ({readyPlayers.Count}/{requiredPlayerCount})"
                : $"[Match] 참가 인원이 부족해 대기 상태로 돌아갑니다 ({readyPlayers.Count}/{requiredPlayerCount})");

            if (canStart)
            {
                roundNumber.Value++; // 다음 라운드 (2026-12-29)
                StartCountdown(); // 초기화를 함께 한다
            }
            else
            {
                ResetPlayersAndField();
                endReason.Value = MatchEndReason.None;
                ResetScore();
                matchState.Value = MatchState.WaitingForPlayers;
            }
        }

        // 서버 전용. 참가 Player의 HP/MP, 무기, 위치·방향과 필드 아이템을 처음 상태로 되돌린다.
        // 상태를 바꾸기 전에 부른다. 다음 라운드 시작 때 HP 0이 남아 있는 순간이 없게 한다.
        // 부르는 시점은 Ended 또는 WaitingForPlayers라 0 -> 최대값 변화는 패배 판정에 쓰이지 않는다.
        private void ResetPlayersAndField()
        {
            foreach (var player in readyPlayers.Values)
            {
                // 아이템 효과(공격력 증가, 보호막)를 모두 지운다. 판이 끝나면 효과는 전부 삭제 (사용자 결정, ItemSystem.md, 2026-12-27)
                var effects = player.gameObject.GetComponentInChildren<PlayerItemEffects>();
                if (effects != null)
                {
                    effects.ServerClearAll();
                }

                player.ResetRuntimeData();
                ResetWeapon(player);

                // 각자의 스폰 위치로 되돌린다. (EntrySystem.md)
                if (playerSpawner != null)
                {
                    playerSpawner.MoveToSpawnPoint(player.OwnerClientId);
                }
            }

            // 필드 아이템(무기 Pickup)을 처음 배치로 되돌린다.
            if (fieldItemSpawner != null)
            {
                fieldItemSpawner.ResetAll();
            }
        }

        // 장착 무기를 기본 무기(맨손)로 되돌린다. 무기 작업 쪽 요청 (GameMatchRuler.md 참고)
        private void ResetWeapon(IMatchPlayer player)
        {
            var holder = player.gameObject.GetComponentInChildren<PlayerWeaponHolder>();
            if (holder == null)
            {
                Debug.LogWarning($"[Match] Client {player.OwnerClientId}의 PlayerWeaponHolder를 찾지 못해 무기 초기화를 건너뜁니다.");
                return;
            }
            holder.ResetToDefault();
        }

        // 모든 인스턴스(서버, 클라이언트)에서 상태가 바뀔 때 호출된다.
        private void OnMatchStateChanged(MatchState previous, MatchState current)
        {
            Debug.Log($"[Match] 상태 변경: {previous} -> {current}");

            if (!IsClient)
            {
                return;
            }

            if (GameClient.Instance == null)
            {
                Debug.LogWarning("GameClient not found in scene. Skip match notification.");
                return;
            }

            switch (current)
            {
                case MatchState.Countdown:
                    GameClient.Instance.NotifyCountdownStarted();
                    break;
                case MatchState.InProgress:
                    GameClient.Instance.NotifyMatchStarted();
                    break;
                case MatchState.Ended:
                    GameClient.Instance.NotifyMatchResult(winnerClientId.Value, endReason.Value, false);
                    break;
                case MatchState.MatchOver:
                    GameClient.Instance.NotifyMatchResult(winnerClientId.Value, endReason.Value, true);
                    break;
                case MatchState.WaitingForPlayers:
                    GameClient.Instance.NotifyWaitingForPlayers();
                    break;
            }
        }
    }
}
