// Client shark: get behind the host's fish and bite it through the game's own catch path (CmdEatPlayer).
FishPlayer fishP = null, sharkP = Me();
foreach (var fp in FishPlayer.All) if (fp != null && !fp.isLocalPlayer && !fp.IsSharkBody && fp.netId != 0) fishP = fp;
var fpos = fishP.transform.position;
Put(fpos - UnityEngine.Vector3.forward * 1.5f, fpos);
var abil = sharkP.GetComponent<FishGame.SharkAbilities>();
typeof(FishGame.SharkAbilities).GetMethod("EatSpecific", BF).Invoke(abil, new object[] { fishP.gameObject });
return "client shark bit fish netId " + fishP.netId;
