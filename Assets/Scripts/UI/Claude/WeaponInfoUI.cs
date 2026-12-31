using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ClaudeScript
{
    /// <summary>
    /// 화면 오른쪽 아래의 장착 무기 정보 표시.
    /// IReadOnlyWeaponDisplayData를 받아 구독하고, 바뀔 때마다 이름, 아이콘, 남은 수(AMMO)를 갱신한다.
    /// 데이터가 연결되기 전에는 기본 문구를 표시한다.
    /// </summary>
    public class WeaponInfoUI : MonoBehaviour
    {
        [Header("UI")]
        [SerializeField] private TMP_Text weaponNameText;
        [SerializeField] private Image weaponIcon; // 선택. 비어 있으면 아이콘을 다루지 않는다
        [SerializeField] private TMP_Text ammoText; // 선택. AMMO 칸의 값. 받은 문자열을 그대로 표시한다

        [Header("Default")]
        [SerializeField] private string defaultText = "UNARMED";
        [SerializeField] private string defaultAmmoText = "-";

        private IReadOnlyWeaponDisplayData data;

        private void Awake()
        {
            Apply(null, null);
            ApplyAmmo(null);
        }

        public void Initialize(IReadOnlyWeaponDisplayData weaponData)
        {
            Unbind();
            data = weaponData;
            if (data == null)
            {
                Apply(null, null);
                ApplyAmmo(null);
                return;
            }

            data.WeaponChanged += Refresh;
            data.AmmoChanged += RefreshAmmo;
            Refresh();
        }

        // 무기가 바뀌면 남은 수도 다시 읽는다(무기 담당: WeaponChanged 시점에 AmmoText가 새 무기 종류로 바뀐다).
        private void Refresh()
        {
            if (data == null) return;
            Apply(data.WeaponName, data.WeaponIcon);
            ApplyAmmo(data.AmmoText);
        }

        private void RefreshAmmo()
        {
            if (data == null) return;
            ApplyAmmo(data.AmmoText);
        }

        private void Apply(string weaponName, Sprite icon)
        {
            if (weaponNameText != null)
                weaponNameText.text = string.IsNullOrEmpty(weaponName) ? defaultText : weaponName;

            if (weaponIcon != null)
            {
                weaponIcon.sprite = icon;
                weaponIcon.enabled = icon != null;
            }
        }

        private void ApplyAmmo(string text)
        {
            if (ammoText != null)
                ammoText.text = string.IsNullOrEmpty(text) ? defaultAmmoText : text;
        }

        private void Unbind()
        {
            if (data != null)
            {
                data.WeaponChanged -= Refresh;
                data.AmmoChanged -= RefreshAmmo;
            }
            data = null;
        }

        private void OnDestroy()
        {
            Unbind();
        }
    }
}
