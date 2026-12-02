var sb = new System.Text.StringBuilder();
foreach (var fp in FishPlayer.All) {
  if (fp == null || !fp.IsSharkBody) continue;
  var a = fp.GetComponent<FishGame.SharkAbilities>();
  sb.Append((fp.isLocalPlayer ? "local" : "remote") + " shark mouth=" + (a.MouthAnchor != null ? a.MouthAnchor.position.ToString("F1") : "none") + " body=" + fp.transform.position.ToString("F1"));
  foreach (var t in fp.GetComponentsInChildren<UnityEngine.Transform>(true)) if (t.name == "SharkModel") sb.Append(" SharkModel scale=" + t.localScale + " active=" + t.gameObject.activeInHierarchy);
  sb.Append("; ");
}
return sb.ToString();
