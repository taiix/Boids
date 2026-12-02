// Fixed cameras over open sand, for before/after.
HideUi(true);
var me = Me(); if (me != null) { Freeze(false); Put(Above(new UnityEngine.Vector3(130f, 0f, -460f), 30f), new UnityEngine.Vector3(130f, -40f, -400f)); Freeze(true); }
var v = __V__;
UnityEngine.Vector3 a, b; 
if (v == 0) { a = Above(new UnityEngine.Vector3(10f, 0f, -330f), 1.6f); b = Above(new UnityEngine.Vector3(10f, 0f, -318f), 0f); }
else if (v == 1) { a = Above(new UnityEngine.Vector3(-20f, 0f, -300f), 9f); b = Above(new UnityEngine.Vector3(-20f, 0f, -290f), 0f); }
else { a = Above(new UnityEngine.Vector3(30f, 0f, -420f), 4f); b = Above(new UnityEngine.Vector3(30f, 0f, -385f), 0f); }
FreeCam(a, b, 60f);
return "v" + v;
