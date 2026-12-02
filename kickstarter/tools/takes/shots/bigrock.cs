Calm(); Extend(); Feed(); RigCam(); HideUi(false);
var c = new UnityEngine.Vector3(-115f, -49f, -448f);
float side = __SIDE__;
var fwd = UnityEngine.Quaternion.Euler(0f, 20f, 0f) * UnityEngine.Vector3.forward * side;
var fish = c + fwd * 7f; fish.y = Ground(fish) + 5.5f;
Put(fish, new UnityEngine.Vector3(c.x, fish.y - 1.5f, c.z));
Freeze(true);
return "fish " + fish.ToString("F1");
