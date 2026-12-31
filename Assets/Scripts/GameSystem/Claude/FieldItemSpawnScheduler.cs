using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// 필드 아이템(무기 Pickup 등)을 시간 간격을 두고 스폰 위치(마커)에 내놓는 서버 권위 스케줄러.
    /// - 매치가 InProgress인 동안에만 동작한다. 시작 시에는 필드에 아무것도 없다.
    /// - 첫 울림은 firstSpawnDelay 뒤, 그다음부터는 울릴 때마다 intervalMin ~ intervalMax 사이에서 랜덤으로 다음 간격을 정한다. (2026-12-26)
    /// - 한 번 울릴 때마다 SpawnPoint(누적 float)에 spawnPointPerTick을 더하고, 정수 부분만큼 소환한 뒤 소환한 수만큼 뺀다.
    /// - 모든 연산 뒤에 % spawnPointCap을 붙여 값이 cap을 넘지 않게 한다. (cap 3이면 한 번에 최대 2개)
    /// - 이미 아이템이 있는 스폰 위치는 건너뛰고, 비어 있는 위치 중에서 서로 다른 곳을 균등 랜덤으로 고른다.
    /// - 필드 상한(maxOnField, 스폰 지점 수와 별개)을 넘게 내지 않는다. 내는 수 = min(정수 부분, 빈 위치 수, 상한 - 필드 수). (2026-12-27)
    ///   위치가 찼는지는 Spawn할 때 받은 NetworkObjectId로 판단한다(Pool 재사용 대응, 2026-12-26).
    /// - 후보 목록에서 균등 랜덤으로 고르므로 같은 아이템이 겹쳐 나올 수 있다.
    /// - 아이템에 FieldItemAppear가 있으면 Spawn 직후 등장 연출을 시작한다(보이지만 주울 수 없음).
    ///   등장이 끝나 주울 수 있게 된 순간 모든 Client에 등장 알림(GameClient.FieldItemsAppeared)을 보낸다. 줍기에는 알림이 없다. (2026-12-26)
    /// - 아이템은 주울 때까지 남는다. 생성과 풀링은 FieldItemSpawner가 한다.
    /// 씬에 여러 개 둘 수 있다(category로 무기/아이템을 나누고 간격과 증가량을 따로 쓴다). 스폰 위치는 스케줄러끼리 공유하지 않는다.
    /// FieldItemSpawner와 같은 GameObject에 붙인다.
    /// </summary>
    public class FieldItemSpawnScheduler : NetworkBehaviour
    {
        [Header("Category")]
        [SerializeField] private FieldItemCategory category = FieldItemCategory.Weapon; // 등장 알림에 함께 보낸다

        [Header("References")]
        [SerializeField] private FieldItemSpawner fieldItemSpawner;
        [SerializeField] private GameMatchRuler matchRuler; // 비어 있으면 서버가 시작된 직후부터 동작한다 (테스트 Scene용)

        [Header("Timing")]
        [SerializeField] private float firstSpawnDelay = 10f; // 초. 라운드 시작부터 첫 울림까지
        [SerializeField] private float intervalMin = 10f;     // 초. 그다음 울림 간격의 최솟값
        [SerializeField] private float intervalMax = 20f;     // 초. 그다음 울림 간격의 최댓값 (울릴 때마다 이 사이에서 랜덤)
        [SerializeField] private float spawnPointPerTick = 1.3f;  // 한 번 울릴 때 SpawnPoint에 더하는 값 (소수 셋째 자리까지만 쓴다)
        [SerializeField] private float spawnPointCap = 3f;        // 모든 연산 뒤 % 하는 값. 이 값 미만으로 유지된다

        [Header("Spawn")]
        [SerializeField] private List<Transform> spawnLocations = new List<Transform>(); // 아이템이 놓일 위치와 회전
        [SerializeField] private List<GameObject> candidates = new List<GameObject>();   // NetworkObject가 있고 NetworkPrefabs 목록에 등록된 Prefab
        [Tooltip("이 스케줄러가 필드에 동시에 둘 수 있는 최대 수. 스폰 지점 수와 별개이다. 0 = 상한 없음(지점 수만큼)")]
        [SerializeField] private int maxOnField = 0; // 필드 상한 (사용자 결정 2026-12-27: 무기 6)

        // 등장을 기다리는 아이템 (서버 전용)
        private struct PendingAppear
        {
            public NetworkObject Item;
            public ulong Id;
            public double ReadyTime;
        }

        // 서버 전용
        private float spawnPoint;
        private float timer;
        private float currentDelay;
        private readonly List<NetworkObject> occupants = new List<NetworkObject>(); // 위치별로 마지막에 놓은 아이템
        private readonly List<ulong> occupantIds = new List<ulong>();              // 그 아이템을 놓을 때의 NetworkObjectId
        private readonly List<PendingAppear> pending = new List<PendingAppear>();
        private readonly List<int> freeBuffer = new List<int>();
        private bool warnedNoCandidates;

        public FieldItemCategory Category { get { return category; } }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            ResetState();
        }

        public override void OnNetworkDespawn()
        {
            ResetState();
            base.OnNetworkDespawn();
        }

        private void Update()
        {
            if (!IsServer || !IsSpawned)
            {
                return;
            }

            if (!ShouldRun())
            {
                // 매치가 진행 중이 아니면 처음 상태로 둔다. 필드의 아이템은 GameMatchRuler가 ResetAll로 정리한다.
                ResetState();
                return;
            }

            timer += Time.deltaTime;
            if (timer >= currentDelay)
            {
                timer = 0f;
                currentDelay = NextInterval();
                Tick();
            }

            ProcessPending();
        }

        private bool ShouldRun()
        {
            return matchRuler == null || matchRuler.State == MatchState.InProgress;
        }

        private void ResetState()
        {
            spawnPoint = 0f;
            timer = 0f;
            currentDelay = Mathf.Max(0.1f, firstSpawnDelay);
            occupants.Clear();
            occupantIds.Clear();
            pending.Clear(); // 등장 중이던 아이템의 알림은 보내지 않는다(라운드가 끝났다)
        }

        private float NextInterval()
        {
            float min = Mathf.Max(0.1f, Mathf.Min(intervalMin, intervalMax));
            float max = Mathf.Max(min, Mathf.Max(intervalMin, intervalMax));
            return Random.Range(min, max);
        }

        private void Tick()
        {
            // 준비만 해 둔 스케줄러(위치나 후보가 비어 있음, 예: 아이템용)는 경고를 한 번만 남기고 조용히 넘어간다.
            if (fieldItemSpawner == null || spawnLocations.Count == 0 || PickCandidate() == null)
            {
                if (!warnedNoCandidates)
                {
                    warnedNoCandidates = true;
                    Debug.LogWarning($"[FieldItemSpawnScheduler] {name} ({category}): Spawner, 스폰 위치 또는 후보가 비어 있어 소환하지 않습니다.");
                }
                return;
            }

            float before = AdvanceSpawnPoint(spawnPoint, spawnPointPerTick, spawnPointCap);
            spawnPoint = before;
            int requested = Mathf.FloorToInt(spawnPoint);

            while (occupants.Count < spawnLocations.Count)
            {
                occupants.Add(null);
                occupantIds.Add(0);
            }

            freeBuffer.Clear();
            for (int i = 0; i < spawnLocations.Count; i++)
            {
                if (spawnLocations[i] != null && IsFree(i))
                {
                    freeBuffer.Add(i);
                }
            }

            int freeCount = freeBuffer.Count;
            int onField = CountOnField();
            int room = maxOnField > 0 ? Mathf.Max(0, maxOnField - onField) : int.MaxValue; // 필드 상한까지 남은 자리
            int spawned = 0;
            int target = Mathf.Min(requested, Mathf.Min(freeBuffer.Count, room));
            for (int n = 0; n < target; n++)
            {
                GameObject prefab = PickCandidate();
                if (prefab == null)
                {
                    break;
                }

                int pick = Random.Range(0, freeBuffer.Count);
                int locationIndex = freeBuffer[pick];
                freeBuffer.RemoveAt(pick);

                // 등장 연출은 Spawn 직전에 준비한다(등장 시각이 Spawn 메시지에 담긴다). 보이지만 주울 수 없다.
                NetworkObject obj = fieldItemSpawner.SpawnItem(prefab, spawnLocations[locationIndex], ArmAppear);
                if (obj != null)
                {
                    ForgetInstance(obj); // Pool이 같은 인스턴스를 다시 꺼냈다: 이전 위치 기록과 대기 알림을 지운다(ID 재활용 대응)
                    occupants[locationIndex] = obj;
                    occupantIds[locationIndex] = obj.NetworkObjectId;
                    spawned++;

                    // 끝나는 시각에 등장 알림을 보낸다. FieldItemAppear가 없으면 바로 알린다.
                    var appear = obj.GetComponent<FieldItemAppear>();
                    double ready = appear != null ? appear.ReadyTime : NetworkManager.ServerTime.Time;
                    pending.Add(new PendingAppear { Item = obj, Id = obj.NetworkObjectId, ReadyTime = ready });
                }
            }

            spawnPoint = AdvanceSpawnPoint(spawnPoint, -spawned, spawnPointCap);
            Debug.Log($"[FieldItemSpawnScheduler] {name} ({category}): SpawnPoint {before:0.###} -> 요청 {requested}개, 빈 위치 {freeCount}곳, 필드 {onField}/{(maxOnField > 0 ? maxOnField.ToString() : "-")}, 소환 {spawned}개, 남은 값 {spawnPoint:0.###}, 다음 울림 {currentDelay:0.#}초 뒤");
        }

        private static void ArmAppear(NetworkObject obj)
        {
            var appear = obj.GetComponent<FieldItemAppear>();
            if (appear != null)
            {
                appear.ArmAppear();
            }
        }

        // 같은 인스턴스를 가리키는 이전 기록을 지운다. NGO는 Despawn된 ID를 120초 뒤 재활용하므로,
        // Pool이 같은 인스턴스를 다른 위치에 다시 꺼냈을 때 ID만으로는 이전 위치가 비었다는 것을 알 수 없다(코드 검토 반영).
        private void ForgetInstance(NetworkObject obj)
        {
            for (int i = 0; i < occupants.Count; i++)
            {
                if (occupants[i] == obj)
                {
                    occupants[i] = null;
                    occupantIds[i] = 0;
                }
            }
            pending.RemoveAll(entry => entry.Item == obj);
        }

        // 등장 연출이 끝난 아이템을 모아 한 번에 알린다.
        private void ProcessPending()
        {
            if (pending.Count == 0)
            {
                return;
            }

            double now = NetworkManager.ServerTime.Time;
            int appeared = 0;
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                PendingAppear entry = pending[i];
                if (entry.Item == null || !entry.Item.IsSpawned || entry.Item.NetworkObjectId != entry.Id)
                {
                    pending.RemoveAt(i); // 그사이 사라졌다
                    continue;
                }
                if (now >= entry.ReadyTime)
                {
                    pending.RemoveAt(i);
                    appeared++;
                }
            }

            if (appeared == 0)
            {
                return;
            }

            int total = CountOnField();
            Debug.Log($"[FieldItemSpawnScheduler] {name} ({category}): 등장 {appeared}개, 필드 총 {total}개");
            ItemsAppearedRpc((byte)category, appeared, total);
        }

        // 이 스케줄러가 놓은 아이템 중 지금 필드에 있는 수 (등장 중인 것 포함)
        private int CountOnField()
        {
            int count = 0;
            for (int i = 0; i < occupants.Count; i++)
            {
                if (!IsFree(i))
                {
                    count++;
                }
            }
            return count;
        }

        [Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Reliable)]
        private void ItemsAppearedRpc(byte itemCategory, int appeared, int total)
        {
            if (GameClient.Instance == null)
            {
                return;
            }
            GameClient.Instance.NotifyFieldItemsAppeared(new FieldItemAppearInfo((FieldItemCategory)itemCategory, appeared, total));
        }

        private bool IsFree(int index)
        {
            NetworkObject obj = occupants[index];
            if (obj == null || !obj.IsSpawned || !obj.gameObject.activeInHierarchy)
            {
                return true; // 주워서 반납되었거나 처음부터 없음
            }

            // Pool에서 다시 꺼내 쓰면 Spawn마다 새 NetworkObjectId를 받는다. 놓을 때의 ID와 다르면 이 위치의 아이템이 아니다.
            return obj.NetworkObjectId != occupantIds[index];
        }

        private GameObject PickCandidate()
        {
            int valid = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                if (candidates[i] != null) valid++;
            }

            if (valid == 0)
            {
                if (!warnedNoCandidates)
                {
                    warnedNoCandidates = true;
                    Debug.LogWarning($"[FieldItemSpawnScheduler] {name} ({category}): 후보 Prefab이 비어 있어 소환하지 않습니다.");
                }
                return null;
            }

            int pick = Random.Range(0, valid);
            for (int i = 0; i < candidates.Count; i++)
            {
                if (candidates[i] == null) continue;
                if (pick == 0) return candidates[i];
                pick--;
            }
            return null;
        }

        /// <summary>
        /// SpawnPoint에 delta를 더하고 cap으로 나눈 나머지를 돌려준다. (더할 때와 뺄 때 모두 사용)
        /// 소수 셋째 자리로 반올림해 float 오차(예: 2.0이 1.9999999로 저장됨)가 정수 판정을 틀리게 하지 않는다.
        /// </summary>
        public static float AdvanceSpawnPoint(float value, float delta, float cap)
        {
            float result = Mathf.Round((value + delta) * 1000f) / 1000f;
            if (cap > 0f)
            {
                result = result % cap;
            }
            if (result < 0f)
            {
                result = 0f;
            }
            return Mathf.Round(result * 1000f) / 1000f;
        }
    }
}
