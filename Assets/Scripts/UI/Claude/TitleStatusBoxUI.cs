using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ClaudeScript
{
    /// <summary>
    /// Title 상태 문구 상자. TitleConnectionUI.StatusChanged를 구독해 문구 종류(안내 / 진행 중 / 오류)에 따라
    /// 색 막대, 아이콘, 문구 색을 바꾼다. 문구 내용은 TitleConnectionUI가 StatusText에 직접 넣는다. (claude/EntryUIRequest.md)
    /// </summary>
    public class TitleStatusBoxUI : MonoBehaviour
    {
        [Header("Data")]
        [SerializeField] private TitleConnectionUI title; // 비어 있으면 Scene에서 찾는다

        [Header("UI")]
        [SerializeField] private Image accentBar;
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private Graphic[] frameLines; // 흰색 틀 선. 문구 종류 색으로 물들인다

        [Header("Info")]
        [SerializeField] private Color infoColor = new Color(0.35f, 0.9f, 1f);
        [SerializeField] private Sprite infoIcon;

        [Header("Progress")]
        [SerializeField] private Color progressColor = new Color(0.91f, 0.93f, 0.96f);
        [SerializeField] private Sprite progressIcon;

        [Header("Error")]
        [SerializeField] private Color errorColor = new Color(1f, 0.54f, 0.24f);
        [SerializeField] private Sprite errorIcon;

        [Header("Text Color")]
        [SerializeField] private Color normalTextColor = new Color(0.85f, 0.9f, 0.95f);
        [SerializeField] private Color errorTextColor = new Color(1f, 0.7f, 0.48f);

        private void Start()
        {
            if (title == null) title = FindAnyObjectByType<TitleConnectionUI>();
            if (title == null) return;

            title.StatusChanged += Show;
            Show(title.CurrentStatus, title.CurrentStatusKind); // 첫 문구는 Awake에서 나오므로 한 번 그린다
        }

        private void OnDestroy()
        {
            if (title != null) title.StatusChanged -= Show;
        }

        private void Show(string message, TitleStatusKind kind)
        {
            Color color;
            Sprite sprite;
            switch (kind)
            {
                case TitleStatusKind.Progress: color = progressColor; sprite = progressIcon; break;
                case TitleStatusKind.Error: color = errorColor; sprite = errorIcon; break;
                default: color = infoColor; sprite = infoIcon; break;
            }

            if (accentBar != null) accentBar.color = color;
            if (frameLines != null)
            {
                foreach (var line in frameLines)
                {
                    if (line != null) line.color = color;
                }
            }
            if (icon != null)
            {
                icon.sprite = sprite;
                icon.color = color;
                icon.enabled = sprite != null;
            }
            if (statusText != null) statusText.color = kind == TitleStatusKind.Error ? errorTextColor : normalTextColor;
        }
    }
}
