var t = typeof(Mirror.NetworkClient); var F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public;
var pend = (System.Collections.IDictionary)t.GetField("pendingSpawns", F).GetValue(null);
var sb = new System.Text.StringBuilder("isSpawnFinished=" + t.GetField("isSpawnFinished", F).GetValue(null) + " pending=" + pend.Count + " [");
foreach (System.Collections.DictionaryEntry e in pend) sb.Append(((Mirror.NetworkIdentity)e.Key).name + " ");
sb.Append("] spawned: ");
foreach (var kv in Mirror.NetworkClient.spawned) if (kv.Value != null && kv.Value.GetComponent<FishPlayer>() != null) sb.Append(kv.Key + "->netId " + kv.Value.netId + " " + kv.Value.name + "; ");
sb.Append(" localPlayer=" + (Mirror.NetworkClient.localPlayer != null ? Mirror.NetworkClient.localPlayer.netId.ToString() : "none"));
return sb.ToString();
