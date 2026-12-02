Calm(); Extend(); Feed(); HideUi(true);
UnityEngine.Vector3 Centre(string name) { foreach (var bm in BoidsManager.All) if (bm != null && bm.name.Contains(name)) { var s = UnityEngine.Vector3.zero; int n = 0; foreach (var f in bm.allFish) if (f != null && f.activeInHierarchy) { s += f.transform.position; n++; } return s / n; } return UnityEngine.Vector3.zero; }
var target = Centre("__SCHOOL__");
UnityEngine.Light sun = null; foreach (var l in UnityEngine.Object.FindObjectsByType<UnityEngine.Light>(UnityEngine.FindObjectsSortMode.None)) if (l.type == UnityEngine.LightType.Directional && l.isActiveAndEnabled) { sun = l; break; }
var toSun = -sun.transform.forward; var flat = new UnityEngine.Vector3(toSun.x, 0f, toSun.z).normalized;
flat = UnityEngine.Quaternion.Euler(0f, __YOFF__, 0f) * flat;
var camP = target - flat * __BACK__ + UnityEngine.Vector3.down * __DOWN__;
camP.y = UnityEngine.Mathf.Max(camP.y, Ground(camP) + 2f);
FreeCam(camP, target + UnityEngine.Vector3.up * __UP__, 60f);
var cam = GameCam();
var shark = cam.ViewportPointToRay(new UnityEngine.Vector3(0.45f, 0.55f, 0f)).GetPoint(__SD__);
var head = cam.transform.right * 1f - UnityEngine.Vector3.up * 0.15f + cam.transform.forward * 0.25f;
Freeze(false); Put(shark, shark + head); Freeze(true);
var me = Me(); me.transform.rotation = UnityEngine.Quaternion.LookRotation(head.normalized, UnityEngine.Vector3.up);
var rb = me.GetComponent<UnityEngine.Rigidbody>(); if (rb) rb.rotation = me.transform.rotation;
return "target " + target.ToString("F0") + " sun elev " + (UnityEngine.Mathf.Asin(toSun.y) * UnityEngine.Mathf.Rad2Deg).ToString("F0");
