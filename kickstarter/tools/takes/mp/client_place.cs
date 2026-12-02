FishPlayer fishP = null; foreach (var fp in FishPlayer.All) if (fp != null && !fp.isLocalPlayer && !fp.IsSharkBody && fp.netId != 0) fishP = fp;
var fpos = fishP.transform.position; Put(fpos - UnityEngine.Vector3.forward * 1.5f, fpos); Feed();
return "client shark placed";
