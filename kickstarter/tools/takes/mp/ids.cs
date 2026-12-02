var sb = new System.Text.StringBuilder();
foreach (var kv in Mirror.NetworkClient.spawned) { var g = kv.Value; if (g != null && g.GetComponent<FishPlayer>() != null) sb.Append("key=" + kv.Key + " netId=" + g.netId + " name=" + g.name + " active=" + g.gameObject.activeInHierarchy + " @" + g.transform.position.ToString("F0") + "; "); }
return sb.ToString();
