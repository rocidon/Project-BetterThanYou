using System;
using Unity.Netcode;
using UnityEngine;

namespace ClaudeScript
{
    /// <summary>
    /// 필드 아이템의 등장(생성 연출) 상태. Pickup Prefab의 루트(NetworkObject와 같은 오브젝트)에 붙인다. (2026-12-26)
    /// - 서버가 Spawn 직전에 ArmAppear()를 부르면, Spawn되는 순간부터 appearDuration 동안 '등장 중'이다. 등장 중에는 보이지만 주울 수 없다.
    ///   값을 Spawn 전에 정하므로 등장 시각이 Spawn 메시지에 함께 담긴다. 원격 Client가 '다 보인 뒤 등장 시작'으로 튀지 않는다(코드 검토 반영).
    /// - 주울 수 있는지는 IsReady로 묻는다. Pickup의 CanInteract가 이것을 확인한다(claude/FieldItemAppearPickupRequest.md).
    /// - 연출(Dissolve 등)은 AppearStarted 이벤트와 AppearProgress(0 → 1)를 쓴다(claude/FieldItemAppearEffectRequest.md).
    /// - ArmAppear를 부르지 않은 아이템(처음 배치, Scene에 직접 놓은 것)은 바로 주울 수 있다.
    /// 끝나는 시각 하나만 동기화하고, 진행도는 각 화면이 NGO 서버 시간으로 계산한다(GameMatchRuler의 라운드 시간과 같은 방식).
    /// </summary>
    public class FieldItemAppear : NetworkBehaviour
    {
        [Tooltip("등장 연출 길이(초). 이 시간이 지나야 주울 수 있다. 연출(Dissolve) 길이에 맞춘다")]
        [SerializeField] private float appearDuration = 1.0f;

        // 등장이 끝나는 서버 시각. 0이면 등장 연출 없이 바로 주울 수 있다.
        private readonly NetworkVariable<double> readyTime = new NetworkVariable<double>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
            );

        private bool armed; // 서버 전용. 다음 Spawn 때 등장 연출을 시작한다

        /// <summary>등장이 끝나는 서버 시각. 0이면 등장 연출 없음.</summary>
        public double ReadyTime { get { return readyTime.Value; } }

        /// <summary>등장 연출이 시작될 때(모든 화면). 인자는 남은 연출 시간(초). 늦게 들어온 화면은 남은 시간만큼만 받는다.</summary>
        public event Action<float> AppearStarted;

        public float AppearDuration { get { return Mathf.Max(0f, appearDuration); } }

        /// <summary>주울 수 있는지. 등장 연출이 끝났거나 연출 없이 나왔으면 true.</summary>
        public bool IsReady { get { return !IsSpawned || NetworkManager.ServerTime.Time >= readyTime.Value; } }

        /// <summary>등장 진행도 0(시작) → 1(끝, 주울 수 있음). 등장 연출이 없으면 1.</summary>
        public float AppearProgress
        {
            get
            {
                if (!IsSpawned || AppearDuration <= 0f)
                {
                    return 1f;
                }
                double remaining = readyTime.Value - NetworkManager.ServerTime.Time;
                return Mathf.Clamp01(1f - (float)(remaining / AppearDuration));
            }
        }

        /// <summary>서버 전용. Spawn 직전에 부른다. 이번 Spawn부터 등장 연출을 시작한다(FieldItemSpawner.SpawnItem의 beforeSpawn).</summary>
        public void ArmAppear()
        {
            armed = true;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            readyTime.OnValueChanged += OnReadyTimeChanged;

            if (IsServer)
            {
                // Spawn 메시지가 나가기 전이라 여기서 정한 값이 Spawn 메시지에 담긴다.
                // ArmAppear가 없으면 0(바로 주울 수 있음). Pool에서 다시 꺼낼 때 남아 있던 이전 값도 여기서 지워진다.
                readyTime.Value = armed ? NetworkManager.ServerTime.Time + AppearDuration : 0;
                armed = false;
                if (!IsClient)
                {
                    return; // 전용 서버: 연출 없음
                }
                // Host: 값이 바뀌면 OnValueChanged로 연출이 시작된다. 값이 같으면(0 → 0) 연출 없음
            }
            else
            {
                RaiseIfAppearing(); // 원격 Client와 늦게 들어온 화면: Spawn 메시지의 값으로 연출을 시작한다
            }
        }

        public override void OnNetworkDespawn()
        {
            readyTime.OnValueChanged -= OnReadyTimeChanged;
            base.OnNetworkDespawn();
        }

        private void OnReadyTimeChanged(double previous, double current)
        {
            RaiseIfAppearing();
        }

        private void RaiseIfAppearing()
        {
            double remaining = readyTime.Value - NetworkManager.ServerTime.Time;
            if (remaining > 0)
            {
                AppearStarted?.Invoke((float)remaining);
            }
        }
    }
}
