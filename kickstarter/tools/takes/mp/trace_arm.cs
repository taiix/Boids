// Install a message tracer that re-wraps Mirror's client handlers every editor tick (they are re-registered on each join attempt).
var F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public;
var log = new System.Collections.Generic.List<string>();
System.AppDomain.CurrentDomain.SetData("rr_trace", log);
var mine = new System.Collections.Generic.HashSet<Mirror.NetworkMessageDelegate>();
var H = (System.Collections.Generic.Dictionary<ushort, Mirror.NetworkMessageDelegate>)typeof(Mirror.NetworkClient).GetField("handlers", F).GetValue(null);
var names = new System.Collections.Generic.Dictionary<ushort, string> {
 { Mirror.NetworkMessageId<Mirror.SceneMessage>.Id, "Scene" }, { Mirror.NetworkMessageId<Mirror.ObjectSpawnStartedMessage>.Id, "SpawnStarted" },
 { Mirror.NetworkMessageId<Mirror.ObjectSpawnFinishedMessage>.Id, "SpawnFinished" }, { Mirror.NetworkMessageId<Mirror.SpawnMessage>.Id, "Spawn" },
 { Mirror.NetworkMessageId<Mirror.NotReadyMessage>.Id, "NotReady" }, { Mirror.NetworkMessageId<Mirror.ObjectDestroyMessage>.Id, "Destroy" },
 { Mirror.NetworkMessageId<Mirror.ObjectHideMessage>.Id, "Hide" }, { Mirror.NetworkMessageId<Mirror.ChangeOwnerMessage>.Id, "ChangeOwner" } };
var fin = typeof(Mirror.NetworkClient).GetField("isSpawnFinished", F);
UnityEditor.EditorApplication.CallbackFunction tick = null;
tick = () => {
  if (!UnityEditor.EditorApplication.isPlaying) { UnityEditor.EditorApplication.update -= tick; return; }
  foreach (var key in new System.Collections.Generic.List<ushort>(H.Keys)) {
    if (!names.ContainsKey(key) || mine.Contains(H[key])) continue;
    var orig = H[key]; var nme = names[key];
    Mirror.NetworkMessageDelegate w = (conn, reader, ch) => {
      string extra = "";
      if (nme == "Spawn") { int p = reader.Position; var m = reader.Read<Mirror.SpawnMessage>(); reader.Position = p; if (m.assetId == 0 || m.assetId == 722060571 || m.assetId == 2413276552 || m.assetId == 1192248053 || m.assetId == 581306269 || m.assetId == 2911096699 || m.assetId == 4004263782 || m.assetId == 1084656961) { orig(conn, reader, ch); return; } extra = " netId=" + m.netId + " asset=" + m.assetId + " local=" + m.isLocalPlayer + " pos=" + m.position.ToString("F0"); }
      if (nme == "Scene") { int p = reader.Position; var m = reader.Read<Mirror.SceneMessage>(); reader.Position = p; extra = " " + m.sceneName; }
      string before = "fin=" + fin.GetValue(null) + " ready=" + Mirror.NetworkClient.ready + " scene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
      orig(conn, reader, ch);
      log.Add(UnityEngine.Time.frameCount + " " + nme + extra + " | before " + before + " | after fin=" + fin.GetValue(null));
    };
    mine.Add(w); H[key] = w;
  }
};
UnityEditor.EditorApplication.update += tick;
return "tracer armed";
