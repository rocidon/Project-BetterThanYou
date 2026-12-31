using Unity.Netcode;
using UnityEngine;

namespace ClaudeScript
{
    // 상호작용 대상이 구현하는 인터페이스.
    // 주체(PlayerInteraction)가 대상을 찾아 활성화(Focus)를 전달하고, 실제 상호작용은 서버에서 Interact로 처리한다.
    public interface IInteractable
    {
        // 상호작용 안내 문구 (예: "무기 줍기")
        string InteractionText { get; }

        // 거리와 각도를 재는 기준 위치
        Transform InteractionPoint { get; }

        // 지금 상호작용할 수 있는지. 서버 검증과 오너의 대상 선택에 사용한다.
        bool CanInteract(NetworkObject interactor);

        // 실제 상호작용. 서버에서만 호출된다.
        void Interact(NetworkObject interactor);

        // 활성화 표시. 오너 클라이언트에서만 호출되며 게임 상태를 바꾸지 않는다.
        void OnFocusEnter();
        void OnFocusExit();
    }
}
