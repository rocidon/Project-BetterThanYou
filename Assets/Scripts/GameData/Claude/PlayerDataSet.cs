using UnityEngine;

namespace ClaudeScript
{
    // Player 기본 능력치. 모든 머신에 같은 에셋이라 동기화하지 않는다.
    // (리팩토링 3단계, 2026-12-24: SettingTest.DummyPlayerDataSet에서 옮김. 원본 프로토타입과 DummyPlayerData 에셋은 2026-12-24에 삭제했다)
    [CreateAssetMenu(fileName = "PlayerData", menuName = "ClaudeScript/Player DataSet", order = int.MaxValue)]
    public class PlayerDataSet : ScriptableObject
    {
        public int HealthPoint;
        public int MagicalPoint;
        public float MaxSpeed;
        public float JumpForce; // 점프 시 위쪽 속도 (m/s)
    }
}
