var me = Me(); var p = me.transform.position + new UnityEngine.Vector3(12f, 3f, -20f); Put(p, p + UnityEngine.Vector3.forward);
return "host moved to " + p.ToString("F1");
