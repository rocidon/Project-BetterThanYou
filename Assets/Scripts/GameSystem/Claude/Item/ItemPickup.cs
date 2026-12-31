using System;
using Unity.Netcode;
using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// 필드에 놓인 아이템(회복, 공격력 증가, 보호막). E로 주우면 서버가 줍는 Player의 PlayerItemEffects에 효과를 바로 적용한다. (ItemSystem.md, 2026-12-27)
    /// WeaponPickup과 같은 방식: 등장 연출(FieldItemAppear) 중에는 주울 수 없고, FieldItemSpawner로 생성되면 주웠을 때 Pool로 반납한다.
    /// </summary>
    public class ItemPickup : NetworkBehaviour, IInteractable, IFieldItem
    {
        [Header("Item")]
        [SerializeField] private ItemData itemData;

        [Header("Visual")]
        [SerializeField] private Transform visual; // 활성화 확대는 시각 오브젝트에만 (Root는 트리거 범위)
        [SerializeField] private float focusScale = 1.1f;

        private Vector3 visualBaseScale = Vector3.one;
        private bool isPicked;
        private Action<NetworkObject> releaseHandler;
        private FieldItemAppear appear;

        public ItemData Data { get { return itemData; } }
        // 키 줄(push E)은 InteractionPromptUI가 붙인다 (2026-12-31, claude/InteractionPromptKeyRequest.md)
        public string InteractionText { get { return "PickUp " + (itemData != null ? itemData.ItemName : "Item"); } }
        public Transform InteractionPoint { get { return visual != null ? visual : transform; } }

        private void Awake()
        {
            appear = GetComponent<FieldItemAppear>();
            if (visual != null)
            {
                visualBaseScale = visual.localScale;
            }
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            isPicked = false; // Pool에서 다시 꺼낼 때
            if (visual != null) visual.localScale = visualBaseScale;
        }

        public void SetReleaseHandler(Action<NetworkObject> handler)
        {
            releaseHandler = handler;
        }

        public bool CanInteract(NetworkObject interactor)
        {
            if (appear != null && !appear.IsReady)
            {
                return false; // 등장 연출 중에는 주울 수 없다
            }
            if (isPicked || itemData == null || interactor == null)
            {
                return false;
            }
            return interactor.GetComponentInChildren<PlayerItemEffects>() != null;
        }

        // 서버
        public void Interact(NetworkObject interactor)
        {
            if (!IsServer || !CanInteract(interactor))
            {
                return;
            }

            interactor.GetComponentInChildren<PlayerItemEffects>().ServerApply(itemData);
            Debug.Log($"[ItemPickup] Client {interactor.OwnerClientId} picked up {itemData.ItemName}");

            isPicked = true;
            if (releaseHandler != null)
            {
                releaseHandler(NetworkObject);
            }
            else
            {
                NetworkObject.Despawn(true);
            }
        }

        public void OnFocusEnter()
        {
            if (visual != null) visual.localScale = visualBaseScale * focusScale;
        }

        public void OnFocusExit()
        {
            if (visual != null) visual.localScale = visualBaseScale;
        }
    }
}
