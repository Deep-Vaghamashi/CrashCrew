
using UnityEngine;
using Unity.Netcode;

public class DisconnectTester : MonoBehaviour
{
#if UNITY_EDITOR
    private void OnGUI()
    {
        NetworkManager manager = NetworkManager.Singleton;

        if (manager == null ||
            !manager.IsHost ||
            !manager.IsListening)
            return;

        GUI.Label(
            new Rect(20, 200, 300, 30),
            "Connected Players: " +
            manager.ConnectedClientsIds.Count
        );

        if (GUI.Button(
            new Rect(20, 235, 180, 40),
            "Disconnect Client"))
        {
            foreach (ulong clientId in
                     manager.ConnectedClientsIds)
            {
                if (clientId == manager.LocalClientId)
                    continue;

                Debug.Log(
                    "Test: Disconnecting Player " + clientId
                );

                manager.DisconnectClient(clientId);
                break;
            }
        }
    }
#endif
}
