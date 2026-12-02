var F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
var sb = new System.Text.StringBuilder();
foreach (var kv in Mirror.NetworkClient.spawned) {
  var id = kv.Value; if (id == null || id.GetComponent<FishPlayer>() == null) continue;
  sb.Append("KEY " + kv.Key + " " + id.name + " netId=" + id.netId + " isClient=" + id.isClient + " isOwned=" + id.isOwned + " active=" + id.gameObject.activeInHierarchy + " instID=" + id.gameObject.GetHashCode());
  var nt = id.GetComponent<Mirror.NetworkTransformBase>();
  if (nt != null) { sb.Append(" NT=" + nt.GetType().Name);
    foreach (var f in nt.GetType().GetFields(F)) { var n = f.Name.ToLower(); if (n.Contains("last") || n.Contains("deserial") || n.Contains("serial")) { var v = f.GetValue(nt); sb.Append(" " + f.Name + "=" + v); } } }
  sb.Append(" pos=" + id.transform.position.ToString("F1") + " parent=" + (id.transform.parent ? id.transform.parent.name : "none") + " || ");
}
foreach (var fp in FishPlayer.All) if (fp != null && fp.netIdentity != null && !Mirror.NetworkClient.spawned.ContainsValue(fp.netIdentity)) sb.Append(" STRAY " + fp.name + " sceneId=" + fp.netIdentity.sceneId + " active=" + fp.gameObject.activeInHierarchy + " pos=" + fp.transform.position.ToString("F1"));
return sb.ToString();
