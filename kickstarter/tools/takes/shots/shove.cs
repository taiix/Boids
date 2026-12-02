Extend(); Feed();
var ui = FishGame.TrashMinigameUI.Instance;
var t = ui.GetType();
var fNeedle = t.GetField("_needle", BF); var fL = t.GetField("_leftPos", BF); var fR = t.GetField("_rightPos", BF);
var pHalf = t.GetProperty("Half", BF); var mPress = t.GetMethod("Press", BF); var mState = t.GetMethod("BoxState", BF);
int hits = 0; int lastFrame = -10; float takeAt = -1f; bool taken = false;
UnityEditor.EditorApplication.CallbackFunction hook = null;
hook = () => {
    if (!UnityEditor.EditorApplication.isPlaying || !FishGame.TrashMinigameUI.IsOpen) { UnityEditor.EditorApplication.update -= hook; return; }
    if (takeAt > 0f) { if (UnityEngine.Time.unscaledTime >= takeAt + 1.2f) { UnityEngine.Time.timeScale = 1f; UnityEditor.EditorApplication.update -= hook; } else if (UnityEngine.Time.unscaledTime >= takeAt && !taken) { taken = true; FishGame.ScreenshotKey.Take(); } return; }
    if (UnityEngine.Time.frameCount - lastFrame < 20) return;
    float n = (float)fNeedle.GetValue(ui); int side = n > 0f ? 1 : -1;
    float centre = side < 0 ? (float)fL.GetValue(ui) : (float)fR.GetValue(ui);
    float half = (float)pHalf.GetValue(ui);
    if (mState.Invoke(ui, new object[] { side }).ToString() != "Ready") return;
    if (UnityEngine.Mathf.Abs(n - centre) > half * 0.45f) return;
    mPress.Invoke(ui, new object[] { side }); hits++; lastFrame = UnityEngine.Time.frameCount;
    if (hits >= __N__) { takeAt = UnityEngine.Time.unscaledTime + __DELAY__; UnityEngine.Time.timeScale = __TS__; }
};
UnityEditor.EditorApplication.update += hook;
return "hooked";
