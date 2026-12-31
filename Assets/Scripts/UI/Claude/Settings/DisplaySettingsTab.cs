using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ClaudeScript
{
    /// <summary>
    /// 설정 창 DISPLAY 탭. 해상도와 화면 모드를 &lt; &gt;로 고르고 APPLY로 적용한다(Screen.SetResolution).
    /// 해상도가 바뀌어 달라지는 것은 UI뿐이라 UI 쪽에서 직접 적용한다(사용자 결정). 에디터 Game 뷰에서는 바뀌지 않고 빌드에서만 바뀐다.
    /// </summary>
    public class DisplaySettingsTab : MonoBehaviour, ISettingsTab
    {
        [SerializeField] private TMP_Text resolutionText;
        [SerializeField] private Button resolutionPrevButton;
        [SerializeField] private Button resolutionNextButton;
        [SerializeField] private TMP_Text screenModeText;
        [SerializeField] private Button screenModePrevButton;
        [SerializeField] private Button screenModeNextButton;
        [SerializeField] private Button applyButton;

        private static readonly FullScreenMode[] Modes = { FullScreenMode.FullScreenWindow, FullScreenMode.Windowed };
        private static readonly string[] ModeNames = { "FULLSCREEN", "WINDOWED" };

        private readonly List<Vector2Int> resolutions = new List<Vector2Int>();
        private int resolutionIndex;
        private int modeIndex;

        private void Awake()
        {
            if (resolutionPrevButton != null) resolutionPrevButton.onClick.AddListener(() => StepResolution(-1));
            if (resolutionNextButton != null) resolutionNextButton.onClick.AddListener(() => StepResolution(1));
            if (screenModePrevButton != null) screenModePrevButton.onClick.AddListener(() => StepMode(-1));
            if (screenModeNextButton != null) screenModeNextButton.onClick.AddListener(() => StepMode(1));
            if (applyButton != null) applyButton.onClick.AddListener(Apply);
        }

        public bool IsCapturingInput { get { return false; } }

        public void DiscardChanges() { }

        public void Refresh()
        {
            BuildResolutionList();
            resolutionIndex = FindResolution(Screen.width, Screen.height);
            modeIndex = Screen.fullScreenMode == FullScreenMode.Windowed ? 1 : 0;
            UpdateTexts();
        }

        public void ResetToDefault()
        {
            // 기본값: 모니터 해상도 + 전체 화면. 적용은 APPLY로 한다.
            BuildResolutionList();
            var native = Screen.currentResolution;
            resolutionIndex = FindResolution(native.width, native.height);
            modeIndex = 0;
            UpdateTexts();
        }

        private void BuildResolutionList()
        {
            resolutions.Clear();
            foreach (var r in Screen.resolutions)
            {
                var size = new Vector2Int(r.width, r.height);
                if (!resolutions.Contains(size)) resolutions.Add(size);
            }
            var current = new Vector2Int(Screen.width, Screen.height);
            if (!resolutions.Contains(current)) resolutions.Add(current);
            resolutions.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        }

        private int FindResolution(int width, int height)
        {
            int index = resolutions.IndexOf(new Vector2Int(width, height));
            return index >= 0 ? index : resolutions.Count - 1;
        }

        private void StepResolution(int step)
        {
            if (resolutions.Count == 0) return;
            resolutionIndex = (resolutionIndex + step + resolutions.Count) % resolutions.Count;
            UpdateTexts();
        }

        private void StepMode(int step)
        {
            modeIndex = (modeIndex + step + Modes.Length) % Modes.Length;
            UpdateTexts();
        }

        private void UpdateTexts()
        {
            if (resolutionText != null && resolutions.Count > 0)
            {
                var r = resolutions[resolutionIndex];
                resolutionText.text = r.x + " x " + r.y;
            }
            if (screenModeText != null) screenModeText.text = ModeNames[modeIndex];
        }

        private void Apply()
        {
            if (resolutions.Count == 0) return;
            var r = resolutions[resolutionIndex];
            Screen.SetResolution(r.x, r.y, Modes[modeIndex]);
        }

        private void OnDestroy()
        {
            if (resolutionPrevButton != null) resolutionPrevButton.onClick.RemoveAllListeners();
            if (resolutionNextButton != null) resolutionNextButton.onClick.RemoveAllListeners();
            if (screenModePrevButton != null) screenModePrevButton.onClick.RemoveAllListeners();
            if (screenModeNextButton != null) screenModeNextButton.onClick.RemoveAllListeners();
            if (applyButton != null) applyButton.onClick.RemoveListener(Apply);
        }
    }
}
