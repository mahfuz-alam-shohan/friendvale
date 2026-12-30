using System.Collections;
using Friendvale.People;
using Friendvale.World.Map;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Friendvale.Cars
{
    /// <summary>
    /// The player and cars: a button beside a car, getting in and out, the thumbs' pedals and steering, and the camera behind the
    /// car. Added by PlayerController when it wakes up. With the screens on, their driving buttons lead (Wheel); without them the thumbs are read here. Left half: slide sideways to steer. Right: gas and brake
    /// (the brake goes backwards once the car stands); a swipe above them looks round.
    /// </summary>
    [DefaultExecutionOrder(60)]
    public sealed class Ride : MonoBehaviour
    {
        public static Ride Current { get; private set; }

        public CarBody In { get; private set; }
        /// <summary>The car whose button shows.</summary>
        public CarBody Beside { get; private set; }
        /// <summary>Told when the player gets in (the car) or out (null).</summary>
        public static event System.Action<CarBody> Changed;
        /// <summary>A program at the wheel (speed test, tests): the thumbs are left out while this is set.</summary>
        public bool Led;

        PlayerController player;
        CharacterController feet;
        Transform eye;
        Camera cam;
        CarPark park;

        Person person;          // the player's body while this class shows it
        float inside;           // 0 beside the car, 1 in the seat
        MeshRenderer[] plain = System.Array.Empty<MeshRenderer>();   // the test shape, where there is no body yet

        void Awake()
        {
            Current = this;
            useGUILayout = false;
            player = GetComponent<PlayerController>();
            feet = GetComponent<CharacterController>();
            park = new GameObject("Cars").AddComponent<CarPark>();
            park.Begin(transform);
            Draw.Make();
        }

        void OnDestroy()
        {
            if (Current == this) { Current = null; Wheel.Driving = Wheel.CanGetIn = Wheel.CanGetOut = Wheel.Busy = false; }
            Draw.Clear();
        }

        // ---------------------------------------------------------------- in and out

        /// <summary>Getting in or out right now.</summary>
        public bool Moving { get; private set; }

        /// <summary>The door opens, the player gets in, the door shuts and the car is theirs.</summary>
        public void GetIn(CarBody car)
        {
            if (In != null || car == null || Moving) return;
            StartCoroutine(Into(car));
        }

        IEnumerator Into(CarBody car)
        {
            Moving = true;
            In = car;
            player.enabled = false;
            player.HasCamera = false;
            feet.enabled = false;
            car.Car.Main = true;
            eye = player.cameraTransform;
            cam = eye != null ? eye.GetComponent<Camera>() : null;
            if (eye != null) { from = eye.position; fromLook = eye.rotation; }
            coming = 0f;
            yaw = car.transform.eulerAngles.y;
            yawSpeed = highSpeed = quick = push = shake = 0f;
            high = car.transform.position.y;
            car.Hit += Knock;
            looked = 0f; lookTurn = 0f; lookUp = 0f;
            var here = transform.position;
            var facing = transform.rotation;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.4f)
            {
                car.Car.LeftDoor = t;
                transform.SetPositionAndRotation(Vector3.Lerp(here, On(CarPark.Door(car, -1)), t), Quaternion.Slerp(facing, car.transform.rotation, t));
                yield return null;
            }
            car.Car.LeftDoor = 1f;
            Show(false);
            var body = PlayerBody.Current;
            if (body != null && body.Person != null && body.Person.Dressed)
            {
                person = body.Person;
                person.Board(car.transform);
                body.Away = true;
                for (inside = 0f; inside < 1f; inside += Time.deltaTime / 0.85f) yield return null;
                inside = 1f;
            }
            Changed?.Invoke(car);
            for (float t = 1f; t > 0f; t -= Time.deltaTime / 0.4f) { car.Car.LeftDoor = t; yield return null; }
            car.Car.LeftDoor = 0f;
            car.Drive(true);
            Moving = false;
        }

        /// <summary>Out on the driver's side, or the other one when something stands there.</summary>
        public void GetOut(bool atOnce = false)
        {
            if (In == null || (Moving || Mathf.Abs(In.Speed) > 2f) && !atOnce) return;
            if (atOnce) StopAllCoroutines();
            StartCoroutine(Out(atOnce));
        }

        IEnumerator Out(bool atOnce)
        {
            Moving = true;
            var car = In;
            car.Drive(false);
            car.Hit -= Knock;
            int side = Free(CarPark.Door(car, -1)) || !Free(CarPark.Door(car, 1)) ? -1 : 1;
            var place = CarPark.Door(car, side);
            if (!Free(place)) place = car.transform.position + Vector3.up * (car.Car.Model.Box.max.y + 0.1f);
            if (!atOnce) for (float t = 0f; t < 1f; t += Time.deltaTime / 0.4f) { Door(car, side, t); yield return null; }
            if (person != null)
            {
                person.WillStand(car.transform.InverseTransformPoint(place));
                if (!atOnce) for (; inside > 0f; inside -= Time.deltaTime / 0.85f) yield return null;
                person = null;
                PlayerBody.Current.Away = false;
            }
            In = null;
            transform.SetPositionAndRotation(On(place), Quaternion.Euler(0f, car.transform.eulerAngles.y, 0f));
            feet.enabled = true;
            player.enabled = true;
            player.HasCamera = true;
            player.Face(car.transform.eulerAngles.y);
            if (cam != null) cam.fieldOfView = usual;
            Show(true);
            Changed?.Invoke(null);
            if (!atOnce) for (float t = 1f; t > 0f; t -= Time.deltaTime / 0.5f) { Door(car, side, t); yield return null; }
            Door(car, side, 0f);
            car.Car.Main = false;
            Moving = false;
        }

        void Show(bool on)
        {
            if (!on) plain = System.Array.FindAll(GetComponentsInChildren<MeshRenderer>(), r => r.enabled);
            foreach (var r in plain) if (r != null) r.enabled = on;
            if (on) plain = System.Array.Empty<MeshRenderer>();
        }

        static void Door(CarBody car, int side, float open)
        {
            if (car == null) return;
            if (side < 0) car.Car.LeftDoor = open; else car.Car.RightDoor = open;
        }

        static bool Free(Vector3 place) => !Physics.CheckCapsule(place + Vector3.up * 0.55f, place + Vector3.up * 1.5f, 0.28f, ~0, QueryTriggerInteraction.Ignore);

        static Vector3 On(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore)) p.y = hit.point.y + 0.05f;
            else p.y = Mathf.Max(p.y, MapLayout.HeightAt(p.x, p.z) + 0.05f);
            return p;
        }

        // ---------------------------------------------------------------- thumbs

        static float H => Screen.height;
        static Vector3 CarCircle => new Vector3(Screen.safeArea.xMax - H * 0.18f, Screen.safeArea.yMin + H * 0.44f, H * 0.075f);
        static Rect GasPedal => new Rect(Screen.safeArea.xMax - H * 0.27f, Screen.safeArea.yMin + H * 0.08f, H * 0.17f, H * 0.29f);
        static Rect BrakePedal => new Rect(Screen.safeArea.xMax - H * 0.50f, Screen.safeArea.yMin + H * 0.08f, H * 0.19f, H * 0.21f);
        static Vector3 OutCircle => new Vector3(Screen.safeArea.xMax - H * 0.12f, Screen.safeArea.yMax - H * 0.34f, H * 0.06f);

        int steerFinger = -1, lookFinger = -1, buttonFinger = -1;
        float steerFrom, wheel;
        float gas, brake;

        static bool Inside(Rect r, Vector2 p) { float g = H * 0.03f; return p.x > r.xMin - g && p.x < r.xMax + g && p.y > r.yMin - g && p.y < r.yMax + g; }
        static bool Inside(Vector3 c, Vector2 p) => (p - (Vector2)c).magnitude < c.z * 1.3f;

        void Update()
        {
            Drives();
            Wheel.Driving = In != null && !Moving && !Led && !player.Led;
            Wheel.CanGetIn = In == null && Beside != null && !Moving;
            Wheel.CanGetOut = Wheel.Driving && Mathf.Abs(In.Speed) < 2f;
            Wheel.Speed = In != null ? In.Speed : 0f;
            Wheel.Busy = Moving;
        }

        void Drives()
        {
            if (SceneStage.Active)
            {
                // A menu or a scene has the camera: the car stops and waits.
                Beside = null;
                if (In != null && !Led && !Moving) { gas = brake = 0f; In.Wheel = In.Gas = 0f; In.Brake = In.Speed > 0.6f ? 1f : 0f; }
                return;
            }
            if (In == null)
            {
                Beside = player.enabled && player.HasCamera && !player.Led && !Moving ? park.InReach(transform.position, 1.9f) : null;
                if (Beside != null && Pressed(CarCircle, Keyboard.current?.eKey)) GetIn(Beside);
                return;
            }
            Beside = null;
            if (player.Led) { GetOut(true); return; }   // the speed test takes the player elsewhere
            if (Moving) return;
            player.HasCamera = false;   // a scene may have given it back to the walker
            // The world loads round the player, so the player goes along.
            transform.SetPositionAndRotation(In.transform.TransformPoint(In.Car.Kind.seats[0]), In.transform.rotation);
            if (Led) return;
            float turn = 0f, go = 0f, stop = 0f;
            if (Wheel.Shown) Listen(ref turn, ref go, ref stop); else Read(ref turn, ref go, ref stop);
            wheel = turn;
            // Pedals have travel: half of it at once, the rest a little slower, and up again quickly. A short tap is a gentle push.
            gas = Mathf.MoveTowards(gas, go, (go < gas ? 9f : gas < 0.5f ? 5.5f : 2.6f) * Time.deltaTime);
            brake = Mathf.MoveTowards(brake, stop, (stop < brake ? 10f : brake < 0.5f ? 6f : 3.2f) * Time.deltaTime);
            In.Wheel = turn;
            In.Gas = gas;
            In.Brake = brake;
            if (Mathf.Abs(In.Speed) < 2f && Pressed(OutCircle, Keyboard.current?.eKey)) GetOut();
        }

        bool Pressed(Vector3 circle, UnityEngine.InputSystem.Controls.KeyControl key)
        {
            if (key != null && key.wasPressedThisFrame) return true;
            if (Wheel.Shown) return Wheel.TakeDoor();
            var screen = Touchscreen.current;
            if (screen == null) return false;
            foreach (var t in screen.touches)
                if (t.press.wasPressedThisFrame && Inside(circle, t.position.ReadValue())) { buttonFinger = t.touchId.ReadValue(); return true; }
            return false;
        }

        void Listen(ref float turn, ref float go, ref float stop)
        {
            turn = Wheel.Steer; go = Wheel.Gas; stop = Wheel.Brake;
            if (Wheel.Look != Vector2.zero) Look(Wheel.Look);
            if (Wheel.Pinch != 1f) Choices.PinchCamera(Wheel.Pinch);
            Keys(ref turn, ref go, ref stop);
        }

        void Read(ref float turn, ref float go, ref float stop)
        {
            var screen = Touchscreen.current;
            bool steers = false, looks = false;
            if (screen != null)
            {
                foreach (var t in screen.touches)
                {
                    if (!t.press.isPressed) continue;
                    int id = t.touchId.ReadValue();
                    Vector2 p = t.position.ReadValue();
                    if (id == buttonFinger) continue;
                    if (t.press.wasPressedThisFrame && p.x < Screen.width * 0.5f && steerFinger < 0) { steerFinger = id; steerFrom = p.x; }
                    if (id == steerFinger)
                    {
                        steers = true;
                        float slide = Mathf.Clamp((p.x - steerFrom) / (H * 0.17f), -1f, 1f);
                        turn = Mathf.Sign(slide) * Mathf.Pow(Mathf.Abs(slide), 1.35f);    // fine near the middle
                    }
                    else if (id == lookFinger) { looks = true; Look(t.delta.ReadValue()); }
                    else if (Inside(GasPedal, p)) go = 1f;
                    else if (Inside(BrakePedal, p)) stop = 1f;
                    else if (t.press.wasPressedThisFrame && lookFinger < 0 && p.x >= Screen.width * 0.5f && !Inside(OutCircle, p)) { lookFinger = id; looks = true; }
                }
            }
            if (!steers) steerFinger = -1;
            if (!looks) lookFinger = -1;
            Keys(ref turn, ref go, ref stop);
        }

        void Keys(ref float turn, ref float go, ref float stop)
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed) go = 1f;
                if (kb.sKey.isPressed) stop = 1f;
                if (kb.aKey.isPressed) turn -= 1f;
                if (kb.dKey.isPressed) turn += 1f;
                turn = Mathf.Clamp(turn, -1f, 1f);
            }
            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed) Look(mouse.delta.ReadValue());
        }

        // ---------------------------------------------------------------- camera

        const float usual = 58f;
        Vector3 from;
        Quaternion fromLook;
        float coming = 1f, yaw, yawSpeed, lookTurn, lookUp, looked, reach = 6f, rise, chosen = 1f, high, highSpeed, quick, push, shake;

        /// <summary>A knock goes through the picture, small and short.</summary>
        void Knock(Vector3 at, float fast) => shake = Mathf.Max(shake, Mathf.Clamp(fast * 0.16f, 0f, 1.6f));

        void Look(Vector2 d)
        {
            float per = 0.15f * Choices.LookTimes * 1080f / Mathf.Max(1, Screen.height);
            lookTurn = Mathf.Repeat(lookTurn + d.x * per + 180f, 360f) - 180f;
            lookUp = Mathf.Clamp(lookUp - d.y * per, -12f, 45f);
            looked = 1.6f;
        }

        void LateUpdate()
        {
            if (In != null && person != null) In.Car.Hold(person, 0, Mathf.Clamp01(inside));
            if (In == null || eye == null || SceneStage.Active) return;
            float dt = Time.deltaTime, speed = In.Speed;
            var car = In.transform;
            var body = In.Rigid;
            var going = body.isKinematic ? Vector3.zero : body.linearVelocity;
            // The camera swings round behind the car, a little late and without a jerk at either end, as somebody who holds it would. At speed it
            // looks where the car goes rather than where it points, and a touch into the bend.
            float share = Mathf.Clamp01(Mathf.Abs(speed) / 35f), turn = car.eulerAngles.y;
            if (speed > 4f)
            {
                float way0 = Mathf.Atan2(going.x, going.z) * Mathf.Rad2Deg, on = Mathf.Clamp01((speed - 4f) / 8f);
                turn += Mathf.Clamp(Mathf.DeltaAngle(turn, way0), -20f, 20f) * 0.5f * on + In.Motion.Steer * 0.3f * on;
            }
            yaw = Mathf.SmoothDampAngle(yaw, turn, ref yawSpeed, Mathf.Lerp(0.36f, 0.22f, share), 400f, dt);
            looked -= dt;
            if (looked < 0f && Mathf.Abs(speed) > 2f) { lookTurn = Mathf.LerpAngle(lookTurn, 0f, 1f - Mathf.Exp(-2.5f * dt)); lookUp = Mathf.Lerp(lookUp, 0f, 1f - Mathf.Exp(-2.5f * dt)); }
            // Uphill it sinks, downhill it rises, half as much as the road does.
            float slope = Mathf.Asin(Mathf.Clamp(car.forward.y, -0.6f, 0.6f)) * Mathf.Rad2Deg;
            rise = Mathf.Lerp(rise, -slope * 0.5f, 1f - Mathf.Exp(-3f * dt));
            var box = In.Car.Model.Box;
            // Bumps stay in the springs: the camera's height follows softly.
            high = Mathf.Abs(high - car.position.y) > 1.2f ? car.position.y : Mathf.SmoothDamp(high, car.position.y, ref highSpeed, 0.12f, 60f, dt);
            var middle = new Vector3(car.position.x, high, car.position.z) + Vector3.up * (box.max.y * 0.82f);
            var look = Quaternion.Euler(11f + rise + lookUp, yaw + lookTurn, 0f);
            // The player's own choice, the same as on foot; a program at the wheel (speed test, tests) always has the usual one.
            float wish = Led || player.Led ? 1f : Mathf.Max(0.6f, Choices.CameraMetres / Choices.UsualCamera);
            chosen = Mathf.Lerp(chosen, wish, 1f - Mathf.Exp(-14f * dt));
            float want = box.size.z * 0.5f + 3.9f * chosen + share * 0.9f;
            // Pulling away it falls back a little, braking it comes nearer.
            if (dt > 0f) push = Mathf.Lerp(push, Mathf.Clamp((speed - quick) / dt, -10f, 6f), 1f - Mathf.Exp(-5f * dt));
            quick = speed;
            want += push * 0.045f;
            var way = -(look * Vector3.forward);
            float free = Physics.SphereCast(middle, 0.25f, way, out var hit, want, CarBody.Ground, QueryTriggerInteraction.Ignore) ? Mathf.Max(1.2f, hit.distance) : want;
            reach = free < reach ? Mathf.MoveTowards(reach, free, Mathf.Max(20f * dt, (reach - free) * 0.35f)) : Mathf.MoveTowards(reach, free, 5f * dt);
            var place = middle + way * reach;
            if (coming < 1f)
            {
                coming = Mathf.Min(1f, coming + dt / 0.7f);
                float s = coming * coming * (3f - 2f * coming);
                eye.SetPositionAndRotation(Vector3.Lerp(from, place, s), Quaternion.Slerp(fromLook, look, s));
            }
            else eye.SetPositionAndRotation(place, look);
            if (shake > 0.001f)
            {
                shake *= Mathf.Exp(-9f * dt);
                float t = Time.time * 34f;
                eye.rotation *= Quaternion.Euler(shake * Mathf.Sin(t), shake * 0.7f * Mathf.Sin(t * 0.83f + 1f), shake * 0.5f * Mathf.Sin(t * 1.21f + 2f));
            }
            if (cam != null) cam.fieldOfView = Mathf.Lerp(usual, 66f, share * share * (3f - 2f * share));
        }

        // ---------------------------------------------------------------- what the thumbs see when the screens aren't there

        void OnGUI()
        {
            if (Wheel.Shown || Event.current.type != EventType.Repaint || SceneStage.Active) return;
            if (In == null)
            {
                if (Beside != null) Draw.Round(CarCircle, Draw.Car, 0.75f);
                return;
            }
            if (Led || Moving) return;
            Draw.Pedal(GasPedal, gas);
            Draw.Pedal(BrakePedal, brake);
            if (Mathf.Abs(In.Speed) < 2f) Draw.Round(OutCircle, Draw.Door, 0.65f);
            var bar = new Vector2(Screen.safeArea.xMin + H * 0.30f, Screen.safeArea.yMin + H * 0.20f);
            Draw.Steering(bar, H * 0.17f, wheel);
            Draw.Speed(new Vector2(Screen.safeArea.center.x, Screen.safeArea.yMin + H * 0.07f), Mathf.Abs(In.Speed) * 3.6f);
        }

        static class Draw
        {
            public static Texture2D Car, Door;
            static Texture2D round, knob, pad;
            static GUIStyle number, unit;

            public static void Make()
            {
                if (round != null) return;
                round = Shape(128, (x, y) => Ring(x, y, 0f, 0.96f) * 0.30f + Ring(x, y, 0.90f, 0.97f) * 0.7f);
                knob = Shape(96, (x, y) => Ring(x, y, 0f, 0.95f));
                pad = Shape(128, (x, y) => { float d = Box(x, y, 0.92f, 0.92f, 0.34f); return Soft(-d) * 0.34f + Soft(0.035f - Mathf.Abs(d + 0.035f)) * 0.6f; });
                // A car seen from the front, and a door with an arrow out of it.
                Car = Shape(128, (x, y) => Mathf.Max(
                    Soft(-Box(x, y + 0.12f, 0.62f, 0.22f, 0.12f)) * (1f - Ring(x - 0.40f, y + 0.08f, 0f, 0.10f)) * (1f - Ring(x + 0.40f, y + 0.08f, 0f, 0.10f)),
                    Mathf.Max(Soft(0.045f - Mathf.Abs(Box(x * (1f + (y - 0.1f) * 0.45f), y - 0.24f, 0.46f, 0.20f, 0.10f))),
                    Mathf.Max(Soft(-Box(x - 0.44f, y + 0.40f, 0.10f, 0.12f, 0.04f)), Soft(-Box(x + 0.44f, y + 0.40f, 0.10f, 0.12f, 0.04f))))));
                Door = Shape(128, (x, y) => Mathf.Max(Soft(0.05f - Mathf.Abs(Box(x + 0.18f, y, 0.34f, 0.52f, 0.06f))) * (x > 0.05f && Mathf.Abs(y) < 0.24f ? 0f : 1f),
                    Mathf.Max(Soft(-Box(x - 0.22f, y, 0.30f, 0.05f, 0.02f)), Soft(0.06f - Mathf.Abs(Mathf.Abs(y) - (0.62f - x) * 1f) * 0.7f) * (x > 0.34f && x < 0.62f ? 1f : 0f))));
            }

            public static void Clear()
            {
                foreach (var t in new[] { round, knob, pad, Car, Door }) if (t != null) Destroy(t);
                round = null;
            }

            static float Soft(float inside) => Mathf.Clamp01(inside * 42f + 0.5f);
            static float Ring(float x, float y, float from, float to) { float r = Mathf.Sqrt(x * x + y * y); return Soft(to - r) * (from > 0f ? Soft(r - from) : 1f); }
            static float Box(float x, float y, float w, float h, float round)
            {
                float a = Mathf.Abs(x) - w + round, b = Mathf.Abs(y) - h + round;
                return Mathf.Min(Mathf.Max(a, b), 0f) + Mathf.Sqrt(Mathf.Max(a, 0f) * Mathf.Max(a, 0f) + Mathf.Max(b, 0f) * Mathf.Max(b, 0f)) - round;
            }

            static Texture2D Shape(int n, System.Func<float, float, float> f)
            {
                var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                var c = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                        c[y * n + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(f((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f))));
                t.SetPixels32(c);
                t.Apply(true, true);
                return t;
            }

            static void Put(Texture2D t, Rect r, float alpha)
            {
                // Touches count from the bottom of the screen, drawing from the top.
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.DrawTexture(new Rect(r.x, Screen.height - r.yMax, r.width, r.height), t);
                GUI.color = Color.white;
            }

            public static void Round(Vector3 c, Texture2D sign, float alpha)
            {
                Put(round, new Rect(c.x - c.z, c.y - c.z, c.z * 2f, c.z * 2f), alpha);
                float s = c.z * 0.62f;
                Put(sign, new Rect(c.x - s, c.y - s, s * 2f, s * 2f), alpha);
            }

            public static void Pedal(Rect r, float down)
            {
                float d = down * 0.04f;
                r = new Rect(r.x + r.width * d, r.y + r.height * d, r.width * (1f - 2f * d), r.height * (1f - 2f * d));
                Put(pad, r, 0.55f + 0.35f * down);
                for (int i = 0; i < 3; i++) Put(knob, new Rect(r.center.x - r.width * 0.05f, r.y + r.height * (0.28f + 0.22f * i) - r.width * 0.05f, r.width * 0.1f, r.width * 0.1f), 0.5f + 0.4f * down);
            }

            public static void Steering(Vector2 at, float reach, float turn)
            {
                float h = reach * 0.34f;
                Put(pad, new Rect(at.x - reach - h * 0.5f, at.y - h * 0.5f, reach * 2f + h, h), 0.5f);
                Put(knob, new Rect(at.x + turn * reach - h * 0.42f, at.y - h * 0.42f, h * 0.84f, h * 0.84f), 0.7f);
            }

            static int shown = -1;
            static string text = "0";

            public static void Speed(Vector2 at, float kmh)
            {
                number ??= new GUIStyle { alignment = TextAnchor.LowerRight, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
                unit ??= new GUIStyle { alignment = TextAnchor.LowerLeft, normal = { textColor = new Color(1f, 1f, 1f, 0.75f) } };
                number.fontSize = Mathf.RoundToInt(Screen.height * 0.065f);
                unit.fontSize = Mathf.RoundToInt(Screen.height * 0.026f);
                int k = Mathf.RoundToInt(kmh);
                if (k != shown) { shown = k; text = k.ToString(); }
                float y = Screen.height - at.y - Screen.height * 0.07f;
                GUI.Label(new Rect(at.x - Screen.height * 0.2f, y, Screen.height * 0.2f, Screen.height * 0.07f), text, number);
                GUI.Label(new Rect(at.x + Screen.height * 0.012f, y - Screen.height * 0.008f, Screen.height * 0.1f, Screen.height * 0.07f), "km/h", unit);
            }
        }
    }
}
