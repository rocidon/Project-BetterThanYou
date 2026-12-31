using UnityEngine;

namespace ClaudeScript
{
    // 버려진 무기 모델이 녹아 사라지는 연출 (2026-12-27, claude/WeaponBreakDissolveRequest.md).
    // PlayerWeaponHolder.WeaponBrokenRpc가 모든 화면에서 만든 모델 사본에 붙인다. Player와 관계없는 월드 오브젝트라 사망·재시작·줍기와 상관없이 혼자 사라진다.
    // DissolveDriver(이펙트 담당)를 실행 중에 붙이고 SetTemplate → Begin → 진행도 1 → endProgress → Destroy.
    public class WeaponBreakDissolve : MonoBehaviour
    {
        private DissolveDriver driver;
        private float duration = 1f;
        private float endProgress;
        private float elapsed;

        public static void Play(GameObject model, Material template, float duration, float endProgress)
        {
            if (model == null)
            {
                return;
            }

            WeaponBreakDissolve fade = model.AddComponent<WeaponBreakDissolve>();
            fade.duration = Mathf.Max(0.01f, duration);
            fade.endProgress = Mathf.Clamp01(endProgress);
            fade.driver = model.AddComponent<DissolveDriver>();
            fade.driver.SetTemplate(template);
            fade.driver.Begin();
            fade.driver.SetProgress(1f);
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            if (driver != null)
            {
                driver.SetProgress(Mathf.Lerp(1f, endProgress, t));
            }

            if (t >= 1f)
            {
                Destroy(gameObject);
            }
        }
    }
}
