using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ClaudeScript
{
    /// <summary>
    /// Room Scene의 방 상태 (2026-12-29, claude/RoomSystem.md). Room Scene에 놓인 NetworkObject에 붙는다.
    /// - 맵 선택(Host만), 인원 수, 상대의 Ready, 방 코드를 모든 화면에 공개한다. 값은 서버만 바꾼다.
    /// - Host가 Enter를 누르면(2명 + 상대 Ready) 고른 맵으로 두 사람이 함께 이동한다.
    /// - Room에 있는 동안만 새 접속을 받는다(ConnectionApprover.AcceptingJoins). 이동을 시작하면 막는다.
    /// - Host가 방을 닫거나 끊기면 Client는 Title로 돌아가 문구를 본다.
    /// UI(RoomUI 등)는 이 값을 읽고 Request~ 함수만 부른다.
    /// </summary>
    public class RoomSession : NetworkBehaviour
    {
        public const string HostClosedMessage = "The host closed the room.";

        [SerializeField] private FieldMapList mapList;
        [SerializeField] private int maxPlayers = 2;
        [Tooltip("캐릭터 색 목록. 색 번호 범위를 정한다 (Player 담당 PlayerColorPalette)")]
        [SerializeField] private PlayerColorPalette colorPalette;
        [Tooltip("상대가 Room에 들어온 순간 소리 (claude/RoomEnterSoundRequest.md). 비어 있으면 소리 없음")]
        [SerializeField] private SoundCue playerJoinedSound;

        private readonly NetworkVariable<int> mapIndex = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> playerCount = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> guestReady = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> entering = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        // 판 수와 캐릭터 색 (2026-12-29)
        private readonly NetworkVariable<int> bestOf = new NetworkVariable<int>(MatchSettings.DefaultBestOf, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> hostColor = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> guestColor = new NetworkVariable<int>(1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<FixedString64Bytes> roomCode = new NetworkVariable<FixedString64Bytes>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Room Scene의 RoomSession. Spawn 전이나 Room 밖에서는 null.</summary>
        public static RoomSession Instance { get; private set; }

        /// <summary>방 상태 값이 바뀔 때(모든 화면). UI는 아래 속성을 다시 읽는다.</summary>
        public event Action Changed;
        /// <summary>잠깐 보여 줄 안내 문구(모든 화면, 영어). 예: A player joined.</summary>
        public event Action<string> Notice;

        public bool IsLocalHost { get { return IsSpawned && IsServer; } }
        public int PlayerCount { get { return playerCount.Value; } }
        public int MaxPlayers { get { return maxPlayers; } }
        public bool IsFull { get { return playerCount.Value >= maxPlayers; } }
        public bool IsGuestReady { get { return guestReady.Value; } }
        public bool IsEntering { get { return entering.Value; } }
        public string RoomCode { get { return roomCode.Value.ToString(); } }
        public int MapIndex { get { return mapIndex.Value; } }
        public int MapCount { get { return mapList != null ? mapList.Count : 0; } }
        public FieldMapList.Entry CurrentMap { get { return mapList != null ? mapList.Get(mapIndex.Value) : null; } }
        /// <summary>Host가 Enter를 누를 수 있는지: 정원이 찼고, 상대가 Ready이고, 이동 중이 아니다.</summary>
        /// <summary>판 수(1, 3, 5). 과반을 먼저 이기면 매치 승리.</summary>
        public int BestOf { get { return bestOf.Value; } }
        /// <summary>Host / Guest의 캐릭터 색 번호. 같은 색도 된다(사용자 결정).</summary>
        public int HostColor { get { return hostColor.Value; } }
        public int GuestColor { get { return guestColor.Value; } }
        /// <summary>로컬 화면의 색 번호(Host면 HostColor, Client면 GuestColor).</summary>
        public int LocalColor { get { return IsLocalHost ? hostColor.Value : guestColor.Value; } }
        /// <summary>고를 수 있는 색 개수. 팔레트가 없으면 0.</summary>
        public int ColorCount { get { return colorPalette != null ? colorPalette.Count : 0; } }
        public bool CanEnter { get { return IsFull && guestReady.Value && !entering.Value && CurrentMap != null; } }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            Instance = this;
            mapIndex.OnValueChanged += OnIntChanged;
            playerCount.OnValueChanged += OnPlayerCountChanged;
            guestReady.OnValueChanged += OnBoolChanged;
            entering.OnValueChanged += OnBoolChanged;
            roomCode.OnValueChanged += OnCodeChanged;
            bestOf.OnValueChanged += OnIntChanged;
            hostColor.OnValueChanged += OnIntChanged;
            guestColor.OnValueChanged += OnIntChanged;

            if (IsServer)
            {
                var approver = GetApprover();
                if (approver != null)
                {
                    roomCode.Value = new FixedString64Bytes(approver.RoomCode ?? string.Empty);
                    approver.AcceptingJoins = true; // Room에 있는 동안 새 접속을 받는다
                }
                if (mapList == null || mapList.Count == 0)
                {
                    Debug.LogWarning("[Room] 맵 목록(FieldMapList)이 비어 있어 입장할 수 없습니다.");
                }
                // Field에서 돌아왔으면 이전 선택을 그대로 쓴다 (새 방이면 Title이 MatchSettings를 비운다)
                mapIndex.Value = MapCount > 0 ? Mathf.Clamp(MatchSettings.MapIndex, 0, MapCount - 1) : 0;
                bestOf.Value = MatchSettings.IsValidBestOf(MatchSettings.BestOf) ? MatchSettings.BestOf : MatchSettings.DefaultBestOf;
                hostColor.Value = ClampColor(MatchSettings.HostColor);
                guestColor.Value = ClampColor(MatchSettings.GuestColor);
                NetworkManager.OnClientConnectedCallback += ServerOnClientConnected;
                NetworkManager.OnClientDisconnectCallback += ServerOnClientDisconnected;
                RefreshPlayerCount();
            }
            else
            {
                NetworkManager.OnClientDisconnectCallback += ClientOnDisconnected;
            }
            Changed?.Invoke();
        }

        public override void OnNetworkDespawn()
        {
            mapIndex.OnValueChanged -= OnIntChanged;
            playerCount.OnValueChanged -= OnPlayerCountChanged;
            guestReady.OnValueChanged -= OnBoolChanged;
            entering.OnValueChanged -= OnBoolChanged;
            roomCode.OnValueChanged -= OnCodeChanged;
            bestOf.OnValueChanged -= OnIntChanged;
            hostColor.OnValueChanged -= OnIntChanged;
            guestColor.OnValueChanged -= OnIntChanged;
            if (NetworkManager != null)
            {
                NetworkManager.OnClientConnectedCallback -= ServerOnClientConnected;
                NetworkManager.OnClientDisconnectCallback -= ServerOnClientDisconnected;
                NetworkManager.OnClientDisconnectCallback -= ClientOnDisconnected;
            }
            if (Instance == this)
            {
                Instance = null;
            }
            base.OnNetworkDespawn();
        }

        // ───── UI가 부르는 함수 (모든 화면) ─────

        /// <summary>Host만: 맵을 delta만큼 넘긴다(끝에서 처음으로 돈다).</summary>
        public void RequestChangeMap(int delta)
        {
            if (IsSpawned && IsServer) ChangeMapRpc(delta);
        }

        /// <summary>Host만: 판 수를 정한다(1, 3, 5).</summary>
        public void RequestChangeRounds(int value)
        {
            if (IsSpawned && IsServer) ChangeRoundsRpc(value);
        }

        /// <summary>누구나: 자기 캐릭터 색을 정한다(색 번호). Client는 Ready 중에는 바꿀 수 없다.</summary>
        public void RequestSetColor(int colorIndex)
        {
            if (IsSpawned) SetColorRpc(colorIndex);
        }

        /// <summary>Client만: Ready를 켜고 끈다.</summary>
        public void RequestSetReady(bool ready)
        {
            if (IsSpawned && !IsServer) SetReadyRpc(ready);
        }

        /// <summary>Host만: 고른 맵으로 입장한다(CanEnter일 때).</summary>
        public void RequestEnter()
        {
            if (IsSpawned && IsServer) EnterRpc();
        }

        /// <summary>방에서 나간다. Host가 나가면 방이 닫힌다.</summary>
        public void Leave()
        {
            if (IsSpawned && entering.Value) return; // 이동 중에는 나갈 수 없다
            bool host = IsSpawned && IsServer;
            Debug.Log(host ? "[Room] 방을 닫았습니다." : "[Room] 방에서 나갔습니다.");
            SessionExit.LeaveToTitle(host ? "Room closed." : "You left the room.", TitleStatusKind.Info);
        }

        // ───── 서버 처리 ─────

        [Rpc(SendTo.Server)]
        private void ChangeMapRpc(int delta, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId || entering.Value || MapCount == 0) return;
            int count = MapCount;
            mapIndex.Value = ((mapIndex.Value + delta) % count + count) % count;
            MatchSettings.MapIndex = mapIndex.Value;
            Debug.Log($"[Room] 맵 선택: {CurrentMap.DisplayName} ({CurrentMap.sceneName})");
        }

        [Rpc(SendTo.Server)]
        private void ChangeRoundsRpc(int value, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId || entering.Value || !MatchSettings.IsValidBestOf(value)) return;
            bestOf.Value = value;
            MatchSettings.BestOf = value;
            Debug.Log($"[Room] 판 수: {value}");
        }

        [Rpc(SendTo.Server)]
        private void SetColorRpc(int colorIndex, RpcParams rpcParams = default)
        {
            if (entering.Value || ColorCount == 0 || colorIndex < 0 || colorIndex >= ColorCount) return;
            bool fromHost = rpcParams.Receive.SenderClientId == NetworkManager.ServerClientId;
            if (fromHost)
            {
                hostColor.Value = colorIndex;
                MatchSettings.HostColor = colorIndex;
            }
            else
            {
                if (guestReady.Value) return; // Ready 중에는 바꾸지 않는다(Host가 보고 있는 상태를 지킨다)
                guestColor.Value = colorIndex;
                MatchSettings.GuestColor = colorIndex;
            }
        }

        [Rpc(SendTo.Server)]
        private void SetReadyRpc(bool ready, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId == NetworkManager.ServerClientId || entering.Value) return;
            guestReady.Value = ready;
        }

        [Rpc(SendTo.Server)]
        private void EnterRpc(RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId || !CanEnter) return;

            string sceneName = CurrentMap.sceneName;
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogWarning($"[Room] {sceneName}이(가) 빌드 목록에 없어 입장할 수 없습니다.");
                Notice?.Invoke("This map is not available.");
                return;
            }

            // Field로 들고 갈 값 (Ruler가 판 수를, PlayerBodyColor가 색을 읽는다)
            MatchSettings.BestOf = bestOf.Value;
            MatchSettings.MapIndex = mapIndex.Value;
            PlayerColorSelection.Clear();
            foreach (var id in NetworkManager.ConnectedClientsIds)
            {
                PlayerColorSelection.Set(id, id == NetworkManager.ServerClientId ? hostColor.Value : guestColor.Value);
            }

            var approver = GetApprover();
            if (approver != null) approver.AcceptingJoins = false; // 이동을 시작하면 새 접속을 막는다(매치 중 참가 불가)
            entering.Value = true;

            var result = NetworkManager.SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
            if (result != SceneEventProgressStatus.Started)
            {
                Debug.LogWarning($"[Room] {sceneName} 로드 실패: {result}");
                entering.Value = false;
                if (approver != null) approver.AcceptingJoins = true;
                Notice?.Invoke("Failed to enter the field.");
                return;
            }
            Debug.Log($"[Room] 입장: {sceneName}");
        }

        private void ServerOnClientConnected(ulong clientId)
        {
            RefreshPlayerCount();
        }

        private void ServerOnClientDisconnected(ulong clientId)
        {
            if (clientId != NetworkManager.ServerClientId)
            {
                guestReady.Value = false; // 나간 사람의 Ready는 지운다
                guestColor.Value = ClampColor(1); // 다음 사람은 기본 색부터
                MatchSettings.GuestColor = guestColor.Value;
            }
            RefreshPlayerCount();
        }

        private void RefreshPlayerCount()
        {
            // 끊김 콜백 시점에는 목록에 아직 남아 있을 수 있어 연결된 Client만 센다
            int count = 0;
            foreach (var id in NetworkManager.ConnectedClientsIds)
            {
                if (NetworkManager.ConnectedClients.ContainsKey(id)) count++;
            }
            playerCount.Value = count;
        }

        // ───── Client: Host가 방을 닫음 ─────

        private void ClientOnDisconnected(ulong clientId)
        {
            // Client 쪽에서 이 콜백은 서버와의 연결이 끊겼다는 뜻이다(어느 id로 오든)
            if (SessionExit.IsLeaving) return;
            Debug.Log("[Room] Host와 연결이 끊겨 Title로 돌아갑니다.");
            SessionExit.LeaveToTitle(HostClosedMessage, TitleStatusKind.Error);
        }

        // ───── 값 변경 → 화면 ─────

        private void OnIntChanged(int previous, int current) { Changed?.Invoke(); }
        private void OnBoolChanged(bool previous, bool current) { Changed?.Invoke(); }
        private void OnCodeChanged(FixedString64Bytes previous, FixedString64Bytes current) { Changed?.Invoke(); }

        private void OnPlayerCountChanged(int previous, int current)
        {
            if (previous > 0 && current > previous)
            {
                Notice?.Invoke("A player joined.");
                // 상대가 들어온 순간에만 (사용자 결정, 2026-12-30). 처음 동기화된 값과 매치 뒤 함께 돌아온 경우는 값이 바뀐 것이 아니라 울리지 않는다
                var sm = SoundManager.Instance;
                if (sm != null) sm.PlaySfx(playerJoinedSound);
            }
            else if (current < previous) Notice?.Invoke("A player left.");
            Changed?.Invoke();
        }

        private int ClampColor(int index)
        {
            int count = ColorCount;
            if (count <= 0) return Mathf.Max(0, index);
            return Mathf.Clamp(index, 0, count - 1);
        }

        private ConnectionApprover GetApprover()
        {
            return NetworkManager != null ? NetworkManager.GetComponent<ConnectionApprover>() : null;
        }
    }
}
