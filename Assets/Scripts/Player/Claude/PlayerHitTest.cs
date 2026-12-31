using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ClaudeScript
{
    // 테스트 전용. Virtual Player 없이 혼자서 피격 반응을 확인하려고 만든 스크립트이다.
    // 확인이 끝나면 이 컴포넌트와 입력 에셋의 TestHit 액션을 함께 지운다.
    // 오너가 TestHit(H)를 누르면 서버가 내 Player에게 정면에서 맞은 것처럼 피해와 피격 반응을 적용한다.
    // 실제 피격과 같은 처리(경직 = 무적, Hit Trigger, 공격 취소, 넉백, 사망)를 거치며, 부위 판정만 건너뛴다.
    // 에디터에서만 동작한다 (#if UNITY_EDITOR, 2026-12-29 사용자 결정). 컴포넌트와 RPC는 빌드에도 남아 있지만 아무 일도 하지 않는다.
    public class PlayerHitTest : PlayerInputBase
    {
        [SerializeField] private InputActionReference testHitInputAction;
        [SerializeField] private Player player;
        [SerializeField] private float testDamage = 10f;

        private InputAction testHitAction;

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            if (!IsOwner)
            {
                return;
            }

#if UNITY_EDITOR // H 피격 테스트는 에디터에서만 (2026-12-29). 빌드에서는 입력을 받지 않는다
            SetInstanceAction(ref testHitAction, testHitInputAction);
            if (testHitAction != null)
            {
                testHitAction.performed += OnTestHit;
            }
#endif
        }

        public override void OnNetworkDespawn()
        {
            if (testHitAction != null)
            {
                testHitAction.performed -= OnTestHit;
            }

            base.OnNetworkDespawn();
        }

        private void OnTestHit(InputAction.CallbackContext context)
        {
            TestHitRpc();
        }

        [Rpc(
            SendTo.Server,
            InvokePermission = RpcInvokePermission.Owner,
            Delivery = RpcDelivery.Reliable
            )]
        private void TestHitRpc()
        {
#if UNITY_EDITOR // 빌드 서버는 요청이 와도 무시한다. RPC 자체는 두 빌드의 RPC 목록이 같도록 남긴다
            player.TestHit(testDamage);
#endif
        }
    }
}
