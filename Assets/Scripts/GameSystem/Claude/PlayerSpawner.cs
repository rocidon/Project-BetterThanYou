using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// ProtoField에서 Player를 생성하는 서버 권위 Spawner.
    /// Title에서는 Player를 만들지 않고, 이 Scene을 로드한 Client마다 스폰 위치에 Player를 만든다.
    /// 그래서 Player가 처음부터 이 Scene에서 생겨 기존 초기화 흐름(HP, Ruler 등록, 카메라, UI)이 그대로 동작한다. (EntrySystem.md 참고)
    /// </summary>
    public class PlayerSpawner : NetworkBehaviour
    {
        [SerializeField] private GameObject playerPrefab; // NetworkPrefabs 목록에 등록된 Player Prefab
        [SerializeField] private List<Transform> spawnPoints = new List<Transform>();

        // 서버 전용. Client -> 사용 중인 스폰 위치 index (-1이면 Spawner 위치)
        private readonly Dictionary<ulong, int> spawnPointOf = new Dictionary<ulong, int>();

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (!IsServer)
            {
                return;
            }

            NetworkManager.SceneManager.OnSceneEvent += HandleSceneEvent;
            NetworkManager.OnClientDisconnectCallback += HandleClientDisconnect;

            // Host의 Player는 Host 자신의 LoadComplete에서 만든다. 그 이벤트는 Client에 로드 이벤트를 보낸 뒤에 오므로,
            // Title에서 기다리던 Client가 생성 메시지를 이전 Scene에서 받아 잃는 일이 없다.
            // 접속한 Client가 없으면 기다릴 이유가 없어 바로 만든다(LoadComplete에서 다시 와도 PlayerObject 검사로 건너뛴다).
            if (IsHost && NetworkManager.ConnectedClientsIds.Count <= 1)
            {
                TrySpawn(NetworkManager.LocalClientId);
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer && NetworkManager != null)
            {
                if (NetworkManager.SceneManager != null)
                {
                    NetworkManager.SceneManager.OnSceneEvent -= HandleSceneEvent;
                }
                NetworkManager.OnClientDisconnectCallback -= HandleClientDisconnect;
            }
            spawnPointOf.Clear();
            base.OnNetworkDespawn();
        }

        /// <summary>
        /// 서버 전용. Client에게 배정된 스폰 위치. 재시작 시 위치 초기화에 쓴다(MoveToSpawnPoint).
        /// </summary>
        /// <summary>서버 전용. 그 Client의 자리 번호(스폰 위치 번호 0, 1). 없으면 -1. 라운드 점수를 자리로 묶는 데 쓴다 (2026-12-29, GameMatchRuler.md)</summary>
        public int GetSeat(ulong clientId)
        {
            return spawnPointOf.TryGetValue(clientId, out int index) ? index : -1;
        }

        public bool TryGetSpawnPoint(ulong clientId, out Transform point)
        {
            point = null;
            if (!spawnPointOf.TryGetValue(clientId, out int index) || index < 0 || index >= spawnPoints.Count)
            {
                return false;
            }
            point = spawnPoints[index];
            return point != null;
        }

        /// <summary>
        /// 서버 전용. Client의 Player를 배정된 스폰 위치로 순간이동시킨다. (매치 재시작, GameMatchRuler가 호출)
        /// 몸의 방향은 오너 카메라의 yaw를 따라가므로, 카메라의 ServerResetYaw로 yaw를 스폰 방향으로 되돌린다. (ClientCamera.md)
        /// </summary>
        public bool MoveToSpawnPoint(ulong clientId)
        {
            if (!IsServer)
            {
                return false;
            }

            if (!TryGetSpawnPoint(clientId, out Transform point))
            {
                Debug.LogWarning($"[Entry] Client {clientId}의 스폰 위치가 없어 위치를 되돌리지 않습니다.");
                return false;
            }

            if (!NetworkManager.ConnectedClients.TryGetValue(clientId, out var client) || client.PlayerObject == null)
            {
                return false;
            }

            var player = client.PlayerObject;
            var body = player.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.position = point.position;
            }

            // NetworkTransform(서버 권위)의 Teleport로 옮겨 다른 화면에서 보간되지 않고 바로 이동하게 한다.
            var networkTransform = player.GetComponent<NetworkTransform>();
            if (networkTransform != null)
            {
                networkTransform.Teleport(point.position, point.rotation, player.transform.localScale);
            }
            else
            {
                player.transform.SetPositionAndRotation(point.position, point.rotation);
            }

            // 서버의 Movement가 매 FixedUpdate 몸을 오너 카메라 yaw로 돌리므로, 카메라 yaw를 스폰 방향으로 바꿔 몸도 따라 돌게 한다.
            var cameraController = player.GetComponentInChildren<PlayerCameraController>();
            if (cameraController != null)
            {
                cameraController.ServerResetYaw(point.eulerAngles.y);
            }
            else
            {
                // Player Prefab 구성이 바뀌어 카메라 컨트롤러가 없을 때 조용히 넘어가지 않게 남긴다.
                Debug.LogWarning($"[Entry] Client {clientId}의 Player에서 PlayerCameraController를 찾지 못해 방향은 되돌리지 않습니다.");
            }
            return true;
        }

        private void HandleSceneEvent(SceneEvent sceneEvent)
        {
            switch (sceneEvent.SceneEventType)
            {
                // 각 Client(Host 포함)가 이 Scene 로드를 마쳤을 때
                case SceneEventType.LoadComplete:
                    if (sceneEvent.SceneName == gameObject.scene.name)
                    {
                        TrySpawn(sceneEvent.ClientId);
                    }
                    break;
                // Host가 이미 이 Scene에 있을 때 접속한 Client의 동기화가 끝났을 때
                case SceneEventType.SynchronizeComplete:
                    TrySpawn(sceneEvent.ClientId);
                    break;
            }
        }

        private void HandleClientDisconnect(ulong clientId)
        {
            spawnPointOf.Remove(clientId);
        }

        private void TrySpawn(ulong clientId)
        {
            if (!IsServer || playerPrefab == null)
            {
                return;
            }

            if (!NetworkManager.ConnectedClients.TryGetValue(clientId, out var client) || client.PlayerObject != null)
            {
                return;
            }

            int index = FindFreeSpawnPoint();
            Transform point = index >= 0 ? spawnPoints[index] : transform;

            var instance = Instantiate(playerPrefab, point.position, point.rotation);
            var networkObject = instance.GetComponent<NetworkObject>();
            if (networkObject == null)
            {
                Debug.LogWarning($"[Entry] {playerPrefab.name}에 NetworkObject가 없어 Player를 생성하지 않습니다.");
                Destroy(instance);
                return;
            }

            networkObject.SpawnAsPlayerObject(clientId, true);
            spawnPointOf[clientId] = index;
            Debug.Log($"[Entry] Client {clientId}의 Player 생성 ({(index >= 0 ? point.name : "Spawner 위치")})");
        }

        private int FindFreeSpawnPoint()
        {
            for (int i = 0; i < spawnPoints.Count; i++)
            {
                if (spawnPoints[i] != null && !spawnPointOf.ContainsValue(i))
                {
                    return i;
                }
            }
            Debug.LogWarning("[Entry] 빈 스폰 위치가 없어 Spawner 위치에 생성합니다.");
            return -1;
        }
    }
}
