using System.Collections;
using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// Title UI 등장 연출: I'M 로고 → Better than You 로고 → 버튼이 옆에서 차례로 날아온다.
    /// 오브젝트의 위치와 크기만 바꾸고, 끝나면 원래 값으로 돌려 둔다.
    /// SetActive는 건드리지 않는다 (TitleConnectionUI가 버튼을 켜고 끈다).
    /// </summary>
    public class TitleUIFlyIn : MonoBehaviour
    {
        public enum FlyFrom { Left, Right, Bottom, Top }

        [System.Serializable]
        public class FlyItem
        {
            public RectTransform target;
            public FlyFrom from = FlyFrom.Left;
            [Tooltip("버튼 등장 시작부터 이 항목이 출발하기까지(초).")]
            public float delay;
            [HideInInspector] public Vector2 home;
        }

        [Header("로고")]
        [SerializeField] private RectTransform imLogo;
        [SerializeField] private RectTransform mainLogo;
        [SerializeField] private float popDuration = 0.35f;
        [Tooltip("I'M 이 뜬 뒤 Better than You 로고까지(초).")]
        [SerializeField] private float mainLogoDelay = 1.0f;
        [Tooltip("Better than You 로고 뒤 버튼이 날아오기 시작할 때까지(초).")]
        [SerializeField] private float buttonsDelay = 0.8f;

        [Header("버튼")]
        [SerializeField] private FlyItem[] items;
        [SerializeField] private float flyDuration = 0.4f;
        [SerializeField] private float flyDistance = 1400f;

        private Vector3 imScale = Vector3.one;
        private Vector3 mainScale = Vector3.one;
        private bool captured;
        private Coroutine running;

        private void Capture()
        {
            if (captured) return;
            captured = true;
            if (imLogo != null) imScale = imLogo.localScale;
            if (mainLogo != null) mainScale = mainLogo.localScale;
            if (items == null) return;
            foreach (var it in items)
                if (it.target != null) it.home = it.target.anchoredPosition;
        }

        /// <summary>등장 전 상태: 로고는 크기 0, 버튼은 화면 밖.</summary>
        public void Hide()
        {
            Capture();
            if (imLogo != null) imLogo.localScale = Vector3.zero;
            if (mainLogo != null) mainLogo.localScale = Vector3.zero;
            if (items == null) return;
            foreach (var it in items)
                if (it.target != null) it.target.anchoredPosition = it.home + Offset(it.from);
        }

        /// <summary>모두 제자리 (Skip, 두 번째 입장).</summary>
        public void ShowImmediate()
        {
            Capture();
            // Run이 띄운 Pop/Fly까지 모두 멈춘다 (UI 연출 중 Skip).
            StopAllCoroutines();
            running = null;
            if (imLogo != null) imLogo.localScale = imScale;
            if (mainLogo != null) mainLogo.localScale = mainScale;
            if (items == null) return;
            foreach (var it in items)
                if (it.target != null) it.target.anchoredPosition = it.home;
        }

        /// <summary>등장 연출 시작. 끝나면 onDone을 부른다.</summary>
        public void Play(System.Action onDone)
        {
            Capture();
            Hide();
            StopAllCoroutines();
            running = StartCoroutine(Run(onDone));
        }

        private IEnumerator Run(System.Action onDone)
        {
            StartCoroutine(Pop(imLogo, imScale));
            yield return Wait(mainLogoDelay);
            StartCoroutine(Pop(mainLogo, mainScale));
            yield return Wait(buttonsDelay);

            float last = 0f;
            if (items != null)
            {
                foreach (var it in items)
                {
                    if (it.target == null) continue;
                    StartCoroutine(Fly(it));
                    last = Mathf.Max(last, it.delay);
                }
            }
            yield return Wait(last + flyDuration);
            running = null;
            onDone?.Invoke();
        }

        private IEnumerator Pop(RectTransform t, Vector3 target)
        {
            if (t == null) yield break;
            float time = 0f;
            while (time < popDuration)
            {
                time += UnityEngine.Time.unscaledDeltaTime;
                float k = EaseOutBack(Mathf.Clamp01(time / popDuration), 2.2f);
                t.localScale = target * k;
                yield return null;
            }
            t.localScale = target;
        }

        private IEnumerator Fly(FlyItem it)
        {
            yield return Wait(it.delay);
            Vector2 start = it.home + Offset(it.from);
            float time = 0f;
            while (time < flyDuration)
            {
                time += UnityEngine.Time.unscaledDeltaTime;
                float k = EaseOutBack(Mathf.Clamp01(time / flyDuration), 1.2f);
                it.target.anchoredPosition = Vector2.LerpUnclamped(start, it.home, k);
                yield return null;
            }
            it.target.anchoredPosition = it.home;
        }

        private Vector2 Offset(FlyFrom from)
        {
            switch (from)
            {
                case FlyFrom.Left: return new Vector2(-flyDistance, 0f);
                case FlyFrom.Right: return new Vector2(flyDistance, 0f);
                case FlyFrom.Bottom: return new Vector2(0f, -flyDistance * 0.6f);
                default: return new Vector2(0f, flyDistance * 0.6f);
            }
        }

        private static IEnumerator Wait(float seconds)
        {
            float t = 0f;
            while (t < seconds) { t += UnityEngine.Time.unscaledDeltaTime; yield return null; }
        }

        private static float EaseOutBack(float x, float s)
        {
            float c3 = s + 1f;
            return 1f + c3 * Mathf.Pow(x - 1f, 3f) + s * Mathf.Pow(x - 1f, 2f);
        }
    }
}
