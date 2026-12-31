using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// 연출용 인물(TitlePlayer, TitleOtherPlayer)이 게임 공격 클립(예: Flying Kick)을 재생할 때
    /// 클립 안의 판정 이벤트를 받아 아무것도 하지 않는다. 받는 곳이 없으면 콘솔에 오류가 쌓인다.
    /// </summary>
    public class DirectionAnimationEventSink : MonoBehaviour
    {
        public void OnStartAttackTracking() { }
        public void OnStopAttackTracking() { }
        public void OnThrowProjectile() { }
        public void OnSwapWeaponToLeftHand() { }
    }
}
