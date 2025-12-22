using Fusion;
using Fusion.Sockets;
using UnityEngine;
using UnityEngine.InputSystem; // Assuming New Input System given 'InputSystem_Actions' file existence, but safety first with legacy check fallback or standard Input

public class LocalInputPoller : MonoBehaviour, INetworkRunnerCallbacks
{
    private void Start()
    {
        // Auto-register if NetworkRunner exists, or wait for one. 
        // Better: NetworkManager can spawn this or we just place it in scene.
    }

    public void OnInput(NetworkRunner runner, NetworkInput input)
    {
        var data = new NetworkInputData();

        // Simple Legacy Input for broad compatibility unless Input System is strictly required. 
        // Given 'Clean Code', we should separate logic, but for "Test Project" standard Input is reliable.
        float h = Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");
        
        data.Direction = new Vector3(h, 0, v);

        input.Set(data);
    }
    
    // Empty implementations for other callbacks to satisfy specific interface requirements if necessary (though usually default interface implementation handles this in C# 8+, Unity's Mono behaviour might need explicit stubbing if older .NET). 
    // Fusion's interfaces often have default implementations in newer versions.
    // Providing stubs to be safe and Clean.
    
    public void OnPlayerJoined(NetworkRunner runner, PlayerRef player) { }
    public void OnPlayerLeft(NetworkRunner runner, PlayerRef player) { }
    public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }
    public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason) { }
    public void OnConnectedToServer(NetworkRunner runner) { }
    public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason) { }
    public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
    public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason) { }
    public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) { }
    public void OnSessionListUpdated(NetworkRunner runner, System.Collections.Generic.List<SessionInfo> sessionList) { }
    public void OnCustomAuthenticationResponse(NetworkRunner runner, System.Collections.Generic.Dictionary<string, object> data) { }
    public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken) { }
    public void OnSceneLoadDone(NetworkRunner runner) { }
    public void OnSceneLoadStart(NetworkRunner runner) { }
    public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
    public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
    public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, System.ArraySegment<byte> data) { }
    public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }
}