using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ClaudeScript
{
    // 오너 전용. 게임 내 메뉴(MenuUI)가 열려 있는 동안 Player의 게임 입력을 막는다.
    // - 열림: PlayerInput을 꺼서 이동(진행 중인 입력은 취소되어 멈춘다), 공격, 점프, 상호작용, 시점 입력을 막는다. 커서는 카메라가 푼다.
    // - 닫힘: 입력을 다시 켜고 커서를 다시 잠근다.
    // 메뉴는 로컬 화면에만 있어 서버는 메뉴 상태를 모른다. 그래서 오너의 입력 쪽에서 막는다.
    // 메뉴가 없는 Scene(지금은 ProtoField)에서는 아무것도 하지 않는다.
    // 결과 화면 (2026-12-29, claude/ResultScreenCursorRequest.md): 매치 결과 화면(MatchResultScreenUI)이 열려 있는 동안 커서를 풀고 시점 입력을 멈춘다.
    //   이동·점프·회전·상호작용은 매치 담당의 잠금(GameMatchRuler.IsActionLocked, MatchOver)이 서버에서 막으므로 입력은 끄지 않는다.
    //   커서는 "메뉴 열림 또는 결과 화면 열림"일 때 풀고, 둘 다 닫혀야 다시 잠근다.
    // 키 설정 (2026-12-27, claude/KeyRebindProposal.md A안): 설정 창이 저장한 바뀐 키(GameSettings.KeyBindingOverrides, JSON)를
    // 스폰할 때와 값이 바뀔 때 이 Player의 입력(PlayerInput.actions)에 불러온다. 메뉴가 열려 입력이 꺼진 동안 바뀌므로 닫으면 새 키로 동작한다.
    public class PlayerMenuInputBlocker : NetworkBehaviour
    {
        [SerializeField] private PlayerInput playerInput;
        [SerializeField] private PlayerCameraController cameraController;

        private MenuUI menu;
        private MatchResultScreenUI resultScreen;
        private bool isMenuOpen;
        private bool isResultOpen;
        private string appliedBindings; // 마지막으로 불러온 키 설정 JSON

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (!IsOwner)
            {
                return;
            }

            ApplyKeyBindings();
            GameSettings.Changed += ApplyKeyBindings;

            // 결과 화면도 Scene의 UI에 하나 있다 (2026-12-29). 메뉴와 같은 방식으로 찾는다
            resultScreen = FindAnyObjectByType<MatchResultScreenUI>();
            if (resultScreen != null)
            {
                resultScreen.OpenStateChanged += OnResultOpenChanged;
                if (resultScreen.IsOpen)
                {
                    OnResultOpenChanged(true);
                }
            }

            // 메뉴는 Scene의 UI에 하나 있다. UI 담당 파일(GameClient, UIManager)을 바꾸지 않으려고 Scene에서 찾는다.
            menu = FindAnyObjectByType<MenuUI>();
            if (menu == null)
            {
                return;
            }

            menu.OpenStateChanged += OnMenuOpenChanged;
            if (menu.IsOpen)
            {
                OnMenuOpenChanged(true);
            }
        }

        public override void OnNetworkDespawn()
        {
            GameSettings.Changed -= ApplyKeyBindings;
            if (menu != null)
            {
                menu.OpenStateChanged -= OnMenuOpenChanged;
                menu = null;
            }
            if (resultScreen != null)
            {
                resultScreen.OpenStateChanged -= OnResultOpenChanged;
                resultScreen = null;
            }
            base.OnNetworkDespawn();
        }

        // 오너: 바뀐 키를 불러온다. 다른 설정(소리, 감도)이 바뀐 때는 값이 같아 건너뛴다
        private void ApplyKeyBindings()
        {
            if (playerInput == null || playerInput.actions == null)
            {
                return;
            }

            string json = GameSettings.KeyBindingOverrides;
            if (json == appliedBindings)
            {
                return;
            }

            appliedBindings = json;
            playerInput.actions.RemoveAllBindingOverrides(); // RESET(빈 문자열)과 지워진 키도 반영한다
            if (!string.IsNullOrEmpty(json))
            {
                playerInput.actions.LoadBindingOverridesFromJson(json);
            }
        }

        private void OnMenuOpenChanged(bool open)
        {
            isMenuOpen = open;
            if (playerInput != null)
            {
                if (open)
                {
                    playerInput.DeactivateInput();
                }
                else
                {
                    playerInput.ActivateInput();
                }
            }

            ApplyCursor();
        }

        // 결과 화면 열림/닫힘: 입력은 그대로 두고 커서와 시점만 (이동 등은 서버의 매치 잠금)
        private void OnResultOpenChanged(bool open)
        {
            isResultOpen = open;
            ApplyCursor();
        }

        // 메뉴나 결과 화면 중 하나라도 열려 있으면 커서를 풀고 시점 회전을 멈춘다
        private void ApplyCursor()
        {
            cameraController?.SetMenuOpen(isMenuOpen || isResultOpen);
        }
    }
}
