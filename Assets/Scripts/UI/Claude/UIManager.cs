using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// Client가 사용하는 UI를 Component로 참조하고, 전달받은 데이터를 각 UI에 주입한다.
    /// 초기화는 GameClient가 호출한다.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        [Header("UI Components")]
        [SerializeField] private HealthBarUI healthBar;
        [SerializeField] private CrosshairUI crosshair;
        [SerializeField] private InteractionPromptUI interactionPrompt;
        [SerializeField] private WeaponInfoUI weaponInfo;
        [SerializeField] private MenuUI menu;
        [SerializeField] private ShieldBarUI shieldBar; // 선택. 보호막 표시 (claude/ShieldUIRequest.md)
        [SerializeField] private BuffIconsUI buffIcons; // 선택. 받은 버프 칸 (체력 바 오른쪽)
        [SerializeField] private CooldownIconsUI cooldownIcons; // 선택. 공격 쿨타임 칸 (무기 정보 창 위)

        /// <summary>게임 내 메뉴. 다른 담당이 이벤트(OpenStateChanged, LeaveRequested, QuitRequested)를 구독할 때 쓴다.</summary>
        public MenuUI Menu => menu;

        public void Initialize(IReadOnlyRuntimeData playerData, PlayerInteraction interaction, IReadOnlyWeaponDisplayData weaponData)
        {
            healthBar.Initialize(playerData);
            crosshair.Show();
            interactionPrompt.Bind(interaction);
            weaponInfo.Initialize(weaponData); // null이면 기본 문구(UNARMED)
            if (cooldownIcons != null) cooldownIcons.Initialize(weaponData);

            // 보호막·버프 칸: 내 Player 루트의 PlayerItemEffects. 없으면 표시하지 않는다.
            var player = playerData as Component;
            var itemEffects = player != null ? player.GetComponent<PlayerItemEffects>() : null;
            if (shieldBar != null) shieldBar.Bind(itemEffects);
            if (buffIcons != null) buffIcons.Bind(itemEffects);
        }
    }
}
