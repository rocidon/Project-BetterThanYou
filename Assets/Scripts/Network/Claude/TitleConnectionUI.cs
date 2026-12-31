// 접속 방식: 빌드는 Relay, 에디터는 LAN 방 코드. 에디터에서도 Relay를 쓰려면 Tools > Claude > Relay In Editor 를 켠다.
#if !UNITY_EDITOR || RELAY_IN_EDITOR
#define CLAUDE_USE_RELAY
#endif

using System;
using System.Net;
using System.Threading.Tasks;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ClaudeScript
{
    /// <summary>Title 상태 문구의 종류. UI가 색·아이콘·팝업을 고를 때 쓴다. (claude/EntryUIRequest.md)</summary>
    public enum TitleStatusKind
    {
        Info,     // 안내
        Progress, // 진행 중
        Error,    // 오류
    }

    /// <summary>
    /// Title의 입장 UI.
    /// - Create Room: Host 시작 → 방 코드를 클립보드에 복사하고 Room Scene으로 이동한다(2026-12-29, claude/RoomSystem.md). 맵 선택과 입장은 Room에서 한다.
    /// - Join: 방 코드로 Client 시작. 접속되면 NGO Scene 동기화로 Host가 있는 Room에 자동으로 들어간다.
    /// - Cancel: Host는 방을 만드는 중(Relay 응답 대기)에, Client는 접속 중에 그만둔다. 처음 화면으로 돌아간다.
    /// - Room이나 게임에서 돌아오면 SessionExit가 남긴 문구(예: The host closed the room.)를 보인다.
    /// 방 코드는 빌드에서 Relay Join Code, 에디터에서 LAN 코드(IP+포트)이다(파일 맨 위 전처리기).
    /// 화면 문구는 영어이다(현재 TMP 폰트에 한글이 없음). (EntrySystem.md 참고)
    /// </summary>
    public class TitleConnectionUI : MonoBehaviour
    {
        [Header("Network")]
        [Tooltip("방을 만든 뒤 Host가 이동할 Room Scene (2026-12-29)")]
        [SerializeField] private string roomSceneName = "Room";
        [Tooltip("LAN 방 코드(에디터)에서만 쓴다. Relay는 포트를 쓰지 않는다.")]
        [SerializeField] private ushort port = 7777;

        [Header("Host")]
        [SerializeField] private Button createRoomButton;
        // 방 코드 표시·복사·Start는 Room Scene으로 옮겼다(2026-12-29, RoomUI).

        [Header("Client")]
        [SerializeField] private TMP_InputField roomCodeInput;
        [SerializeField] private Button joinButton;

        [Header("Cancel")]
        [Tooltip("방을 만드는 중(Host) 또는 접속 중(Client)에만 보인다. 비어 있어도 동작한다(UI 담당이 연결).")]
        [SerializeField] private Button cancelButton;

        [Header("Status")]
        [SerializeField] private TMP_Text statusText;

        /// <summary>문구가 바뀔 때마다 발행한다. 문구는 StatusText에도 그대로 들어간다. (claude/EntryUIRequest.md)</summary>
        public event Action<string, TitleStatusKind> StatusChanged;

        /// <summary>지금 표시 중인 문구와 종류. 늦게 구독한 UI가 처음 상태를 읽을 때 쓴다.</summary>
        public string CurrentStatus { get; private set; } = string.Empty;
        public TitleStatusKind CurrentStatusKind { get; private set; } = TitleStatusKind.Info;

        private NetworkManager subscribedManager;

        private int attemptId;          // 취소할 때 늘린다. 늦게 끝난 Relay 응답이 자기 번호와 다르면 버린다.
        private bool requestPending;    // Relay 응답을 기다리는 중(아직 StartHost/StartClient 전)
        private bool hostAttempt;       // 지금 세션이 Host 쪽인지(취소 문구 고르기용)
        private bool waitingForShutdown;// 직접 끈 Shutdown이 끝날 때까지 다시 시작과 접속 실패 문구를 막는다.
        private bool clientConnected;   // Client가 방에 들어간 적이 있는지. 그 뒤에 끊기면 Host가 방을 닫은 것으로 본다.

        private void Awake()
        {
            createRoomButton.onClick.AddListener(OnCreateRoom);
            joinButton.onClick.AddListener(OnJoin);
            if (cancelButton != null)
            {
                cancelButton.onClick.AddListener(OnCancel);
            }
            ShowIdle("Create a room or enter a room code.", TitleStatusKind.Info);
        }

        private void Start()
        {
            // Room·게임에서 돌아왔을 때 남긴 문구 (2026-12-29)
            if (SessionExit.TakePendingMessage(out string returnMessage, out TitleStatusKind returnKind))
            {
                SetStatus(returnMessage, returnKind);
            }

            subscribedManager = NetworkManager.Singleton;
            if (subscribedManager == null)
            {
                Debug.LogWarning("[Entry] NetworkManager가 없습니다.");
                SetStatus("NetworkManager not found.", TitleStatusKind.Error);
                return;
            }
            subscribedManager.OnClientConnectedCallback += HandleClientConnected;
            subscribedManager.OnClientDisconnectCallback += HandleClientDisconnected;
            subscribedManager.OnServerStopped += HandleStopped;
            subscribedManager.OnClientStopped += HandleStopped;
        }

        private void OnDestroy()
        {
            if (subscribedManager != null)
            {
                subscribedManager.OnClientConnectedCallback -= HandleClientConnected;
                subscribedManager.OnClientDisconnectCallback -= HandleClientDisconnected;
                subscribedManager.OnServerStopped -= HandleStopped;
                subscribedManager.OnClientStopped -= HandleStopped;
            }
        }

        // ───────── Host ─────────

        private void OnCreateRoom()
        {
            var networkManager = NetworkManager.Singleton;
            if (!CanBeginSession(networkManager))
            {
                return;
            }
            BeginAttempt(true);
#if CLAUDE_USE_RELAY
            _ = CreateRelayRoomAsync(networkManager, attemptId);
#else
            CreateLanRoom(networkManager);
#endif
        }

        private void CreateLanRoom(NetworkManager networkManager)
        {
            IPAddress address = RoomCode.GetLocalIPv4();
            // 모든 주소에서 대기해야 같은 LAN의 다른 PC가 접속할 수 있다.
            GetTransport(networkManager).SetConnectionData(address.ToString(), port, "0.0.0.0");

            if (!networkManager.StartHost())
            {
                ShowIdle("Failed to create a room.", TitleStatusKind.Error);
                return;
            }
            OnRoomCreated(RoomCode.Encode(address, port), $"{address}:{port}");
        }

        private async Task CreateRelayRoomAsync(NetworkManager networkManager, int attempt)
        {
            requestPending = true;
            SetStatus("Creating a room...", TitleStatusKind.Progress);

            if (!await TrySignInAsync(attempt))
            {
                return;
            }

            string joinCode;
            try
            {
                joinCode = await RelayConnector.CreateRoomAsync(GetTransport(networkManager));
            }
            catch (Exception e)
            {
                if (IsCurrent(attempt))
                {
                    Debug.LogWarning($"[Entry] Relay 방 생성 실패: {e.Message}");
                    ShowIdle("Failed to create a room.", TitleStatusKind.Error);
                }
                return;
            }

            if (!IsCurrent(attempt))
            {
                return; // 기다리는 동안 취소했다. 만든 Relay 방은 쓰지 않으면 저절로 사라진다.
            }
            requestPending = false;

            if (!networkManager.StartHost())
            {
                ShowIdle("Failed to create a room.", TitleStatusKind.Error);
                return;
            }
            OnRoomCreated(joinCode, "Relay");
        }

        private void OnRoomCreated(string code, string where)
        {
            var networkManager = NetworkManager.Singleton;
            GUIUtility.systemCopyBuffer = code;
            Debug.Log($"[Entry] 방 생성: {code} ({where})");

            // 새 방: 이전 방의 판 수·맵·색 선택을 비운다 (2026-12-29, RoomSystem.md)
            MatchSettings.Clear();
            PlayerColorSelection.Clear();

            var approver = networkManager.GetComponent<ConnectionApprover>();
            if (approver != null)
            {
                approver.RoomCode = code; // Room에서 모든 화면에 보인다(RoomSession)
                approver.AcceptingJoins = true;
            }

            // Room으로 이동한다. 네트워크 Scene 이동이라 뒤에 들어오는 Client도 Room으로 맞춰진다.
            var result = networkManager.SceneManager.LoadScene(roomSceneName, LoadSceneMode.Single);
            if (result != SceneEventProgressStatus.Started)
            {
                Debug.LogWarning($"[Entry] {roomSceneName} 로드 실패: {result}");
                waitingForShutdown = true;
                networkManager.Shutdown();
                ShowIdle("Failed to create a room.", TitleStatusKind.Error);
                return;
            }
            SetCancelVisible(false); // 이동이 시작되면 취소할 수 없다(Room에서 Leave).
            SetStatus("Room created. Code copied. Entering the room...", TitleStatusKind.Progress);
        }

        // ───────── Client ─────────

        private void OnJoin()
        {
            var networkManager = NetworkManager.Singleton;
            if (!CanBeginSession(networkManager))
            {
                return;
            }
#if CLAUDE_USE_RELAY
            if (!RelayConnector.TryNormalizeJoinCode(roomCodeInput.text, out string joinCode))
            {
                SetStatus("Invalid room code.", TitleStatusKind.Error);
                return;
            }
            BeginAttempt(false);
            _ = JoinRelayRoomAsync(networkManager, joinCode, attemptId);
#else
            if (!RoomCode.TryDecode(roomCodeInput.text, out IPAddress address, out ushort roomPort))
            {
                SetStatus("Invalid room code.", TitleStatusKind.Error);
                return;
            }
            BeginAttempt(false);
            GetTransport(networkManager).SetConnectionData(address.ToString(), roomPort);
            StartClient(networkManager, $"{address}:{roomPort}");
#endif
        }

        private async Task JoinRelayRoomAsync(NetworkManager networkManager, string joinCode, int attempt)
        {
            requestPending = true;
            SetStatus("Connecting...", TitleStatusKind.Progress);

            if (!await TrySignInAsync(attempt))
            {
                return;
            }

            try
            {
                await RelayConnector.JoinRoomAsync(GetTransport(networkManager), joinCode);
            }
            catch (Exception e)
            {
                if (IsCurrent(attempt))
                {
                    // 없는 코드도 여기로 온다(Relay가 바로 거절하므로 LAN처럼 오래 기다리지 않는다).
                    Debug.LogWarning($"[Entry] Relay 방 참가 실패({joinCode}): {e.Message}");
                    ShowIdle("Could not connect to the room.", TitleStatusKind.Error);
                }
                return;
            }

            if (!IsCurrent(attempt))
            {
                return; // 기다리는 동안 취소했다.
            }
            requestPending = false;
            StartClient(networkManager, $"Relay {joinCode}");
        }

        private void StartClient(NetworkManager networkManager, string where)
        {
            if (!networkManager.StartClient())
            {
                ShowIdle("Failed to join.", TitleStatusKind.Error);
                return;
            }
            Debug.Log($"[Entry] 방 접속 시도: {where}");
            SetStatus("Connecting...", TitleStatusKind.Progress);
        }

        private void HandleClientConnected(ulong clientId)
        {
            var networkManager = NetworkManager.Singleton;
            if (networkManager == null || networkManager.IsServer || clientId != networkManager.LocalClientId)
            {
                return;
            }
            clientConnected = true;
            SetStatus("Connected. Entering the room...", TitleStatusKind.Progress); // NGO가 곧 Room을 불러온다
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            var networkManager = NetworkManager.Singleton;
            if (waitingForShutdown || networkManager == null || networkManager.IsServer)
            {
                return; // 직접 취소한 것은 실패로 보지 않는다.
            }

            // 서버가 보낸 사유가 없으면 NGO가 만든 내부 문자열이 오므로, 화면에는 방 정원 초과만 따로 표시한다.
            string reason = networkManager.DisconnectReason;
            Debug.Log($"[Entry] 접속 종료: {reason}");
            string message;
            if (clientConnected)
            {
                message = "The host closed the room."; // 대기 중에 끊김 = Host 취소(또는 Host 네트워크 끊김)
            }
            else if (reason == ConnectionApprover.RoomFullReason)
            {
                message = "The room is full.";
            }
            else if (reason == ConnectionApprover.MatchStartedReason)
            {
                message = "The match has already started.";
            }
            else
            {
                message = "Could not connect to the room.";
            }
            ShowIdle(message, TitleStatusKind.Error);
        }

        // ───────── Cancel ─────────

        private void OnCancel()
        {
            var networkManager = NetworkManager.Singleton;
            attemptId++;            // 기다리던 Relay 응답은 버린다.
            requestPending = false;

            if (networkManager != null && (networkManager.IsListening || networkManager.ShutdownInProgress))
            {
                waitingForShutdown = true; // HandleStopped에서 풀린다.
                if (!networkManager.ShutdownInProgress)
                {
                    networkManager.Shutdown();
                }
            }

            Debug.Log(hostAttempt ? "[Entry] 방 취소: 방을 닫았습니다." : "[Entry] 접속 취소");
            ShowIdle(hostAttempt ? "Room closed." : "Join canceled.", TitleStatusKind.Info);
        }

        private void HandleStopped(bool wasHost)
        {
            if (!waitingForShutdown)
            {
                return;
            }
            waitingForShutdown = false;
            // Shutdown이 끝났으니 다시 방 만들기·참가를 할 수 있다.
            createRoomButton.interactable = true;
            SetJoinControls(true);
        }

        // ───────── 공통 ─────────

        private bool CanBeginSession(NetworkManager networkManager)
        {
            return networkManager != null && !networkManager.IsListening && !networkManager.ShutdownInProgress
                && !waitingForShutdown && !requestPending;
        }

        private void BeginAttempt(bool asHost)
        {
            attemptId++;
            hostAttempt = asHost;
            clientConnected = false;
            createRoomButton.interactable = false;
            SetJoinControls(false);
            SetCancelVisible(true);
        }

        private bool IsCurrent(int attempt)
        {
            return this != null && attempt == attemptId; // 취소했거나 Title을 떠났으면 false
        }

        private async Task<bool> TrySignInAsync(int attempt)
        {
            try
            {
                await RelayConnector.EnsureSignedInAsync();
            }
            catch (Exception e)
            {
                if (IsCurrent(attempt))
                {
                    Debug.LogWarning($"[Entry] UGS 로그인 실패: {e.Message}");
                    ShowIdle("Could not reach the online service.", TitleStatusKind.Error);
                }
                return false;
            }
            return IsCurrent(attempt);
        }

        private void ShowIdle(string message, TitleStatusKind kind)
        {
            requestPending = false;
            clientConnected = false;
            SetCancelVisible(false);
            // 직접 끈 Shutdown이 끝나기 전에는 다시 시작하지 못하게 둔다(HandleStopped에서 풀림).
            createRoomButton.interactable = !waitingForShutdown;
            SetJoinControls(!waitingForShutdown);
            SetStatus(message, kind);
        }

        private void SetJoinControls(bool interactable)
        {
            roomCodeInput.interactable = interactable;
            joinButton.interactable = interactable;
        }

        private void SetCancelVisible(bool visible)
        {
            if (cancelButton != null)
            {
                cancelButton.gameObject.SetActive(visible);
            }
        }

        private void SetStatus(string message, TitleStatusKind kind)
        {
            CurrentStatus = message;
            CurrentStatusKind = kind;
            if (statusText != null)
            {
                statusText.text = message;
            }
            StatusChanged?.Invoke(message, kind);
        }

        private static UnityTransport GetTransport(NetworkManager networkManager)
        {
            return networkManager.GetComponent<UnityTransport>();
        }
    }
}
