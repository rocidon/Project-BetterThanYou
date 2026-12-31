using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ClaudeScript
{
    /// <summary>
    /// 설정 창 CONTROLS 탭. 마우스 감도 슬라이더와 키 목록, 키 변경을 맡는다.
    /// 마우스 감도와 키 변경은 모두 APPLY를 눌러야 저장·적용된다(사용자 결정). 그 전에는 화면만 바뀌고, 적용하지 않고 창을 닫으면 버린다.
    /// 감도는 pendingSensitivity, 키는 입력 파일의 작업용 사본(pendingActions)에 담아 둔다.
    /// 적용하면 감도를 GameSettings.MouseSensitivity(카메라 담당이 읽음)에, 덮어쓰기 JSON을 GameSettings.KeyBindingOverrides에 넣고 원본 에셋에도 불러온다.
    /// Player는 그 값을 자기 PlayerInput에 불러온다(claude/KeyRebindProposal.md, A안).
    /// </summary>
    public class ControlsSettingsTab : MonoBehaviour, ISettingsTab
    {
        [Serializable]
        private class KeyRow
        {
            public string actionName;   // 예: "Move", "Jump"
            public string partName;     // 합성 입력의 부분 이름(예: Move의 "forward"). 아니면 비워 둔다
            public TMP_Text keyText;
            public Button button;       // 누르면 키 변경 대기
        }

        [Header("Mouse Sensitivity")]
        [SerializeField] private Slider sensitivitySlider;      // 1 ~ 30 정수 (값 / 10 = 배율)
        [SerializeField] private TMP_Text sensitivityValueText;

        [Header("Keys")]
        [SerializeField] private InputActionAsset inputActions; // Player의 PlayerInputAction (원본)
        [SerializeField] private KeyRow[] keyRows;
        [SerializeField] private Button applyButton;            // 바꾼 감도·키를 저장·적용. 바뀐 것이 없으면 비활성

        [Header("Waiting For Key")]
        [SerializeField] private GameObject waitingHint;        // 아래 안내 문구 (대기 중에만 켬)
        [SerializeField] private string waitingText = "PRESS KEY";
        [SerializeField] private Color waitingColor = new Color(1f, 0.54f, 0.24f);
        [SerializeField] private Color keyColor = Color.white;

        private const float SliderScale = 10f;

        private InputActionAsset pendingActions;   // 작업용 사본. APPLY 전까지는 여기만 바뀐다
        private float pendingSensitivity = GameSettings.DefaultMouseSensitivity; // APPLY 전 감도
        private bool hasPendingChanges;
        private InputActionRebindingExtensions.RebindingOperation operation;
        private int captureEndFrame = -1;

        /// <summary>키 입력을 기다리는 중인지. 기다림이 끝난 그 프레임도 true라 ESC가 메뉴까지 가지 않는다.</summary>
        public bool IsCapturingInput
        {
            get { return operation != null || Time.frameCount == captureEndFrame; }
        }

        private void Awake()
        {
            if (sensitivitySlider != null) sensitivitySlider.onValueChanged.AddListener(OnSensitivityChanged);
            if (applyButton != null) applyButton.onClick.AddListener(ApplyKeys);
            if (keyRows != null)
            {
                foreach (var row in keyRows)
                {
                    var captured = row;
                    if (row.button != null) row.button.onClick.AddListener(() => StartRebind(captured));
                }
            }
            if (waitingHint != null) waitingHint.SetActive(false);
        }

        private void OnDisable()
        {
            // 탭을 바꾸거나 설정 창을 닫으면 기다림을 취소한다(바꾼 키는 창을 닫을 때 DiscardChanges에서 버린다).
            CancelRebind();
        }

        public void Refresh()
        {
            if (!hasPendingChanges)
            {
                pendingSensitivity = GameSettings.MouseSensitivity;
                RebuildPending();
            }
            if (sensitivitySlider != null) sensitivitySlider.SetValueWithoutNotify(Mathf.Round(pendingSensitivity * SliderScale));
            SetSensitivityText(pendingSensitivity);
            RefreshKeys();
        }

        public void ResetToDefault()
        {
            CancelRebind();
            pendingSensitivity = GameSettings.DefaultMouseSensitivity;
            EnsurePending();
            if (pendingActions != null) pendingActions.RemoveAllBindingOverrides();
            hasPendingChanges = true; // 기본값도 APPLY로 적용한다
            Refresh();
        }

        public void DiscardChanges()
        {
            CancelRebind();
            hasPendingChanges = false;
            Refresh(); // 저장된 감도·키로 되돌린다
        }

        // ---------- 마우스 감도 ----------

        private void OnSensitivityChanged(float sliderValue)
        {
            pendingSensitivity = sliderValue / SliderScale;
            SetSensitivityText(pendingSensitivity);
            hasPendingChanges = true;
            if (applyButton != null) applyButton.interactable = true;
        }

        private void SetSensitivityText(float value)
        {
            if (sensitivityValueText != null) sensitivityValueText.text = value.ToString("0.0");
        }

        // ---------- 작업용 사본 ----------

        private void EnsurePending()
        {
            if (pendingActions == null) RebuildPending();
        }

        /// <summary>원본 입력 파일을 복사하고 저장된 키를 불러온다. 바꾼 키(미적용)는 사라진다.</summary>
        private void RebuildPending()
        {
            if (inputActions == null) return;
            if (pendingActions == null) pendingActions = Instantiate(inputActions);
            pendingActions.RemoveAllBindingOverrides();
            string json = GameSettings.KeyBindingOverrides;
            if (!string.IsNullOrEmpty(json)) pendingActions.LoadBindingOverridesFromJson(json);
        }

        // ---------- 키 표시 ----------

        private void RefreshKeys()
        {
            if (applyButton != null) applyButton.interactable = hasPendingChanges;
            if (keyRows == null) return;
            foreach (var row in keyRows)
            {
                if (row.keyText == null) continue;
                InputAction action;
                int index = FindBinding(row, out action);
                row.keyText.text = index >= 0 ? ShortName(action.bindings[index].effectivePath) : "-";
                row.keyText.color = keyColor;
                row.keyText.fontSize = row.keyText.text.Length > 3 ? 30f : 36f;
            }
        }

        private int FindBinding(KeyRow row, out InputAction action)
        {
            EnsurePending();
            action = pendingActions != null ? pendingActions.FindAction(row.actionName) : null;
            if (action == null) return -1;
            var bindings = action.bindings;
            for (int i = 0; i < bindings.Count; i++)
            {
                var b = bindings[i];
                bool match = string.IsNullOrEmpty(row.partName)
                    ? !b.isComposite && !b.isPartOfComposite
                    : b.isPartOfComposite && string.Equals(b.name, row.partName, StringComparison.OrdinalIgnoreCase);
                if (match) return i;
            }
            return -1;
        }

        private static string ShortName(string path)
        {
            if (string.IsNullOrEmpty(path)) return "-";
            string readable = InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);
            string upper = string.IsNullOrEmpty(readable) ? "-" : readable.ToUpperInvariant();
            switch (upper)
            {
                case "LEFT BUTTON": return "LMB";
                case "RIGHT BUTTON": return "RMB";
                case "MIDDLE BUTTON": return "MMB";
                case "FORWARD": return "MB5";
                case "BACK": return "MB4";
                default: return upper;
            }
        }

        // ---------- 키 변경 (작업용 사본) ----------

        private void StartRebind(KeyRow row)
        {
            CancelRebind();

            InputAction action;
            int index = FindBinding(row, out action);
            if (index < 0) return;

            string oldPath = action.bindings[index].effectivePath;
            if (row.keyText != null)
            {
                row.keyText.text = waitingText;
                row.keyText.color = waitingColor;
                row.keyText.fontSize = 28f;
            }
            if (waitingHint != null) waitingHint.SetActive(true);

            operation = action.PerformInteractiveRebinding(index)
                .WithExpectedControlType("Button")
                .WithControlsHavingToMatchPath("<Keyboard>")
                .WithControlsHavingToMatchPath("<Mouse>")
                .WithControlsExcluding("<Keyboard>/anyKey")
                .WithControlsExcluding("<Pointer>/press")
                .WithControlsExcluding("<Mouse>/press")
                .WithCancelingThrough("<Keyboard>/escape")
                .OnMatchWaitForAnother(0.1f)
                .OnComplete(op =>
                {
                    SwapDuplicate(action, index, oldPath);
                    if (!SamePath(action.bindings[index].effectivePath, oldPath)) hasPendingChanges = true;
                    FinishRebind();
                })
                .OnCancel(op => FinishRebind())
                .Start();
        }

        /// <summary>새 키를 이미 다른 줄이 쓰고 있으면 그 줄에 이전 키를 넣어 맞바꾼다(Player 담당 답변 3).</summary>
        private void SwapDuplicate(InputAction changedAction, int changedIndex, string oldPath)
        {
            string newPath = changedAction.bindings[changedIndex].effectivePath;
            if (string.IsNullOrEmpty(newPath) || keyRows == null) return;
            foreach (var row in keyRows)
            {
                InputAction action;
                int index = FindBinding(row, out action);
                if (index < 0 || (action == changedAction && index == changedIndex)) continue;
                if (!SamePath(action.bindings[index].effectivePath, newPath)) continue;
                action.ApplyBindingOverride(index, oldPath);
            }
        }

        private static bool SamePath(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        private void FinishRebind()
        {
            if (operation != null) operation.Dispose();
            operation = null;
            captureEndFrame = Time.frameCount;
            if (waitingHint != null) waitingHint.SetActive(false);
            RefreshKeys();
        }

        private void CancelRebind()
        {
            if (operation == null) return;
            operation.Cancel(); // OnCancel → FinishRebind
            if (operation != null) { operation.Dispose(); operation = null; }
            if (waitingHint != null) waitingHint.SetActive(false);
        }

        // ---------- 적용 ----------

        /// <summary>APPLY: 감도와 바꾼 키를 저장하고 원본 에셋에도 불러온다. 바뀐 키가 없으면 빈 문자열(Player 담당 요청).</summary>
        private void ApplyKeys()
        {
            CancelRebind();
            if (pendingActions == null || inputActions == null) return;

            bool hasOverride = false;
            foreach (var map in pendingActions.actionMaps)
            {
                foreach (var action in map.actions)
                {
                    var bindings = action.bindings;
                    for (int i = 0; i < bindings.Count; i++)
                    {
                        var b = bindings[i];
                        if (string.IsNullOrEmpty(b.overridePath)) continue;
                        if (SamePath(b.overridePath, b.path)) { action.RemoveBindingOverride(i); continue; } // 원래 키로 돌아온 것은 지운다
                        hasOverride = true;
                    }
                }
            }
            string json = hasOverride ? pendingActions.SaveBindingOverridesAsJson() : string.Empty;

            inputActions.RemoveAllBindingOverrides();
            if (!string.IsNullOrEmpty(json)) inputActions.LoadBindingOverridesFromJson(json);
            GameSettings.MouseSensitivity = pendingSensitivity;   // 카메라가 매 프레임 읽는다
            GameSettings.KeyBindingOverrides = json;               // 바뀌면 Changed → Player가 다시 불러온다
            GameSettings.Save();

            hasPendingChanges = false;
            RefreshKeys();
        }

        private void OnDestroy()
        {
            CancelRebind();
            if (sensitivitySlider != null) sensitivitySlider.onValueChanged.RemoveListener(OnSensitivityChanged);
            if (applyButton != null) applyButton.onClick.RemoveListener(ApplyKeys);
            if (keyRows != null)
                foreach (var row in keyRows)
                    if (row.button != null) row.button.onClick.RemoveAllListeners();
            if (pendingActions != null) Destroy(pendingActions);
        }
    }
}
