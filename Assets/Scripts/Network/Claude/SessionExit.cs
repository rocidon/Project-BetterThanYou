using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ClaudeScript
{
    /// <summary>
    /// 세션 종료(매치 나가기, 게임 종료)를 맡는다.
    /// 메뉴 버튼(GameClient가 연결)과 Host 이탈 후 자동 귀환에서 호출한다. (EntrySystem.md "나가기 / Title 귀환")
    /// </summary>
    public static class SessionExit
    {
        public const string TitleSceneName = "Title";

        /// <summary>로컬이 스스로 나가는 중인지. 이 동안의 끊김은 상대 이탈로 처리하지 않는다.</summary>
        public static bool IsLeaving { get; private set; }

        /// <summary>Title에 돌아왔을 때 보여 줄 문구 (2026-12-29). TitleConnectionUI가 TakePendingMessage로 한 번 읽는다.</summary>
        private static string pendingMessage;
        private static TitleStatusKind pendingKind;

        // Domain Reload를 끈 Play 모드에서도 이전 값이 남지 않게 한다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            IsLeaving = false;
            pendingMessage = null;
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        /// <summary>Title로 돌아가며 Title 문구 상자에 message를 보인다 (Room에서 나감, Host가 방을 닫음 등).</summary>
        public static void LeaveToTitle(string message, TitleStatusKind kind)
        {
            if (IsLeaving)
            {
                return;
            }
            pendingMessage = message;
            pendingKind = kind;
            LeaveToTitle();
        }

        /// <summary>남겨 둔 문구를 꺼낸다(한 번만). 없으면 false.</summary>
        public static bool TakePendingMessage(out string message, out TitleStatusKind kind)
        {
            message = pendingMessage;
            kind = pendingKind;
            pendingMessage = null;
            return !string.IsNullOrEmpty(message);
        }

        /// <summary>
        /// 네트워크를 끄고 NetworkManager를 정리한 뒤 Title로 돌아간다.
        /// </summary>
        public static void LeaveToTitle()
        {
            if (IsLeaving)
            {
                return;
            }
            IsLeaving = true;
            SceneManager.sceneLoaded += HandleSceneLoaded;

            ShutdownNetwork(true);

            // 카메라가 잠근 커서를 풀어 Title 버튼을 누를 수 있게 한다.
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // 네트워크 Scene 로드가 아니라 일반 로드로 이동한다(네트워크는 이미 꺼짐).
            SceneManager.LoadScene(TitleSceneName, LoadSceneMode.Single);
        }

        /// <summary>
        /// 네트워크를 정상 종료한 뒤 게임을 끈다. 에디터에서는 Play 모드를 끈다.
        /// </summary>
        public static void QuitGame()
        {
            if (IsLeaving)
            {
                return;
            }
            IsLeaving = true;

            ShutdownNetwork(false);

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // destroyManager: NetworkManager는 DontDestroyOnLoad라 Title로 가도 남는다.
        // Title에도 NetworkManager가 있으므로 두 개가 되지 않게 파괴한다.
        private static void ShutdownNetwork(bool destroyManager)
        {
            var networkManager = NetworkManager.Singleton;
            if (networkManager == null)
            {
                return;
            }

            if (networkManager.IsListening)
            {
                networkManager.Shutdown();
            }

            if (destroyManager)
            {
                Object.Destroy(networkManager.gameObject);
            }
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != TitleSceneName)
            {
                return;
            }
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            IsLeaving = false;
        }
    }
}
