using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ClaudeScript
{
    // 상호작용 주체. Player Root에 둔다. (트리거 이벤트는 Rigidbody가 있는 Root에만 전달된다)
    // 1. 대상의 트리거 범위에 들어오면 후보에 넣고, 나가면 뺀다. (서버와 모든 클라이언트에서 각각 관리)
    // 2. 오너: 후보가 있을 때만 Update를 켜서, CanInteract + 카메라 정면 각도를 만족하는 대상 하나에 활성화(Focus)를 전달한다.
    // 3. 오너: E 입력 시 Bridge로 서버에 요청한다.
    // 4. 서버: 대상이 서버 쪽 후보(범위 안)에 있고 CanInteract면 Interact를 호출한다.
    public class PlayerInteraction : PlayerInputBase
    {
        [Header("Input")]
        [SerializeField] private InputActionReference interactInputAction;
        [SerializeField] private InputAction interactAction;

        [Header("Network Bridge")]
        [SerializeField] private InteractionNetworkBridge interactionBridge;

        [Header("Component")]
        [SerializeField] private PlayerActionGate actionGate; // 사망, 공격 중 상호작용 차단 (서버)

        [Header("Condition")]
        [SerializeField] private float interactAngle = 30.0f; // 카메라 정면 기준 허용 각

        private readonly List<IInteractable> candidates = new List<IInteractable>(); // 범위 안 대상 (트리거로 관리)
        private Camera mainCamera;
        private IInteractable focusedTarget;
        private bool isInit;

        public IInteractable FocusedTarget { get { return focusedTarget; } }
        // 오너: 지금 상호작용 키의 표시 이름 (설정 창의 키 변경 반영). 안내 문구 첫 줄 "push E"용 (2026-12-31, claude/InteractionPromptKeyRequest.md)
        public string InteractKeyDisplayName { get { return interactAction != null ? interactAction.GetBindingDisplayString() : "E"; } }

        public event Action<IInteractable> FocusChanged; // UI 연결용 (활성화 대상이 바뀔 때)

        public void Initialize()
        {
            interactionBridge.Initialize(this);

            if (!IsOwner)
            {
                enabled = false;
                return;
            }

            SetInstanceAction(ref interactAction, interactInputAction);
            interactAction.performed += OnInteract;

            mainCamera = Camera.main;
            isInit = true;
            RefreshEnabled();
        }

        public override void OnNetworkDespawn()
        {
            if (isInit && interactAction != null)
            {
                interactAction.performed -= OnInteract;
            }

            SetFocus(null);
            candidates.Clear();
            isInit = false;

            base.OnNetworkDespawn();
        }

        // 트리거 이벤트는 비활성화된 컴포넌트에도 전달된다. 그래서 후보가 없을 때 enabled를 꺼도 진입을 감지할 수 있다.
        private void OnTriggerEnter(Collider other)
        {
            IInteractable target = other.GetComponentInParent<IInteractable>();
            if (!IsAlive(target) || candidates.Contains(target))
            {
                return;
            }

            candidates.Add(target);
            RefreshEnabled();
        }

        private void OnTriggerExit(Collider other)
        {
            IInteractable target = other.GetComponentInParent<IInteractable>();
            if (target == null)
            {
                return;
            }

            candidates.Remove(target);
            if (target == focusedTarget)
            {
                SetFocus(null);
            }

            RefreshEnabled();
        }

        // 오너이고 후보가 있을 때만 Update를 실행한다.
        private void RefreshEnabled()
        {
            enabled = isInit && candidates.Count > 0;
            if (!enabled)
            {
                SetFocus(null);
            }
        }

        private void Update()
        {
            if (!isInit)
            {
                return;
            }

            RemoveDeadCandidates();
            if (candidates.Count == 0)
            {
                RefreshEnabled();
                return;
            }

            SetFocus(SelectFocusTarget());
        }

        private IInteractable SelectFocusTarget()
        {
            if (mainCamera == null)
            {
                return null;
            }

            IInteractable best = null;
            float bestAngle = interactAngle;
            Transform cam = mainCamera.transform;

            foreach (IInteractable target in candidates)
            {
                if (!target.CanInteract(NetworkObject))
                {
                    continue;
                }

                // 카메라 정면 기준 각도
                float angle = Vector3.Angle(cam.forward, target.InteractionPoint.position - cam.position);
                if (angle <= bestAngle)
                {
                    bestAngle = angle;
                    best = target;
                }
            }

            return best;
        }

        // 범위 안에서 디스폰된 대상은 OnTriggerExit가 오지 않아 직접 정리한다.
        private void RemoveDeadCandidates()
        {
            candidates.RemoveAll(target => !IsAlive(target));
        }

        private void SetFocus(IInteractable target)
        {
            if (target == focusedTarget)
            {
                return;
            }

            if (IsAlive(focusedTarget))
            {
                focusedTarget.OnFocusExit();
            }

            focusedTarget = target;

            if (IsAlive(focusedTarget))
            {
                focusedTarget.OnFocusEnter();
            }

            FocusChanged?.Invoke(focusedTarget);
        }

        private void OnInteract(InputAction.CallbackContext context)
        {
            if (!isInit || !IsOwner || !IsAlive(focusedTarget))
            {
                return;
            }

            NetworkObject targetObject = ((Component)focusedTarget).GetComponentInParent<NetworkObject>();
            if (targetObject == null)
            {
                Debug.LogWarning("상호작용 대상에 NetworkObject가 없습니다.");
                return;
            }

            interactionBridge.RequestInteract(targetObject);
        }

        // 서버: 요청 검증 후 상호작용
        public void ServerTryInteract(NetworkObject targetObject)
        {
            if (!IsServer || targetObject == null)
            {
                return;
            }

            IInteractable target = targetObject.GetComponentInChildren<IInteractable>();
            if (!IsAlive(target))
            {
                return;
            }

            // 사망, 공격 중에는 상호작용하지 않는다 (Action Gate)
            if (actionGate != null && !actionGate.CanInteract)
            {
                return;
            }

            RemoveDeadCandidates();

            // 서버 기준으로 범위 안에 있는지
            if (!candidates.Contains(target))
            {
                Debug.Log("상호작용 거부: 서버 기준 범위 밖");
                return;
            }

            if (!target.CanInteract(NetworkObject))
            {
                return;
            }

            target.Interact(NetworkObject);
        }

        // 파괴된 Unity 오브젝트는 인터페이스 null 비교로 걸러지지 않아 Object로 확인한다.
        // Pool(FieldItemSpawner)로 반납된 대상은 파괴되지 않고 꺼진 채 남는다. 꺼질 때 OnTriggerExit가 오지 않으므로
        // 꺼져 있거나 Spawn 상태가 아닌 대상도 살아 있지 않은 것으로 본다. (FieldItemSpawner.md 참고)
        private static bool IsAlive(IInteractable target)
        {
            UnityEngine.Object obj = target as UnityEngine.Object;
            if (obj == null)
            {
                return false;
            }

            Component component = obj as Component;
            if (component == null)
            {
                return true;
            }

            if (!component.gameObject.activeInHierarchy)
            {
                return false;
            }

            NetworkObject networkObject = component.GetComponentInParent<NetworkObject>();
            return networkObject == null || networkObject.IsSpawned;
        }
    }
}
