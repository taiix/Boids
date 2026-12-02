// ---- 4K screenshot staging ----
string PREVIEW = @"C:/Users/STANIS~1/AppData/Local/Temp/claude/ca81d60a304e2024/ac0c62f4-921b-4913-8120-822f5401899c/scratchpad/preview.png";
FishGame.ScreenshotMode SM() => UnityEngine.Object.FindAnyObjectByType<FishGame.ScreenshotMode>();
void HideUi(bool h) { typeof(FishGame.ScreenshotMode).GetMethod("SetHidden", BF).Invoke(SM(), new object[] { h }); }
UnityEngine.Camera GameCam() { var c = Cam(); return c != null ? c.GetComponent<UnityEngine.Camera>() ?? c.GetComponentInChildren<UnityEngine.Camera>() : UnityEngine.Camera.main; }
// Take the camera off the orbit rig and place it by hand (the game camera, all its post).
void FreeCam(UnityEngine.Vector3 pos, UnityEngine.Vector3 look, float fov = -1f)
{
    var oc = Cam(); if (oc != null) oc.enabled = false;
    var cam = GameCam();
    cam.transform.SetPositionAndRotation(pos, UnityEngine.Quaternion.LookRotation(look - pos, UnityEngine.Vector3.up));
    if (fov > 0f) cam.fieldOfView = fov;
}
void RigCam() { var oc = Cam(); if (oc != null) oc.enabled = true; }
// Hold the body still where it is put (no drift while the shot settles).
void Freeze(bool on) { var rb = Me().GetComponent<UnityEngine.Rigidbody>(); if (rb != null) { rb.isKinematic = on; } }
void Preview() { UnityEngine.ScreenCapture.CaptureScreenshot(PREVIEW, 1); }
