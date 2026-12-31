using Unity.Netcode;
using UnityEngine;

namespace ClaudeScript
{
    // GameMatchRuler가 매치 참가 Player에게 쓰는 것만 모은 인터페이스 (2026-12-23, Player 리팩토링 1단계)
    // ClaudeScript.Player가 구현한다. (리팩토링 중에는 원본 프로토타입도 구현했으며, 원본은 2026-12-24에 삭제했다)
    // Ruler가 Player 구체 클래스에 묶이지 않게 해, Player를 교체해도 Ruler를 다시 고치지 않아도 된다.
    public interface IMatchPlayer
    {
        ulong OwnerClientId { get; }
        bool IsSpawned { get; }
        GameObject gameObject { get; } // 무기 Holder 등 하위 컴포넌트를 찾을 때 (Component가 구현)
        float HealthPoint { get; } // 시간 종료 판정용 현재 HP (2026-12-26, Player에 이미 있는 공개 속성)
        void RegisterHealthChanged(NetworkVariable<float>.OnValueChangedDelegate eventHandler);
        void ResetRuntimeData();
    }
}
