Extend(); Feed(); HideUi(true);
// A swimming turtle with ammonites close by.
UnityEngine.Transform bestT = null; float bestScore = float.MaxValue; int bestN = 0;
var amms = new System.Collections.Generic.List<UnityEngine.Vector3>();
foreach (var t in UnityEngine.Object.FindObjectsByType<UnityEngine.Transform>(UnityEngine.FindObjectsInactive.Exclude)) if (t.name == "AmmoniteLOD0") amms.Add(t.position);
foreach (var sw in UnityEngine.Object.FindObjectsByType<FishGame.TurtleSwimmer>(UnityEngine.FindObjectsSortMode.None))
{
    if (!sw.name.StartsWith("SwimmingTurtle")) continue;
    int n = 0; float near = 999f;
    foreach (var a in amms) { float d = UnityEngine.Vector3.Distance(a, sw.transform.position); if (d < 18f) n++; near = UnityEngine.Mathf.Min(near, d); }
    float score = near - n * 3f;
    if (score < bestScore) { bestScore = score; bestT = sw.transform; bestN = n; }
}
foreach (var b in bestT.GetComponents<UnityEngine.Behaviour>()) if (b is FishGame.TurtleSwimmer) b.enabled = false;
var T = bestT.position;
var amm = T; float an = 999f; foreach (var a in amms) { float d = UnityEngine.Vector3.Distance(a, T); if (d < an) { an = d; amm = a; } }
// Search: camera around the pair, aimed between them; score = how close turtle/ammonite land to their marks.
var mid = (T + amm) * 0.5f; var cam = GameCam();
UnityEngine.Vector3 bestP = mid; UnityEngine.Vector3 bestL = mid; float bestE = 99f;
for (int yaw = 0; yaw < 360; yaw += 10)
for (float dist = 5f; dist <= 10f; dist += 1f)
for (float h = -6f; h <= 1f; h += 1f)
for (float up = 0f; up <= 4f; up += 1f)
{
    var cp = mid + UnityEngine.Quaternion.Euler(0f, yaw, 0f) * UnityEngine.Vector3.forward * dist; cp.y = mid.y + h;
    if (cp.y < Ground(cp) + 1f) continue;
    var lk = mid + UnityEngine.Vector3.up * up;
    cam.transform.SetPositionAndRotation(cp, UnityEngine.Quaternion.LookRotation(lk - cp));
    var vt = cam.WorldToViewportPoint(T); var va = cam.WorldToViewportPoint(amm);
    if (vt.z < 0 || va.z < 0) continue;
    float e = UnityEngine.Mathf.Abs(vt.x - 0.74f) + UnityEngine.Mathf.Abs(vt.y - 0.40f) + UnityEngine.Mathf.Abs(va.x - 0.24f) + UnityEngine.Mathf.Abs(va.y - 0.62f);
    if (e < bestE) { bestE = e; bestP = cp; bestL = lk; }
}
FreeCam(bestP, bestL, 62f);
var fish = cam.ViewportPointToRay(new UnityEngine.Vector3(0.49f, 0.52f, 0f)).GetPoint(4f);
Freeze(false); Put(fish, fish + cam.transform.forward); Freeze(true);
return "err " + bestE.ToString("F2") + " turtle " + cam.WorldToViewportPoint(T).ToString("F2") + " amm " + cam.WorldToViewportPoint(amm).ToString("F2");
