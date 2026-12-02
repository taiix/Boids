// Rejoin and trace the order of spawn-related messages (diagnostic, nothing is changed in the game).
var F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public;
var nm = (CustomNetworkManager)Mirror.NetworkManager.singleton;
nm.DevStartClient(null, "localhost");
var log = new System.Collections.Generic.List<string>();
System.AppDomain.CurrentDomain.SetData("rr_trace", log);
var H = (System.Collections.Generic.Dictionary<ushort, Mirror.NetworkMessageDelegate>)typeof(Mirror.NetworkClient).GetField("handlers", F).GetValue(null);
var names = new System.Collections.Generic.Dictionary<ushort, string> {
 { Mirror.NetworkMessageId<Mirror.SceneMessage>.Id, "Scene" }, { Mirror.NetworkMessageId<Mirror.ObjectSpawnStartedMessage>.Id, "SpawnStarted" },
 { Mirror.NetworkMessageId<Mirror.ObjectSpawnFinishedMessage>.Id, "SpawnFinished" }, { Mirror.NetworkMessageId<Mirror.SpawnMessage>.Id, "Spawn" },
 { Mirror.NetworkMessageId<Mirror.NotReadyMessage>.Id, "NotReady" }, { Mirror.NetworkMessageId<Mirror.ObjectDestroyMessage>.Id, "Destroy" },
 { Mirror.NetworkMessageId<Mirror.ObjectHideMessage>.Id, "Hide" }, { Mirror.NetworkMessageId<Mirror.ChangeOwnerMessage>.Id, "ChangeOwner" } };
var fin = typeof(Mirror.NetworkClient).GetField("isSpawnFinished", F);
int wrapped = 0;
foreach (var key in new System.Collections.Generic.List<ushort>(H.Keys))
{
    if (!names.ContainsKey(key)) continue;
    var orig = H[key]; var nme = names[key];
    H[key] = (conn, reader, ch) =>
    {
        string extra = "";
        if (nme == "Spawn") { int p = reader.Position; var m = reader.Read<Mirror.SpawnMessage>(); reader.Position = p; extra = " netId=" + m.netId + " asset=" + m.assetId + " local=" + m.isLocalPlayer + " pos=" + m.position.ToString("F0"); }
        if (nme == "Scene") { int p = reader.Position; var m = reader.Read<Mirror.SceneMessage>(); reader.Position = p; extra = " " + m.sceneName; }
        string before = "fin=" + fin.GetValue(null) + " loading=" + Mirror.NetworkClient.isLoadingScene + " scene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        orig(conn, reader, ch);
        log.Add(UnityEngine.Time.frameCount + " " + nme + extra + " | before " + before + " | after fin=" + fin.GetValue(null));
    };
    wrapped++;
}
return "rejoining; wrapped " + wrapped + " handlers";
