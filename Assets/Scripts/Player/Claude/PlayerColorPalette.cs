using UnityEngine;

namespace ClaudeScript
{
    // Player 몸 색 표 (번호 → 색). Room 색 고르기(UI)와 Field의 Player 몸 색(PlayerBodyColor)이 같은 표를 쓴다 (2026-12-29).
    // 번호만 네트워크로 동기화하고, 색 값은 각 화면이 이 에셋에서 읽는다.
    [CreateAssetMenu(menuName = "ClaudeScript/Player Color Palette", fileName = "PlayerColorPalette")]
    public class PlayerColorPalette : ScriptableObject
    {
        [SerializeField] private Color[] colors = new Color[]
        {
            new Color(0.35f, 0.9f, 1f),   // 0 청록
            new Color(1f, 0.54f, 0.24f),  // 1 주황
            new Color(0.61f, 1f, 0.34f),  // 2 연두
            new Color(0.85f, 0.45f, 1f)   // 3 보라
        };

        public int Count { get { return colors != null ? colors.Length : 0; } }

        public bool IsValidIndex(int index)
        {
            return index >= 0 && index < Count;
        }

        // 범위 밖이면 false (색을 바꾸지 않는다)
        public bool TryGetColor(int index, out Color color)
        {
            if (!IsValidIndex(index))
            {
                color = Color.white;
                return false;
            }

            color = colors[index];
            return true;
        }
    }
}
