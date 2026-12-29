using UnityEngine;
using UnityEngine.SceneManagement;

namespace Friendvale.People
{
    /// <summary>
    /// Gives the player a real body in place of the plain test shape. Added by itself when a scene with a player starts.
    /// The chosen look is kept on the phone.
    /// </summary>
    [DefaultExecutionOrder(50)]     // after the player has moved
    public sealed class PlayerBody : MonoBehaviour
    {
        const string Saved = "people.look";

        public static PlayerBody Current { get; private set; }

        public Person Person { get; private set; }
        /// <summary>Set to sit down on something 0.45 m high right behind the player, clear to stand up.</summary>
        public bool Sitting;

        public bool InTheAir => player != null && !player.OnGround;

        PlayerController player;
        CharacterController body;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
            SceneManager.sceneLoaded -= Loaded;
            SceneManager.sceneLoaded += Loaded;
        }

        static void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (Current != null || mode != LoadSceneMode.Single) return;   // map cells come and go beside the world
            var player = FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
            if (player != null) player.gameObject.AddComponent<PlayerBody>();
        }

        void Awake()
        {
            Current = this;
            player = GetComponent<PlayerController>();
            body = GetComponent<CharacterController>();
            var person = new GameObject("Player's person");
            DontDestroyOnLoad(person);
            Person = person.AddComponent<Person>();
            Person.Main = true;
            Person.KeepShadow = true;   // when the camera is right behind the head
            var look = Look.Read(PlayerPrefs.GetString(Saved, ""));
            Person.Wear(look.Head == null ? new Look("m", "m03", "red_henley", "indigo_jeans") : look);
            player.InsteadOfJump = ClimbWhatIsInFront;
            if (GetComponent<JumpButton>() == null) gameObject.AddComponent<JumpButton>().player = player;
        }

        void OnDestroy()
        {
            if (Person != null) Destroy(Person.gameObject);
            if (Current == this) Current = null;
        }

        /// <summary>Changes what the player looks like and remembers it.</summary>
        public void Choose(Look look)
        {
            Person.Wear(look);
            PlayerPrefs.SetString(Saved, Person.Look.ToString());
        }

        void Update()
        {
            if (Person.Dressed) Plain(false);
            if (player.GettingReady && Person.Mover != null) Person.Mover.GetReady(player.ReadySeconds);
            var mover = Person.Mover;
            if (ladder != null)
            {
                // Pushing the stick away climbs, pulling it back goes down.
                rung = Mathf.Clamp(rung + player.HeldMove.y * 0.75f * Time.deltaTime, 0f, ladder.height);
                var foot = ladder.transform.position;
                Person.OnLadder = rung;
                Person.Move(foot, ladder.transform.eulerAngles.y, true, 0f, false);
                transform.position = foot + Vector3.up * (rung + body.skinWidth) - ladder.transform.forward * Mover.LadderReach;
                if (rung <= 0f && player.HeldMove.y < -0.1f) LeaveLadder();
                else if (rung > ladder.height - 1.05f && player.HeldMove.y > 0f)
                {
                    // The last metre is a climb over the edge.
                    var top = ladder;
                    float from = foot.y + rung;
                    ladder = null;
                    Person.OnLadder = null;
                    climbing = true;
                    var edge = top.transform.position + top.transform.forward * 0.05f;
                    mover.ClimbOnto(new Vec(edge.x, 0f, edge.z), top.transform.eulerAngles.y * Mathf.Deg2Rad, foot.y + top.height - from, from);
                }
            }
            else if (climbing)
            {
                // The climb moves the body; the player's own place follows it.
                var on = mover.ShownPlace;
                transform.position = new Vector3(on.X, on.Y + body.skinWidth, on.Z);
                Person.Move(new Vector3(on.X, on.Y, on.Z), mover.ShownTurn * Mathf.Rad2Deg, true, 0f, false);
                if (mover.Story == null) EndClimb();
            }
            else
            {
                player.CarriedSpeed = mover != null && mover.Carried(out float carried) ? carried : -1f;
                // The capsule floats its skin's width above the ground.
                var place = transform.position + body.center - Vector3.up * (body.height * 0.5f + body.skinWidth);
                Person.Crouching = player.Crouching;
                Person.Balancing = OnSomethingNarrow(place);
                Person.Move(place, transform.eulerAngles.y, player.OnGround, player.Rise, Sitting);
            }
            // With the camera pushed right up to the player there is nothing good to see of them.
            if (Person.Dressed && player.HasCamera)
            {
                Person.Hidden = player.CameraReach < (Person.Hidden ? 1f : 0.85f);
            }
        }

        // ---------------------------------------------------------------- climbing and balancing

        const float LowestClimb = 0.5f, HighestClimb = 2.15f, Near = 0.95f;
        bool climbing, narrow;
        Ladder ladder;
        float rung;
        int nextLook;

        /// <summary>
        /// Looks for an edge in front that a person can get onto. Nothing has to be marked in the map: walls, fences, benches
        /// and steps are found by their shape. Things that are not to be climbed get NoClimb in their name.
        /// </summary>
        bool ClimbWhatIsInFront()
        {
            if (climbing || Person.Mover == null || !Person.Dressed || Person.Mover.Busy) return false;
            var feet = transform.position - Vector3.up * body.skinWidth;
            var ahead = transform.forward;
            ahead.y = 0f;
            ahead.Normalize();
            var step = Ladder.Near(feet, ahead);
            if (step != null)
            {
                ladder = step;
                rung = 0f;
                player.Held = true;
                player.Crouching = false;
                body.enabled = false;
                transform.rotation = Quaternion.Euler(0f, step.transform.eulerAngles.y, 0f);
                return true;
            }
            const int all = ~0;
            // The front of it: something upright, faced more or less straight.
            if (!Physics.CapsuleCast(feet + Vector3.up * 0.55f, feet + Vector3.up * 1.7f, 0.12f, ahead, out var front, Near, all, QueryTriggerInteraction.Ignore)) return false;
            var into = new Vector3(-front.normal.x, 0f, -front.normal.z);
            if (Mathf.Abs(front.normal.y) > 0.5f || into.sqrMagnitude < 0.01f) return false;
            into.Normalize();
            if (Vector3.Dot(into, ahead) < 0.7f || !MayClimb(front.collider)) return false;
            // Its top, a little behind the front.
            var over = front.point + into * 0.12f;
            over.y = feet.y + HighestClimb + 0.35f;
            if (!Physics.Raycast(over, Vector3.down, out var top, HighestClimb + 0.35f - LowestClimb, all, QueryTriggerInteraction.Ignore)) return false;
            float height = top.point.y - feet.y;
            if (top.normal.y < 0.8f || height < LowestClimb || height > HighestClimb || !MayClimb(top.collider)) return false;
            // Room to rise in front of it and to stand up on it.
            var stand = new Vector3(front.point.x, top.point.y, front.point.z) + into * 0.3f;
            if (Physics.CheckCapsule(stand + Vector3.up * 0.45f, stand + Vector3.up * 1.55f, 0.28f, all, QueryTriggerInteraction.Ignore)) return false;
            if (Physics.Raycast(feet + Vector3.up * 1.7f, Vector3.up, height, all, QueryTriggerInteraction.Ignore)) return false;

            climbing = true;
            player.Held = true;
            player.Crouching = false;
            body.enabled = false;
            float turn = Mathf.Atan2(into.x, into.z);
            Person.Mover.ClimbOnto(new Vec(front.point.x, 0f, front.point.z), turn, height, feet.y);
            transform.rotation = Quaternion.Euler(0f, turn * Mathf.Rad2Deg, 0f);
            return true;
        }

        static bool MayClimb(Collider c) => !(c is CharacterController) && c.attachedRigidbody == null && !c.name.Contains("NoClimb");

        void LeaveLadder()
        {
            ladder = null;
            Person.OnLadder = null;
            EndClimb();
        }

        void EndClimb()
        {
            climbing = false;
            player.Held = false;
            body.enabled = true;
        }

        /// <summary>True when the ground falls away on both sides within half a step.</summary>
        bool OnSomethingNarrow(Vector3 place)
        {
            if (!player.OnGround) return narrow = false;
            if (Time.frameCount < nextLook) return narrow;
            nextLook = Time.frameCount + 6;
            var side = transform.right * 0.34f;
            return narrow = Falls(place + side) && Falls(place - side);
        }

        static bool Falls(Vector3 at) => !Physics.Raycast(at + Vector3.up * 0.3f, Vector3.down, 0.75f, ~0, QueryTriggerInteraction.Ignore);

        bool plain = true;

        /// <summary>The test shape shows until the real body is ready.</summary>
        void Plain(bool on)
        {
            if (plain == on) return;
            plain = on;
            foreach (var r in GetComponentsInChildren<MeshRenderer>()) r.enabled = on;
        }
    }
}
