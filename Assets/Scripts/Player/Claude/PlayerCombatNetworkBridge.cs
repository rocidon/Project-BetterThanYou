using Unity.Netcode;
using UnityEngine;

namespace ClaudeScript
{
    public class PlayerCombatNetworkBridge : NetworkBehaviour
    {
        private PlayerCombat playerCombat;
        public void Initialize(PlayerCombat combat)
        {
            playerCombat = combat;
        }

        public void RequestAttack()
        {
            if(!IsOwner)
            {
                return;
            }

            AttackRpc();
        }

        [Rpc(
            SendTo.Server,
            InvokePermission = RpcInvokePermission.Owner,
            Delivery = RpcDelivery.Reliable
            )]
        private void AttackRpc()
        {
            playerCombat.AttackEvent();
        }

        // Right click: special attack request
        public void RequestSpecialAttack()
        {
            if (!IsOwner)
            {
                return;
            }

            SpecialAttackRpc();
        }

        [Rpc(
            SendTo.Server,
            InvokePermission = RpcInvokePermission.Owner,
            Delivery = RpcDelivery.Reliable
            )]
        private void SpecialAttackRpc()
        {
            playerCombat.SpecialAttackEvent();
        }

        // R: reload request (throw weapons)
        public void RequestReload()
        {
            if (!IsOwner)
            {
                return;
            }

            ReloadRpc();
        }

        [Rpc(
            SendTo.Server,
            InvokePermission = RpcInvokePermission.Owner,
            Delivery = RpcDelivery.Reliable
            )]
        private void ReloadRpc()
        {
            playerCombat.ReloadEvent();
        }
    }
}

