using TMPro;
using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// 상호작용 안내 문구. 로컬 Player의 PlayerInteraction.FocusChanged를 구독해,
    /// 활성화된 대상이 있으면 그 InteractionText를 대상 바로 위(월드 공간)에 표시하고 없으면 숨긴다.
    /// - 문구 내용은 대상(IInteractable)이 정한다. 이 UI는 받은 문구를 그대로 보여주기만 한다.
    /// - 위치: 대상의 InteractionPoint + worldOffset. 회전: 카메라를 향하게 한다(빌보드).
    ///   참고: Steve Streeting, "Enemy health bars in 1 draw call in Unity" (sinbad/UnityInstancedHealthBars)
    /// - 씬에 하나만 두고, 대상이 바뀌면 그 대상 위로 옮긴다. 내 FocusChanged로만 켜지므로 상대 화면에는 보이지 않는다.
    /// - 확장: 문구 외의 표시물(아이콘, 배경 등)은 visualRoot 아래에 두면 함께 켜지고 꺼지며 함께 따라다닌다.
    /// </summary>
    public class InteractionPromptUI : MonoBehaviour
    {
        [Header("Display")]
        [SerializeField] private TMP_Text promptText;   // 3D용 TextMeshPro 또는 World Space Canvas의 TextMeshProUGUI
        [SerializeField] private GameObject visualRoot; // 선택. 비어 있으면 promptText만 켜고 끈다

        [Header("Key line (claude/InteractionPromptKeyRequest.md, 2026-12-31)")]
        [Tooltip("첫 줄. {0} = 지금 줍기(Interact) 키 이름. 키 설정을 바꾸면 그 키가 나온다")]
        [SerializeField] private string keyLineFormat = "<size=75%>push <color=#5AE6FF>{0}</color></size>";
        [SerializeField] private string fallbackKey = "E"; // PlayerInteraction이 없을 때

        [Header("Placement")]
        [SerializeField] private Vector3 worldOffset = new Vector3(0.0f, 0.5f, 0.0f); // 대상 InteractionPoint 기준 (월드 축)

        private PlayerInteraction boundInteraction;
        private IInteractable currentTarget;
        private Camera mainCamera;
        private bool followsWorld; // 화면 공간 Canvas 안에 있으면 위치/회전을 건드리지 않는다

        private void Awake()
        {
            // 화면 공간(Overlay/Camera) Canvas 아래에 있으면 월드 좌표로 옮기면 안 된다.
            // 씬 작업으로 월드 공간 오브젝트로 바뀌기 전까지 기존 배치(조준점 아래)를 그대로 유지하기 위한 처리이다.
            Canvas parentCanvas = GetComponentInParent<Canvas>(true);
            followsWorld = parentCanvas == null || parentCanvas.renderMode == RenderMode.WorldSpace;

            Hide();
        }

        private void OnDestroy()
        {
            Unbind();
        }

        public void Bind(PlayerInteraction interaction)
        {
            Unbind();
            boundInteraction = interaction;
            if (boundInteraction == null)
            {
                Hide();
                return;
            }

            boundInteraction.FocusChanged += HandleFocusChanged;
            // 구독 전에 이미 활성화된 대상이 있을 수 있으므로 현재 상태를 한 번 반영한다.
            HandleFocusChanged(boundInteraction.FocusedTarget);
        }

        private void Unbind()
        {
            if (boundInteraction != null)
            {
                boundInteraction.FocusChanged -= HandleFocusChanged;
                boundInteraction = null;
            }
        }

        private void HandleFocusChanged(IInteractable target)
        {
            if (!IsAlive(target))
            {
                Hide();
                return;
            }

            currentTarget = target;
            // 첫 줄은 실제 키(대상은 둘째 줄 문구만 낸다, 사용자 결정 B안)
            string key = boundInteraction != null ? boundInteraction.InteractKeyDisplayName : fallbackKey;
            if (string.IsNullOrEmpty(key)) key = fallbackKey;
            promptText.text = string.Format(keyLineFormat, key) + "\n" + target.InteractionText;
            SetVisible(true);

            // 표시되는 첫 프레임부터 올바른 위치에 있도록 바로 한 번 맞춘다.
            if (followsWorld)
            {
                FollowTarget();
            }
        }

        // 보이는 동안에만 실행된다 (SetVisible에서 enabled를 함께 바꾼다).
        // 대상과 카메라가 이번 프레임에 움직인 뒤에 맞추기 위해 LateUpdate를 쓴다.
        private void LateUpdate()
        {
            if (!IsAlive(currentTarget))
            {
                Hide();
                return;
            }

            if (followsWorld)
            {
                FollowTarget();
            }
        }

        private void FollowTarget()
        {
            transform.position = currentTarget.InteractionPoint.position + worldOffset;

            if (mainCamera == null)
            {
                mainCamera = Camera.main;
                if (mainCamera == null)
                {
                    return;
                }
            }

            // 빌보드: 카메라에서 문구로 향하는 방향을 정면으로, 카메라의 오른쪽 축과 수직인 방향을 위로 둔다.
            Transform cam = mainCamera.transform;
            Vector3 direction = transform.position - cam.position;
            if (direction.sqrMagnitude < 0.0001f)
            {
                return;
            }

            direction.Normalize();
            Vector3 up = Vector3.Cross(direction, cam.right);
            transform.rotation = Quaternion.LookRotation(direction, up);
        }

        private void Hide()
        {
            currentTarget = null;
            SetVisible(false);
        }

        // GameObject 자신은 켜 둔 채 표시물만 켜고 끈다. (CrosshairUI와 같은 이유: 꺼진 채 저장되면 Awake 순서 문제가 생긴다)
        private void SetVisible(bool visible)
        {
            if (visualRoot != null && visualRoot != gameObject)
            {
                visualRoot.SetActive(visible);
            }
            else if (promptText != null)
            {
                promptText.enabled = visible;
            }

            enabled = visible;
        }

        // 파괴된 Unity 오브젝트는 인터페이스 null 비교로 걸러지지 않아 Object로 확인한다.
        private static bool IsAlive(IInteractable target)
        {
            return (target as Object) != null;
        }
    }
}
