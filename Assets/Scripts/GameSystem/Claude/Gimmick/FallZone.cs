using Unity.Netcode;
using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// 낙사 구역 (2026-12-30, claude/FieldGimmickRequest.md). 필드의 DeadZone 트리거에 붙인다.
    /// 서버에서 Player가 닿으면 GameMatchRuler.ReportFall을 부른다(라운드 중이면 그 라운드 패배, 언제나 스폰 위치로 복귀).
    /// Player가 아닌 것(투사체, Pickup)은 무시한다. 다른 낙사 맵에도 트리거에 붙이기만 하면 된다.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class FallZone : MonoBehaviour
    {
        private void Reset()
        {
            var col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            var networkManager = NetworkManager.Singleton;
            if (networkManager == null || !networkManager.IsServer)
            {
                return;
            }

            var player = other.GetComponentInParent<IMatchPlayer>();
            if (player == null || !player.IsSpawned)
            {
                return;
            }

            var ruler = GameMatchRuler.Instance;
            if (ruler == null)
            {
                Debug.LogWarning($"[FallZone] GameMatchRuler가 없어 Client {player.OwnerClientId}의 낙사를 처리하지 않습니다.");
                return;
            }
            ruler.ReportFall(player);
        }
    }
}
