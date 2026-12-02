FishPlayer fishP = null, sharkP = Me();
foreach (var fp in FishPlayer.All) if (fp != null && !fp.isLocalPlayer && !fp.IsSharkBody) fishP = fp;
var fpos = fishP.transform.position;
var from = fpos - UnityEngine.Vector3.forward * __D__f;
Put(from, fpos);
var abil = sharkP.GetComponent<FishGame.SharkAbilities>();
var edible = fishP.GetComponentInChildren<FishGame.Edible>(true);
typeof(FishGame.SharkAbilities).GetMethod("DoLunge", BF).Invoke(abil, null);
return "lunged from " + __D__ + " m; ready=" + abil.LungeReady + " edible=" + (edible != null) + (edible != null ? " enabled=" + edible.enabled + " col=" + (edible.GetComponent<UnityEngine.Collider>() != null) : "");
