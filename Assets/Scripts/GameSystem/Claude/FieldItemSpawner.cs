using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// 필드 아이템이 구현한다. Spawner가 아이템을 꺼낼 때 반납 함수를 넘겨준다.
    /// 아이템은 사라질 때 직접 파괴하지 않고 이 함수로 Spawner에 돌려준다.
    /// </summary>
    public interface IFieldItem
    {
        void SetReleaseHandler(Action<NetworkObject> releaseHandler);
    }

    /// <summary>
    /// 필드 아이템(무기 Pickup 등)을 생성 위치(마커)에 배치하는 서버 권위 Spawner.
    /// - 서버에서 Prefab별 Pool을 관리한다. 반납된 인스턴스는 파괴하지 않고(Despawn(false)) 꺼 두었다가 다시 Spawn한다.
    /// - Client는 NGO의 Spawn/Despawn 메시지로 각자 생성/파괴한다. Client 쪽 Pool(INetworkPrefabInstanceHandler)은 아직 없다.
    /// - 서버 시작 시 처음 배치를 만들고, 매치 재시작 시 GameMatchRuler가 ResetAll로 처음 배치로 되돌린다.
    /// (FieldItemSpawner.md 참고)
    /// </summary>
    public class FieldItemSpawner : NetworkBehaviour
    {
        [Serializable]
        private struct SpawnEntry
        {
            public Transform point;   // 생성 위치와 회전
            public GameObject prefab; // NetworkObject가 있고 NetworkPrefabs 목록에 등록된 Prefab
        }

        [Header("Spawn")]
        [SerializeField] private List<SpawnEntry> spawnEntries = new List<SpawnEntry>();

        // 서버 전용. Prefab별로 쉬고 있는 인스턴스
        private readonly Dictionary<GameObject, Stack<NetworkObject>> pool = new Dictionary<GameObject, Stack<NetworkObject>>();
        // 서버 전용. 인스턴스 -> 원본 Prefab
        private readonly Dictionary<NetworkObject, GameObject> prefabOf = new Dictionary<NetworkObject, GameObject>();
        // 서버 전용. 지금 필드에 나와 있는 인스턴스
        private readonly HashSet<NetworkObject> activeItems = new HashSet<NetworkObject>();

        // 서버 전용. Scene 로드가 끝날 때까지 처음 배치를 미루는 중인지
        private bool isWaitingForSceneLoad;

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            if (!IsServer)
            {
                return;
            }

            // 접속한 Client가 있는 상태에서 이 Scene이 로드되면(Title에서 기다리다 함께 이동), 이 시점의 Client는 아직 이전 Scene에 있다.
            // 지금 Spawn하면 Client가 이전 Scene에 만들었다가 Scene 전환 때 잃는다. 그래서 Host의 로드 완료(Client에 로드 이벤트를 보낸 뒤)까지 미룬다.
            if (NetworkManager.ConnectedClientsIds.Count > 1 && NetworkManager.SceneManager != null)
            {
                isWaitingForSceneLoad = true;
                NetworkManager.SceneManager.OnSceneEvent += HandleSceneEvent;
                return;
            }

            SpawnAll();
        }

        private void HandleSceneEvent(SceneEvent sceneEvent)
        {
            if (sceneEvent.SceneEventType != SceneEventType.LoadComplete
                || sceneEvent.ClientId != NetworkManager.ServerClientId
                || sceneEvent.SceneName != gameObject.scene.name)
            {
                return;
            }

            StopWaitingForSceneLoad();
            SpawnAll();
        }

        private void StopWaitingForSceneLoad()
        {
            if (isWaitingForSceneLoad && NetworkManager != null && NetworkManager.SceneManager != null)
            {
                NetworkManager.SceneManager.OnSceneEvent -= HandleSceneEvent;
            }
            isWaitingForSceneLoad = false;
        }

        public override void OnNetworkDespawn()
        {
            StopWaitingForSceneLoad();
            // 필드에 나와 있는 인스턴스는 NGO가 정리한다. 쉬고 있는 인스턴스만 직접 파괴한다.
            foreach (var stack in pool.Values)
            {
                foreach (var obj in stack)
                {
                    if (obj != null)
                    {
                        Destroy(obj.gameObject);
                    }
                }
            }
            pool.Clear();
            prefabOf.Clear();
            activeItems.Clear();

            base.OnNetworkDespawn();
        }

        /// <summary>
        /// 서버 전용. 필드에 남은 아이템을 모두 반납하고 처음 배치로 다시 생성한다. (매치 재시작)
        /// </summary>
        public void ResetAll()
        {
            if (!IsServer)
            {
                return;
            }

            foreach (var obj in new List<NetworkObject>(activeItems))
            {
                Release(obj);
            }

            SpawnAll();
            Debug.Log($"[FieldItemSpawner] 처음 배치로 되돌렸습니다. ({activeItems.Count}개)");
        }

        /// <summary>
        /// 서버 전용. 아이템을 Pool로 반납한다. 아이템이 사라질 때(줍기 등) 호출된다.
        /// </summary>
        public void Release(NetworkObject obj)
        {
            if (!IsServer || obj == null || !activeItems.Remove(obj))
            {
                return;
            }

            if (obj.IsSpawned)
            {
                obj.Despawn(false); // 서버 인스턴스는 남긴다. Client 쪽 복사본은 파괴된다.
            }
            obj.gameObject.SetActive(false); // 서버에서 보이거나 트리거로 남지 않게 한다

            if (prefabOf.TryGetValue(obj, out var prefab))
            {
                GetStack(prefab).Push(obj);
            }
            else
            {
                Destroy(obj.gameObject);
            }
        }

        /// <summary>
        /// 서버 전용. 스케줄러가 호출한다. 아이템 하나를 Pool에서 꺼내거나 새로 만들어 위치(마커)에 Spawn한다.
        /// </summary>
        public NetworkObject SpawnItem(GameObject prefab, Transform point, Action<NetworkObject> beforeSpawn = null)
        {
            // beforeSpawn: Spawn 직전에 부른다. 여기서 정한 NetworkVariable 값이 Spawn 메시지에 함께 담긴다 (예: 등장 연출 준비, 2026-12-26)
            if (!IsServer || prefab == null || point == null)
            {
                return null;
            }

            return Get(prefab, point.position, point.rotation, beforeSpawn);
        }

        private void SpawnAll()
        {
            foreach (var entry in spawnEntries)
            {
                if (entry.point == null || entry.prefab == null)
                {
                    Debug.LogWarning($"[FieldItemSpawner] {name}: 생성 위치 또는 Prefab이 비어 있는 항목을 건너뜁니다.");
                    continue;
                }
                Get(entry.prefab, entry.point.position, entry.point.rotation);
            }
        }

        // 서버 전용. Pool에서 꺼내거나 새로 만들어 Spawn한다.
        private NetworkObject Get(GameObject prefab, Vector3 position, Quaternion rotation, Action<NetworkObject> beforeSpawn = null)
        {
            NetworkObject obj = null;
            var stack = GetStack(prefab);
            while (stack.Count > 0 && obj == null)
            {
                obj = stack.Pop(); // 파괴된 인스턴스는 Unity null로 걸러진다
            }

            if (obj != null)
            {
                obj.transform.SetPositionAndRotation(position, rotation);
                obj.gameObject.SetActive(true);
            }
            else
            {
                var instance = Instantiate(prefab, position, rotation);
                obj = instance.GetComponent<NetworkObject>();
                if (obj == null)
                {
                    Debug.LogWarning($"[FieldItemSpawner] {prefab.name}에 NetworkObject가 없어 생성하지 않습니다.");
                    Destroy(instance);
                    return null;
                }
                prefabOf[obj] = prefab;
            }

            foreach (var item in obj.GetComponentsInChildren<IFieldItem>(true))
            {
                item.SetReleaseHandler(Release);
            }

            beforeSpawn?.Invoke(obj);
            obj.Spawn(true);
            activeItems.Add(obj);
            return obj;
        }

        private Stack<NetworkObject> GetStack(GameObject prefab)
        {
            if (!pool.TryGetValue(prefab, out var stack))
            {
                stack = new Stack<NetworkObject>();
                pool.Add(prefab, stack);
            }
            return stack;
        }
    }
}
