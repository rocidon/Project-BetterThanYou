using Unity.Netcode;
using UnityEngine;

namespace ClaudeScript
{
    // Player의 실행 중 데이터(속도, 방향, HP, MP)를 읽고 쓰는 인터페이스. Player가 구현해 하위 컴포넌트와 UI에 넘긴다.
    // (리팩토링 3단계, 2026-12-24: SettingTest의 IReadOnlyRunTimeDataDummyPlayer.cs에서 옮김. 원본 프로토타입은 2026-12-24에 삭제했다)

    // 이동 데이터 읽기 (PlayerMovement)
    public interface IReadOnlyRuntimeSpeedData
    {
        float Speed { get; }
        Vector3 Direction { get; }
        float JumpForce { get; } // DataSet 값. 점프 시 위쪽 속도
    }

    // 능력치 읽기 (UI: HP Bar)
    public interface IReadOnlyRuntimeStatsData
    {
        float HealthPoint { get; }
        float MaxHealthPoint { get; } // DataSet 값. HP Bar 최대값
        float MagicalPoint { get; }

        void RegisterHealthChanged(NetworkVariable<float>.OnValueChangedDelegate eventHandler);
    }

    public interface IReadOnlyRuntimeData : IReadOnlyRuntimeSpeedData, IReadOnlyRuntimeStatsData
    {
    }

    // 이동 데이터 쓰기 (서버, Movement와 MovementNetworkBridge)
    public interface ISetSpeedData
    {
        void SetSpeed(float speed);
        void SetAccelerator(float accel);
        void SetSpeedToMax(); // 최대 이동 속도로 바로 (고정 속도 이동, 2026-12-28)
        void SetDirection(Vector3 direction);
        void AddDirection(Vector3 direction);
    }

    // 능력치 쓰기 (서버, HurtBox의 피해 적용)
    public interface ISetStatsData : ISetSpeedData
    {
        void SetHealth(float value);
        void SetMagical(float value);
    }

    public interface IRuntimeData : IReadOnlyRuntimeData, ISetStatsData
    {
    }
}
