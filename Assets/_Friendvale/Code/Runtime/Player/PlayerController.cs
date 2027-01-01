using System;
using Friendvale.World.Map;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Friendvale
{
    /// <summary>
    /// Walking. Phone: drag on the half of the screen where the stick is to walk, drag on the other half to look around,
    /// two fingers there bring the camera nearer or further away. The jump button also climbs what stands in front, the small one
    /// crouches; both are where the player put them (Controls).
    /// A short push walks, a full push runs. Editor: WASD to run, with Shift to walk, space to jump, C to crouch, right mouse to look.
    /// The camera follows from behind and above.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour
    {
        public Transform cameraTransform;
        public float walkSpeed = 4.6f;
        public float lookSpeed = 0.15f;
        public float cameraDistance = Choices.UsualCamera;    // for the speed test; players choose their own
        public float cameraHeight = 2.2f;

        CharacterController body;
        float yaw;
        float pitch = 12f;
        float fallSpeed;
        Follow follow = new Follow(6.5f);
        float away = -1f;     // how far it would like to be; follows the choice softly
        int moveTouchId = -1, jumpTouchId = -1, crouchTouchId = -1, hitTouchId = -1, buttonTouchId = -1, lookTouchId = -1, zoomTouchId = -1;
        float apart;          // between the two fingers that move the camera; 0 while there is only one

        // A body has weight: it gets going and stops within a few steps, not at once.
        const float SpeedUp = 13f, SlowDown = 18f, Gravity = 12.5f, JumpSpeed = 3.4f;
        Vector2 going;          // metres a second over the ground
        float readyLeft = -1f, offGround;
        bool jumpAsked;

        /// <summary>For the body: standing on something, metres a second upwards, and the short bend of the knees before a jump.</summary>
        public bool OnGround { get; private set; } = true;
        public float Rise { get; private set; }
        public bool GettingReady { get; private set; }
        public float ReadySeconds { get; private set; }
        public bool JumpHeld => jumpTouchId >= 0;
        /// <summary>The fist button was pressed; whoever does the punching (Fists) takes it.</summary>
        public bool HitAsked { get; set; }
        public bool HitHeld => hitTouchId >= 0;
        /// <summary>Asked before a jump: true when the body does something better with it, such as climbing what stands in front.</summary>
        public System.Func<bool> InsteadOfJump { get; set; }
        /// <summary>While the body climbs it moves the player itself; the stick waits.</summary>
        public bool Held { get; set; }
        /// <summary>What the stick says while held: x to the right, y ahead, -1 to 1.</summary>
        public Vector2 HeldMove { get; private set; }
        /// <summary>A roll or a hard landing carries the player on at this speed whatever the stick says; below 0: nothing does.</summary>
        public float CarriedSpeed { get; set; } = -1f;
        /// <summary>Low and slow; fits under things. Standing up again waits until there is room.</summary>
        public bool Crouching
        {
            get => crouching;
            set
            {
                if (value == crouching || !value && !RoomToStand()) return;
                crouching = value;
                float bottom = tallCentre.y - tall * 0.5f, height = value ? Mathf.Min(LowHeight, tall) : tall;
                body.height = height;
                body.center = new Vector3(tallCentre.x, bottom + height * 0.5f, tallCentre.z);
            }
        }
        const float LowHeight = 1.25f;
        bool crouching;
        float tall;
        Vector3 tallCentre;

        bool RoomToStand()
        {
            var foot = transform.position + tallCentre - Vector3.up * (tall * 0.5f);
            float from = LowHeight - body.radius, to = tall - body.radius;
            return to <= from || !Physics.SphereCast(foot + Vector3.up * from, body.radius * 0.9f, Vector3.up, out _, to - from, ~0, QueryTriggerInteraction.Ignore);
        }

        public float CameraReach => follow.Reach;
        /// <summary>The jump button on the screen: middle (from the lower left) and radius in pixels.</summary>
        public static Vector3 JumpCircle => Circle(Controls.Part.Jump);
        /// <summary>The smaller button, for crouching.</summary>
        public static Vector3 CrouchCircle => Circle(Controls.Part.Crouch);

        static float Unit => Mathf.Min(Screen.height / 1080f, Screen.width / 1800f);

        /// <summary>From the screens' design units (down from the upper left) to pixels.</summary>
        static Vector3 Circle(Controls.Part part)
        {
            float k = Unit;
            var safe = Screen.safeArea;
            var s = Controls.Now.At(part, new Controls.Frame(Screen.width / k, Screen.height / k, safe.xMin / k, (Screen.width - safe.xMax) / k));
            return new Vector3(s.X * k, Screen.height - s.Y * k, s.Corner * k);
        }

        /// <summary>For the stick on the screen: whether a thumb is walking, where it went down, how far it pushes (-1 to 1).</summary>
        public bool Walking => moveTouchId >= 0;
        public Vector2 StickCentre => moveTouchStart;
        public Vector2 StickMove { get; private set; }
        Vector2 moveTouchStart;

        /// <summary>Off while a scene has the camera (SceneStage): the player stands still and leaves the camera alone.</summary>
        public bool HasCamera { get; set; } = true;

        /// <summary>The speed test walks by itself: how it pushes the stick and swipes (per second), while Led is on.</summary>
        public bool Led { get; set; }
        public Vector2 LedMove { get; set; }
        public Vector2 LedLook { get; set; }

        void Awake()
        {
            body = GetComponent<CharacterController>();
            tall = body.height;
            tallCentre = body.center;
            // Here and not on a scene event: on a phone the first scene doesn't announce itself like one loaded later.
            if (GetComponent<People.PlayerBody>() == null) gameObject.AddComponent<People.PlayerBody>();
            if (GetComponent<Cars.Ride>() == null) gameObject.AddComponent<Cars.Ride>();
            if (GetComponent<People.PlayerHealth>() == null) gameObject.AddComponent<People.PlayerHealth>();
            if (GetComponent<Townsfolk.Fists>() == null) gameObject.AddComponent<Townsfolk.Fists>();
            if (GetComponent<Townsfolk.Crowd>() == null) gameObject.AddComponent<Townsfolk.Crowd>();
            if (GetComponent<Places.Places>() == null) gameObject.AddComponent<Places.Places>();
            yaw = transform.eulerAngles.y;
        }

        /// <summary>The same as pressing the jump button.</summary>
        public void Jump() => jumpAsked = true;

        /// <summary>Turns the view to a direction in degrees.</summary>
        public void Face(float degrees) { yaw = degrees; pitch = 8f; }

        void Update()
        {
            Vector2 move = Vector2.zero;
            Vector2 look = Vector2.zero;
            ReadTouch(ref move, ref look);
            StickMove = move;
            ReadKeyboardMouse(ref move, ref look);
            if (!HasCamera) { move = Vector2.zero; look = Vector2.zero; }
            if (Led) { move = LedMove; look = LedLook * (Time.deltaTime * Screen.height / 1080f); }

            HeldMove = move;
            if (Held) move = Vector2.zero;

            // The same swipe turns the view the same way on every phone, sharp screen or not.
            float perPixel = lookSpeed * Choices.LookTimes * 1080f / Mathf.Max(1, Screen.height);
            yaw += look.x * perPixel;
            pitch = Mathf.Clamp(pitch - look.y * perPixel, -10f, 60f);

            if (Held)
            {
                going = Vector2.zero;
                fallSpeed = 0f;
                OnGround = true;
                Rise = 0f;
                jumpAsked = false;
                readyLeft = -1f;
                return;
            }

            var forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            var right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            float dt = Time.deltaTime;
            var push = forward * move.y + right * move.x;
            // Half a push is a walk, a full one a run, with every speed between.
            float share = push.magnitude, speed = share < 0.01f ? 0f : Crouching ? Mathf.Lerp(0.5f, 1.3f, share) : Mathf.Lerp(0.7f, walkSpeed, share * share);
            var want = share < 0.01f ? Vector2.zero : new Vector2(push.x, push.z) / share * speed;
            float change = (speed < going.magnitude - 0.1f ? SlowDown : SpeedUp) * (OnGround ? 1f : 0.35f);
            going = Vector2.MoveTowards(going, want, change * dt);
            if (CarriedSpeed >= 0f)
            {
                var ahead = transform.forward;
                going = new Vector2(ahead.x, ahead.z).normalized * CarriedSpeed;
                move = Vector2.zero;
                jumpAsked = false;
            }

            bool grounded = body.isGrounded;
            offGround = grounded ? 0f : offGround + dt;
            GettingReady = false;
            // A tap just before landing or just after an edge still counts.
            if (jumpAsked && readyLeft < 0f && offGround < 0.1f && fallSpeed <= 0f)
            {
                if (InsteadOfJump != null && InsteadOfJump()) { jumpAsked = false; return; }
                Crouching = false;
                if (Crouching) { jumpAsked = false; return; }   // no room above
                ReadySeconds = readyLeft = going.magnitude > 2f ? People.Mover.ReadyTimeRunning : People.Mover.ReadyTime;
                GettingReady = true;
                jumpAsked = false;
            }
            if (grounded && fallSpeed <= 0f) fallSpeed = -3f;
            else fallSpeed -= Gravity * dt;
            if (readyLeft >= 0f)
            {
                readyLeft -= dt;
                if (readyLeft < 0f) fallSpeed = JumpSpeed;
            }
            // The world ends here: nobody walks off its edge.
            var here = transform.position;
            going.x = Inside(here.x, going.x);
            going.y = Inside(here.z, going.y);
            var hit = body.Move(new Vector3(going.x, fallSpeed, going.y) * dt);
            if ((hit & CollisionFlags.Above) != 0 && fallSpeed > 0f) fallSpeed = 0f;
            OnGround = body.isGrounded && fallSpeed <= 0f;
            Rise = OnGround ? 0f : fallSpeed;
            if (!OnGround && fallSpeed < -30f) fallSpeed = -30f;
            if (fallSpeed < -6f) BackOnTheLand();

            if (move.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(push), 1f - Mathf.Exp(-9f * dt));
            }
        }

        const float Rim = 12f;

        /// <summary>A speed along one side of the map, without the part that leads over its edge.</summary>
        public static float Inside(float at, float speed) =>
            at < Rim ? Mathf.Max(speed, 0f) : at > MapLayout.MapSize - Rim ? Mathf.Min(speed, 0f) : speed;

        /// <summary>Fallen through a hole, or where the ground isn't loaded yet: the map still knows how high the land is.</summary>
        void BackOnTheLand()
        {
            var at = transform.position;
            float land = MapLayout.HeightAt(at.x, at.z);
            if (at.y > land - 3f) return;
            body.enabled = false;
            transform.position = new Vector3(at.x, land + 0.1f, at.z);
            body.enabled = true;
            fallSpeed = 0f;
        }

        void OnControllerColliderHit(ControllerColliderHit hit) => LooseBody.Push(hit, new Vector3(going.x, 0f, going.y));

        void LateUpdate()
        {
            Shader.SetGlobalVector(WatchId, Vector4.zero);
            if (cameraTransform == null || !HasCamera) return;
            var orbit = Quaternion.Euler(pitch, yaw, 0f);
            var foot = transform.position;
            var focus = new Vector3(foot.x, follow.Up(foot.y, OnGround && !Held, Time.deltaTime) + 1.6f, foot.z);
            // Where the camera would like to be, brought in front of any wall or bridge on the way.
            float wish = Led ? cameraDistance : Choices.CameraMetres;
            away = away < 0f || Led ? wish : Mathf.Lerp(away, wish, 1f - Mathf.Exp(-14f * Time.deltaTime));
            var arm = -(orbit * Vector3.forward) * away + Vector3.up * (cameraHeight - 1.6f);
            float want = arm.magnitude;
            var way = arm / want;
            Look(focus, way, want, out float wall, out float thin);
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            from = focus; back = way; far = want;
            float beside = follow.Beside(freeAt ??= FreeAt, want, wall, Mathf.DeltaAngle(lastYaw, yaw) / dt, going.magnitude, dt);
            lastYaw = yaw;
            float reach = follow.Back(wall, thin, beside, dt);
            cameraTransform.position = focus + way * reach;
            // Close to a wall the picture has to begin nearer than usual, or its corner looks through the wall.
            if (eyes == null) eyes = cameraTransform.GetComponent<Camera>();
            if (eyes != null) eyes.nearClipPlane = reach < want - 0.05f ? 0.15f : 0.3f;
            Shader.SetGlobalVector(WatchId, new Vector4(focus.x, focus.y - 0.4f, focus.z, 1f));
            cameraTransform.rotation = Quaternion.LookRotation(-way);
        }

        static readonly RaycastHit[] inTheWay = new RaycastHit[32];
        const float Eye = 0.28f;    // the camera keeps this far from everything

        /// <summary>How far the view back from the player is free of walls, and of thin things: posts, lamps. Trees don't count, they thin out.</summary>
        static void Look(Vector3 focus, Vector3 way, float want, out float wall, out float thin)
        {
            wall = thin = want;
            const int all = ~(1 << LooseThings.Layer);
            wall = Open(focus, way, want);
            if (wall >= want) return;
            // A post: the view is free on both sides of it, above and below, all the way from beside the player to beside the camera.
            var side = Vector3.Cross(Vector3.up, way).normalized * 0.5f;
            var up = Vector3.Cross(way, side).normalized * (Eye + 0.04f);
            var end = way * (want + Eye);
            for (int i = 0; i < 4; i++)
            {
                var from = focus + ((i & 1) == 0 ? side : -side) + (i < 2 ? up : -up);
                if (!Free(focus, from, all) || !Free(from, from + end, all)) return;
            }
            thin = Mathf.Min(thin, wall);
            wall = want;
        }

        static readonly int WatchId = Shader.PropertyToID("_FvWatch");

        Vector3 from, back;     // the view of this frame, for the looks beside it
        float far, lastYaw;
        Func<float, float> freeAt;
        Camera eyes;

        float FreeAt(float degrees) => Open(from, Quaternion.Euler(0f, degrees, 0f) * back, far);

        /// <summary>How far the camera could go this way, its whole width.</summary>
        static float Open(Vector3 focus, Vector3 way, float want)
        {
            int n = Physics.SphereCastNonAlloc(focus, Eye, way, inTheWay, want, ~(1 << LooseThings.Layer), QueryTriggerInteraction.Ignore);
            float open = want;
            for (int i = 0; i < n; i++)
            {
                var hit = inTheWay[i];
                if (hit.distance <= 0f || hit.collider is CapsuleCollider) continue;    // already touching it, such as the player's own body; a trunk
                open = Mathf.Min(open, Mathf.Max(0.6f, hit.distance));
            }
            return open;
        }

        static bool Free(Vector3 a, Vector3 b, int layers) =>
            !Physics.Linecast(a, b, out var hit, layers, QueryTriggerInteraction.Ignore) || hit.collider is CapsuleCollider;

        void ReadTouch(ref Vector2 move, ref Vector2 look)
        {
            var screen = Touchscreen.current;
            if (screen == null) return;
            bool moveFound = false, jumpFound = false, crouchFound = false, hitFound = false, lookFound = false, zoomFound = false;
            if (!Screens.Walks) { moveTouchId = jumpTouchId = crouchTouchId = hitTouchId = lookTouchId = zoomTouchId = -1; apart = 0f; return; }    // a menu or a sheet is open
            Vector3 circle = JumpCircle, low = CrouchCircle, fist = Circle(Controls.Part.Hit), stick = Circle(Controls.Part.Stick);
            float half = Screen.width * 0.5f, push = 130f * Unit * Controls.Now.SizeOf(Controls.Part.Stick);
            Vector2 first = default, second = default, turned = default;
            foreach (var touch in screen.touches)
            {
                if (!touch.press.isPressed) continue;
                int id = touch.touchId.ReadValue();
                Vector2 pos = touch.position.ReadValue();
                if (touch.press.wasPressedThisFrame)
                {
                    // What a finger does is settled where it goes down, buttons first.
                    if (Screens.Covers(pos)) buttonTouchId = id;
                    else if (jumpTouchId < 0 && (pos - (Vector2)circle).magnitude < circle.z * 1.25f) { jumpTouchId = id; jumpAsked = true; }
                    else if (crouchTouchId < 0 && (pos - (Vector2)low).magnitude < low.z * 1.25f) { crouchTouchId = id; if (OnGround && !Held) Crouching = !Crouching; }
                    else if (hitTouchId < 0 && (pos - (Vector2)fist).magnitude < fist.z * 1.2f) { hitTouchId = id; HitAsked = true; }
                    else if (pos.x < half == stick.x < half) { if (moveTouchId < 0) { moveTouchId = id; moveTouchStart = pos; } }
                    else if (lookTouchId < 0) lookTouchId = id;
                    else if (zoomTouchId < 0) zoomTouchId = id;
                }
                if (id == buttonTouchId) continue;
                if (id == crouchTouchId) crouchFound = true;
                else if (id == hitTouchId) hitFound = true;
                else if (id == jumpTouchId) jumpFound = true;
                else if (id == moveTouchId) { moveFound = true; move = Vector2.ClampMagnitude((pos - moveTouchStart) / push, 1f); }
                else if (id == lookTouchId) { lookFound = true; first = pos; turned = touch.delta.ReadValue(); }
                else if (id == zoomTouchId) { zoomFound = true; second = pos; if (!lookFound) turned = touch.delta.ReadValue(); }
            }
            // One finger looks around, two move the camera; while there are two the view stays still, so neither does a bit of both.
            if (lookFound && zoomFound)
            {
                float now = Mathf.Max((first - second).magnitude, 40f * Unit);
                if (apart > 0f) Choices.PinchCamera(now / apart);
                apart = now;
            }
            else
            {
                if (apart == 0f && (lookFound || zoomFound)) look += turned;   // not in the frame in which the other finger lifts
                apart = 0f;
                if (!lookFound) { lookTouchId = zoomFound ? zoomTouchId : -1; zoomTouchId = -1; }
                else if (!zoomFound) zoomTouchId = -1;
            }
            if (!moveFound) moveTouchId = -1;
            if (!jumpFound) jumpTouchId = -1;
            if (!crouchFound) crouchTouchId = -1;
            if (!hitFound) hitTouchId = -1;
            if (offGround > 0.35f && !jumpFound) jumpAsked = false;
        }

        void ReadKeyboardMouse(ref Vector2 move, ref Vector2 look)
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed) move.y += 1f;
                if (kb.sKey.isPressed) move.y -= 1f;
                if (kb.dKey.isPressed) move.x += 1f;
                if (kb.aKey.isPressed) move.x -= 1f;
                move = Vector2.ClampMagnitude(move, kb.shiftKey.isPressed ? 0.45f : 1f);
                if (kb.spaceKey.wasPressedThisFrame) jumpAsked = true;
                if (kb.fKey.wasPressedThisFrame) HitAsked = true;
                if (kb.cKey.wasPressedThisFrame && OnGround && !Held) Crouching = !Crouching;
            }
            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed) look += mouse.delta.ReadValue();
        }
    }
}
