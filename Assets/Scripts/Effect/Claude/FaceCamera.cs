using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// 이 오브젝트의 회전을 이 화면의 카메라(Camera.main)와 같게 맞춘다.
    /// 로컬 XY 평면이 화면과 평행해져서, 평면으로 만든 2D 이펙트(보호막 등)가 어느 방향에서도 정면으로 보인다.
    /// 각 Client가 자기 카메라 기준으로만 돌리므로 네트워크 동기화는 없다. 위치는 바꾸지 않는다.
    /// </summary>
    public class FaceCamera : MonoBehaviour
    {
        Camera cam;

        void LateUpdate()
        {
            if (cam == null || !cam.isActiveAndEnabled) cam = Camera.main;
            if (cam == null) return;
            transform.rotation = cam.transform.rotation;
        }
    }
}
