using UnityEngine;

namespace ClaudeScript
{
    // 카메라 충돌이 무시하는 소품 표시 (2026-12-31, claude/CameraPropCollisionSync.md).
    // 이 컴포넌트가 Collider의 오브젝트나 부모에 있으면 카메라가 그 Collider에 당겨지지 않는다(PlayerCameraController.ResolveCameraCollision).
    // 레이어는 그대로라 공격·투사체·이동·발소리 등 다른 판정은 바뀌지 않는다.
    // 카메라 높이(정면 기준 약 2.2 m)보다 낮은 엄폐물(드럼통 등)에 붙인다. 키 큰 벽·기둥에는 붙이지 않는다(카메라가 벽 너머를 비춘다).
    [DisallowMultipleComponent]
    public class CameraPassThrough : MonoBehaviour
    {
    }
}
