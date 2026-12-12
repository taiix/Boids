using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace FishGame
{
    /// <summary>
    /// Third-person follow camera that doubles as the AIM source for the fish.
    /// The mouse moves yaw/pitch; the fish steers toward <see cref="AimDirection"/>.
    /// Pitch is clamped just short of straight up/down so the fish never gimbal-flips
    /// while still allowing free diving/rising (full 3D swimming).
    ///
    /// Hold the free-look button (right mouse by default) to orbit the camera around the
    /// fish WITHOUT steering it: the aim freezes, the camera swings freely, and on release
    /// the camera eases back behind the fish.
    ///
    /// The first-person key (V / right stick click) switches to looking out of the creature's own
    /// eyes - fish and shark alike - and back. Steering is the same either way; in first person the
    /// free-look button looks around without turning. The body you're in is hidden from your own view
    /// (it still casts its shadow, and everyone else sees it as normal). The choice is remembered
    /// across role swaps, respawns and sessions; spectating (being eaten) is always third person.
    /// </summary>
    public class FishOrbitCamera : MonoBehaviour
    {
        [Header("Target")]
        [Tooltip("The fish to follow. If empty, uses this object's parent.")]
        [SerializeField] Transform target;
        [Tooltip("Unparent from the fish on play so the camera follows purely by script (smooth). " +
                 "Parenting to the fish's interpolated Rigidbody causes jitter on fast turns. Keep ON.")]
        [SerializeField] bool detachFromParentOnStart = true;

        [Header("Look")]
        [SerializeField] float mouseSensitivity = 0.12f;
        [SerializeField] float gamepadSensitivity = 180f;
        [Tooltip("How far up/down you can look, in degrees (kept < 90 to avoid flipping).")]
        [SerializeField] float pitchLimit = 85f;
        [SerializeField] bool invertY = false;
        [SerializeField] bool lockCursor = true;

        [Header("Free look (hold to orbit without steering)")]
        [Tooltip("How fast the camera eases back behind the fish after you release free-look.")]
        [SerializeField] float freeLookReturnSpeed = 8f;

        [Header("Steering mode")]
        [Tooltip("ON = turn with the keyboard (A/D yaw, Up/Down arrows pitch). OFF = steer with the mouse. " +
                 "Toggle at runtime with the toggle key.")]
        [SerializeField] bool keyboardSteering = false;
        [Tooltip("Key that flips between mouse and keyboard steering.")]
        [SerializeField] Key toggleSteeringKey = Key.T;
        [SerializeField] float keyboardYawSpeed = 120f;   // deg/sec
        [SerializeField] float keyboardPitchSpeed = 90f;  // deg/sec

        /// <summary>True while the fish is being turned by the keyboard instead of the mouse.</summary>
        public bool KeyboardSteering => keyboardSteering;

        [Header("Follow rig")]
        [Tooltip("Distance the camera sits behind the fish.")]
        [SerializeField] float distance = 5f;
        [Tooltip("How high above the fish the camera floats.")]
        [SerializeField] float height = 1.4f;
        [Tooltip("Position smoothing time. Lower = snappier, higher = floatier.")]
        [SerializeField] float followSmoothTime = 0.08f;
        [Tooltip("How far ahead of the fish the camera looks (keeps the nose lower on screen).")]
        [SerializeField] float lookAheadHeight = 0.5f;

        [Header("Collision (don't clip into ground/terrain)")]
        [Tooltip("Pull the camera in toward the fish when geometry is between them.")]
        [SerializeField] bool avoidClipping = true;
        [Tooltip("Layers that block the camera (seabed, terrain, reefs). Narrow this if it catches things it shouldn't.")]
        [SerializeField] LayerMask collisionMask = ~0;
        [Tooltip("Thickness of the camera probe so it pulls in before the lens actually touches a surface.")]
        [SerializeField] float collisionRadius = 0.3f;
        [Tooltip("Closest the camera will zoom toward the fish when fully blocked.")]
        [SerializeField] float minDistance = 0.8f;
        [Tooltip("Extra gap kept between the camera and whatever it hit.")]
        [SerializeField] float collisionBuffer = 0.2f;
        [Tooltip("How fast the camera zooms back OUT after the obstacle clears. Pull-in is always instant " +
                 "(so it never clips); this only smooths the recovery.")]
        [SerializeField] float zoomReturnSharpness = 8f;

        [Header("First person (toggle)")]
        [Tooltip("Key that switches between first and third person (gamepad: right stick click).")]
        [SerializeField] Key firstPersonKey = Key.V;
        [Tooltip("Where the eyes are, in the body's own space (before its scale). Zero = worked out from the " +
                 "model: up at the front, a little above the middle.")]
        [SerializeField] Vector3 eyeOffset;
        [Tooltip("Seconds the view takes to swing between third and first person.")]
        [SerializeField] float viewBlendSeconds = 0.25f;
        [Tooltip("How far the first-person eye keeps from the seabed and rocks (metres). The eyes sit up at the " +
                 "nose, ahead of the body the collider keeps out of the ground - nosing into the sand would " +
                 "otherwise put the view under it - so it's pulled back toward the body's middle when needed.")]
        [SerializeField] float firstPersonClearance = 0.2f;
        [Tooltip("Near clip plane in first person: close, so a surface right in front of your face isn't " +
                 "sliced open (third person keeps the camera's own).")]
        [SerializeField] float firstPersonNearClip = 0.05f;

        const string FirstPersonPref = "FishGame.FirstPerson";
        static bool s_firstPerson;
        static bool s_prefLoaded;

        /// <summary>True while the player has chosen to look out of the creature's eyes.</summary>
        public static bool FirstPerson => s_firstPerson;

        float _fpBlend;            // 0 = third person, 1 = first person (eased between)
        Vector3 _tpPos;            // where the third-person rig is, kept up to date even in first person
        bool _tpPosValid;
        Vector3 _eyeLocal;         // eye point in the target's own space
        Transform _eyeFor;         // the target _eyeLocal was worked out for
        readonly List<(Renderer renderer, ShadowCastingMode mode)> _hidden = new List<(Renderer, ShadowCastingMode)>();
        Transform _hiddenBody;     // the body we've hidden from our own view, if any
        Camera _camera;
        float _thirdPersonNearClip = -1f; // the camera's own near plane, put back in third person

        readonly RaycastHit[] _camHits = new RaycastHit[8];
        float _currentDistance;

        InputAction _turnAction; // keyboard steering: x = yaw (A/D), y = pitch (Up/Down arrows)
        float _yaw;        // steering yaw the fish follows
        float _pitch;      // steering pitch the fish follows
        float _freeYaw;    // camera-only orbit offset while free-looking
        float _freePitch;  // camera-only orbit offset while free-looking
        Vector3 _posVelocity; // SmoothDamp scratch
        const float ZoomInSharpness = 18f;   // how fast the arm shortens when something is in the way
        float _holdOutUntil;                 // the arm stays short until then, so it doesn't pump in and out
        Transform _spectating; // watching another creature through its view (input ignored)

        /// <summary>World-space direction the player is aiming (camera forward). Steer the fish toward this.</summary>
        public Vector3 AimDirection => Quaternion.Euler(_pitch, _yaw, 0f) * Vector3.forward;
        /// <summary>Full aim rotation (yaw + pitch).</summary>
        public Quaternion AimRotation => Quaternion.Euler(_pitch, _yaw, 0f);

        /// <summary>The creature being watched while spectating (null when following our own).</summary>
        public Transform SpectateTarget => _spectating;
        /// <summary>The creature the camera follows right now (our own, or the one we spectate).</summary>
        public Transform Target => target;

        // A menu or the results screen has the mouse: it mustn't also swing the camera or flip views.
        static bool MouseTaken => PauseMenu.IsOpen || RoundScreen.ShowingResults || MinigameHud.HasMouse;

        void Awake()
        {
            _currentDistance = distance;

            if (target == null && transform.parent != null)
                target = transform.parent;

            // Look, free-look and the controller's first-person button are GameInput's; this is the keyboard-only steering.
            _turnAction = new InputAction("KeyboardTurn", InputActionType.Value, expectedControlType: "Vector2");
            _turnAction.AddCompositeBinding("2DVector")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow");

            if (!s_prefLoaded)
            {
                s_prefLoaded = true;
                s_firstPerson = PlayerPrefs.GetInt(FirstPersonPref, 0) == 1;
            }
            _fpBlend = s_firstPerson ? 1f : 0f; // a new body starts straight in the view you left

            // Start aligned with the target's current heading.
            if (target != null)
            {
                Vector3 e = target.eulerAngles;
                _yaw = e.y;
                _pitch = 0f;
            }
        }
        /// <summary>
        /// Swing the view round to look along <paramref name="direction"/> (from behind the fish), easing
        /// over <paramref name="seconds"/>. The mouse still works meanwhile. Used e.g. by the trash
        /// minigame to look past the fish toward the sinkhole.
        /// </summary>
        public void TurnToward(Vector3 direction, float pitch = 12f, float seconds = 0.5f)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 1e-6f) return;
            _turnYaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            _turnPitch = Mathf.Clamp(pitch, -pitchLimit, pitchLimit);
            _turnRate = 4f / Mathf.Max(0.05f, seconds);
            _turnUntil = Time.unscaledTime + seconds * 1.5f;
            _freeYaw = _freePitch = 0f;
        }
        float _turnYaw, _turnPitch, _turnRate, _turnUntil = -1f;

        public void SetTarget(Transform t)
        {
            _spectating = null;
            target = t;
            if (t != null) _yaw = t.eulerAngles.y;
        }

        /// <summary>
        /// Watch another creature through its own view: sit behind it and turn with its heading (e.g.
        /// the shark eating us sees roughly what its own camera does). Input is ignored until
        /// <see cref="SetTarget"/> is called again.
        /// </summary>
        public void Spectate(Transform other)
        {
            _spectating = other;
            target = other;
            _freeYaw = _freePitch = 0f;
        }
        void OnEnable()
        {
            _turnAction.Enable();
        }

        void OnDisable()
        {
            _turnAction.Disable();
            HideBody(null); // never leave a body invisible
        }

        void Start()
        {
            // Follow the fish by reference, not by parenting -> no parented-Rigidbody jitter.
            if (detachFromParentOnStart && transform.parent != null)
            {
                if (target == null) target = transform.parent;
                transform.SetParent(null, true);
            }

            if (lockCursor)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        void Update()
        {
            // Spectating: follow the other creature's heading instead of our own input.
            if (_spectating != null)
            {
                Vector3 f = _spectating.forward;
                float yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
                float pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg, -pitchLimit, pitchLimit);
                float k = 1f - Mathf.Exp(-6f * Time.deltaTime);
                _yaw = Mathf.LerpAngle(_yaw, yaw, k);
                _pitch = Mathf.Lerp(_pitch, pitch, k);
                return;
            }

            // Swinging round on request (TurnToward).
            if (Time.unscaledTime < _turnUntil)
            {
                float k = 1f - Mathf.Exp(-_turnRate * Time.unscaledDeltaTime);
                _yaw = Mathf.LerpAngle(_yaw, _turnYaw, k);
                _pitch = Mathf.Lerp(_pitch, _turnPitch, k);
            }

            // Flip steering mode on the toggle key.
            var kb = Keyboard.current;
            if (kb != null && kb[toggleSteeringKey].wasPressedThisFrame && !MouseTaken)
            {
                keyboardSteering = !keyboardSteering;
                Debug.Log($"[FishOrbitCamera] Steering = {(keyboardSteering ? "KEYBOARD (A/D yaw, Up/Down arrows pitch)" : "MOUSE")}");
            }

            // First / third person.
            if (!MouseTaken &&
                ((kb != null && kb[firstPersonKey].wasPressedThisFrame) || GameInput.FirstPerson.WasPressedThisFrame()))
            {
                s_firstPerson = !s_firstPerson;
                PlayerPrefs.SetInt(FirstPersonPref, s_firstPerson ? 1 : 0);
            }

            // Mouse delta is already per-frame movement, so we DON'T multiply by deltaTime.
            // Gamepad is a sustained axis, so that one is time-scaled.
            // The Escape menu frees the mouse for its buttons; it mustn't also swing the camera.
            Vector2 mouse = MouseTaken ? Vector2.zero : GameInput.Look.ReadPointer();
            Vector2 stick = MouseTaken ? Vector2.zero : GameInput.Look.ReadPad();
            float dx = mouse.x * mouseSensitivity + stick.x * gamepadSensitivity * Time.deltaTime;
            float dy = mouse.y * mouseSensitivity + stick.y * gamepadSensitivity * Time.deltaTime;

            float pitchDelta = invertY ? dy : -dy;

            if (GameInput.FreeLook.IsPressed())
            {
                // Free-look: orbit the camera only. The steering angles (and thus the fish's
                // aim) stay frozen, so the fish keeps swimming its current heading.
                _freeYaw += dx;
                _freePitch += pitchDelta;
                // Keep the COMBINED pitch within the limit so we never flip over the fish.
                _freePitch = Mathf.Clamp(_freePitch, -pitchLimit - _pitch, pitchLimit - _pitch);
            }
            else
            {
                if (keyboardSteering)
                {
                    // Keyboard steers the fish: A/D = yaw, Up/Down arrows = pitch. Mouse is ignored.
                    Vector2 turn = _turnAction.ReadValue<Vector2>();
                    _yaw += turn.x * keyboardYawSpeed * Time.deltaTime;
                    float kp = turn.y * keyboardPitchSpeed * Time.deltaTime;
                    _pitch = Mathf.Clamp(_pitch + (invertY ? -kp : kp), -pitchLimit, pitchLimit);
                }
                else
                {
                    // Mouse steers the fish.
                    _yaw += dx;
                    _pitch = Mathf.Clamp(_pitch + pitchDelta, -pitchLimit, pitchLimit);
                }

                // Ease the orbit offset back to zero -> camera swings home behind the fish.
                float k = 1f - Mathf.Exp(-freeLookReturnSpeed * Time.deltaTime);
                _freeYaw = Mathf.Lerp(_freeYaw, 0f, k);
                _freePitch = Mathf.Lerp(_freePitch, 0f, k);
            }
        }

        void LateUpdate()
        {
            if (target == null) return;
            float dt = Time.deltaTime;

            // Camera orientation uses steering + free-look offset; the fish only ever sees the
            // steering angles via AimDirection, so orbiting never turns the fish.
            Quaternion camRot = Quaternion.Euler(_pitch + _freePitch, _yaw + _freeYaw, 0f);
            Vector3 pivot = Unblocked(target.position, Vector3.up, height);   // top of the spring arm (under any roof)
            Vector3 backDir = -(camRot * Vector3.forward);            // fish -> camera
            if (avoidClipping) backDir = SlideAround(pivot, backDir, dt);

            // Spring arm: cast along the IDEAL arm direction from the stable pivot (NOT from the
            // jittery camera position) so the result doesn't feed back into itself and shake.
            float targetDist = distance;
            if (avoidClipping)
            {
                int n = Physics.SphereCastNonAlloc(pivot, collisionRadius, backDir, _camHits, distance,
                                                   collisionMask, QueryTriggerInteraction.Ignore);
                float nearest = distance;
                for (int i = 0; i < n; i++)
                {
                    if (_camHits[i].collider.transform.IsChildOf(target) || IsPushedTrash(_camHits[i].collider)) continue; // ignore the fish itself, and trash it's shoving
                    if (_camHits[i].distance < nearest) nearest = _camHits[i].distance;
                }
                if (nearest < targetDist)
                    targetDist = Mathf.Max(minDistance, nearest - collisionBuffer);
            }

            // Ease IN quickly (a pop reads as a glitch; the clamp below still stops any clipping) and OUT slowly,
            // and only after the way has stayed clear for a moment: brushing a wall, the ground or a cave roof
            // no longer snaps the camera in and out.
            if (targetDist < distance - 0.05f) _holdOutUntil = Time.time + 0.4f;
            if (targetDist < _currentDistance)
                _currentDistance = Mathf.Lerp(_currentDistance, targetDist, 1f - Mathf.Exp(-ZoomInSharpness * dt));
            else if (Time.time >= _holdOutUntil)
                _currentDistance = Mathf.Lerp(_currentDistance, targetDist, 1f - Mathf.Exp(-zoomReturnSharpness * 0.5f * dt));

            // Smooth the follow (lag as the fish moves), then place the camera along the arm. Tracked even
            // in first person, so switching back swings out to where the rig would be by now.
            Vector3 desiredPos = pivot + backDir * _currentDistance;
            if (!_tpPosValid) { _tpPos = transform.position; _tpPosValid = true; }
            _tpPos = Vector3.SmoothDamp(_tpPos, desiredPos, ref _posVelocity, followSmoothTime);
            _tpPos = KeepInsideWalls(_tpPos);
            // The arm only clears where the camera is heading; the lagging follow can still swing it through a
            // rock wall when turning in a tight space (a cave). Never leave it behind anything solid.
            if (avoidClipping)
            {
                Vector3 toCam = _tpPos - pivot;
                float len = toCam.magnitude;
                if (len > 1e-3f)
                {
                    Vector3 safe = Unblocked(pivot, toCam / len, len);
                    float gap = (safe - _tpPos).magnitude;
                    if (gap > 0.4f) { _tpPos = safe; _posVelocity = Vector3.zero; }   // well inside something: never show it
                    else if (gap > 1e-3f) _tpPos = Vector3.Lerp(_tpPos, safe, 1f - Mathf.Exp(-35f * dt));
                }
            }

            // Look at the fish. Guard against a near-zero direction when zoomed in tight, which
            // would make the rotation jitter — fall back to the orbit direction instead.
            Vector3 lookTarget = target.position + Vector3.up * lookAheadHeight;
            Vector3 lookDir = lookTarget - _tpPos;
            Quaternion tpRot = lookDir.sqrMagnitude > 0.0004f
                ? Quaternion.LookRotation(lookDir, Vector3.up)
                : camRot;

            // First person: out of the creature's eyes, looking where it aims (free-look looks around).
            // Kept level - the body banks and rolls, the view doesn't. Spectating is always third person.
            bool firstPerson = s_firstPerson && _spectating == null;
            _fpBlend = Mathf.MoveTowards(_fpBlend, firstPerson ? 1f : 0f, dt / Mathf.Max(viewBlendSeconds, 0.01f));
            if (_fpBlend <= 0f)
            {
                transform.SetPositionAndRotation(_tpPos, tpRot);
            }
            else
            {
                float e = _fpBlend * _fpBlend * (3f - 2f * _fpBlend);
                transform.SetPositionAndRotation(KeepInsideWalls(Vector3.Lerp(_tpPos, SafeEyePoint(), e)),
                                                 Quaternion.Slerp(tpRot, camRot, e));
            }

            // Our own body would fill the view from inside it: hide it (shadow kept) once we're mostly in.
            bool inside = firstPerson && _fpBlend > 0.5f;
            HideBody(inside ? target : null);
            SetNearClip(inside);
        }

        // Fish pinned against a wall or the floor: instead of the arm collapsing into the body, swing the
        // camera up and round the obstacle (smoothly) to the nearest direction that has room.
        static readonly Vector2[] SlideTries =
        {
            new Vector2(0, 25), new Vector2(0, -25), new Vector2(25, 0), new Vector2(25, 25), new Vector2(25, -25),
            new Vector2(50, 0), new Vector2(50, 35), new Vector2(50, -35), new Vector2(75, 0), new Vector2(0, 60), new Vector2(0, -60),
        };
        Vector2 _slide;   // smoothed (elevation, yaw) offset in degrees

        float Room(Vector3 from, Vector3 dir, float max)
        {
            int n = Physics.SphereCastNonAlloc(from, collisionRadius, dir, _camHits, max, collisionMask, QueryTriggerInteraction.Ignore);
            float nearest = max;
            for (int i = 0; i < n; i++)
            {
                if (_camHits[i].collider.transform.IsChildOf(target) || IsPushedTrash(_camHits[i].collider)) continue;
                if (_camHits[i].distance < nearest) nearest = _camHits[i].distance;
            }
            return nearest;
        }

        Vector3 SlideAround(Vector3 pivot, Vector3 dir, float dt)
        {
            float want = Mathf.Min(distance, 3.2f);
            Vector2 goal = Vector2.zero;
            if (Room(pivot, dir, want) < want - 0.15f)
            {
                float best = -1f;
                foreach (var t in SlideTries)
                {
                    Vector3 d = Quaternion.AngleAxis(t.y, Vector3.up) * Vector3.RotateTowards(dir, Vector3.up, t.x * Mathf.Deg2Rad, 0f);
                    float room = Room(pivot, d, want);
                    if (room >= want - 0.15f) { goal = t; break; }
                    if (room > best + 0.3f) { best = room; goal = t; }   // nothing fully clear: the roomiest, nearest one
                }
            }
            _slide = Vector2.Lerp(_slide, goal, 1f - Mathf.Exp(-5f * dt));
            if (_slide.sqrMagnitude < 0.01f) return dir;
            return (Quaternion.AngleAxis(_slide.y, Vector3.up) * Vector3.RotateTowards(dir, Vector3.up, _slide.x * Mathf.Deg2Rad, 0f)).normalized;
        }

        // Trash being pushed (the trash minigame shoves the fish into it) mustn't count as a wall: the probe
        // starts inside its collider and the camera snapped into the fish on every hit.
        static bool IsPushedTrash(Collider c)
        {
            var rb = c.attachedRigidbody;
            return rb != null && rb.TryGetComponent(out PushableTrash _);
        }

        // As far as `length` from `from` along `dir` as the camera probe gets before touching something solid
        // (our own body aside), less the buffer.
        Vector3 Unblocked(Vector3 from, Vector3 dir, float length)
        {
            if (!avoidClipping || length <= 0f) return from + dir * length;
            int n = Physics.SphereCastNonAlloc(from, collisionRadius, dir, _camHits, length, collisionMask,
                                               QueryTriggerInteraction.Ignore);
            float nearest = length;
            for (int i = 0; i < n; i++)
            {
                if (target != null && (_camHits[i].collider.transform.IsChildOf(target) || IsPushedTrash(_camHits[i].collider))) continue;
                if (_camHits[i].distance < nearest) nearest = _camHits[i].distance;
            }
            if (nearest < length) nearest = Mathf.Max(0f, nearest - collisionBuffer);
            return from + dir * nearest;
        }

        // The arena glass is thin, and the spring arm only clamps where the camera is heading, not where
        // the smoothed follow has it right now; turning along a wall could leave the lagging camera, or the
        // corners of its near clip plane, on the far side. Pin it to its fish's side with room for the
        // whole near plane.
        Vector3 KeepInsideWalls(Vector3 pos)
        {
            var walls = ArenaWalls.Instance;
            if (walls == null || target == null) return pos;
            float margin = collisionRadius;
            if (_camera != null || TryGetComponent(out _camera))
            {
                float near = _camera.nearClipPlane;
                float h = near * Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
                margin = Mathf.Max(margin, Mathf.Sqrt(near * near + h * h * (1f + _camera.aspect * _camera.aspect)));
            }
            return walls.KeepOnSide(target.position, pos, margin + 0.05f);
        }

        // ---------------------------------------------------------------- first person

        Vector3 EyePoint()
        {
            if (_eyeFor != target)
            {
                _eyeFor = target;
                _eyeLocal = eyeOffset != Vector3.zero ? eyeOffset : AutoEye(target);
            }
            return target.TransformPoint(_eyeLocal);
        }

        // The eye, kept out of the seabed and rocks: a sphere is swept from the body's middle (which its
        // collider keeps clear of the ground) out to the eye, and stops short of anything in the way.
        Vector3 SafeEyePoint()
        {
            Vector3 eye = EyePoint();
            if (!avoidClipping) return eye;
            Vector3 from = target.position;
            Vector3 d = eye - from;
            float len = d.magnitude;
            if (len < 1e-4f) return eye;
            d /= len;
            int n = Physics.SphereCastNonAlloc(from, firstPersonClearance, d, _camHits, len, collisionMask,
                                               QueryTriggerInteraction.Ignore);
            float nearest = len;
            for (int i = 0; i < n; i++)
            {
                var hit = _camHits[i];
                if (hit.collider.transform.IsChildOf(target) || IsPushedTrash(hit.collider)) continue; // our own body, or trash we're pushing
                // (Something already overlapping the middle reports distance 0: the eye stays at the middle.)
                if (hit.distance < nearest) nearest = hit.distance;
            }
            return from + d * nearest;
        }

        void SetNearClip(bool firstPerson)
        {
            if (_camera == null && !TryGetComponent(out _camera)) return;
            if (_thirdPersonNearClip < 0f) _thirdPersonNearClip = _camera.nearClipPlane;
            float want = firstPerson ? Mathf.Min(firstPersonNearClip, _thirdPersonNearClip) : _thirdPersonNearClip;
            if (!Mathf.Approximately(_camera.nearClipPlane, want)) _camera.nearClipPlane = want;
        }

        // The body's meshes measured in its own space (nose along +Z): eyes near the front, a little above
        // the middle - right for a small fish and a five-metre shark alike.
        static Vector3 AutoEye(Transform body)
        {
            bool any = false;
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            foreach (var r in body.GetComponentsInChildren<Renderer>())
            {
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                Transform space = r is SkinnedMeshRenderer smr && smr.rootBone != null ? smr.rootBone : r.transform;
                Bounds lb = r.localBounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var local = body.InverseTransformPoint(space.TransformPoint(corner));
                    min = Vector3.Min(min, local);
                    max = Vector3.Max(max, local);
                    any = true;
                }
            }
            if (!any) return new Vector3(0f, 0.2f, 0.5f);
            Vector3 c = (min + max) * 0.5f, ext = (max - min) * 0.5f;
            return new Vector3(c.x, c.y + ext.y * 0.35f, max.z - ext.z * 0.25f);
        }

        // Hide the body we're looking out of (only on this machine - shadows stay), or put the last one back.
        void HideBody(Transform body)
        {
            if (_hiddenBody == body) return;
            foreach (var (r, mode) in _hidden)
                if (r != null) r.shadowCastingMode = mode;
            _hidden.Clear();
            _hiddenBody = body;
            if (body == null) return;
            foreach (var r in body.GetComponentsInChildren<Renderer>())
            {
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                if (r.transform.IsChildOf(transform)) continue;
                _hidden.Add((r, r.shadowCastingMode));
                r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
        }

        void OnDestroy() => HideBody(null);
    }
}
