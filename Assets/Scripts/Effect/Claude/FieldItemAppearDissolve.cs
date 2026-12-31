using UnityEngine;

namespace ClaudeScript
{
    // 필드 아이템 등장 Dissolve 연결 (2026-12-27, claude/FieldItemAppearEffectRequest.md)
    // Pickup의 Visual에 DissolveDriver와 함께 둔다. 루트의 FieldItemAppear 진행도(0 → 1)를 매 프레임 DissolveDriver에 넣는다.
    // 등장 연출이 없는 Pickup(처음 배치, Scene에 직접 놓은 것)은 진행도가 처음부터 1이라 아무것도 하지 않는다.
    // Pool에서 다시 꺼내 등장하면 진행도가 다시 0부터 올라가므로 처음부터 재생된다.
    // LateUpdate: PickupSpinner가 Visual을 돌린 뒤의 위치로 높이를 잰다.
    public class FieldItemAppearDissolve : MonoBehaviour
    {
        [SerializeField] private DissolveDriver driver;

        private FieldItemAppear appear;

        private void Awake()
        {
            if (driver == null) driver = GetComponent<DissolveDriver>();
            appear = GetComponentInParent<FieldItemAppear>();
        }

        private void OnEnable()
        {
            if (appear != null) appear.AppearStarted += OnAppearStarted;
        }

        private void OnDisable()
        {
            if (appear != null) appear.AppearStarted -= OnAppearStarted;
            if (driver != null) driver.End();
        }

        // 등장이 시작된 순간 바로 숨긴다 (첫 프레임에 다 보였다가 사라지지 않게)
        private void OnAppearStarted(float remaining)
        {
            Apply();
        }

        private void LateUpdate()
        {
            Apply();
        }

        private void Apply()
        {
            if (appear == null || driver == null)
            {
                return;
            }

            float progress = appear.AppearProgress;
            if (progress < 1f)
            {
                driver.Begin();
                driver.SetProgress(progress);
            }
            else if (driver.IsActive)
            {
                driver.End();
            }
        }
    }
}
