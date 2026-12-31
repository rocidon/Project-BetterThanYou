using System.Collections.Generic;

namespace ClaudeScript
{
    // Room에서 고른 색 번호를 Field까지 들고 가는 곳 (서버, 2026-12-29).
    // Room의 RoomSession은 Field로 넘어가면 사라지므로, 입장 담당이 Enter 때 Set으로 접속자별 번호를 넣는다.
    // Field의 PlayerBodyColor가 Player Spawn 때 TryGet으로 읽는다. 값이 없으면 기본 번호(Host 0, Client 1)를 쓴다.
    // Scene이 바뀌어도 남는 정적 값이다. 방을 새로 만들 때 Clear한다.
    public static class PlayerColorSelection
    {
        private static readonly Dictionary<ulong, int> indices = new Dictionary<ulong, int>();

        public static void Set(ulong clientId, int colorIndex)
        {
            indices[clientId] = colorIndex;
        }

        public static bool TryGet(ulong clientId, out int colorIndex)
        {
            return indices.TryGetValue(clientId, out colorIndex);
        }

        public static void Remove(ulong clientId)
        {
            indices.Remove(clientId);
        }

        public static void Clear()
        {
            indices.Clear();
        }
    }
}
