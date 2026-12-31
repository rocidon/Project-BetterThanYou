using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ClaudeScript
{
    // FPS·Ping 표시 (2026-12-28, 사용자 요청). 어떤 시스템에도 속하지 않는다.
    // - 게임이 시작되면 스스로 하나 생기고 Scene이 바뀌어도 남는다 (Scene 배치·Prefab·UI 연결 없음)
    // - OnGUI로 화면 오른쪽 위에 그린다 (Canvas·폰트 에셋 없음, 다른 UI와 겹치지 않게)
    // - F3으로 켜고 끈다. 처음에는 켜진 상태. 실제 빌드에도 들어간다
    // - FPS: 0.5초 평균 (실제 시간 기준). Ping: Client는 Transport의 서버 왕복 시간(RTT), Host는 "-" (자기 자신이 서버)
    // 문서: claude/PerformanceOverlay.md
    public class PerformanceOverlay : MonoBehaviour
    {
        // 바꾸기 쉽게 모아 둔 값
        private const float SampleInterval = 0.5f;   // FPS 평균 구간 (초)
        private const float PingInterval = 0.5f;     // Ping 갱신 간격 (초)
        private const float FpsWarn = 60f;           // 이 아래면 노랑
        private const float FpsBad = 30f;            // 이 아래면 빨강
        private const float PingWarn = 80f;          // 이 위면 노랑 (ms)
        private const float PingBad = 150f;          // 이 위면 빨강 (ms)
        private const bool StartVisible = true;

        private static PerformanceOverlay instance;

        private bool visible = StartVisible;
        private float sampleTime;
        private int sampleFrames;
        private float fps;
        private float frameMs;
        private float pingTimer;
        private string pingText = "Ping -";
        private Color pingColor = Color.white;
        private GUIStyle style;
        private GUIStyle shadowStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (instance != null)
            {
                return;
            }

            GameObject go = new GameObject("[PerformanceOverlay]");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<PerformanceOverlay>();
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f3Key.wasPressedThisFrame)
            {
                visible = !visible;
            }

            sampleFrames++;
            sampleTime += Time.unscaledDeltaTime;
            if (sampleTime >= SampleInterval)
            {
                fps = sampleFrames / sampleTime;
                frameMs = sampleTime * 1000f / sampleFrames;
                sampleFrames = 0;
                sampleTime = 0f;
            }

            pingTimer -= Time.unscaledDeltaTime;
            if (pingTimer <= 0f)
            {
                pingTimer = PingInterval;
                UpdatePing();
            }
        }

        private void UpdatePing()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsListening)
            {
                pingText = "Ping - (Offline)";
                pingColor = Color.white;
                return;
            }

            if (manager.IsServer)
            {
                pingText = "Ping - (Host)";
                pingColor = Color.white;
                return;
            }

            if (!manager.IsConnectedClient || manager.NetworkConfig.NetworkTransport == null)
            {
                pingText = "Ping - (Connecting)";
                pingColor = Color.white;
                return;
            }

            ulong rtt = manager.NetworkConfig.NetworkTransport.GetCurrentRtt(NetworkManager.ServerClientId);
            pingText = "Ping " + rtt + " ms";
            pingColor = rtt > PingBad ? Color.red : (rtt > PingWarn ? Color.yellow : Color.white);
        }

        private void OnGUI()
        {
            if (!visible)
            {
                return;
            }

            int fontSize = Mathf.Max(12, Screen.height / 45);
            if (style == null || style.fontSize != fontSize)
            {
                style = new GUIStyle(GUI.skin.label);
                style.fontSize = fontSize;
                style.fontStyle = FontStyle.Bold;
                style.alignment = TextAnchor.UpperRight;
                shadowStyle = new GUIStyle(style);
                shadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
            }

            float width = fontSize * 12f;
            float line = fontSize * 1.4f;
            float x = Screen.width - width - 10f;
            float y = 8f;

            Color fpsColor = fps < FpsBad ? Color.red : (fps < FpsWarn ? Color.yellow : Color.white);
            DrawLine(new Rect(x, y, width, line), "FPS " + Mathf.RoundToInt(fps) + " (" + frameMs.ToString("0.0") + " ms)", fpsColor);
            DrawLine(new Rect(x, y + line, width, line), pingText, pingColor);
        }

        private void DrawLine(Rect rect, string text, Color color)
        {
            GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), text, shadowStyle); // 밝은 배경에서도 보이게 그림자
            style.normal.textColor = color;
            GUI.Label(rect, text, style);
        }
    }
}
