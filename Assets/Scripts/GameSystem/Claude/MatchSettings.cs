using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// Room에서 정한 매치 설정을 Field까지 들고 가는 곳 (서버, 2026-12-29, GameMatchRuler.md "라운드").
    /// Room의 RoomSession이 Enter 때 넣고, Field의 GameMatchRuler가 Spawn 때 읽는다. Scene이 바뀌어도 남는다.
    /// 방을 새로 만들 때(Title) Clear한다. Room의 맵·색 선택도 여기 남겨 Room으로 돌아왔을 때 그대로 보여 준다.
    /// </summary>
    public static class MatchSettings
    {
        public const int DefaultBestOf = 3;

        /// <summary>판 수(1, 3, 5). 이 판 수의 과반을 먼저 이기면 매치 승리.</summary>
        public static int BestOf { get; set; } = DefaultBestOf;

        // Room 값 보관 (Field에서 Room으로 돌아왔을 때 이전 선택을 그대로 보여 준다)
        /// <summary>Room에서 고른 맵 번호(FieldMapList).</summary>
        public static int MapIndex { get; set; }
        /// <summary>Room에서 고른 Host / Guest 캐릭터 색 번호(PlayerColorPalette). 기본 0, 1.</summary>
        public static int HostColor { get; set; } = 0;
        public static int GuestColor { get; set; } = 1;

        public static bool IsValidBestOf(int value)
        {
            return value == 1 || value == 3 || value == 5;
        }

        public static void Clear()
        {
            BestOf = DefaultBestOf;
            MapIndex = 0;
            HostColor = 0;
            GuestColor = 1;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Clear();
        }
    }
}
