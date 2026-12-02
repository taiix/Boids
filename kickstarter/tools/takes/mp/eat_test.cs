FishPlayer fishP = null, sharkP = Me();
foreach (var fp in FishPlayer.All) if (fp != null && !fp.isLocalPlayer && !fp.IsSharkBody) fishP = fp;
var fpos = fishP.transform.position;
Put(fpos - UnityEngine.Vector3.forward * 1.5f, fpos);
var abil = sharkP.GetComponent<FishGame.SharkAbilities>();
var mouth = abil.MouthAnchor.position;
typeof(FishGame.SharkAbilities).GetMethod("EatSpecific", BF).Invoke(abil, new object[] { fishP.gameObject });
return "mouth->fish " + UnityEngine.Vector3.Distance(mouth, fpos).ToString("F2") + " m; eaten-call done";
