using System;
using Unity.Netcode;
using UnityEngine;

namespace ClaudeScript
{
    // 필드에 놓인 무기 (상호작용 대상). 주우면 줍는 Player의 PlayerWeaponHolder에 장착하고, 자신은 사라진다(Despawn).
    // - 들고 있던 무기는 사라진다. 필드에 떨어뜨리지 않는다. (사용자 결정)
    // - 같은 무기도 주울 수 있다. 들던 무기를 버리고 새로 장착한다(투척 무기는 남은 수가 처음 값으로). (사용자 결정, 2026-12-25. 이전: 같은 무기는 주울 수 없음)
    // - 어떤 무기인지는 무기 Prefab을 직접 참조한다. Holder가 목록에서 ID를 찾으므로 ID 순서가 바뀌어도 고칠 필요가 없다.
    // 이후 내구도가 생기면: 내구도가 다한 무기는 맨손으로 돌아가고, 플레이어가 다시 Pickup을 찾아 줍는 흐름이 된다.
    // FieldItemSpawner로 생성되면 주웠을 때 파괴하지 않고 Spawner에 반납한다(IFieldItem). Spawner 없이 Scene에 놓으면 지금처럼 Despawn(true)한다.
    public class WeaponPickup : NetworkBehaviour, IInteractable, IFieldItem
    {
        [Header("Weapon")]
        [SerializeField] private GameObject weaponPrefab; // PlayerWeaponHolder 목록에 있는 무기 Prefab
        [SerializeField] private string weaponName = "Weapon"; // 안내 문구용
        [SerializeField] private bool stayAfterPickup = false; // 켜면 주워도 사라지지 않는다 (테스트용 무기 진열대, SampleScene, 2026-12-25)

        [Header("Visual")]
        [SerializeField] private Transform visual; // 활성화 확대는 시각 오브젝트에만 적용한다 (Root는 트리거 범위)
        [SerializeField] private float focusScale = 1.1f;

        private Vector3 visualBaseScale = Vector3.one;
        private bool isPicked; // 서버: 같은 프레임에 두 번 처리되지 않게 한다
        private Action<NetworkObject> releaseHandler; // 서버: FieldItemSpawner의 반납 함수 (없으면 직접 Despawn)
        private FieldItemAppear appear; // 등장 연출. 끝나기 전에는 주울 수 없다 (claude/FieldItemAppearPickupRequest.md, 2026-12-27)

        public string InteractionText { get { return "PickUp " + weaponName; } } // 2026-12-31: 키 안내(push E) 줄은 InteractionPromptUI가 실제 키로 붙인다 (claude/InteractionPromptKeyRequest.md)
        public Transform InteractionPoint { get { return visual != null ? visual : transform; } }

        private void Awake()
        {
            appear = GetComponent<FieldItemAppear>();
            if (visual != null)
            {
                visualBaseScale = visual.localScale;
            }
        }

        // Pool에서 다시 꺼내 쓸 때를 위해 상태를 초기화한다
        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            isPicked = false;
            if (visual != null) visual.localScale = visualBaseScale;
        }

        // 서버: FieldItemSpawner가 꺼낼 때 호출한다
        public void SetReleaseHandler(Action<NetworkObject> handler)
        {
            releaseHandler = handler;
        }

        public bool CanInteract(NetworkObject interactor)
        {
            if (appear != null && !appear.IsReady)
            {
                return false; // 등장 연출 중에는 보이지만 주울 수 없다 (서버 Interact도 이 검사를 다시 한다)
            }

            if (isPicked || weaponPrefab == null || interactor == null)
            {
                return false;
            }

            ClaudeScript.PlayerWeaponHolder holder = interactor.GetComponentInChildren<ClaudeScript.PlayerWeaponHolder>();
            return holder != null && holder.HasWeapon(weaponPrefab);
        }

        // 서버
        public void Interact(NetworkObject interactor)
        {
            if (!IsServer || !CanInteract(interactor))
            {
                return;
            }

            ClaudeScript.PlayerWeaponHolder holder = interactor.GetComponentInChildren<ClaudeScript.PlayerWeaponHolder>();
            holder.Equip(weaponPrefab);

            Debug.Log($"[WeaponPickup] Client {interactor.OwnerClientId} picked up {weaponName}");
            if (stayAfterPickup)
            {
                return; // 테스트용: 남겨 두고 다시 주울 수 있다
            }

            isPicked = true;
            if (releaseHandler != null)
            {
                releaseHandler(NetworkObject); // Spawner의 Pool로 반납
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
