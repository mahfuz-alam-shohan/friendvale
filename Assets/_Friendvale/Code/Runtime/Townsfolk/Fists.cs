using Friendvale.People;
using UnityEngine;

namespace Friendvale.Townsfolk
{
    /// <summary>
    /// The player's fists. A tap of the button is one punch: left, right, then a wide one, at whoever stands nearest in front. Only
    /// townspeople are hit; friends online never are. Sits on the player.
    /// </summary>
    public sealed class Fists : MonoBehaviour, IFighter
    {
        static readonly string[] Turns = { "punch_left", "punch_right", "punch_wide" };
        const float Quick = 1.3f;

        public Person Body => PlayerBody.Current != null ? PlayerBody.Current.Person : null;
        public Vector3 Place => transform.position + feet.center - Vector3.up * (feet.height * 0.5f + feet.skinWidth);
        public bool Out => !player.enabled || down || PlayerHealth.Current != null && PlayerHealth.Current.Waking;
        public bool Swings => act != null && !met;
        /// <summary>For tests: punches thrown and met.</summary>
        public int Thrown { get; private set; }
        public int Landed { get; private set; }
        /// <summary>Stands with both fists up, because somebody wants to fight.</summary>
        public bool Ready => ready != null;

        PlayerController player;
        CharacterController feet;
        StoryMove act, ready;
        Vector3 shoved;
        Citizen foe;        // who wants to fight, while the fists are up
        Punch punch;
        bool met, again, down;
        float hitAt, sinceLast = 9f;
        int turn;
        Citizen at;

        void Awake()
        {
            player = GetComponent<PlayerController>();
            feet = GetComponent<CharacterController>();
        }

        /// <summary>The same as pressing the button.</summary>
        public void Hit()
        {
            if (act != null) { if (met || act.Time > hitAt - 0.12f) again = true; return; }
            var body = PlayerBody.Current;
            var mover = Body != null ? Body.Mover : null;
            bool up = ready != null && mover != null && mover.Story == ready;
            if (Out || mover == null || !up && (mover.Busy || mover.Story != null) || player.Held || !player.OnGround || !player.HasCamera || body.Climbing || body.OnLadder || body.Sitting) return;
            if (player.Crouching) { player.Crouching = false; if (player.Crouching) return; }
            string move = Turns[sinceLast < 1.1f ? turn % 3 : 0];
            if (!mover.Motions.Has(move)) return;
            turn = sinceLast < 1.1f ? turn + 1 : 1;
            foreach (var p in Punch.All) if (p.Move == move) punch = p;
            at = Target();
            if (at != null) Face(at.Place, 1f);
            var motion = mover.Motions[move];
            act = new StoryMove { Motion = motion, Place = Here(), Turn = transform.eulerAngles.y * Mathf.Deg2Rad, Looks = true, FadeIn = 0.08f, Speed = Quick, Aim = at != null ? punch.Aim : 0f };
            hitAt = motion.Land / motion.Fps;
            met = again = false;
            player.Held = true;
            ready = null;       // from the guard straight into the punch
            Thrown++;
            mover.Play(act);
        }

        Vec Here() { var p = Place; return new Vec(p.x, p.y, p.z); }

        /// <summary>Whoever stands in front, the nearest first; right beside counts too.</summary>
        Citizen Target()
        {
            var crowd = Crowd.Current;
            if (crowd == null) return null;
            Citizen best = null;
            float least = float.MaxValue;
            var ahead = transform.forward;
            foreach (var c in crowd.All)
            {
                if (c.Out) continue;
                var d = c.Place - Place;
                if (Mathf.Abs(d.y) > 1.2f) continue;
                d.y = 0f;
                float far = d.magnitude, front = far > 0.05f ? Vector3.Dot(d / far, ahead) : 1f;
                if (far > (front > 0.35f ? 2.5f : 1.5f)) continue;
                float cost = far - front * 0.8f - (c.Foe == (IFighter)this ? 0.6f : 0f);
                if (cost < least) { least = cost; best = c; }
            }
            return best;
        }

