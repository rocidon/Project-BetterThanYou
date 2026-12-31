using Unity.Netcode;
using UnityEngine;

namespace ClaudeScript
{
    // 상호작용 요청을 서버로 전달하는 Bridge. 네트워크 전달은 Bridge가 맡는 기존 책임 분리를 따른다.
    public class InteractionNetworkBridge : NetworkBehaviour
    {
        private PlayerInteraction playerInteraction;

        public void Initialize(PlayerInteraction interaction)
        {
            playerInteraction = interaction;
        }

        public void RequestInteract(NetworkObject target)
        {
            if (!IsOwner || target == null)
            {
                return;
            }

            RequestInteractRpc(new NetworkObjectReference(target));
        }

        [Rpc(
            SendTo.Server,
            InvokePermission = RpcInvokePermission.Owner,
            Delivery = RpcDelivery.Reliable
            )]
        private void RequestInteractRpc(NetworkObjectReference targetReference)
        {
            if (playerInteraction == null)
            {
                return;
            }

            // 이미 디스폰된 대상
            if (!targetReference.TryGet(out NetworkObject target))
            {
                return;
            }

            playerInteraction.ServerTryInteract(target);
        }
    }
}
