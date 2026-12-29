using UnityEngine;
using UnityEngine.InputSystem;

namespace Friendvale
{
    /// <summary>
    /// Walking for the first map test. Phone: drag on the left half of the screen to walk,
    /// drag on the right half to look around. Editor: WASD to walk, right mouse to look.
    /// The camera follows from behind and above.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour
    {
        public Transform cameraTransform;
        public float walkSpeed = 4.6f;
        public float lookSpeed = 0.15f;
        public float cameraDistance = 6.5f;
        public float cameraHeight = 2.2f;

        CharacterController body;
        float yaw;
        float pitch = 12f;
        float fallSpeed;
        float reach = 6.5f;   // how far behind the player the camera is now
        int moveTouchId = -1;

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
            yaw = transform.eulerAngles.y;
        }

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

            // The same swipe turns the view the same way on every phone, sharp screen or not.
            float perPixel = lookSpeed * 1080f / Mathf.Max(1, Screen.height);
            yaw += look.x * perPixel;
            pitch = Mathf.Clamp(pitch - look.y * perPixel, -10f, 60f);

            var forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            var right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            var velocity = (forward * move.y + right * move.x) * walkSpeed;

            fallSpeed = body.isGrounded ? -3f : fallSpeed - 20f * Time.deltaTime;
            velocity.y = fallSpeed;
            body.Move(velocity * Time.deltaTime);

            if (move.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(forward * move.y + right * move.x), 10f * Time.deltaTime);
            }
        }

        void LateUpdate()
        {
            if (cameraTransform == null || !HasCamera) return;
            var orbit = Quaternion.Euler(pitch, yaw, 0f);
            var focus = transform.position + Vector3.up * 1.6f;
            // Where the camera would like to be, brought in front of any wall, bridge or trunk on the way.
            var arm = -(orbit * Vector3.forward) * cameraDistance + Vector3.up * (cameraHeight - 1.6f);
            float want = arm.magnitude;
            var way = arm / want;
            float free = Physics.SphereCast(focus, 0.28f, way, out var hit, want, ~0, QueryTriggerInteraction.Ignore) ? Mathf.Max(0.6f, hit.distance) : want;
            // In at once, so it never looks through a wall; back out gently.
            reach = free < reach ? free : Mathf.MoveTowards(reach, free, 7f * Time.deltaTime);
            cameraTransform.position = focus + way * reach;
            cameraTransform.rotation = Quaternion.LookRotation(-way);
        }

        void ReadTouch(ref Vector2 move, ref Vector2 look)
        {
            var screen = Touchscreen.current;
            if (screen == null) return;
            bool moveFound = false;
            float half = Screen.width * 0.5f;
            foreach (var touch in screen.touches)
            {
                if (!touch.press.isPressed) continue;
                int id = touch.touchId.ReadValue();
                Vector2 pos = touch.position.ReadValue();
                if (touch.press.wasPressedThisFrame && pos.x < half && moveTouchId < 0)
                {
                    moveTouchId = id;
                    moveTouchStart = pos;
                }
                if (id == moveTouchId)
                {
                    moveFound = true;
                    move = Vector2.ClampMagnitude((pos - moveTouchStart) / (Screen.height * 0.12f), 1f);
                }
                else if (pos.x >= half)
                {
                    look += touch.delta.ReadValue();
                }
            }
            if (!moveFound) moveTouchId = -1;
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
                move = Vector2.ClampMagnitude(move, 1f);
            }
            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed) look += mouse.delta.ReadValue();
        }
    }
}
