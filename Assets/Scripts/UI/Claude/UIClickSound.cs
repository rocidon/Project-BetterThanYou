using UnityEngine;
using UnityEngine.UI;

namespace ClaudeScript
{
    /// <summary>
    /// 버튼을 누르면 클릭 소리를 낸다 (claude/UISoundRequest.md). 같은 오브젝트의 Button.onClick에 붙는다.
    /// 막힌(interactable false) 버튼은 onClick이 오지 않아 소리도 나지 않는다.
    /// 칸·창을 여닫는 버튼에는 붙이지 않는다. 그 버튼은 여닫는 쪽 스크립트가 열기·닫기 소리를 낸다.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class UIClickSound : MonoBehaviour
    {
        [SerializeField] private SoundCue sound;

        private Button button;

        private void Awake()
        {
            button = GetComponent<Button>();
            button.onClick.AddListener(OnClick);
        }

        private void OnDestroy()
        {
            if (button != null) button.onClick.RemoveListener(OnClick);
        }

        private void OnClick()
        {
            Play(sound);
        }

        /// <summary>UI 소리 하나를 낸다. 칸이 비었거나 SoundManager가 없으면 아무 일도 없다.</summary>
        public static void Play(SoundCue cue)
        {
            if (cue == null) return;
            var sm = SoundManager.Instance;
            if (sm != null) sm.PlaySfx(cue);
        }
    }
}
