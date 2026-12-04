using UnityEngine;

namespace FishGame
{
    /// <summary>
    /// A body hitting the seabed or a rock at speed kicks up a puff: sand off the seabed, bubbles and a ripple off
    /// anything else, and a small shake for whoever is watching that body. Only where the body is simulated (the
    /// machine driving it) do collisions happen. FishPlayer adds it to each body.
    ///
    /// This used to be BodyJuice, which also squashed and stretched the model, flipped a fish when a task was done
    /// near it and played idle moves (a flick, a look around, a barrel roll, the shark's lazy stretch). The user
    /// had all of that removed on 2026-12-04; the model now only swims.
    /// </summary>
    public class BodyBumps : MonoBehaviour
    {
        float _nextBump;

        void OnCollisionEnter(Collision c)
        {
            float hit = c.relativeVelocity.magnitude;
            if (hit < 3f || Time.time < _nextBump || c.contactCount == 0) return;
            _nextBump = Time.time + 0.4f;
            if (c.collider.GetComponentInParent<FishPlayer>() != null) return; // bumping another swimmer: nothing to kick up

            Vector3 at = c.GetContact(0).point;
            if (((1 << c.collider.gameObject.layer) & (1 << 3)) != 0) // the seabed (Terrain layer): a cloud of sand
                SandTrails.Kick(at, Mathf.Clamp(0.4f + hit * 0.08f, 0.5f, 1.4f));
            else
            {
                WaterFx.BubbleBurst(at, 10, 0.2f, 1.2f, new Vector2(0.02f, 0.05f));
                WaterFx.Shockwave(at, Mathf.Clamp(hit * 0.4f, 1.5f, 4f), 0.35f);
            }
            if (GameFeel.IsViewTarget(transform)) GameFeel.Shake(Mathf.Clamp(hit * 0.03f, 0.1f, 0.3f));
        }
    }
}
