// Host shark view: lurk, hear the fish (the game's own hearing hook, as a voice packet would), lock, chase, lunge.
FishPlayer fishP = null, sharkP = Me();
foreach (var fp in FishPlayer.All) if (fp != null && !fp.isLocalPlayer && !fp.IsSharkBody) fishP = fp;
var fishVoice = fishP.GetComponent<FishGame.ProximityVoice>();
var sharkVoice = sharkP.GetComponent<FishGame.ProximityVoice>();
var targeting = sharkP.GetComponentInChildren<FishGame.SharkTargeting>(true);
var setLock = typeof(FishGame.SharkTargeting).GetMethod("SetLock", BF);
var abil = sharkP.GetComponent<FishGame.SharkAbilities>();
var doLunge = typeof(FishGame.SharkAbilities).GetMethod("DoLunge", BF);
var c = Rec("__NAME__", __SECS__f, 0.4f);
c.hunt = false; c.throttle = 0.15f; c.boost = false; c.lungeRange = 0f; c.goal = fishP.transform.position; c.turnRate = 40f;
float t0 = UnityEngine.Time.time; int step = 0;
UnityEditor.EditorApplication.CallbackFunction tick = null;
tick = () =>
{
    if (!UnityEditor.EditorApplication.isPlaying || fishP == null) { UnityEditor.EditorApplication.update -= tick; return; }
    float t = UnityEngine.Time.time - t0;
    if (step == 0 && t > __HEAR1__f) { fishVoice.ServerHeardBy(sharkVoice, Mirror.NetworkServer.localConnection); step = 1; }
    if (step == 1 && t > __HEAR1__f + 0.9f) { fishVoice.ServerHeardBy(sharkVoice, Mirror.NetworkServer.localConnection); step = 2; }
    if (step == 2 && t > __LOCK__f) { setLock.Invoke(targeting, new object[] { fishP.gameObject }); step = 3; }
    if (step == 3 && t > __CHASE__f) { c.follow = fishP.transform; c.throttle = 1f; c.boost = true; c.turnRate = 90f; step = 4; }
    if (step == 4) { var to = fishP.transform.position - sharkP.transform.position; if (to.magnitude < __LUNGEDIST__f && UnityEngine.Vector3.Angle(sharkP.transform.forward, to) < 12f && abil.LungeReady) { doLunge.Invoke(abil, null); step = 5; } }
    if (step == 5 || t > __SECS__f + 2f) { if (step != 5) UnityEditor.EditorApplication.update -= tick; }
};
UnityEditor.EditorApplication.update += tick;
return "shark rec; fish netId " + fishP.netId + " dist " + UnityEngine.Vector3.Distance(fishP.transform.position, sharkP.transform.position).ToString("F1");
