// MPPM staging: make the host the shark and the client the fish (the game's own F8 path, server side).
var nm = (CustomNetworkManager)Mirror.NetworkManager.singleton;
var sb = new System.Text.StringBuilder();
foreach (var conn in Mirror.NetworkServer.connections.Values)
{
    if (conn?.identity == null) continue;
    var fp = conn.identity.GetComponent<FishPlayer>();
    bool isHost = conn == Mirror.NetworkServer.localConnection;
    bool shark = fp.IsSharkBody;
    if (isHost != shark) { nm.ServerSwitchRole(conn); sb.Append((isHost ? "host" : "client") + " swapped; "); }
    else sb.Append((isHost ? "host" : "client") + " already ok; ");
}
return sb.ToString();
