using UnityEngine;
using UnityEngine.UI;

namespace ClaudeScript
{
    /// <summary>
    /// 화면 중앙의 조준점. 표시와 숨김만 담당한다.
    /// 로컬 Player가 등록되면 UIManager가 Show를 호출한다.
    /// GameObject는 켜 둔 채 Image만 켜고 끈다.
    /// </summary>
    public class CrosshairUI : MonoBehaviour
    {
        [SerializeField] private Image crosshairImage;

        private void Awake()
        {
            Hide();
        }

        public void Show()
        {
            crosshairImage.enabled = true;
        }

        public void Hide()
        {
            crosshairImage.enabled = false;
        }
    }
}
