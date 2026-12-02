// Camera only: keep the shark where it is, swing the view so the school sits lower right of it.
UnityEngine.Vector3 Centre(string name) { foreach (var bm in BoidsManager.All) if (bm != null && bm.name.Contains(name)) { var s = UnityEngine.Vector3.zero; int n = 0; foreach (var f in bm.allFish) if (f != null && f.activeInHierarchy) { s += f.transform.position; n++; } return s / n; } return UnityEngine.Vector3.zero; }
var cam = GameCam(); var sc = Centre("Region 3-3"); var sh = Me().transform.position;
var aim = UnityEngine.Vector3.Lerp(sh, sc, 0.45f);
FreeCam(cam.transform.position, aim, 60f);
return "school vp " + cam.WorldToViewportPoint(sc).ToString("F2") + " shark vp " + cam.WorldToViewportPoint(sh).ToString("F2");
