// Client fish view: hold still in the school while the shark closes in. The camera swings round a little.
var c = Rec("__NAME__", __SECS__f, 0.4f);
c.hunt = false; c.throttle = 0.3f; c.boost = false; c.blendAt = __BLEND__f;
c.freeYawFrom = 0f; c.freeYawTo = 35f; c.freePitch = 8f;
return "fish rec";
