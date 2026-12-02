// ---- locked camera helpers for the TikTok takes (append after prelude.cs) ----
UnityEngine.Camera GameCamTT()
{
    var oc = Cam();
    if (oc != null)
    {
        var cm = oc.GetComponent<UnityEngine.Camera>();
        if (cm == null) cm = oc.GetComponentInChildren<UnityEngine.Camera>();
        if (cm != null) return cm;
    }
    return UnityEngine.Camera.main;
}
// Take the game camera off the orbit rig and hold it at pos, looking at look. Run tt_rig.cs afterwards.
void LockCam(UnityEngine.Vector3 pos, UnityEngine.Vector3 look)
{
    var oc = Cam(); if (oc != null) oc.enabled = false;
    var cam = GameCamTT();
    cam.transform.SetPositionAndRotation(pos, UnityEngine.Quaternion.LookRotation(look - pos, UnityEngine.Vector3.up));
}
// TikTok "which one is the player?" (#3): same idea from below, the school dark against the surface light.
Calm();
Extend();
var s = BigSchool();
var from = s + new UnityEngine.Vector3(-2f, 0f, 2f);
Put(from, s);
Feed();
var c = Rec("tt02_spot_low", 10f, 0.8f);
c.hunt = true; c.throttle = 0.5f; c.boost = false; c.turnRate = 40f; c.blendAt = 0.05f;
// 10 m under the school, 6 m to the side, looking up. Keep it above the seabed.
var camPos = s + new UnityEngine.Vector3(6f, -10f, 0f);
float floor = Ground(camPos) + 1.5f; if (camPos.y < floor) camPos.y = floor;
LockCam(camPos, s);
return "spot low: school n=" + schoolSize;
