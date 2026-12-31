using System;
using Unity.Netcode;
using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// 방 정원(접속 인원) 제한. NetworkManager와 같은 오브젝트에 둔다.
    /// 접속은 Title에서 일어나고 NetworkManager는 Scene을 넘어 유지되므로, 승인도 NetworkManager 쪽에서 맡는다.
    /// (매치 시작 인원은 GameMatchRuler.requiredPlayerCount가 따로 관리한다. EntrySystem.md 참고)
    /// </summary>
    [RequireComponent(typeof(NetworkManager))]
    public class ConnectionApprover : MonoBehaviour
    {
        public const string RoomFullReason = "Room is full";
        public const string MatchStartedReason = "Match started"; // 2026-12-29: Room에 있을 때만 받는다(claude/RoomSystem.md)

        /// <summary>서버 전용. 새 접속을 받을지. RoomSession이 Room에서 켜고, Field로 이동을 시작하면 끈다.</summary>
        public bool AcceptingJoins { get; set; } = true;

        /// <summary>서버 전용. 이 방의 코드(Title에서 방을 만들 때 넣는다). RoomSession이 모든 화면에 공개한다.</summary>
        public string RoomCode { get; set; }

        [SerializeField] private int maxPlayers = 2;

        private NetworkManager networkManager;
        private Action<NetworkManager.ConnectionApprovalRequest, NetworkManager.ConnectionApprovalResponse> approvalCallback;

        // Start에서 등록한다. 버튼으로 StartHost/StartClient하기 전이고, NetworkManager 초기화 뒤이다.
        private void Start()
        {
            networkManager = GetComponent<NetworkManager>();
            if (!networkManager.NetworkConfig.ConnectionApproval)
            {
                Debug.LogWarning("[Entry] NetworkManager의 Connection Approval이 꺼져 있어 방 정원 제한이 적용되지 않습니다.");
            }

            approvalCallback = Approve;
            networkManager.ConnectionApprovalCallback = approvalCallback;
        }

        private void OnDestroy()
        {
            if (networkManager != null && networkManager.ConnectionApprovalCallback == approvalCallback)
            {
                networkManager.ConnectionApprovalCallback = null;
            }
        }

        // 서버 전용. 접속 수(Host 포함)가 maxPlayers 이상이면 거부한다.
        // 승인 처리 중인 접속은 접속 수에 들어가지 않으므로, 정확히 동시에 들어오는 두 접속은 둘 다 승인될 수 있다.
        private void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            int connectedCount = networkManager.ConnectedClientsIds.Count;
            response.Pending = false;

            // Host 자신(StartHost)은 항상 받는다. 다른 접속은 Room에 있을 때만 받는다.
            if (!AcceptingJoins && request.ClientNetworkId != NetworkManager.ServerClientId)
            {
                response.Approved = false;
                response.Reason = MatchStartedReason;
                Debug.Log($"[Entry] 접속 거부: Client {request.ClientNetworkId} (매치 진행 중)");
                return;
            }

            if (connectedCount >= maxPlayers)
            {
                response.Approved = false;
                response.Reason = RoomFullReason;
                Debug.Log($"[Entry] 접속 거부: Client {request.ClientNetworkId} (현재 {connectedCount}/{maxPlayers})");
                return;
            }

            response.Approved = true;
            // Title의 NetworkManager는 Player Prefab이 없다. Player는 ProtoField의 PlayerSpawner가 만든다.
            response.CreatePlayerObject = networkManager.NetworkConfig.PlayerPrefab != null;
        }
    }
}
