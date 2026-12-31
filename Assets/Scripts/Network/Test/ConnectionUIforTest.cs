using Unity.Netcode;
using UnityEngine;

namespace SettingTest
{
    public class ConnectionUIforTest : MonoBehaviour
    {
        public void OnClickHost()
        {
            NetworkManager.Singleton.StartHost();
        }

        public void OnClickClient()
        {
            NetworkManager.Singleton.StartClient();
        }

        public void OnClickServer()
        {
            NetworkManager.Singleton.StartServer();
        }
    }
}

