using UnityEngine;

namespace ClaudeScript
{
    // 이펙트를 바로 지우지 않고 꼬리를 남긴 채 사라지게 한다 (2026-12-25, WeaponEffect.md "A. 꼬리 소멸")
    // 1. 붙어 있던 곳에서 떼어 낸다 (그 자리에 남는다)
    // 2. TrailRenderer는 새로 그리지 않고(emitting = false), 파티클은 방출만 멈춘다(이미 나온 입자는 수명대로). 그 밖의 Renderer는 바로 끈다
    // 3. 남은 꼬리가 사라질 시간(Trail time, 파티클 최대 수명 중 긴 것, 최대 MaxFadeTime) 뒤 지운다
    // 비활성화 중(OnDisable)에는 부모를 바꿀 수 없으므로 부르지 않는다 (그때는 바로 Destroy)
    public static class EffectFade
    {
        public const float MaxFadeTime = 3f;

        public static void Release(GameObject effect)
        {
            Release(effect, MaxFadeTime);
        }

        // maxFadeTime: 남은 꼬리를 기다리는 최대 시간 (초). 차지처럼 바로 사라져야 하는 이펙트는 짧게 준다 (2026-12-26)
        public static void Release(GameObject effect, float maxFadeTime)
        {
            if (effect == null)
            {
                return;
            }

            effect.transform.SetParent(null, true);
            float wait = 0f;

            TrailRenderer[] trails = effect.GetComponentsInChildren<TrailRenderer>();
            for (int i = 0; i < trails.Length; i++)
            {
                trails[i].emitting = false;
                wait = Mathf.Max(wait, trails[i].time);
            }

            ParticleSystem[] particles = effect.GetComponentsInChildren<ParticleSystem>();
            for (int i = 0; i < particles.Length; i++)
            {
                particles[i].Stop(false, ParticleSystemStopBehavior.StopEmitting);
                ParticleSystem.MainModule main = particles[i].main;
                float speed = main.simulationSpeed > 0.0001f ? main.simulationSpeed : 1f;
                wait = Mathf.Max(wait, MaxLifetime(main.startLifetime) / speed);
            }

            Renderer[] renderers = effect.GetComponentsInChildren<Renderer>();
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] is TrailRenderer || renderers[i] is ParticleSystemRenderer)
                {
                    continue;
                }

                renderers[i].enabled = false;
            }

            Object.Destroy(effect, Mathf.Clamp(wait, 0f, Mathf.Max(0f, maxFadeTime)));
        }

        private static float MaxLifetime(ParticleSystem.MinMaxCurve lifetime)
        {
            switch (lifetime.mode)
            {
                case ParticleSystemCurveMode.Constant: return lifetime.constant;
                case ParticleSystemCurveMode.TwoConstants: return lifetime.constantMax;
                default: return lifetime.curveMultiplier;
            }
        }
    }
}
