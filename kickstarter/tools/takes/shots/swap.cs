RigCam(); HideUi(false); UnityEngine.Time.timeScale = 1f;
var me = Me(); var rb = me.GetComponent<UnityEngine.Rigidbody>(); if (rb != null && rb.isKinematic) rb.isKinematic = false;
Calm(); Extend();
((CustomNetworkManager)Mirror.NetworkManager.singleton).ServerSwitchRole(Mirror.NetworkServer.localConnection);
return "swap requested";
