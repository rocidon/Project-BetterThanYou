using Unity.Netcode;
using UnityEngine;

namespace ClaudeScript
{
    // 이동 입력을 서버로 전달한다. 오너가 서버(Host)이면 RPC 없이 바로 적용한다.
    // 카메라 yaw는 최신 값만 중요해서 RPC 대신 NetworkVariable로 보낸다 (서버가 캐릭터 회전에 사용).
    public class PlayerMovementNetworkBridge : NetworkBehaviour
    {
        [SerializeField] private PlayerMovement move;
        private ISetSpeedData speedData;
        private bool isInit = false;

        private NetworkVariable<float> lookYaw = new NetworkVariable<float>(
            0f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Owner
            );

        public float LookYaw { get { return lookYaw.Value; } }

        // 카메라 위아래 각도 (투척 조준점, 2026-12-25). yaw와 같은 방식으로 오너가 쓴다
        private NetworkVariable<float> lookPitch = new NetworkVariable<float>(
            0f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Owner
            );

        public float LookPitch { get { return lookPitch.Value; } }

        public void Init(ISetSpeedData data)
        {
            if (data == null)
            {
                Debug.LogWarning($"Client Id : {OwnerClientId}가 SpeedData를 받아오질 못했습니다.");
            }

            speedData = data;
            isInit = true;
        }

        // 오너: 카메라 yaw 전달
        public void SubmitLookYaw(float yaw)
        {
            if (!IsOwner)
            {
                return;
            }

            if (Mathf.Approximately(lookYaw.Value, yaw))
            {
                return;
            }

            lookYaw.Value = yaw;
        }

        // 오너: 카메라 pitch 전달
        public void SubmitLookPitch(float pitch)
        {
            if (!IsOwner || Mathf.Approximately(lookPitch.Value, pitch))
            {
                return;
            }

            lookPitch.Value = pitch;
        }

        // 오너: 점프 요청
        public void RequestJump()
        {
            if (!isInit || !IsOwner)
            {
                return;
            }

            JumpRpc();
        }

        // 오너: 이동 입력 (정면 기준 로컬 방향)
        public void SendMoveInput(Vector3 dir)
        {
            if (!isInit || !IsOwner)
            {
                return;
            }

            if (IsServer)
            {
                speedData.SetDirection(dir); // 입력 값(합성된 방향 전체)으로 바꾼다. 더하면 뗀 키의 방향이 남는다 (2026-12-27)
                return;
            }

            MoveInputRpc(dir);
        }

        // 오너: 이동 입력 끝
        public void SendMoveCancel(Vector3 dir)
        {
            if (!isInit || !IsOwner)
            {
                return;
            }

            if (IsServer)
            {
                StopMove(dir);
                return;
            }

            StopMoveRpc(dir);
        }

        private void StopMove(Vector3 dir)
        {
            speedData.SetDirection(dir);
            speedData.SetSpeed(0.0f);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner, Delivery = RpcDelivery.Reliable)]
        private void MoveInputRpc(Vector3 dir)
        {
            speedData.SetDirection(dir); // 입력 값(합성된 방향 전체)으로 바꾼다. 더하면 뗀 키의 방향이 남는다 (2026-12-27)
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner, Delivery = RpcDelivery.Reliable)]
        private void StopMoveRpc(Vector3 dir)
        {
            StopMove(dir);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner, Delivery = RpcDelivery.Reliable)]
        private void JumpRpc()
        {
            move.JumpEvent();
        }
    }
}
