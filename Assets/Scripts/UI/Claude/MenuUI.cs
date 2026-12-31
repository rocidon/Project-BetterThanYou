using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ClaudeScript
{
    /// <summary>
    /// 게임 내 메뉴. ESC로 열고 닫으며, 버튼이 눌렸다는 신호만 이벤트로 알린다.
    /// 실제 동작(매치 나가기, 게임 종료, 커서 해제, 입력 차단)은 각 담당이 이벤트를 구독해 처리한다(UISystem.md "데이터 연결 인계").
    /// SETTINGS를 누르면 메뉴 상자를 숨기고 설정 창(SettingsPanelUI)을 연다. 설정 창이 열려 있을 때 ESC는 메뉴로 돌아간다.
    /// </summary>
    public class MenuUI : MonoBehaviour
    {
        [Header("UI")]
        [SerializeField] private GameObject visualRoot;     // 켜고 끄는 단위. 이 컴포넌트가 붙은 오브젝트는 켜 둔다
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button leaveMatchButton;
        [SerializeField] private Button quitGameButton;

        [Header("Settings")]
        [SerializeField] private SettingsPanelUI settingsPanel;
        [SerializeField] private GameObject[] hideWhileSettings; // 설정 창이 열린 동안 숨길 메뉴 요소(MENU 글자, 메뉴 상자)

        [Header("Sound (claude/UISoundRequest.md)")]
        [SerializeField] private SoundCue openSound;   // ESC로 메뉴를 열 때
        [SerializeField] private SoundCue closeSound;  // 메뉴를 닫을 때 (설정 창이 함께 닫히면 설정 창의 닫기 소리만)

        /// <summary>메뉴가 열려 있는지. 설정 창이 열려 있어도 메뉴는 열린 상태이다.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>열림(true) / 닫힘(false)이 바뀔 때. 커서·시점(카메라 담당), 입력 차단(Player 담당)이 구독한다.</summary>
        public event Action<bool> OpenStateChanged;

        /// <summary>Leave Match 버튼. 입장 담당이 구독해 LeaveToTitle()을 호출한다.</summary>
        public event Action LeaveRequested;

        /// <summary>Quit Game 버튼. 입장 담당이 구독해 QuitGame()을 호출한다.</summary>
        public event Action QuitRequested;

        private void Awake()
        {
            if (settingsButton != null) settingsButton.onClick.AddListener(OpenSettings);
            if (leaveMatchButton != null) leaveMatchButton.onClick.AddListener(HandleLeave);
            if (quitGameButton != null) quitGameButton.onClick.AddListener(HandleQuit);
            if (settingsPanel != null) settingsPanel.Closed += HandleSettingsClosed;
            ApplyVisible(false);
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame) return;
            if (settingsPanel != null && settingsPanel.IsCapturingInput) return; // 키 변경 대기 중의 ESC는 취소에 쓴다

            if (settingsPanel != null && settingsPanel.IsOpen)
                settingsPanel.Close();   // 설정 창 → 메뉴로 돌아감
            else
                Toggle();
        }

        public void Open() { SetOpen(true); }
        public void Close() { SetOpen(false); }
        public void Toggle() { SetOpen(!IsOpen); }

        private void SetOpen(bool open)
        {
            if (IsOpen == open) return;
            bool settingsWasOpen = settingsPanel != null && settingsPanel.IsOpen;
            if (!open && settingsWasOpen)
                settingsPanel.Close();
            ApplyVisible(open);
            if (open) UIClickSound.Play(openSound);
            else if (!settingsWasOpen) UIClickSound.Play(closeSound);
            OpenStateChanged?.Invoke(open);
        }

        private void ApplyVisible(bool open)
        {
            IsOpen = open;
            if (visualRoot != null) visualRoot.SetActive(open);
        }

        private void OpenSettings()
        {
            if (settingsPanel == null) return;
            SetMenuContentVisible(false);
            settingsPanel.Open();
        }

        private void HandleSettingsClosed()
        {
            SetMenuContentVisible(true);
        }

        private void SetMenuContentVisible(bool visible)
        {
            if (hideWhileSettings == null) return;
            foreach (var go in hideWhileSettings)
                if (go != null) go.SetActive(visible);
        }

        private void HandleLeave()
        {
            if (LeaveRequested == null)
            {
                Debug.Log("[Menu] Leave Match pressed. No handler connected yet.");
                return;
            }
            LeaveRequested.Invoke();
        }

        private void HandleQuit()
        {
            if (QuitRequested == null)
            {
                Debug.Log("[Menu] Quit Game pressed. No handler connected yet.");
                return;
            }
            QuitRequested.Invoke();
        }

        private void OnDestroy()
        {
            if (settingsButton != null) settingsButton.onClick.RemoveListener(OpenSettings);
            if (leaveMatchButton != null) leaveMatchButton.onClick.RemoveListener(HandleLeave);
            if (quitGameButton != null) quitGameButton.onClick.RemoveListener(HandleQuit);
            if (settingsPanel != null) settingsPanel.Closed -= HandleSettingsClosed;
        }
    }
}
