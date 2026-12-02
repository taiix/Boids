// Move the host shark next to the client fish so both are in view.
FishPlayer other = null; foreach (var fp in FishPlayer.All) if (fp != null && !fp.isLocalPlayer) other = fp;
var target = other.transform.position + new UnityEngine.Vector3(10f, 2f, 10f);
Put(target, other.transform.position);
return "host shark moved to " + target.ToString("F0");
