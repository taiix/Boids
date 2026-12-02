var me = Me(); var p = me.transform.position + new UnityEngine.Vector3(0f, 0f, 15f);
Put(p, p + UnityEngine.Vector3.forward);
return "client fish moved to " + p.ToString("F0");
