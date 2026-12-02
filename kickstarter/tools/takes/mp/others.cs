var sb = new System.Text.StringBuilder();
foreach (var fp in FishPlayer.All) if (fp != null) sb.Append((fp.isLocalPlayer ? "ME " : "OTHER ") + (fp.IsSharkBody ? "shark" : "fish") + " netId=" + fp.netId + " @" + fp.transform.position.ToString("F1") + "; ");
return sb.ToString();
