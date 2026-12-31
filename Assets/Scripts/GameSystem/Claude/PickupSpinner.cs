using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// 필드 아이템(Pickup)의 Visual이 기울어진 채 수직축(Y)을 기준으로 계속 도는 시각 연출.
    /// Visual에 붙인다. 게임 상태나 네트워크와 무관하고, 각 Client가 시간으로 계산한다.
    /// WeaponPickup의 포커스 확대(localScale)와 InteractionPoint(위치)에는 영향이 없다.
    /// </summary>
    public class PickupSpinner : MonoBehaviour
    {
        [SerializeField] private Vector3 tiltEuler = new Vector3(0f, 0f, 45f); // 눕힌 기울기. 모델의 길쭉한 방향에 맞춰 조정한다
        [SerializeField] private float spinSpeed = 90f;                        // 초당 회전 각도

        private void Update()
        {
            float angle = (Time.time * spinSpeed) % 360f;
            transform.localRotation = Quaternion.AngleAxis(angle, Vector3.up) * Quaternion.Euler(tiltEuler);
        }
    }
}
