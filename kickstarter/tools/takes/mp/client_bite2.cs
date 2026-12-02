FishPlayer fishP = null, sharkP = Me(); foreach (var fp in FishPlayer.All) if (fp != null && !fp.isLocalPlayer && !fp.IsSharkBody && fp.netId != 0) fishP = fp;
var abil = sharkP.GetComponent<FishGame.SharkAbilities>();
typeof(FishGame.SharkAbilities).GetMethod("EatSpecific", BF).Invoke(abil, new object[] { fishP.gameObject });
return "bite sent, dist " + UnityEngine.Vector3.Distance(sharkP.transform.position, fishP.transform.position).ToString("F1");
