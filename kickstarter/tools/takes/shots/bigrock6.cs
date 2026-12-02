var cam = GameCam();
var ray = cam.ViewportPointToRay(new UnityEngine.Vector3(0.43f, 0.36f, 0f));
var camP = cam.transform.position + UnityEngine.Vector3.up * 0.8f;
var dir = ray.direction; dir.y = 0.10f; dir.Normalize();
FreeCam(camP, camP + dir * 20f, 58f);
var fish = camP + dir * 11f; fish.y -= 0.4f;
Freeze(false); Put(fish, fish + new UnityEngine.Vector3(dir.x, 0f, dir.z)); Freeze(true);
return "ok " + camP.ToString("F1");
