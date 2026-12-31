using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ClaudeScript
{
    /// <summary>설정 창의 탭 하나. 설정 창이 탭을 보여 줄 때와 RESET을 누를 때 부른다.</summary>
    public interface ISettingsTab
    {
        /// <summary>현재 값으로 화면을 다시 그린다.</summary>
        void Refresh();

        /// <summary>이 탭의 값을 기본값으로 되돌린다.</summary>
        void ResetToDefault();

        /// <summary>키 입력을 받는 중인지(키 변경 대기). 이 동안 ESC는 설정 창·메뉴를 닫지 않는다.</summary>
        bool IsCapturingInput { get; }

        /// <summary>APPLY하지 않은 변경을 버린다. 설정 창을 닫을 때 부른다.</summary>
        void DiscardChanges();
    }

    /// <summary>
    /// 설정 창. 열기·닫기, 탭 전환(선택된 탭을 세로 틀로 감쌈), RESET, BACK/X를 맡는다.
    /// 값의 저장과 적용은 각 탭(DisplaySettingsTab, SoundSettingsTab, ControlsSettingsTab)이 한다.
    /// 게임 중에는 MenuUI가 열고 닫으며, Title에서는 설정 버튼(Inspector 클릭 연결)이 Open을 부른다.
    /// </summary>
    public class SettingsPanelUI : MonoBehaviour
    {
        [Serializable]
        private class Tab
        {
            public Button button;
            public TMP_Text label;
            public GameObject frame;   // 선택됐을 때 켜는 좌우 세로 틀
            public GameObject page;    // 탭 내용. ISettingsTab 컴포넌트가 붙어 있다
        }

        [Header("UI")]
        [SerializeField] private GameObject visualRoot;   // 켜고 끄는 단위. 이 컴포넌트가 붙은 오브젝트는 켜 둔다
        [SerializeField] private Tab[] tabs;
        [SerializeField] private Button resetButton;
        [SerializeField] private Button backButton;
        [SerializeField] private Button closeButton;

        [Header("Tab Colors")]
        [SerializeField] private Color selectedTabColor = Color.white;
        [SerializeField] private Color normalTabColor = new Color(0.62f, 0.72f, 0.8f, 0.7f);

        [Header("Escape")]
        [Tooltip("ESC로 닫는다. 게임 중에는 MenuUI가 ESC를 처리하므로 끈다(Title에서만 켬).")]
        [SerializeField] private bool closeOnEscape;

        [Header("Sound (claude/UISoundRequest.md)")]
        [SerializeField] private SoundCue openSound;   // 창을 열 때 (여는 버튼에는 클릭 소리를 붙이지 않는다)
        [SerializeField] private SoundCue closeSound;  // BACK, X, ESC로 닫을 때

        private int currentTab;

        /// <summary>설정 창이 열려 있는지.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>지금 탭이 키 입력을 받는 중인지. MenuUI가 ESC를 처리하기 전에 확인한다.</summary>
        public bool IsCapturingInput
        {
            get
            {
                if (!IsOpen) return false;
                var tab = CurrentTab();
                return tab != null && tab.IsCapturingInput;
            }
        }

        /// <summary>설정 창이 닫힐 때. MenuUI가 메뉴 상자를 다시 보여 준다.</summary>
        public event Action Closed;

        private void Awake()
        {
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                if (tabs[i].button != null) tabs[i].button.onClick.AddListener(() => SelectTab(index));
            }
            if (resetButton != null) resetButton.onClick.AddListener(HandleReset);
            if (backButton != null) backButton.onClick.AddListener(Close);
            if (closeButton != null) closeButton.onClick.AddListener(Close);
            if (visualRoot != null) visualRoot.SetActive(false);
            IsOpen = false;
        }

        private void Update()
        {
            if (!closeOnEscape || !IsOpen || IsCapturingInput) return;
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                Close();
        }

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            if (visualRoot != null) visualRoot.SetActive(true);
            SelectTab(currentTab);
            UIClickSound.Play(openSound);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            if (visualRoot != null) visualRoot.SetActive(false);
            foreach (var t in tabs)
            {
                var settingsTab = t.page != null ? t.page.GetComponent<ISettingsTab>() : null;
                if (settingsTab != null) settingsTab.DiscardChanges();
            }
            GameSettings.Save();
            UIClickSound.Play(closeSound);
            if (Closed != null) Closed();
        }

        public void SelectTab(int index)
        {
            if (tabs == null || tabs.Length == 0) return;
            currentTab = Mathf.Clamp(index, 0, tabs.Length - 1);
            for (int i = 0; i < tabs.Length; i++)
            {
                bool selected = i == currentTab;
                if (tabs[i].label != null) tabs[i].label.color = selected ? selectedTabColor : normalTabColor;
                if (tabs[i].frame != null) tabs[i].frame.SetActive(selected);
                if (tabs[i].page != null) tabs[i].page.SetActive(selected);
            }
            var tab = CurrentTab();
            if (tab != null) tab.Refresh();
        }

        private void HandleReset()
        {
            var tab = CurrentTab();
            if (tab != null) tab.ResetToDefault();
        }

        private ISettingsTab CurrentTab()
        {
            var page = tabs[currentTab].page;
            return page != null ? page.GetComponent<ISettingsTab>() : null;
        }

        private void OnDestroy()
        {
            if (resetButton != null) resetButton.onClick.RemoveListener(HandleReset);
            if (backButton != null) backButton.onClick.RemoveListener(Close);
            if (closeButton != null) closeButton.onClick.RemoveListener(Close);
            if (tabs == null) return;
            foreach (var tab in tabs)
                if (tab.button != null) tab.button.onClick.RemoveAllListeners();
        }
    }
}
