var go = UnityEngine.GameObject.Find("DevHost");
string r = "devhost=" + (go != null) + " clientActive=" + Mirror.NetworkClient.active;
if (go != null) UnityEngine.Object.DestroyImmediate(go);
if (Mirror.NetworkClient.active) { Mirror.NetworkManager.singleton.StopClient(); r += " (stopped client)"; }
return r;
