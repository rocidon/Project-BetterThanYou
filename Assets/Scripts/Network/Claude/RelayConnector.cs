using System;
using System.Threading.Tasks;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;

namespace ClaudeScript
{
    /// <summary>
    /// Unity Relay 접속. 빌드(또는 에디터에서 RELAY_IN_EDITOR를 켰을 때) TitleConnectionUI가 쓴다.
    /// - Host: Relay 방(Allocation)을 만들고 Join Code를 받는다.
    /// - Client: Join Code로 Relay 방에 참가한다.
    /// 두 경우 모두 UnityTransport에 Relay 정보를 넣기까지만 하고, StartHost/StartClient는 호출한 쪽이 한다. (EntrySystem.md 참고)
    /// </summary>
    public static class RelayConnector
    {
        private const string ConnectionType = "dtls";
        private const int MaxClients = 1; // 1:1 대전 → Host 외 1명

        private static Task signInTask;

        /// <summary>UGS 초기화와 익명 로그인. 이미 끝났으면 바로 돌아온다. 실패하면 다음 호출에서 다시 시도한다.</summary>
        public static Task EnsureSignedInAsync()
        {
            if (signInTask == null || signInTask.IsFaulted || signInTask.IsCanceled)
            {
                signInTask = SignInAsync();
            }
            return signInTask;
        }

        /// <summary>Relay 방을 만들고 Transport에 넣은 뒤 Join Code를 돌려준다.</summary>
        public static async Task<string> CreateRoomAsync(UnityTransport transport)
        {
            await EnsureSignedInAsync();
            Allocation allocation = await RelayService.Instance.CreateAllocationAsync(MaxClients);
            string joinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
            transport.SetRelayServerData(allocation.ToRelayServerData(ConnectionType));
            return joinCode;
        }

        /// <summary>Join Code로 Relay 방에 참가하고 Transport에 넣는다. 없는 코드면 예외가 난다.</summary>
        public static async Task JoinRoomAsync(UnityTransport transport, string joinCode)
        {
            await EnsureSignedInAsync();
            JoinAllocation allocation = await RelayService.Instance.JoinAllocationAsync(joinCode);
            transport.SetRelayServerData(allocation.ToRelayServerData(ConnectionType));
        }

        /// <summary>입력한 코드를 정리한다(공백 제거, 대문자). 글자나 숫자가 아닌 문자가 있으면 false.</summary>
        public static bool TryNormalizeJoinCode(string input, out string joinCode)
        {
            joinCode = (input ?? string.Empty).Trim().ToUpperInvariant();
            if (joinCode.Length == 0)
            {
                return false;
            }
            foreach (char c in joinCode)
            {
                if (!char.IsLetterOrDigit(c))
                {
                    return false;
                }
            }
            return true;
        }

        private static async Task SignInAsync()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                var options = new InitializationOptions();
                // 같은 PC에서 여러 개(빌드 2개, MPPM 가상 플레이어)를 띄워도 서로 다른 플레이어로 로그인하도록 실행마다 새 프로필을 쓴다.
                options.SetProfile("p" + Guid.NewGuid().ToString("N").Substring(0, 12));
                await UnityServices.InitializeAsync(options);
            }
            if (!AuthenticationService.Instance.IsSignedIn)
            {
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            }
        }
    }
}
