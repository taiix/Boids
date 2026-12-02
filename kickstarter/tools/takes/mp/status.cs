var sb = new System.Text.StringBuilder();
foreach (var conn in Mirror.NetworkServer.connections.Values)
{
    if (conn?.identity == null) continue;
    var fp = conn.identity.GetComponent<FishPlayer>();
    var v = fp.GetComponent<FishGame.FishVitals>();
    sb.Append((conn == Mirror.NetworkServer.localConnection ? "host " : "client ") + (fp.IsSharkBody ? "shark" : "fish") + "@" + fp.transform.position.ToString("F0") + " dead=" + (v != null && v.IsDead) + " out=" + fp.IsOut + "; ");
}
var m = FishGame.MatchManager.Instance; sb.Append("phase=" + m.Phase + " left=" + m.RemainingSeconds.ToString("0"));
return sb.ToString();
