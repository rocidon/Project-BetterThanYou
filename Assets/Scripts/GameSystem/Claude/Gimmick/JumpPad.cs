using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// 점프대 (2026-12-30, claude/FieldGimmickRequest.md). 점프대 트리거에 붙이고 착지 지점(LandingTarget)을 넣는다.
    /// 서버: 밟은 Player를 착지 지점에 떨어지는 포물선(정점 apexHeight)의 시작 속도로 PlayerMovement.Launch 한다.
    ///   비행은 Player 쪽이 맡는다(중력은 물리, 착지할 때까지 이동 입력 무시, 맞거나 몸 이동 공중 공격을 쓰면 끊김). claude/JumpPadPlayerSync.md
    /// 모든 화면: 밟는 순간 발사음(launchSound)을 각 화면에서 낸다(Rpc 없음).
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class JumpPad : MonoBehaviour
    {
        [SerializeField] private Transform landingTarget;
        [Tooltip("출발 높이에서 정점까지의 높이(m)")]
        [SerializeField] private float apexHeight = 6f;
        [Tooltip("같은 Player가 다시 발동되기까지의 시간(초)")]
        [SerializeField] private float cooldown = 1f;
        [Tooltip("발사음. 비어 있으면 소리 없음")]
        [SerializeField] private SoundCue launchSound;

        private readonly Dictionary<int, float> nextTimeOf = new Dictionary<int, float>();

        private void Reset()
        {
            var col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
            if (landingTarget == null) landingTarget = transform.Find("LandingTarget");
        }

        private void OnTriggerEnter(Collider other)
        {
            var networkManager = NetworkManager.Singleton;
            if (networkManager == null || !networkManager.IsListening || landingTarget == null)
            {
                return;
            }

            var player = other.GetComponentInParent<IMatchPlayer>();
            var playerComponent = player as Component;
            if (playerComponent == null || !player.IsSpawned)
            {
                return;
            }

            // 카운트다운·결과 화면처럼 움직임이 잠긴 동안은 발동하지 않는다
            var ruler = GameMatchRuler.Instance;
            if (ruler != null && ruler.IsActionLocked)
            {
                return;
            }

            int key = playerComponent.GetInstanceID();
            float next;
            if (nextTimeOf.TryGetValue(key, out next) && Time.time < next)
            {
                return;
            }
            nextTimeOf[key] = Time.time + cooldown;

            if (networkManager.IsServer)
            {
                var movement = playerComponent.GetComponentInChildren<PlayerMovement>();
                var body = playerComponent.GetComponent<Rigidbody>();
                if (movement == null || body == null)
                {
                    Debug.LogWarning($"[JumpPad] Client {player.OwnerClientId}의 PlayerMovement/Rigidbody를 찾지 못했습니다.");
                    return;
                }

                float flightTime;
                Vector3 velocity = ComputeLaunchVelocity(body.position, out flightTime);
                if (!movement.Launch(velocity))
                {
                    return; // 경직·사망 등 움직일 수 없는 상태라 날리지 않았다
                }
                Debug.Log($"[JumpPad] Client {player.OwnerClientId} 발사 → {landingTarget.position} ({flightTime:0.00}초)");
            }

            if (networkManager.IsClient)
            {
                var sm = SoundManager.Instance;
                if (sm != null) sm.PlaySfxAt(launchSound, transform.position);
            }
        }

        // 착지 지점에 떨어지는 시작 속도. 물리 중력 기준. vy = √(2gh), t = vy/g + √(2(h + 높이차)/g), 수평 = 거리 / t
        private Vector3 ComputeLaunchVelocity(Vector3 start, out float flightTime)
        {
            float g = Mathf.Max(0.01f, -Physics.gravity.y);
            Vector3 target = landingTarget.position;
            float h = Mathf.Max(0.1f, apexHeight);
            float drop = Mathf.Max(0f, h + (start.y - target.y));
            float vy0 = Mathf.Sqrt(2f * g * h);
            flightTime = vy0 / g + Mathf.Sqrt(2f * drop / g);
            Vector3 horizontal = target - start;
            horizontal.y = 0f;
            horizontal /= flightTime;
            return new Vector3(horizontal.x, vy0, horizontal.z);
        }
    }
}
