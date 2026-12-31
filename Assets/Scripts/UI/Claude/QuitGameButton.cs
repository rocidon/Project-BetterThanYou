using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// Title 화면의 게임 종료 버튼. 버튼 onClick에서 Quit()을 연결한다.
    /// 빌드에서는 Application.Quit, 에디터에서는 Play 모드를 멈춘다.
    /// </summary>
    public class QuitGameButton : MonoBehaviour
    {
        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
