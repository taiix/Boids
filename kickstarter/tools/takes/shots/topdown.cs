Calm(); Extend(); Feed(); HideUi(true);
var p = new UnityEngine.Vector3(__X__, 0f, __Z__);
var shark = Above(p, __AH__);
var head = UnityEngine.Quaternion.Euler(0f, __YAW__, 0f) * UnityEngine.Vector3.forward;
Freeze(false); Put(shark, shark + head); Freeze(true);
var camP = shark - head * 5f + UnityEngine.Vector3.up * 13f;
FreeCam(camP, shark + head * 1.5f, 60f);
return "ok " + shark.ToString("F0");
