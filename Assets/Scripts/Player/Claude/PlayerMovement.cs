// 이동 방식 (2026-12-28, 사용자 결정): 기본은 고정 속도(누르는 순간 최대 속도, 방향을 바꿔도 그대로).
// 아래 줄의 주석을 풀면 이전 가속 방식(0.05씩 가속, 90°보다 크게 꺾으면 0부터, 막혔다 풀리면 속도 유지)으로 돌아간다
//#define PLAYER_ACCEL_MOVE
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ClaudeScript
{
    //브릿지가 클라에서 서버로 전송하는 역할
    //브릿지에서 Direction을 저장하고 Movement가 실행하는 용
    public class PlayerMovement : PlayerInputBase
    {
        private PlayerMovementNetworkBridge networkBridge;
        private IReadOnlyRuntimeSpeedData playerSpeed;
        private ISetSpeedData playerSpeedSet;
        private bool IsInit = false;
        private bool IsGround = true; // Animator의 IsGrounded 기본값(true)과 맞춘다. 서버에서만 갱신한다.

        // 점프 직후 이 시간 동안은 바닥에 닿아 있어도 접지로 보지 않는다 (점프 직후 바로 착지로 판정되는 것을 막는다).
        // 이전에는 상승 속도(0.1 m/s 초과)로 막았는데, 오르막을 걸어 올라갈 때도 상승 속도가 생겨 Falling으로 넘어갔다 (2026-12-26, ProtoField 14° 경사)
        private const float JumpGroundIgnoreTime = 0.2f;
        private float jumpGroundIgnoreEndTime; // 서버

        // 땅에서 떨어진 직후 이 시간 동안은 접지로 본다 (경사 꼭대기·경계에서 한두 프레임 뜨는 것을 덮는다, 2026-12-27)
        private const float GroundGraceTime = 0.1f;
        private float lastTouchGroundTime = -1f; // 서버

        [Header("Component")]
        [SerializeField] private Transform movementTransform;
        [SerializeField] private Rigidbody playerRigidBody;

        [Header("Ground Check")]
        [SerializeField] private LayerMask groundLayerMask;
        [SerializeField] private float groundCheckRadius = 0.1f;
        [SerializeField] private float groundCheckOffset = 0.05f;

        [Header("Actions")]
        [SerializeField] private InputActionReference Move;
        [SerializeField] private InputAction moveAction;
        [SerializeField] private InputActionReference Jump;
        [SerializeField] private InputAction jumpAction;

        [Header("Animator")]
        [SerializeField] private PlayerAnimator playerBlendAnimator;

        [Header("Action Gate")]
        [SerializeField] private PlayerActionGate actionGate; // death / attack gate (server)

        [Header("Rotation")]
        [SerializeField] private float recoverTurnSpeed = 720f; // deg/s. Turn back to camera yaw after the rotation lock ends (attack, death)
        [SerializeField] private float recoverEndAngle = 1f; // deg. Within this angle, snap and go back to instant follow
        private bool isRecoveringRotation = false; // server only

        [Header("Knockback")]
        [SerializeField] private float knockbackDeceleration = 20f; // m/s^2. Speed 4 -> about 0.4m push
        private Vector3 knockbackVelocity = Vector3.zero; // server only

        [Header("Attack Move (dash)")]
        [SerializeField] private LayerMask attackMoveBlockMask; // a dash stops when it hits this layer (Wall)
        private Vector3 attackMoveVelocity = Vector3.zero; // server only
        private float attackMoveEndTime = 0f; // server only
        private System.Action attackMoveBlocked; // server only: called when the dash hits a wall
        private bool attackMoveVertical; // server only: the attack move also sets the vertical velocity (laser recoil, 2026-12-25)
        private bool attackMoveFromGround; // server only: the dash started on the ground -> follows the ground slope (2026-12-27)
        private bool wasAttackMoving; // server only
        [SerializeField] private float slopeProbeDistance = 0.6f; // 돌진 중 발밑 바닥 기울기를 재는 거리 (m, 발 위 0.3에서 아래로)

        [Header("Speed Keep (2026-12-27)")]
        [SerializeField] private float directionChangeAngle = 90f; // 입력 방향이 이 각도보다 크게 바뀌면(뒤쪽으로 꺾음) 속도를 0부터 다시 가속한다. 90° 이하(옆으로 꺾음)는 유지 (2026-12-27 사용자 결정)
        private bool wasMoveBlocked; // server only
        private float heldSpeed; // server only: 이동이 막히기 직전 속도
        private Vector3 heldDirection; // server only: 그때의 입력 방향 (로컬)
        private Vector3 lastMoveDirection; // server only

        // 서버: 지금 Rigidbody의 수평 속도 (2026-12-30, 망치 공중 떠오르기)
        public Vector3 GetHorizontalVelocity() { Vector3 v = playerRigidBody.linearVelocity; v.y = 0f; return v; }
        public bool IsAttackMoving { get { return Time.time < attackMoveEndTime; } } // server
        public bool IsLaunched { get { return isLaunched; } } // server: 점프대 등으로 날아가는 중 (2026-12-30)
        private bool isLaunched;

        // Server: horizontal forward of the camera yaw the owner sent (glove step direction, 2026-12-25)
        // 서버가 받은 카메라 조준 방향, 위아래 포함 (2026-12-30). pitch: + = 아래. minPitch ~ maxPitch로 제한
        public Vector3 GetCameraAimForward(float minPitch, float maxPitch)
        {
            float yaw = networkBridge != null ? networkBridge.LookYaw : movementTransform.eulerAngles.y;
            float pitch = Mathf.Clamp(networkBridge != null ? networkBridge.LookPitch : 0f, minPitch, maxPitch);
            return Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(pitch, 0f, 0f) * Vector3.forward;
        }

        public Vector3 CameraForward { get { return Quaternion.Euler(0f, networkBridge != null ? networkBridge.LookYaw : movementTransform.eulerAngles.y, 0f) * Vector3.forward; } }

        public void Initialize(PlayerMovementNetworkBridge receiver, ISetSpeedData data, IReadOnlyRuntimeSpeedData speedData)
        {
            playerSpeedSet = data;
            playerSpeed = speedData;
            networkBridge = receiver;

            SetInstanceAction(ref moveAction, Move);
            SetInstanceAction(ref jumpAction, Jump);

            // >> : Set Action EventHandler
            moveAction.performed += OnMove;
            moveAction.canceled += OnMoveCanceled;

            jumpAction.performed += OnJump;
            // << : Set Action EventHandler

            IsInit = true;
        }

        // Despawn: 입력 연결을 끊는다 (2026-12-28, PlayerCombat과 같은 이유)
        public override void OnNetworkDespawn()
        {
            if (moveAction != null)
            {
                moveAction.performed -= OnMove;
                moveAction.canceled -= OnMoveCanceled;
            }

            if (jumpAction != null)
            {
                jumpAction.performed -= OnJump;
            }

            IsInit = false;
            base.OnNetworkDespawn();
        }

        private void OnMove(InputAction.CallbackContext context)
        {
            if (!IsOwner)
            {
                return;
            }

            networkBridge.SendMoveInput(context.ReadValue<Vector3>());
        }

        private void OnJump(InputAction.CallbackContext context)
        {
            if(!IsOwner)
            {
                return;
            }

            networkBridge.RequestJump();
        }

        public void JumpEvent()
        {
            if(!IsServer )
            {
                return;
            }

            if (!IsGround)
            {
                return;
            }

            // No jump while dead or attacking (action gate)
            if (!CanJump())
            {
                return;
            }

            Vector3 vel = playerRigidBody.linearVelocity;
            vel.y = playerSpeed.JumpForce; // DataSet 값 (PlayerDataSet.JumpForce)
            playerRigidBody.linearVelocity = vel;
            jumpGroundIgnoreEndTime = Time.time + JumpGroundIgnoreTime;
            lastTouchGroundTime = -1f; // 점프는 접지 유예를 쓰지 않는다

            // IsGrounded를 먼저 false로 바꾼 뒤 Trigger를 보낸다. 순서가 바뀌면 JumpAir에 들어가자마자 JumpLand로 넘어간다.
            SetGrounded(false);
            playerBlendAnimator?.PlayJump();
        }


        private void OnMoveCanceled(InputAction.CallbackContext context)
        {
            if (!IsOwner)
            {
                return;
            }
            networkBridge.SendMoveCancel(Vector3.zero);
        }

        private void Update()
        {
            if (!IsInit)
            {
                return;
            }

            if (!IsServer)
            {
                return;
            }
        }

        private void FixedUpdate()
        {
            if(!IsInit)
            {
                return;
            }

            if(!IsServer)
            {
                return;
            }

            UpdateGrounded();

            ApplyRotation();

#if PLAYER_ACCEL_MOVE
            // 속도 유지 (2026-12-27): 이동이 막히는 순간(공격, 돌진, 경직 등) 속도를 기억하고, 풀릴 때 같은 방향이면 그 속도로 이어 간다
            bool moveBlocked = IsAttackMoving || !CanMove();
            if (moveBlocked && !wasMoveBlocked)
            {
                heldSpeed = playerSpeed.Speed;
                heldDirection = playerSpeed.Direction;
            }
            else if (!moveBlocked && wasMoveBlocked)
            {
                RestoreHeldSpeed();
            }
            wasMoveBlocked = moveBlocked;
#endif

            // Attack move (dash): pushes the body even while normal movement is blocked by the attack
            if (IsAttackMoving)
            {
                wasAttackMoving = true;
                ApplyAttackMove();
                return;
            }

            // 땅에서 시작한 돌진이 끝난 순간: 경사를 오르던 위쪽 속도를 지워 튀어 오르지 않게 한다 (2026-12-27)
            if (wasAttackMoving)
            {
                wasAttackMoving = false;
                if (attackMoveFromGround && !attackMoveVertical && IsGround)
                {
                    Vector3 endVel = playerRigidBody.linearVelocity;
                    if (endVel.y > 0f)
                    {
                        endVel.y = 0f;
                        playerRigidBody.linearVelocity = endVel;
                    }
                }
            }

            // Dead or hit stun: stand still, except a knockback slide (action gate)
            if (!CanMove())
            {
                isLaunched = false; // 경직·사망이면 날아가기도 끝 (사용자 결정 D)

                // Attack that blocks movement, in the air: ignore input but keep the jump's horizontal inertia. Stops on landing.
                if (!IsGround && actionGate != null && actionGate.IsAttackInputLocked)
                {
                    playerSpeedSet.SetSpeed(0f);
                    return;
                }

                StopHorizontal();
                ApplyKnockbackVelocity();
                return;
            }

            // 넉백이 남아 있으면 이동 입력보다 먼저 밀린다 (2026-12-28). 경직이 걸리지 않아 움직일 수 있는 상태여도 넉백을 받는다(기획서).
            // 이전에는 여기서 넉백을 지워, 경직이 아닌 피격은 넉백이 없었다
            if (knockbackVelocity.sqrMagnitude > 0f)
            {
                ApplyKnockbackVelocity();
                return;
            }

            // 날아가는 중 (2026-12-30): 착지할 때까지 이동 입력을 무시하고 수평 속도는 물리 그대로
            if (isLaunched)
            {
                if (!IsGround)
                {
                    playerSpeedSet.SetSpeed(0f);
                    return;
                }
                isLaunched = false;
            }

            SimulateMovement();
        }

        private void SimulateMovement()
        {
#if !PLAYER_ACCEL_MOVE
            // 고정 속도 (2026-12-28): 이동 입력이 있으면 최대 속도(기본 + 무기 보너스). 방향 전환에도 그대로
            if (playerSpeed.Direction.magnitude > 0)
            {
                playerSpeedSet.SetSpeedToMax();
            }

            ApplyMovement();
#else
            // 방향 전환 때만 다시 가속한다 (2026-12-27): 입력 방향이 directionChangeAngle보다 바뀌면 속도 0부터
            Vector3 moveDirection = playerSpeed.Direction;
            if (moveDirection.sqrMagnitude > 0.0001f && lastMoveDirection.sqrMagnitude > 0.0001f
                && Vector3.Angle(moveDirection, lastMoveDirection) > directionChangeAngle + 0.5f) // 경계값(정확히 90°)은 유지 쪽
            {
                playerSpeedSet.SetSpeed(0f);
            }
            lastMoveDirection = moveDirection;

            if(playerSpeed.Direction.magnitude > 0)
            {
                playerSpeedSet.SetAccelerator(0.05f);
            }

            ApplyMovement();
#endif
        }

        private void UpdateGrounded()
        {
            Vector3 checkPoint = movementTransform.position + Vector3.up * groundCheckOffset;
            bool isTouchGround = Physics.CheckSphere(checkPoint, groundCheckRadius, groundLayerMask, QueryTriggerInteraction.Ignore);

            // 점프 직후에는 바닥과 겹쳐 있어도 접지로 보지 않는다. (점프 직후 바로 착지로 판정되는 것을 막는다)
            bool isJustJumped = Time.time < jumpGroundIgnoreEndTime;

            // 땅에서 떨어진 직후 짧은 유예 (2026-12-27): 경사 꼭대기·경계에서 한두 프레임 뜨는 것은 접지로 본다
            if (isTouchGround && !isJustJumped)
            {
                lastTouchGroundTime = Time.time;
            }
            bool inGrace = lastTouchGroundTime >= 0f && Time.time - lastTouchGroundTime < GroundGraceTime;

            SetGrounded((isTouchGround || inGrace) && !isJustJumped);
        }

        private void SetGrounded(bool isGrounded)
        {
            if (IsGround == isGrounded)
            {
                return;
            }

            IsGround = isGrounded;
            playerBlendAnimator?.SetGrounded(isGrounded);
        }

        // 오너가 보낸 카메라 yaw로 캐릭터 정면을 맞춘다.
        private void ApplyRotation()
        {
            // Lock body facing while dead or attacking (attack direction stays where it started)
            if (!CanRotate())
            {
                isRecoveringRotation = true; // turn back smoothly when the lock ends
                return;
            }

            Quaternion target = Quaternion.Euler(0f, networkBridge.LookYaw, 0f);

            // After a lock: turn toward the camera yaw at recoverTurnSpeed. Normal mouse look stays instant.
            if (isRecoveringRotation)
            {
                Quaternion next = Quaternion.RotateTowards(playerRigidBody.rotation, target, recoverTurnSpeed * Time.fixedDeltaTime);
                if (Quaternion.Angle(next, target) > recoverEndAngle)
                {
                    playerRigidBody.MoveRotation(next);
                    return;
                }
                isRecoveringRotation = false;
            }

            playerRigidBody.MoveRotation(target);
        }

        // Action gate. Without a gate everything is allowed.
        private bool CanJump()
        {
            return actionGate == null || actionGate.CanJump;
        }

        private bool CanRotate()
        {
            return actionGate == null || actionGate.CanRotate;
        }

        private bool CanMove()
        {
            return actionGate == null || actionGate.CanMove;
        }

        // Server: start a knockback (horizontal). Applied while movement is blocked by hit stun.
        // 서버: 몸을 그 속도로 날린다 (2026-12-30, 점프대 claude/JumpPadPlayerSync.md). 중력은 물리에 맡긴다.
        // 착지할 때까지 이동 입력만 무시하고 수평 속도는 건드리지 않는다. 공격 이동(돌진 등), 넉백, 경직·사망이 오면 끝난다(사용자 결정 C·D).
        // 지금 움직일 수 없는 상태(경직, 사망, 카운트다운 잠금)면 날리지 않고 false
        public bool Launch(Vector3 velocity)
        {
            if (!IsServer || !CanMove())
            {
                return false;
            }

            StopAttackMove();
            knockbackVelocity = Vector3.zero;
            playerRigidBody.linearVelocity = velocity;
            jumpGroundIgnoreEndTime = Time.time + JumpGroundIgnoreTime; // 점프와 같이 떠나는 순간 바로 착지로 보지 않는다
            lastTouchGroundTime = -1f;
            SetGrounded(false); // Animator: Falling → 착지 때 JumpLand (사용자 결정 B, 이륙 동작 없음)
            isLaunched = true;
            return true;
        }

        // 서버: 날아가기를 끝낸다 (낙사·리셋 등). 속도는 그대로
        public void StopLaunch()
        {
            isLaunched = false;
        }

        public void ApplyKnockback(Vector3 velocity)
        {
            if (!IsServer)
            {
                return;
            }

            velocity.y = 0f;
            knockbackVelocity = velocity;
            StopAttackMove(); // a hit cancels a dash
            isLaunched = false; // 맞으면 날아가기도 끊긴다 (사용자 결정 D)
        }

        // Server: attack move (dash, 2026-12-25). Horizontal velocity for duration seconds. onBlocked: called when it hits a wall (attackMoveBlockMask)
        // keepVertical: also set the vertical velocity (recoil). Otherwise horizontal only and gravity stays
        public void StartAttackMove(Vector3 velocity, float duration, System.Action onBlocked, bool keepVertical = false)
        {
            if (!IsServer || duration <= 0f)
            {
                return;
            }

            if (!keepVertical)
            {
                velocity.y = 0f;
            }
            isLaunched = false; // 공중 공격의 몸 이동이 날아가기를 덮어쓴다 (사용자 결정 C)
            attackMoveVertical = keepVertical;
            attackMoveFromGround = IsGround; // 땅에서 시작하면 바닥 기울기를 따라간다 (2026-12-27)
            attackMoveVelocity = velocity;
            attackMoveEndTime = Time.time + duration;
            attackMoveBlocked = onBlocked;
        }

        // Server: change the attack move direction while it runs (laser push follows the aim)
        public void SetAttackMoveVelocity(Vector3 velocity)
        {
            if (!IsServer || !IsAttackMoving)
            {
                return;
            }

            if (!attackMoveVertical)
            {
                velocity.y = 0f;
            }
            attackMoveVelocity = velocity;
        }

        public void StopAttackMove()
        {
            attackMoveVertical = false;
            attackMoveEndTime = 0f;
            attackMoveVelocity = Vector3.zero;
            attackMoveBlocked = null;
        }

        private void ApplyAttackMove()
        {
            // 아래로 내려꽂는 이동은 착지하면 멈춘다 (2026-12-30, 망치 내려찍기). 땅을 계속 누르지 않게
            if (attackMoveVertical && attackMoveVelocity.y < 0f && IsGround)
            {
                StopAttackMove();
                StopHorizontal();
                return;
            }

            float speed = attackMoveVelocity.magnitude;
            if (speed > Mathf.Epsilon)
            {
                // Look one step ahead with the body collider. A wall ahead stops the dash (and the caller stuns the body)
                Vector3 direction = attackMoveVelocity / speed;
                float distance = speed * Time.fixedDeltaTime + 0.05f;
                RaycastHit[] hits = playerRigidBody.SweepTestAll(direction, distance, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < hits.Length; i++)
                {
                    if ((attackMoveBlockMask.value & (1 << hits[i].collider.gameObject.layer)) != 0)
                    {
                        System.Action blocked = attackMoveBlocked;
                        StopAttackMove();
                        StopHorizontal();
                        if (blocked != null) blocked();
                        return;
                    }
                }
            }

            playerSpeedSet.SetSpeed(0f);
            Vector3 vel = playerRigidBody.linearVelocity;
            vel.x = attackMoveVelocity.x;
            vel.z = attackMoveVelocity.z;
            if (attackMoveVertical)
            {
                vel.y = attackMoveVelocity.y;
            }
            else if (attackMoveFromGround && TryGetGroundNormal(out Vector3 groundNormal))
            {
                // 바닥 기울기를 따라간다 (2026-12-27): 수평 속도는 그대로 두고, 그 수평 이동이 바닥 면 위에 머무는 만큼의 위아래 속도를 준다.
                // 오르막에서 경사를 파고들어 튀어 오르거나, 내리막에서 바닥보다 빨리 나가 뜨는 것을 막는다
                if (groundNormal.y > 0.01f)
                {
                    vel.y = -(groundNormal.x * vel.x + groundNormal.z * vel.z) / groundNormal.y;
                }
            }
            playerRigidBody.linearVelocity = vel;
        }

        // 서버: 발밑 바닥의 법선. 발 위 0.3 m에서 아래로 slopeProbeDistance만큼 Ground 레이어를 잰다 (2026-12-27)
        private bool TryGetGroundNormal(out Vector3 normal)
        {
            normal = Vector3.up;
            Vector3 origin = movementTransform.position + Vector3.up * 0.3f;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 0.3f + slopeProbeDistance, groundLayerMask, QueryTriggerInteraction.Ignore))
            {
                normal = hit.normal;
                return true;
            }

            return false;
        }

        // 서버: 이동이 풀렸을 때, 막히기 전과 같은 방향을 누르고 있으면 그 속도로 이어 간다 (2026-12-27)
        private void RestoreHeldSpeed()
        {
            Vector3 now = playerSpeed.Direction;
            if (heldSpeed > 0f && now.sqrMagnitude > 0.0001f && heldDirection.sqrMagnitude > 0.0001f
                && Vector3.Angle(now, heldDirection) <= directionChangeAngle + 0.5f)
            {
                playerSpeedSet.SetSpeed(heldSpeed);
            }

            lastMoveDirection = now; // 풀린 직후 방향 비교의 기준
            heldSpeed = 0f;
        }

        private void ApplyKnockbackVelocity()
        {
            if (knockbackVelocity.sqrMagnitude <= 0f)
            {
                return;
            }

            Vector3 vel = playerRigidBody.linearVelocity;
            vel.x = knockbackVelocity.x;
            vel.z = knockbackVelocity.z;
            playerRigidBody.linearVelocity = vel;

            knockbackVelocity = Vector3.MoveTowards(knockbackVelocity, Vector3.zero, knockbackDeceleration * Time.fixedDeltaTime);
        }

        // Stand still: speed 0 (Animator goes Idle), horizontal velocity 0, vertical velocity kept
        private void StopHorizontal()
        {
            playerSpeedSet.SetSpeed(0f);
            Vector3 vel = playerRigidBody.linearVelocity;
            vel.x = 0f;
            vel.z = 0f;
            playerRigidBody.linearVelocity = vel;
        }

        private void ApplyMovement()
        {
            Vector3 direction = playerSpeed.Direction;
            direction.y = 0f;
            direction.Normalize();

            // 입력 축은 로컬(정면 기준 좌우/앞뒤)로 두고 실제 이동만 월드로 변환한다. Animator의 MoveX/MoveY는 로컬 입력을 그대로 쓴다.
            // While attacking, move relative to the locked body facing (matches MoveX/MoveY)
            // While turning back, also move relative to the body facing
            float moveYaw = (!CanRotate() || isRecoveringRotation) ? playerRigidBody.rotation.eulerAngles.y : networkBridge.LookYaw;
            direction = Quaternion.Euler(0f, moveYaw, 0f) * direction;

            // Attack move speed multiplier (e.g. heavy weapons slow down during the normal attack)
            float speedMultiplier = actionGate != null ? actionGate.MoveSpeedMultiplier : 1f;
            Vector3 horizontalVel = direction * playerSpeed.Speed * speedMultiplier;
            Vector3 vel = playerRigidBody.linearVelocity;

            vel.x = horizontalVel.x;
            vel.z = horizontalVel.z;    

            playerRigidBody.linearVelocity = vel;
        }
    }
}



