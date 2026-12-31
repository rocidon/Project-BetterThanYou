using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 체력 바 UI. fill의 RectTransform 앵커로 비율을 표현하므로 스프라이트가 필요 없다.
/// </summary>
public class HealthBarUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private RectTransform fill;
    [SerializeField] private Image fillImage;

    [Header("Values")]
    [SerializeField] private float maxHealth = 100f;
    [SerializeField, Range(0f, 1f)] private float startRatio = 1f;

    [Header("Appearance")]
    [SerializeField] private Color fullColor = new Color(0.2f, 0.8f, 0.3f);
    [SerializeField] private Color lowColor = new Color(0.85f, 0.2f, 0.2f);
    [SerializeField] private float smoothSpeed = 8f;

    private float currentHealth;
    private float displayedRatio;

    public float Ratio => maxHealth > 0f ? currentHealth / maxHealth : 0f;

    private void Awake()
    {
        currentHealth = maxHealth * startRatio;
        displayedRatio = Ratio;
        Apply(displayedRatio);
    }

    private void Update()
    {
        if (Mathf.Approximately(displayedRatio, Ratio)) return;

        displayedRatio = Mathf.Lerp(displayedRatio, Ratio, smoothSpeed * Time.unscaledDeltaTime);
        if (Mathf.Abs(displayedRatio - Ratio) < 0.001f) displayedRatio = Ratio;
        Apply(displayedRatio);
    }

    public void SetMaxHealth(float value, bool refill = true)
    {
        maxHealth = Mathf.Max(1f, value);
        currentHealth = refill ? maxHealth : Mathf.Min(currentHealth, maxHealth);
    }

    public void SetHealth(float value)
    {
        currentHealth = Mathf.Clamp(value, 0f, maxHealth);
    }

    private void Apply(float ratio)
    {
        if (fill != null)
        {
            Vector2 anchorMax = fill.anchorMax;
            anchorMax.x = Mathf.Clamp01(ratio);
            fill.anchorMax = anchorMax;
        }

        if (fillImage != null)
        {
            fillImage.color = Color.Lerp(lowColor, fullColor, ratio);
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        maxHealth = Mathf.Max(1f, maxHealth);
        Apply(startRatio);
    }
#endif
}
