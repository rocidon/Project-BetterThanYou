using System.Collections.Generic;
using UnityEngine;

namespace ClaudeScript
{
    // 탐지 시스템 (Scene 싱글톤). 피격 대상(Player) 목록만 가진다.
    // Player가 서버에서 Spawn될 때 등록하고 Despawn될 때 해제한다. AttackTracker가 공격 판정 중 이 목록의 대상마다 부위 판정을 질의한다.
    // 벽 같은 막는 오브젝트는 등록하지 않는다. AttackTracker가 물리 질의로 직접 찾는다 (피격 판정 재설계, 2026-12-24).
    // (리팩토링: SettingTest.ColliderDetectorTest → ColliderDetector → DetectSystem(사용자 결정, 2026-12-24). 쓰지 않던 물리 질의 코드는 지웠다)
    public class DetectSystem : MonoBehaviour
    {
        public static DetectSystem Instance { get { return instance; } }
        private static DetectSystem instance;

        private readonly List<IHurtTarget> hurtTargets = new List<IHurtTarget>();

        public IReadOnlyList<IHurtTarget> HurtTargets { get { return hurtTargets; } }

        private void Awake()
        {
            if (instance == null)
            {
                instance = this;
            }
            else
            {
                Destroy(this);
            }
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }

        public void RegisterHurtTarget(IHurtTarget target)
        {
            if (target == null || hurtTargets.Contains(target))
            {
                return;
            }

            hurtTargets.Add(target);
        }

        public void UnregisterHurtTarget(IHurtTarget target)
        {
            hurtTargets.Remove(target);
        }
    }
}
