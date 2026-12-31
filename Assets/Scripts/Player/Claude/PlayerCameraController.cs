using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ClaudeScript
{
    // 오너 클라이언트 전용 카메라 컨트롤러.
    // 마우스로 yaw/pitch를 계산해 CameraRig(yaw)와 pitchPivot(pitch, 궤도 중심)을 돌리고, Main Camera가 CameraPivot(카메라 위치)을 따라간다.
    // 궤도 방식이라 pitch가 바뀌어도 캐릭터가 화면의 같은 자리에 남는다.
    // 카메라는 서버를 기다리지 않고 즉시 회전한다. 캐릭터 회전은 yaw를 Bridge로 보내 서버가 처리한다.
    // 궤도 중심에서 카메라 위치 사이가 벽에 막히면 카메라를 궤도 중심 쪽으로 당겨, 벽 너머를 비추지 않게 한다.
    public class PlayerCameraController : PlayerInputBase
    {
        [Header("Input")]
        [SerializeField] private InputActionReference lookInputAction;
        [SerializeField] private InputAction lookAction;

        [Header("Camera Rig")]
        [SerializeField] private Transform cameraRig;
        [SerializeField] private Transform pitchPivot; // 궤도 중심. pitch를 여기에 적용한다.
        [SerializeField] private Transform cameraPivot; // 카메라 위치. Main Camera가 따라간다.

        [Header("Network Bridge")]
        [SerializeField] private PlayerMovementNetworkBridge movementBridge;
        [SerializeField] private PlayerBeamCaster beamCaster; // 광선을 쏘는 동안 시점 회전을 느리게 한다 (BeamData.lookSpeedMultiplier, 2026-12-25)

        [Header("Look")]
        [SerializeField] private float lookSensitivity = 0.1f;
        [SerializeField] private float minPitch = -40f;
        [SerializeField] private float maxPitch = 70f;

        [Header("Collision")]
        [SerializeField] private LayerMask collisionMask; // 카메라를 막는 레이어 (Wall, Ground). Player는 넣지 않아 상대 캐릭터는 통과한다.
        [SerializeField] private float collisionRadius = 0.35f; // Near Clip(0.3)과 FOV(60) 기준으로 카메라 앞면이 벽을 뚫지 않는 크기
        [SerializeField] private float minDistance = 0.1f; // 궤도 중심에서 카메라까지의 최소 거리
        [SerializeField] private float returnSpeed = 5f; // 원래 거리로 돌아가는 속도 (m/s)

        private Camera mainCamera;
        private float yaw;
        private float pitch;
        private bool isInit;
        private float currentDistance = -1f; // 현재 적용 중인 카메라 거리 (-1: 아직 없음)
        [SerializeField] private float shakePerHitStop = 0.6f; // 카메라 흔들림 크기 = 히트스톱(초) × 이 값 (m). 0.1초 → 0.06 m (2026-12-29)
        [SerializeField] private float shakeTimePerHitStop = 2.5f; // 흔들리는 시간 = 히트스톱(초) × 이 값
        private float shakeAmplitude;
        private float shakeDuration;
        private float shakeEndTime;
        private bool isMenuOpen; // 게임 내 메뉴가 열려 있으면 커서를 풀고 시점 회전을 멈춘다

        public void Initialize()
        {
            if (!IsOwner)
            {
                return;
            }

            SetInstanceAction(ref lookAction, lookInputAction);

            // Main Camera가 없어도 초기화는 계속한다. 카메라는 LateUpdate에서 찾을 때까지 다시 찾는다.
            mainCamera = Camera.main;
            if (mainCamera == null)
            {
                Debug.LogWarning("Main Camera를 찾지 못했습니다. 찾을 때까지 매 프레임 다시 찾습니다.");
            }

            yaw = transform.root.eulerAngles.y;
            pitch = 0f;

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            movementBridge.SubmitLookYaw(yaw);
            movementBridge.SubmitLookPitch(pitch);
            isInit = true;
        }

        private void Update()
        {
            if (!isInit)
            {
                return;
            }

            // 메뉴가 열려 있으면 시점을 돌리지 않는다. (입력도 PlayerMenuInputBlocker가 끄지만, 카메라 쪽에서도 막아 둔다)
            if (isMenuOpen)
            {
                return;
            }

            Vector2 delta = lookAction.ReadValue<Vector2>();
            float sensitivity = lookSensitivity * GameSettings.MouseSensitivity * Mathf.Min(beamCaster != null ? beamCaster.LookSpeedMultiplier : 1f, GetAttackLookSpeed()); // 투사체 공격 중 감속 (2026-12-30) // 설정 창 감도 배율 (2026-12-27, claude/MouseSensitivityRequest.md)
            yaw = Mathf.Repeat(yaw + delta.x * sensitivity, 360f);
            pitch = Mathf.Clamp(pitch - delta.y * sensitivity, minPitch, maxPitch);

            movementBridge.SubmitLookYaw(yaw);
            movementBridge.SubmitLookPitch(pitch); // 투척 조준점
        }

        // 오너: 게임 내 메뉴 열림/닫힘. 열리면 커서를 풀어 보이게 하고 시점 회전을 멈춘다. 닫히면 다시 잠근다. (PlayerMenuInputBlocker가 호출)
        public void SetMenuOpen(bool open)
        {
            if (!IsOwner)
            {
                return;
            }

            isMenuOpen = open;
            Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = open;
        }

        // 서버: 오너 카메라의 yaw를 지정한 방향으로 되돌린다. 몸은 서버 Movement가 카메라 yaw를 따라가므로 함께 돌아간다.
        // 매치 재시작 시 스폰 방향으로 되돌릴 때 쓴다. (호출은 PlayerSpawner.MoveToSpawnPoint 쪽 요청, ClientCamera.md)
        public void ServerResetYaw(float newYaw)
        {
            if (!IsServer)
            {
                return;
            }

            ResetYawRpc(newYaw);
        }

        [Rpc(SendTo.Owner, Delivery = RpcDelivery.Reliable)]
        private void ResetYawRpc(float newYaw)
        {
            yaw = Mathf.Repeat(newYaw, 360f);
            movementBridge.SubmitLookYaw(yaw);
        }

        private void LateUpdate()
        {
            if (!isInit)
            {
                return;
            }

            // Scene 로드로 Main Camera가 파괴되면(Player는 유지됨) 새 Scene의 카메라를 다시 가져온다.
            // Unity null 비교라 파괴된 카메라도 null로 판단된다. 다시 가져와도 없으면 이 프레임은 건너뛴다.
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
                if (mainCamera == null)
                {
                    return;
                }
            }

            // 부모(캐릭터) 회전과 상관없이 카메라 yaw를 즉시 적용한다.
            cameraRig.rotation = Quaternion.Euler(0f, yaw, 0f);
            // 궤도 중심을 기울여 카메라가 캐릭터 주위를 돌게 한다.
            pitchPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);

            Vector3 cameraPosition = ResolveCameraCollision() + GetShakeOffset();
            mainCamera.transform.SetPositionAndRotation(cameraPosition, cameraPivot.rotation);
        }

        // 오너: 맞았거나 때렸을 때 카메라를 짧게 흔든다 (히트스톱, 2026-12-29). 더 센 흔들림이 오면 그것으로 바꾼다
        public void ShakeForHitStop(float hitStop)
        {
            if (!IsOwner || hitStop <= 0f)
            {
                return;
            }

            float amplitude = hitStop * shakePerHitStop;
            float remaining = shakeEndTime - Time.time;
            if (remaining > 0f && shakeDuration > 0f && shakeAmplitude * (remaining / shakeDuration) > amplitude)
            {
                return; // 지금 흔들림이 더 세다
            }

            shakeAmplitude = amplitude;
            shakeDuration = Mathf.Max(0.01f, hitStop * shakeTimePerHitStop);
            shakeEndTime = Time.time + shakeDuration;
        }

        private Vector3 GetShakeOffset()
        {
            float remaining = shakeEndTime - Time.time;
            if (remaining <= 0f || shakeDuration <= 0f)
            {
                return Vector3.zero;
            }

            return Random.insideUnitSphere * (shakeAmplitude * (remaining / shakeDuration));
        }

        // 궤도 중심에서 원하는 카메라 위치(CameraPivot)까지 구를 쏴서, 막히면 막힌 지점 앞으로 당긴다.
        // 궤도 중심은 캐릭터 안(벽 이쪽)에 있으므로, 그 사이 구간만 비어 있으면 벽 너머가 보이지 않는다.
        // CameraPivot 자체는 원래 위치를 유지하고, Main Camera 위치만 바꾼다.
        private Vector3 ResolveCameraCollision()
        {
            Vector3 origin = pitchPivot.position;
            Vector3 toCamera = cameraPivot.position - origin;
            float desiredDistance = toCamera.magnitude;

            if (desiredDistance <= Mathf.Epsilon)
            {
                return cameraPivot.position;
            }

            Vector3 direction = toCamera / desiredDistance;
            float targetDistance = desiredDistance;

            // CameraPassThrough가 붙은 소품(낮은 엄폐물)은 건너뛴다 (2026-12-31)
            float sphereDistance = FindNearestCameraBlock(true, origin, direction, desiredDistance);
            if (sphereDistance < float.MaxValue)
            {
                targetDistance = sphereDistance;
            }

            // SphereCast는 시작 위치에서 이미 겹친 Collider를 감지하지 않는다.
            // 벽에 기대면 궤도 중심의 구가 벽과 겹쳐 벽을 놓치고, 카메라가 벽 뒤에 남는다.
            // 궤도 중심은 Player 캡슐 안이라 벽 안에 있을 수 없으므로, 두께 없는 Raycast로 한 번 더 확인한다.
            float rayDistance = FindNearestCameraBlock(false, origin, direction, desiredDistance);
            if (rayDistance < float.MaxValue)
            {
                targetDistance = Mathf.Min(targetDistance, rayDistance - collisionRadius);
            }

            targetDistance = Mathf.Max(targetDistance, minDistance);

            if (currentDistance < 0f || targetDistance < currentDistance)
            {
                // 당길 때는 즉시 당긴다. 늦게 당기면 그 순간 벽 너머가 보인다.
                currentDistance = targetDistance;
            }
            else
            {
                // 돌아갈 때는 부드럽게 돌아가 기둥 등을 지날 때 카메라가 튀지 않게 한다.
                currentDistance = Mathf.MoveTowards(currentDistance, targetDistance, returnSpeed * Time.deltaTime);
            }

            return origin + direction * currentDistance;
        }

        // 카메라를 막는 것 중 가장 가까운 거리. 없으면 float.MaxValue. CameraPassThrough가 붙은 Collider는 건너뛴다 (2026-12-31)
        // SphereCast는 시작 위치에서 이미 겹친 Collider(distance 0, point zero)를 건너뛴다(이전 SphereCast와 같은 동작. 그 경우는 Raycast가 맡는다)
        private readonly RaycastHit[] cameraHits = new RaycastHit[16];
        private float FindNearestCameraBlock(bool sphere, Vector3 origin, Vector3 direction, float distance)
        {
            int count = sphere
                ? Physics.SphereCastNonAlloc(origin, collisionRadius, direction, cameraHits, distance, collisionMask, QueryTriggerInteraction.Ignore)
                : Physics.RaycastNonAlloc(origin, direction, cameraHits, distance, collisionMask, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = cameraHits[i];
                if (hit.collider == null || hit.distance >= nearest)
                {
                    continue;
                }

                if (sphere && hit.distance <= 0f && hit.point == Vector3.zero)
                {
                    continue;
                }

                if (hit.collider.GetComponentInParent<CameraPassThrough>() != null)
                {
                    continue;
                }

                nearest = hit.distance;
            }

            return nearest;
        }

        private PlayerWeaponHolder weaponHolder; // 공격 중 카메라 감속을 읽는다 (2026-12-30). 처음 읽을 때 같은 Player에서 찾는다
        private float GetAttackLookSpeed()
        {
            if (weaponHolder == null)
            {
                weaponHolder = transform.root.GetComponentInChildren<PlayerWeaponHolder>();
                if (weaponHolder == null)
                {
                    return 1f;
                }
            }
            return weaponHolder.AttackLookSpeedMultiplier;
        }
    }
}
