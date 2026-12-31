using System.Collections;
using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// Title의 Join 펼침 연출(연출 담당, 연출/TitleJoinReveal.md).
    /// 칸이 켜지면(OnEnable) origin(Join 버튼)의 오른쪽 끝에서 작고 투명하게 출발해 원래 자리로 나온다.
    /// Close()를 부르면 origin으로 빨려 들어간 뒤 스스로 꺼진다. Open()은 켜기 + 나오기(접히는 도중이면 되돌아 나온다).
    /// 켜고 끄는 판단은 UI 쪽(TitleJoinToggleUI)이 한다. 이 컴포넌트는 모양만 바꾼다.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class TitleJoinRevealFx : MonoBehaviour
    {
        [SerializeField] private RectTransform origin;          // 나오는 곳 (JoinButton)
        [SerializeField] private float openDuration = 0.25f;
        [SerializeField] private float closeDuration = 0.18f;
        [SerializeField] private float openDelay = 0f;
        [SerializeField] private float closeDelay = 0f;
        [SerializeField] private Vector2 startScale = new Vector2(0.15f, 0.6f);
        [SerializeField] private float overshoot = 1.6f;          // 나올 때 크기가 살짝 넘치는 정도

        private RectTransform rt;
        private CanvasGroup group;
        private Vector2 homePosition;
        private Vector3 homeScale;
        private bool initialized;
        private float progress = 1f;   // 0 = 접힘(origin), 1 = 펼침(원래 자리)
        private Coroutine running;

        private void Awake()
        {
            Init();
        }

        private void Init()
        {
            if (initialized) return;
            initialized = true;
            rt = (RectTransform)transform;
            group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            homePosition = rt.anchoredPosition;
            homeScale = rt.localScale;
        }

        private void OnEnable()
        {
            Init();
            // Scene이 열릴 때 처음 켜지는 것은 연출하지 않는다(곧 UI 쪽이 접는다)
            if (Time.timeSinceLevelLoad < 0.1f || origin == null)
            {
                SetProgress(1f);
                return;
            }
            SetProgress(0f);
            Animate(1f, openDuration, openDelay, false);
        }

        private void OnDisable()
        {
            running = null;
            SetProgress(1f);   // 다음에 켤 때 원래 값에서 시작
        }

        /// <summary>켜고 나온다. 접히는 도중이면 그 자리에서 되돌아 나온다.</summary>
        public void Open()
        {
            Init();
            if (!gameObject.activeSelf) { gameObject.SetActive(true); return; }   // OnEnable이 나오기를 한다
            Animate(1f, openDuration, 0f, false);
        }

        /// <summary>origin으로 빨려 들어간 뒤 꺼진다. 연출할 수 없는 상태면 바로 끈다.</summary>
        public void Close()
        {
            Init();
            if (!gameObject.activeInHierarchy || origin == null || Time.timeSinceLevelLoad < 0.1f)
            {
                gameObject.SetActive(false);
                return;
            }
            Animate(0f, closeDuration, closeDelay, true);
        }

        private void Animate(float target, float duration, float delay, bool disableAtEnd)
        {
            if (running != null) StopCoroutine(running);
            running = StartCoroutine(Run(target, duration, delay, disableAtEnd));
        }

        private IEnumerator Run(float target, float duration, float delay, bool disableAtEnd)
        {
            group.interactable = !disableAtEnd;
            group.blocksRaycasts = !disableAtEnd;
            if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
            float speed = duration > 0f ? 1f / duration : 1000f;
            while (!Mathf.Approximately(progress, target))
            {
                SetProgress(Mathf.MoveTowards(progress, target, speed * Time.unscaledDeltaTime));
                yield return null;
            }
            running = null;
            if (disableAtEnd) gameObject.SetActive(false);
        }

        private void SetProgress(float p)
        {
            progress = p;
            if (rt == null) return;
            if (origin == null || p >= 1f)
            {
                rt.anchoredPosition = homePosition;
                rt.localScale = homeScale;
                if (group != null) { group.alpha = 1f; group.interactable = true; group.blocksRaycasts = true; }
                return;
            }
            float move = 1f - Mathf.Pow(1f - p, 3f);                 // 빠르게 나와 천천히 멈춤
            float c = overshoot;
            float back = 1f + (c + 1f) * Mathf.Pow(p - 1f, 3f) + c * Mathf.Pow(p - 1f, 2f); // 살짝 넘침
            rt.anchoredPosition = Vector2.LerpUnclamped(StartPosition(), homePosition, move);
            rt.localScale = new Vector3(homeScale.x * Mathf.LerpUnclamped(startScale.x, 1f, back),
                                        homeScale.y * Mathf.LerpUnclamped(startScale.y, 1f, back),
                                        homeScale.z);
            group.alpha = Mathf.Clamp01(p * 2.5f);
        }

        // origin의 오른쪽 끝(세로 가운데)을 이 칸의 anchoredPosition 기준으로 바꾼다
        private Vector2 StartPosition()
        {
            var parent = rt.parent as RectTransform;
            if (parent == null) return homePosition;
            Vector3 world = origin.TransformPoint(new Vector3(origin.rect.xMax, origin.rect.center.y, 0f));
            Vector2 local = parent.InverseTransformPoint(world);
            // 이 칸의 왼쪽 끝이 origin 오른쪽 끝에 닿게(작아진 크기 기준)
            float halfWidth = rt.rect.width * homeScale.x * startScale.x * rt.pivot.x;
            local.x += halfWidth;
            Vector2 homeLocal = (Vector2)rt.localPosition - (rt.anchoredPosition - homePosition);
            return homePosition + (local - homeLocal);
        }
    }
}
