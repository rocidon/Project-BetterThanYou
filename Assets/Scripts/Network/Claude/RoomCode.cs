using System;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace ClaudeScript
{
    /// <summary>
    /// 방 코드 <-> 접속 주소(IPv4, 포트) 변환.
    /// IPv4 4바이트 + 포트 2바이트(48비트)를 Crockford Base32 10자("XXXXX-XXXXX")로 표기한다.
    /// 보안이 아니라 표기 방식이다. 코드에서 IP를 누구나 알아낼 수 있다.
    /// 같은 PC나 같은 LAN에서만 접속된다. 인터넷 너머 접속은 이후 Unity Relay Join Code로 교체한다. (EntrySystem.md 참고)
    /// </summary>
    public static class RoomCode
    {
        // 헷갈리는 I, L, O, U를 뺀 Crockford Base32
        private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
        public const int CodeLength = 10;

        public static string Encode(IPAddress address, ushort port)
        {
            byte[] ip = address.GetAddressBytes();
            if (ip.Length != 4)
            {
                throw new ArgumentException("IPv4 주소만 방 코드로 만들 수 있습니다.", nameof(address));
            }

            ulong value = ((ulong)ip[0] << 40) | ((ulong)ip[1] << 32) | ((ulong)ip[2] << 24) | ((ulong)ip[3] << 16) | port;

            char[] chars = new char[CodeLength];
            for (int i = CodeLength - 1; i >= 0; i--)
            {
                chars[i] = Alphabet[(int)(value & 31)];
                value >>= 5;
            }
            return new string(chars, 0, 5) + "-" + new string(chars, 5, 5);
        }

        public static bool TryDecode(string code, out IPAddress address, out ushort port)
        {
            address = null;
            port = 0;
            if (string.IsNullOrWhiteSpace(code))
            {
                return false;
            }

            ulong value = 0;
            int count = 0;
            foreach (char raw in code.ToUpperInvariant())
            {
                if (raw == '-' || char.IsWhiteSpace(raw))
                {
                    continue;
                }

                // 입력 실수 보정: O -> 0, I/L -> 1
                char c = raw == 'O' ? '0' : (raw == 'I' || raw == 'L') ? '1' : raw;
                int index = Alphabet.IndexOf(c);
                if (index < 0 || ++count > CodeLength)
                {
                    return false;
                }
                value = (value << 5) | (uint)index;
            }

            if (count != CodeLength || (value >> 48) != 0)
            {
                return false;
            }

            port = (ushort)(value & 0xFFFF);
            address = new IPAddress(new[] { (byte)(value >> 40), (byte)(value >> 32), (byte)(value >> 24), (byte)(value >> 16) });
            return port != 0;
        }

        /// <summary>
        /// 이 PC의 LAN IPv4 주소. 게이트웨이가 있는 네트워크를 우선한다. 찾지 못하면 127.0.0.1.
        /// </summary>
        public static IPAddress GetLocalIPv4()
        {
            IPAddress fallback = null;
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                {
                    continue;
                }

                var props = nic.GetIPProperties();
                bool hasGateway = false;
                foreach (var gateway in props.GatewayAddresses)
                {
                    if (gateway.Address.AddressFamily == AddressFamily.InterNetwork && !gateway.Address.Equals(IPAddress.Any))
                    {
                        hasGateway = true;
                        break;
                    }
                }

                foreach (var unicast in props.UnicastAddresses)
                {
                    if (unicast.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(unicast.Address))
                    {
                        continue;
                    }
                    if (hasGateway)
                    {
                        return unicast.Address;
                    }
                    if (fallback == null)
                    {
                        fallback = unicast.Address;
                    }
                }
            }
            return fallback ?? IPAddress.Loopback;
        }
    }
}