        void Face(Vector3 who, float share)
        {
            var d = who - Place;
            d.y = 0f;
            if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), share);
        }

        void Update()
        {
            sinceLast += Time.deltaTime;
            if (player.HitAsked) { player.HitAsked = false; Hit(); }
            if (down) { Lies(); return; }
            // A blow that met pushes half a step back.
            if (shoved.sqrMagnitude > 0.01f && !Out && feet.enabled) { feet.Move((shoved + Vector3.down) * Time.deltaTime); shoved *= Mathf.Exp(-7f * Time.deltaTime); }
            else shoved = Vector3.zero;
            Punch.Aims(Body, act != null ? at : foe);
            if (act != null && at != null) punch.Strikes(Body.Mover, act, hitAt);
            if (act == null) { Guards(); return; }
            var mover = Body != null ? Body.Mover : null;
            if (mover == null || mover.Story != act || Out) { Ends(); return; }
            float dt = Time.deltaTime;
            // The step into it, up to an arm's length; never through anybody.
            var step = Vector3.down * (3f * dt);
            if (at != null && !at.Out && !met)
            {
                Face(at.Place, 1f - Mathf.Exp(-16f * dt));
                var d = at.Place - Place;
                d.y = 0f;
                float room = at.Ducks ? Citizen.DuckRoom : punch.Room(this);
                if (d.magnitude < room - 0.05f) step -= d.normalized * Mathf.Min(1.6f * dt, room - d.magnitude);      // no room for a fist: half a step back
                else if (d.magnitude > room) step += d.normalized * Mathf.Min(3.4f * dt, d.magnitude - room);
            }
            feet.Move(step);
            act.Place = Here();
            act.Turn = transform.eulerAngles.y * Mathf.Deg2Rad;
            if (!met && act.Time >= hitAt)
            {
                met = true;
                var who = at != null && !at.Out ? at : Target();
                var rules = StreetRules.Now;
                if (who != null && punch.Meet(this, who, punch.Hard > 0.7f ? rules.playerPunch * 1.5f : rules.playerPunch))
                {
                    Landed++;
                    Street.Tell(Happening.Punch, Place, 18f, this, who);
                }
            }
            // Free again as soon as the fist has been where it went: the next punch, or a step away.
            if (met && act.Time > hitAt + 0.16f && (again || player.HeldMove.sqrMagnitude > 0.05f) || act.Time > act.Motion.Seconds - 0.12f)
            {
                bool more = again;
                Ends();
                if (more) Hit();
            }
        }

        /// <summary>Between punches the fists stay up and the eyes on whoever fights back, until the player walks, or nobody wants more.</summary>
        void Guards()
        {
            var body = PlayerBody.Current;
            var mover = Body != null ? Body.Mover : null;
            if (mover == null) { ready = null; foe = null; return; }
            if (ready != null && mover.Story != ready) ready = null;       // something else has begun
            bool free = !Out && !player.Held && player.OnGround && !player.GettingReady && !player.Crouching && player.HasCamera
                && player.HeldMove.sqrMagnitude < 0.02f && !body.Climbing && !body.OnLadder && !body.Sitting;
            foe = null;
            if (free && Crowd.Current != null)
            {
                float least = ready != null ? 5.5f : 4.5f;
                foreach (var c in Crowd.Current.All)
                {
                    if (c.Out || c.Does != Citizen.Doing.Fight || c.Foe != (IFighter)this) continue;
                    var d = c.Place - Place;
                    if (Mathf.Abs(d.y) > 1.2f) continue;
                    d.y = 0f;
                    if (d.magnitude < least) { least = d.magnitude; foe = c; }
                }
            }
            if (foe == null) { Lowers(); return; }
            if (ready == null)
            {
                if (mover.Busy || mover.Story != null || !mover.Motions.Has("guard")) return;
                ready = new StoryMove { Motion = mover.Motions["guard"], Place = Here(), Turn = transform.eulerAngles.y * Mathf.Deg2Rad, Looks = true, Stands = true, FadeIn = 0.2f, FadeOut = 0.25f };
                mover.Play(ready);
            }
            Face(foe.Place, 1f - Mathf.Exp(-7f * Time.deltaTime));
            ready.Place = Here();
            ready.Turn = transform.eulerAngles.y * Mathf.Deg2Rad;
        }

        void Lowers()
        {
            if (ready == null) return;
            var mover = Body != null ? Body.Mover : null;
            if (mover != null && mover.Story == ready) mover.StopStory();
            ready = null;
        }

        void Ends()
        {
            var mover = Body != null ? Body.Mover : null;
            if (mover != null && mover.Story == act) mover.StopStory();
            act = null;
            again = false;
            sinceLast = 0f;
            player.Held = false;
        }

        public void Struck(in Blow blow)
        {
            var mover = Body != null ? Body.Mover : null;
            if (mover == null || Out) return;
            Body.BonePlace(blow.Low ? Bone.Spine : Bone.Head, out var p, out _);
            if (!blow.Low) p += Vector3.up * 0.06f;
            var way = blow.Low ? -blow.Way : blow.Way;
            mover.Jolt(new Vec(way.x, way.y, way.z), 0.7f + 0.6f * blow.Strong, -blow.Side * 0.9f);
            shoved = new Vector3(blow.Way.x, 0f, blow.Way.z) * (1.4f + 1.4f * blow.Strong);
            Noises.Say("punch_" + Random.Range(1, 4), p, 0.6f + 0.4f * blow.Strong);
            Mayo.Heard(p, 0.4f + 0.4f * blow.Strong);
            Mayo.Hit(p, blow.Into(p), 0.12f + 0.3f * blow.Strong, Body);
            if (Crowd.Current != null) Crowd.Current.Mess(35f);
            var health = PlayerHealth.Current;
            if (health == null) return;
            health.Take(blow.Takes);
            if (!health.Waking) return;
            // That was the last one: down, and the picture fades.
            if (act != null) Ends();
            Lowers();
            if (!mover.Motions.Has("crumple") || mover.Story != null) return;
            down = true;
            player.Held = true;
            act = new StoryMove { Motion = mover.Motions["crumple"], Place = Here(), Turn = transform.eulerAngles.y * Mathf.Deg2Rad, FadeIn = 0.15f, Hold = true };
            mover.Play(act);
        }

        void Lies()
        {
            var health = PlayerHealth.Current;
            if (health != null && health.Waking && health.Dark < 1f) return;
            down = false;
            Ends();
        }
    }
}
