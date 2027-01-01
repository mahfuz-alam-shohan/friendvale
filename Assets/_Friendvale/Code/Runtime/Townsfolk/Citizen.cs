using System;
using System.Collections.Generic;
using Friendvale.Cars;
using Friendvale.People;
using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale.Townsfolk
{
    /// <summary>
    /// One of the townspeople: walks the streets, talks, telephones, greets, and answers what happens. Everybody has a temper of their
    /// own (brave, hot, kind), so the same blow makes one run, one hide and one hit back. Stepped by Crowd; nothing runs by itself.
    /// </summary>
    public sealed class Citizen : MonoBehaviour, IFighter
    {
        public enum Doing { Walk, Stand, Phone, Chat, Dodge, Flee, Cower, Fight, Thrown, Down, Dead, Watch, Help, Mourn, Leave }

        public Person Body { get; private set; }
        public Doing Does { get; private set; }
        public float Health { get; internal set; } = 1f;
        /// <summary>0 to 1 each: stands up to things; quick to anger; cares for others.</summary>
        public float Brave, Hot, Kind;
        /// <summary>Which of the recorded voices, "m1" to "f4".</summary>
        public string Voice { get; private set; }
        public Talk Talk { get; } = new Talk();
        /// <summary>Seconds since dying.</summary>
        public float DeadFor { get; private set; }

        public Vector3 Place => transform.position;
        public bool Out => Does == Doing.Down || Does == Doing.Dead || Does == Doing.Thrown;
        public bool Swings => punching && !met;
        public bool Free => Does == Doing.Walk || Does == Doing.Stand || Does == Doing.Phone;
        public IFighter Foe => foe;

        internal Crowd Crowd;
        internal int Node = -1;     // the point they walk to
        int from = -1;

        CharacterController feet;
        System.Random dice;
        Mover Mover => Body.Mover;

        float turn, speed, fall, clock, wants;        // degrees; m/s; until the next idea
        Vector3 goal;
        bool goes;

        public static Citizen Make(Crowd crowd, int number, Vector3 at, float turn, System.Random dice)
        {
            var go = new GameObject("Citizen") { layer = LooseThings.Layer };     // the camera looks past them; a car knows how to push such things aside
            go.transform.position = at;
            var c = go.AddComponent<Citizen>();
            c.Crowd = crowd;
            c.dice = new System.Random(dice.Next());
            c.feet = go.AddComponent<CharacterController>();
            c.feet.height = 1.75f; c.feet.radius = 0.28f; c.feet.center = new Vector3(0f, 0.875f + c.feet.skinWidth, 0f); c.feet.stepOffset = 0.4f; c.feet.slopeLimit = 50f;
            c.turn = turn;
            c.Body = new GameObject("Citizen's person").AddComponent<Person>();
            c.Body.Wear(Wardrobe.Catalog.FromNumber(number));
            var look = c.Body.Look;
            int head = look.Head.Length > 0 ? look.Head[look.Head.Length - 1] - '0' : 1;
            c.Voice = look.Sex + (1 + (head - 1) % 4);
            c.Talk.Pitch = c.Roll(0.98f, 1.03f);      // nobody sounds quite like the next with the same voice
            c.Brave = c.Roll(0f, 1f); c.Hot = c.Roll(0f, 1f); c.Kind = c.Roll(0f, 1f);
            c.busy = c.Chance(0.4f);
            c.Body.Move(at, turn, true, 0f, false);
            c.Stroll();
            return c;
        }

        void OnDestroy() { if (Body != null) Destroy(Body.gameObject); }

        float Roll(float a, float b) => a + (b - a) * (float)dice.NextDouble();
        bool Chance(float share) => dice.NextDouble() < share;

        // ---------------------------------------------------------------- every frame

        internal void Step(float dt)
        {
            if (Mover == null) { Body.Move(Place, turn, true, 0f, false); return; }
            hush -= dt; greeted -= dt; bumpedFor -= dt; calm -= dt; carSoon -= dt; slipSoon -= dt; stareQuiet -= dt;
            Talk.Place = Place + Vector3.up * 1.6f;
            Talk.Step(dt);
            Mover.JawOpen = Talk.Jaw;

            if (Does != Doing.Dead && Does != Doing.Thrown) Cars(dt);
            if (!Out) { Meets(); Hears(dt); }

            clock -= dt;
            look = null;
            switch (Does)
            {
                case Doing.Walk: StepWalk(); break;
                case Doing.Stand: if (laughsAt != null) StepLast(dt); if (clock <= 0f && ends != null) { var then = ends; ends = null; then(); } else if (clock <= 0f) { if (kept) clock = 60f; else Stroll(); } break;
                case Doing.Phone: StepPhone(); break;
                case Doing.Chat: StepChat(dt); break;
                case Doing.Leave: StepLeave(); break;
                case Doing.Dodge: if (clock <= 0f || !goes) DodgeDone(); break;
                case Doing.Flee: StepFlee(); break;
                case Doing.Cower: if (clock <= 0f) { EndAct(); Stroll(); } break;
                case Doing.Fight: StepFight(dt); break;
                case Doing.Thrown: StepThrown(dt); break;
                case Doing.Down: StepDown(); break;
                case Doing.Dead: StepDead(dt); break;
                case Doing.Watch: StepWatch(); break;
                case Doing.Help: StepHelp(); break;
                case Doing.Mourn: if (clock <= 0f) { EndAct(); Stroll(); } break;
            }
            Punch.Aims(Body, Does == Doing.Fight ? foe : null);
            if (Does == Doing.Fight && punching && foe != null) punch.Strikes(Body.Mover, act, hitAt);
            Carried(dt);
            Go(dt);
            Mover.EyesClosed = Mathf.MoveTowards(Mover.EyesClosed, Does == Doing.Dead || Does == Doing.Down && clock > 0f ? 1f : 0f, dt * 5f);
            Mover.Mood = Mathf.MoveTowards(Mover.Mood, Does == Doing.Fight ? -1f : Does == Doing.Flee || Does == Doing.Cower || Does == Doing.Mourn ? -0.6f : glad, dt * 2f);
            Body.Move(Place, turn, true, 0f, false, look);
        }

        float glad;
        Vector3? look;

        // ---------------------------------------------------------------- moves that are played

        StoryMove act;
        Action after;
        bool acting => act != null;

        /// <summary>Plays a recorded move. A loop goes on until EndAct; anything else ends by itself and then does `then`.</summary>
        void Act(string move, Action then = null, bool looks = true, float fade = 0.25f, bool hold = false, float quick = 1f, float at = 0f, float aim = 0f)
        {
            if (!Mover.Motions.Has(move)) { then?.Invoke(); return; }
            speed = 0f;
            goes = false;
            after = then;
            act = new StoryMove { Motion = Mover.Motions[move], Place = At(Place), Turn = turn * Mathf.Deg2Rad, Looks = looks, FadeIn = fade, Hold = hold, Speed = quick, Time = at, Aim = aim };
            Mover.Play(act);
        }

        bool Acts(string move) => act != null && act.Motion.Name == move;

        void EndAct()
        {
            if (act == null) return;
            var was = act;
            act = null;
            after = null;
            if (Mover.Story == was) Mover.StopStory();
            StandWhereShown();
        }

        /// <summary>The body follows where a move has carried it.</summary>
        void StandWhereShown()
        {
            var shown = Mover.ShownPlace;
            turn = (Mover.ShownTurn - Mover.Aimed) * Mathf.Rad2Deg;
            var to = new Vector3(shown.X, Place.y, shown.Z);
            if (feet.enabled) feet.Move(to - Place); else transform.position = to;
        }

        /// <summary>A small push sideways, whatever they are doing.</summary>
        internal void Aside(Vector3 by)
        {
            if (Out) return;
            if (act != null) act.Place = new Vec(act.Place.X + by.x, act.Place.Y, act.Place.Z + by.z);
            else if (feet.enabled) feet.Move(by);
        }

        /// <summary>From head to foot, as somebody lies there.</summary>
        internal void Lying(out Vector3 head, out Vector3 foot)
        {
            head = foot = Place;
            if (Mover == null) return;
            Body.BonePlace(Bone.Head, out head, out _);
            Body.BonePlace(Bone.FootL, out foot, out _);
        }

        static readonly string[] Rants = { "rant_up", "rant_away", "rant_jab", "rant_what" };
        string ranted;

        /// <summary>Moves that somebody angry makes while they speak.</summary>
        internal static bool InAnger(string move) => move.StartsWith("rant_") || move == "talk_angry" || move == "talk_rage";

        /// <summary>One big gesture of anger, never the same twice running, and a step towards who it is meant for, or back from them (below 0).</summary>
        void Rages(string how = null, IFighter at = null, float step = 0f, Action then = null)
        {
            while (how == null || how == ranted) how = Rants[dice.Next(Rants.Length)];
            ranted = how;
            glad = -0.9f;
            Act(how, then, fade: 0.2f);
            if (at != null && step != 0f) Steps(at, step, 0.1f);
        }

        /// <summary>Still shouting and pointing: the fists come after that.</summary>
        bool Threatens => Acts("talk_rage") || ranted != null && Acts(ranted);

        Vector3 carry;
        float carryIn, carryLeft;
        const float StepTakes = 0.42f;

        /// <summary>A step towards somebody or back, talking on; never nearer than an arm.</summary>
        void Steps(IFighter from, float far, float soon)
        {
            var d = from.Place - Place;
            d.y = 0f;
            float now = d.magnitude;
            if (now < 0.05f) return;
            if (far > 0f) far = Mathf.Min(far, now - 0.92f);
            if (Mathf.Abs(far) < 0.08f) return;
            carry = d / now * (far / StepTakes);
            carryIn = soon;
            carryLeft = StepTakes;
        }

        void Carried(float dt)
        {
            if (carryLeft <= 0f || (carryIn -= dt) > 0f) return;
            if (act == null || !feet.enabled) { carryLeft = 0f; return; }
            float share = Mathf.Min(dt, carryLeft);
            carryLeft -= share;
            var was = Place;
            feet.Move(carry * share);
            act.Stands = true;
            act.Place = new Vec(act.Place.X + Place.x - was.x, act.Place.Y, act.Place.Z + Place.z - was.z);
        }

        static Vec At(Vector3 p) => new Vec(p.x, p.y, p.z);

        // ---------------------------------------------------------------- on foot

        void Go(float dt)
        {
            if (act != null)
            {
                if (Mover.Story != act)
                {
                    // It has ended by itself.
                    act = null;
                    StandWhereShown();
                    var then = after;
                    after = null;
                    then?.Invoke();
                    return;
                }
                act.Turn = turn * Mathf.Deg2Rad;
                if (feet.enabled)
                {
                    var shown = Mover.ShownPlace;
                    feet.Move(new Vector3(0f, -2f * dt, 0f));
                    act.Place = new Vec(act.Place.X, Place.y, act.Place.Z);
                    if (new Vector2(shown.X - Place.x, shown.Z - Place.z).sqrMagnitude > 0.04f) feet.Move(new Vector3(shown.X - Place.x, 0f, shown.Z - Place.z));
                }
                return;
            }
            if (!feet.enabled) return;
            float want = 0f;
            if (goes)
            {
                var to = goal - Place;
                to.y = 0f;
                float far = to.magnitude;
                if (far < stop) goes = false;
                else
                {
                    to = Around(to / far, far);
                    float way = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, off = Mathf.Abs(Mathf.DeltaAngle(turn, way));
                    turn = Mathf.MoveTowardsAngle(turn, way, (wants > 2.5f ? 420f : 210f) * dt);
                    want = off > 100f ? 0f : wants * Mathf.Lerp(1f, 0.35f, Mathf.InverseLerp(25f, 100f, off));
                }
            }
            speed = Mathf.MoveTowards(speed, want, (want > 2.5f || speed > 2.5f ? 9f : 3.2f) * dt);
            fall = feet.isGrounded ? -2f : Mathf.Max(fall - 12.5f * dt, -20f);
            float rad = turn * Mathf.Deg2Rad;
            var before = Place;
            feet.Move(new Vector3(Mathf.Sin(rad) * speed, fall, Mathf.Cos(rad) * speed) * dt);
            // Against a wall or a bench: try another way.
            var went = Place - before;
            went.y = 0f;
            stuck = speed > 0.5f && went.magnitude < speed * dt * 0.25f ? stuck + dt : Mathf.Max(0f, stuck - dt * 2f);
            if (stuck > 0.9f) { stuck = 0f; Blocked(); }
            if (Place.y < MapLayout.HeightAt(Place.x, Place.z) - 4f) Lost = true;
        }
        float stuck;
        /// <summary>Fell out of the world or can't get anywhere: Crowd takes them away when nobody looks.</summary>
        public bool Lost { get; private set; }

        /// <summary>People pass each other on the right.</summary>
        Vector3 Around(Vector3 way, float far)
        {
            var side = new Vector3(way.z, 0f, -way.x);
            float push = 0f;
            foreach (var o in Crowd.All) if (o != this && !o.Out) push += Beside(o.Place - Place, way, side, far);
            if (Crowd.Player != null) push += Beside(Crowd.Player.position - Place, way, side, far);
            return push == 0f ? way : (way + side * Mathf.Clamp(push, -0.9f, 0.9f)).normalized;
        }

        static float Beside(Vector3 d, Vector3 way, Vector3 side, float far)
        {
            float ahead = d.x * way.x + d.z * way.z, across = d.x * side.x + d.z * side.z;
            if (ahead < 0f || ahead > 2.4f || ahead > far + 0.3f || Mathf.Abs(across) > 0.75f) return 0f;
            return (across > 0.12f ? -1f : 1f) * (0.75f - Mathf.Abs(across)) * (1.4f - ahead * 0.45f);
        }

        void Head(Vector3 to, float pace, float near = 0.35f) { goal = to; wants = pace; goes = true; stop = near; }
        float stop = 0.35f;

        void Face(Vector3 at, float dt, float quick = 300f)
        {
            var d = at - Place;
            if (d.x * d.x + d.z * d.z > 0.01f) turn = Mathf.MoveTowardsAngle(turn, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, quick * dt);
        }

        void LookAt(IFighter who) { if (who?.Body != null && who.Body.Mover != null) { who.Body.BonePlace(Bone.Head, out var p, out _); look = p; } }

        void Blocked()
        {
            if (Does == Doing.Walk || Does == Doing.Flee) { if (from >= 0) { (Node, from) = (from, Node); Aim(); } else Lost = true; }
            else goes = false;
        }

        // ---------------------------------------------------------------- the everyday

        /// <summary>On the way again, from wherever they are.</summary>
        /// <summary>Nothing goes on with them that somebody would miss.</summary>
        internal bool Calm => (Does == Doing.Walk || Does == Doing.Stand && ends == null || Does == Doing.Phone) && !Talk.Now;
        /// <summary>For how long they have been out of the picture, and the time they haven't lived yet (Crowd).</summary>
        internal float Unseen, Owed;
        /// <summary>Has somewhere to be: walks on, rather quick, and stops for nobody they meet.</summary>
        bool busy;

        /// <summary>Just arrived: walks in from further off, towards a place and past it.</summary>
        internal void Comes(Vector3 to)
        {
            int far = Node < 0 ? -1 : Crowd.Map.Away(Node, to);
            if (far < 0) return;
            from = far;
            clock = Roll(18f, 40f);
        }

        internal void Stroll()
        {
            EndAct();
            Does = Doing.Walk;
            foe = null;
            other = null;
            backTo = null;
            ends = null;
            scene = laughsAt = null;
            glad = Roll(-0.1f, 0.5f);
            pace = busy ? Roll(1.45f, 1.75f) : Roll(1.1f, 1.5f);
            clock = Roll(7f, 26f);
            int near = Crowd.Map.Nearest(Place);
            if (near < 0) { Lost = true; return; }
            if (Node < 0 || (Crowd.Map.At[Node] - Place).sqrMagnitude > 400f) { from = -1; Node = near; }
            Aim();
        }
        float pace;

        void Aim()
        {
            // Not all in one line: everybody keeps to a way of their own, a step beside the middle.
            var at = Crowd.Map.At[Node];
            Head(new Vector3(at.x + Roll(-0.6f, 0.6f), Place.y, at.z + Roll(-0.6f, 0.6f)), Does == Doing.Flee ? wants : pace);
        }

        void Onward()
        {
            int next = Crowd.Map.Onward(Node, from, dice);
            if (next < 0) { Lost = true; return; }
            from = Node;
            Node = next;
            Aim();
        }

        void StepWalk()
        {
            if (!goes) Onward();
            if (clock > 0f) return;
            // Time for something else: a word with somebody near, the phone, or a look round.
            clock = Roll(8f, 30f);
            if (Chance(0.3f)) Says("mutter", 0.75f);      // to themselves, walking on
            if (busy || Crowd.EnoughStand) return;
            var near = Crowd.Nearest(Place, 11f, o => o != this && o.Free && !o.kept && !o.busy);
            if (near != null && Chance(0.6f)) { Chats(near); return; }
            if (Chance(0.4f)) { Phones(); return; }
            Does = Doing.Stand;
            goes = false;
            clock = Roll(4f, 12f);
        }

        void Phones()
        {
            Does = Doing.Phone;
            goes = false;
            clock = Roll(9f, 22f);
            words = Roll(0.5f, 2f);
            call = null;
            Act("phone", looks: false, fade: 0.45f);
        }
        float words;

        Dialogue call;          // the half of it that is heard here
        int told;

        void StepPhone()
        {
            if (Talk.Now) return;
            if (call == null && clock <= 0f) { EndAct(); Stroll(); return; }
            if ((words -= Time.deltaTime) > 0f) return;
            if (call == null)
            {
                call = Crowd.Floor(this, null, out _);
                told = 0;
                words = call == null ? 1.5f : call.Turns[0].Pause;
                return;
            }
            if (told == call.Turns.Count) { call = null; words = 99f; clock = Roll(1.5f, 4f); return; }
            Crowd.Words++;
            Talk.Say(call.Turns[told++].Line, 1f);
            words = told < call.Turns.Count ? call.Turns[told].Pause : 0.3f;       // the other end speaks
        }

        // ---------------------------------------------------------------- a chat of two

        Citizen other;
        bool myTurn, opens;
        Scene scene;            // the talk they play; the one who opened it leads
        /// <summary>The one who answers, for the colour of their words.</summary>
        internal bool Second => scene != null ? scene.B == this : laughsAt != null;
        /// <summary>This talk is being heard, its end included.</summary>
        internal bool Plays => call != null && Does == Doing.Phone || scene != null && (Does == Doing.Chat || scene.B.laughsAt == scene);

        public void Chats(Citizen with) { Meet(with, true); with.Meet(this, false); }

        void Meet(Citizen with, bool first)
        {
            EndAct();
            Does = Doing.Chat;
            other = with;
            scene = laughsAt = null;
            opens = myTurn = first;
            clock = 14f;        // to get there
            words = 0.4f;
            // Both go to the middle, a step apart.
            var between = (Place + with.Place) * 0.5f;
            var way = Place - between;
            way.y = 0f;
            Head(between + way.normalized * 0.62f, 1.35f);
        }

        static readonly string[] Talks = { "talk_calm", "talk_easy", "talk_tell", "talk_excited" };

        void StepChat(float dt)
        {
            if (other == null || other.Does != Doing.Chat || other.other != this) { EndAct(); Stroll(); return; }
            LookAt(other);
            var d = other.Place - Place;
            d.y = 0f;
            if (!acting)
            {
                if (goes && d.magnitude > 1.35f) { if (clock <= 0f) { Stroll(); } return; }
                goes = false;
                Face(other.Place, dt);
                if (d.magnitude > 2.2f) { Stroll(); return; }
                if (speed > 0.1f) return;
                bool angry = scene != null && scene.What.Angry;
                if (angry && Talk.Left > 0.9f) Rages(); else Act(Talk.Now && !angry ? Talks[dice.Next(Talks.Length)] : angry ? "listen_angry" : "listen", fade: 0.4f);
                clock = 40f;
                return;
            }
            Face(other.Place, dt, 120f);
            if (!opens || !other.acting) return;
            if (scene == null) { Waits(dt); return; }
            // Nobody begins before the other has finished, unless it is written that they cut in.
            float left = Mathf.Max(scene.A.Talk.Left, scene.B.Talk.Left);
            if (scene.Wait < 0f ? left > -scene.Wait : left > 0f || (scene.Wait -= dt) > 0f) return;
            var what = scene.What;
            if (scene.Next == what.Turns.Count)
            {
                if (left > 0f) return;
                if (what.Fall != null && scene.Spilt) scene.A.Leaves(scene);
                else if (what.Fall == null && what.Pace > 0f) scene.A.Storms(what.Pace);
                else if (Crowd.MayQuarrel && Hot + other.Hot > 1.25f && Chance(0.4f)) Quarrel(other);
                else Parts();
                return;
            }
            var turn = what.Turns[scene.Next++];
            scene.Wait = scene.Next < what.Turns.Count ? what.Turns[scene.Next].Pause : 0.15f;
            Crowd.Words++;
            var tells = turn.First ? scene.A : scene.B;
            tells.Tells(turn);
            tells.other.Listens();
        }

        void Tells(Dialogue.Turn turn)
        {
            Talk.Say(turn.Line, 1f);
            if (turn.Move.StartsWith("rant_"))
            {
                Rages(turn.Move, other, 0.26f);
                other.Steps(this, -0.24f, 0.4f);
                return;
            }
            glad = turn.Move == "laugh" ? 1f : InAnger(turn.Move) ? -0.8f : 0.3f;
            Act(turn.Move.Length > 0 ? turn.Move : Talks[dice.Next(Talks.Length)], fade: 0.3f);
        }

        void Listens()
        {
            bool angry = scene != null && scene.What.Angry;
            if (angry) glad = -0.7f;
            string how = angry ? "listen_angry" : "listen";
            if (!Acts(how)) Act(how, fade: 0.4f);
        }

        /// <summary>They stand together and wait until the street is theirs, with their hands talking.</summary>
        void Waits(float dt)
        {
            var found = Crowd.Floor(this, other, out bool turned);
            if (found != null)
            {
                scene = other.scene = new Scene { What = found, A = turned ? other : this, B = turned ? this : other, Wait = 0.2f + found.Turns[0].Pause };
                if (found.Fall != null) scene.Spilt = scene.A.Spills(scene);
                return;
            }
            if (clock <= 0f) { Parts(); return; }
            if ((words -= dt) > 0f) return;
            words = Roll(2.5f, 5f);
            myTurn = !myTurn;
            (myTurn ? this : other).Act(Talks[dice.Next(Talks.Length)], fade: 0.5f);
            (myTurn ? other : this).Listens();
        }

        const float SpillAway = 2.7f;

        /// <summary>A little mayonnaise lies behind them, where they will go. False when there is no room for it.</summary>
        bool Spills(Scene s)
        {
            var way = Place - other.Place;
            way.y = 0f;
            way = way.normalized;
            var on = ~(1 << LooseThings.Layer);
            if (Physics.SphereCast(Place + Vector3.up * 0.8f, 0.3f, way, out _, SpillAway + 1.6f, on, QueryTriggerInteraction.Ignore)) return false;
            var at = Place + way * SpillAway;
            at.y = Ground(at);
            if (Mathf.Abs(at.y - Place.y) > 0.12f) return false;
            Mayo.Lay(at, Vector3.up, 0.42f, 1, stays: 70f);
            s.Spill = at;
            return true;
        }

        // The end of a talk with a fall: A goes, slips, and B has the last word.
        Scene laughsAt;
        float fallen;

        void Leaves(Scene s)
        {
            var b = s.B;
            EndAct();
            Does = Doing.Leave;
            clock = 6f;
            hush = b.hush = 9f;
            Head(s.Spill, s.What.Pace);
            b.EndAct();
            b.Does = Doing.Stand;
            b.goes = false;
            b.facing = this;
            b.clock = 16f;
            b.laughsAt = s;
            b.fallen = 0f;
            b.Act("listen", fade: 0.4f);
        }

        void StepLeave()
        {
            if (scene == null || clock <= 0f) { Stroll(); return; }
            var d = scene.Spill - Place;
            d.y = 0f;
            if (goes && d.magnitude > 0.4f) return;
            Slips(scene.What.Fall.Line);
        }

        void StepLast(float dt)
        {
            var s = laughsAt;
            if (s.A == null || fallen == 0f && s.A.Does != Doing.Down && s.A.Does != Doing.Leave) { laughsAt = null; clock = Mathf.Min(clock, 1.5f); return; }
            if (fallen == 0f && s.A.Does != Doing.Down) return;
            glad = 1f;
            fallen += dt;
            if (fallen > 0.7f && !Acts("laugh")) Act("laugh", fade: 0.3f);
            if (s.A.Talk.Now || fallen < s.What.Last.Pause + 0.7f || Talk.Now) return;
            if (s.Next > s.What.Turns.Count) { laughsAt = null; clock = 1.5f; return; }
            s.Next = s.What.Turns.Count + 1;
            Talk.Say(s.What.Last.Line, 1.2f);
        }

        void Laughs() { if (Does == Doing.Chat && acting) { Act("laugh", fade: 0.35f); glad = 1f; } }

        /// <summary>Somebody starts to swear close by: they stop in the middle of a word and look over there.</summary>
        internal void Breaks(Citizen by)
        {
            if (call != null && Does == Doing.Phone) { call = null; words = Roll(4f, 7f); Talk.Hush(); return; }
            if (scene == null || Does != Doing.Chat) return;
            var with = other;
            scene = with.scene = null;
            var n = new News { What = Happening.Horn, At = by.Place, By = by };
            foreach (var one in new[] { this, with }) { one.Talk.Hush(); one.Watches(n, null, Roll(0f, 2f)); }
        }

        void Parts()
        {
            var with = other;
            scene = with.scene = null;
            Act("wave", Stroll);
            Does = Doing.Stand;
            clock = 9f;
            with.Act(Chance(0.5f) ? "wave" : "shrug", with.Stroll);
            with.Does = Doing.Stand;
            with.clock = 9f;
        }

        /// <summary>Walks off in anger and leaves the other standing.</summary>
        void Storms(float fast)
        {
            var with = other;
            scene = with.scene = null;
            Stroll();
            glad = -0.8f;
            pace = fast;
            clock = 14f;
            Head(goal, pace);
            with.EndAct();
            with.Does = Doing.Stand;
            with.goes = false;
            with.facing = this;
            with.clock = 5f;
            with.Act("shrug");
        }

        /// <summary>From words to blows.</summary>
        internal void Quarrel(Citizen with)
        {
            scene = with.scene = null;
            with.Talk.Hush();
            Crowd.Quarrelled();
            Says("provoke", 1.4f, true);
            Rages("rant_jab", with, 0.2f);
            with.Fights(this, 2.2f);
            Fights(with, 1.6f);
        }

        // ---------------------------------------------------------------- words

        /// <summary>Seconds in which they say nothing of their own accord.</summary>
        internal float hush;

        /// <summary>Says a line that fits, if somebody would hear it and nobody else is talking already.</summary>
        float Says(string situation, float loud = 1f, bool over = false)
        {
            if (Talk.Now && !over || hush > 0f && Does != Doing.Thrown) return 0f;
            if (!Crowd.MaySpeak(this, over)) return 0f;
            // The hot and the timid have words of their own, where there are any.
            string own = situation + (Hot > 0.6f ? "_hot" : Brave < 0.35f ? "_shy" : "");
            return Talk.Say(Voice, Speech.Of(Voice, own).Count > 0 ? own : situation, loud, dice);
        }

        /// <summary>Has turned to the player.</summary>
        public bool Facing => facing != null && facing == Crowd.PlayerFighter;
        /// <summary>For films and tests: that voice and no other.</summary>
        public void SpeaksAs(string voice) => Voice = voice;
        /// <summary>For films and tests: stands here for so long.</summary>
        public void Stays(float seconds) { kept = true; ends = null; backTo = null; EndAct(); Does = Doing.Stand; goes = false; facing = null; clock = greeted = seconds; }
        /// <summary>For films and tests: walks there, and on from there as they like.</summary>
        public void Heads(Vector3 to, float fast)
        {
            Stroll();
            pace = fast;
            clock = greeted = 90f;
            Node = Crowd.Map.Nearest(to);
            Head(to, fast);
        }
        /// <summary>For films and tests: a word to themselves, walking.</summary>
        public void Mutters() => Says("mutter", 0.75f);
        public void Calls() { Phones(); words = 0.2f; }

        // ---------------------------------------------------------------- the player and others near

        float greeted, bumpedFor, slipSoon;
        int bumps;

        void Meets()
        {
            if (Does != Doing.Leave && slipSoon <= 0f && !acting && speed > 0.9f && Mayo.Slick(Place))
            {
                slipSoon = 25f;
                // Only where there is room to fall, and to be seen falling.
                if (!Crowd.Clear(this, 1.7f)) slipSoon = 0.5f;
                else if (Chance(speed > 2.5f ? 0.6f : 0.28f)) { Slips(); return; }
            }
            var p = Crowd.Player;
            if (p == null || Crowd.PlayerAway || Does == Doing.Fight || Does == Doing.Flee || Does == Doing.Dodge) return;
            var d = p.position - Place;
            if (Mathf.Abs(d.y) > 1.4f) return;
            d.y = 0f;
            float far = d.magnitude;
            var goingAt = Crowd.PlayerGoing;
            bool into = Vector3.Dot(goingAt, -d) > 0.9f * far || Crowd.PlayerPushes && Vector3.Dot(p.forward, -d) > 0.8f * far;
            if (far < 0.78f && bumpedFor <= 0f && into) { Bumped(d / Mathf.Max(0.01f, far), Mathf.Max(1f, goingAt.magnitude)); return; }
            Followed(d, far, goingAt);
            // Somebody stands there and looks at them: they bear it for a moment.
            var eyes = p.forward;
            bool stares = far < 3f && stareQuiet <= 0f && ends == null && Does != Doing.Chat && Does != Doing.Phone && goingAt.sqrMagnitude < 0.1f && Vector3.Dot(eyes, -d) > 0.9f * far;
            stared = stares || stared < 0f ? stared + Time.deltaTime : Mathf.Max(0f, stared - Time.deltaTime);
            if (stares && Free && stared > (stares2 ? 3f : 2f) && !Talk.Now)
            {
                float took = Says(stares2 ? "stare_again" : "stare", 1.1f);
                if (took == 0f) return;
                stared = 0f;
                facing = Crowd.PlayerFighter;
                greeted = 60f;
                EndAct();
                Does = Doing.Stand;
                goes = false;
                glad = -0.6f;
                clock = took + 1.6f;       // stared at still, they soon say it again, and worse
                if (stares2) { Rages(null, facing, 0.2f); ends = StaredEnough; clock = took + 0.3f; } else Rages("rant_what");
                stares2 = !stares2;
                return;
            }
            if (greeted > 0f || far > 3.4f || !Free || stared > 0.3f) return;
            float ahead = Vector3.Dot(d / Mathf.Max(0.01f, far), Before);
            if (ahead < 0.3f) return;
            greeted = Roll(50f, 110f);
            if (Crowd.PlayerMessy && Chance(0.8f)) { Greets("mayo_seen", d); return; }
            if (Chance(0.65f)) Greets(Hot > 0.72f && Kind < 0.5f ? "greet_grumpy" : "greet", d);
        }

        float stared, followed, stareQuiet;
        Action ends;        // what comes when they have stood there long enough

        /// <summary>Said twice, and still those eyes: now they do something, each in their own way, and say no more about it for a good while.</summary>
        void StaredEnough()
        {
            stareQuiet = 60f;
            stared = 0f;
            greeted = 90f;
            kept = false;
            var p = Crowd.PlayerFighter;
            // Right up to them, chin first; then off.
            if (p != null && Hot > 0.6f && Brave > 0.5f) { Rages("rant_jab", p, 0.9f); clock = 3f; ends = WalksOff; return; }
            // Turns their back and stays.
            if (p != null && Hot < 0.4f && Brave > 0.4f) { facing = null; EndAct(); backTo = p; clock = Roll(6f, 9f); return; }
            // The timid are gone at once; anybody else throws up an arm first.
            if (p == null || Brave < 0.35f) { WalksOff(); return; }
            Rages("rant_away", p, -0.25f, WalksOff);
            clock = 6f;
        }
        IFighter backTo;

        /// <summary>Off, and away from the player.</summary>
        void WalksOff()
        {
            var p = Crowd.Player;
            Stroll();
            glad = -0.7f;
            pace = Brave < 0.35f ? 2.1f : 1.8f;
            if (p == null || Lost) return;
            int next = Crowd.Map.Away(Node, p.position);
            if (next >= 0 && (Crowd.Map.At[next] - p.position).sqrMagnitude > (Crowd.Map.At[Node] - p.position).sqrMagnitude) { from = Node; Node = next; }
            Aim();
        }
        bool stares2;       // it has been said once
        Vector3 Before => new Vector3(Mathf.Sin(turn * Mathf.Deg2Rad), 0f, Mathf.Cos(turn * Mathf.Deg2Rad));

        /// <summary>The same steps behind them, all the way: they turn round.</summary>
        void Followed(Vector3 d, float far, Vector3 going)
        {
            bool behind = Does == Doing.Walk && speed > 0.5f && far < 5f && Vector3.Dot(d, Before) < -0.6f * far && Vector3.Dot(going, Before) > 0.6f;
            followed = behind ? followed + Time.deltaTime : Mathf.Max(0f, followed - Time.deltaTime * 0.5f);
            if (followed < 7f) return;
            followed = -12f;
            if (Says("followed", 1.1f) == 0f) return;
            facing = Crowd.PlayerFighter;
            Does = Doing.Stand;
            goes = false;
            glad = -0.5f;
            clock = Roll(2.5f, 4f);
            Rages("rant_what");
        }

        void Greets(string how, Vector3 d)
        {
            glad = how == "greet_grumpy" ? -0.5f : 0.9f;
            Says(how);
            if (Does == Doing.Phone) return;
            EndAct();
            Does = Doing.Stand;
            goes = false;
            clock = Roll(2.2f, 3.8f);
            facing = Crowd.PlayerFighter;
            if (how == "greet" && Chance(0.45f)) Act("wave", quick: 1.2f);
        }
        IFighter facing;
        bool kept;      // stays where the film put them, and nobody comes for a chat

        void Bumped(Vector3 way, float fast)
        {
            bumpedFor = 1.6f;
            bumps++;
            stared = -5f;       // what they say about that comes first
            Mover.Jolt(At(-way), Mathf.Clamp01(0.25f + fast * 0.09f), Chance(0.5f) ? 0.4f : -0.4f);
            Noises.Say("knock_soft", Place + Vector3.up, 0.25f);
            facing = Crowd.PlayerFighter;
            glad = -0.4f;
            Crowd.Interrupts(this);
            if (bumps >= 3 && Hot * 0.7f + Brave * 0.5f > 0.62f) { Says("provoke", 1.3f, true); Rages("rant_jab", facing, 0.3f); Fights(Crowd.PlayerFighter, 1.2f); return; }
            if (bumps >= 4 && Brave < 0.4f) { Says("scared", 1.2f, true); Flees(Place + way); return; }
            float says = Says(bumps > 1 ? "bump_again" : "bump", 1f, true);
            if (Does == Doing.Phone) return;
            EndAct();
            Does = Doing.Stand;
            goes = false;
            ends = null;
            backTo = null;
            clock = Mathf.Max(Roll(1.8f, 3.2f), says + 0.5f);
            // Thrown back half a step with open arms; the second time the bold come back at them.
            if (bumps == 1) Rages("rant_what", facing, -0.3f);
            else Rages(null, facing, Hot * 0.6f + Brave * 0.5f > 0.5f ? 0.35f : -0.35f);
        }

        void Slips(Speech.Line own = null)
        {
            Crowd.Slips++;
            if (own != null) Talk.Say(own, 1.5f); else Says("slip", 1.5f, true);
            goes = false;
            Does = Doing.Down;
            feet.enabled = false;
            clock = 0f;
            Act("slip", null, looks: false, fade: 0.12f, hold: true);
            downFor = act != null ? act.Motion.Seconds + Roll(0.4f, 1.4f) : 1f;
            clock = downFor;
            Street.Tell(Happening.Slip, Place, 12f, this);
        }

        // ---------------------------------------------------------------- what others do

        struct News { public Happening What; public Vector3 At; public IFighter By, To; public float Wait; }
        News news;
        bool any;
        float calm;

        internal void Hear(Happening what, Vector3 at, float reach, IFighter by, IFighter to)
        {
            if (Out || by == (IFighter)this || to == (IFighter)this || Does == Doing.Fight || laughsAt != null && what == Happening.Slip) return;
            float far = Vector3.Distance(at, Place);
            if (far > reach || any && news.What >= what) return;
            if (calm > 0f && what < Happening.Down) return;
            news = new News { What = what, At = at, By = by, To = to, Wait = Roll(0.12f, 0.55f) + far * 0.012f };
            any = true;
        }

        void Hears(float dt)
        {
            if (!any || (news.Wait -= dt) > 0f) return;
            any = false;
            var n = news;
            float far = Vector3.Distance(n.At, Place);
            calm = Roll(3f, 6f);
            switch (n.What)
            {
                case Happening.Slip:
                    if (Does == Doing.Flee) return;
                    Watches(n, "laugh", Roll(3f, 5f));
                    Says("laugh_line");
                    glad = 1f;
                    return;
                case Happening.NearMiss:
                case Happening.Horn:
                    if (Free && far < 14f) Watches(n, null, Roll(1.2f, 2.4f));
                    if (n.What == Happening.Horn && far < 9f && Chance(0.7f)) Says("horn", 1.2f);
                    return;
                case Happening.Crash:
                    if (Does == Doing.Flee) return;
                    Watches(n, null, Roll(4f, 8f));
                    Says("crash_seen", 1.1f);
                    return;
                case Happening.Punch:
                case Happening.Fight:
                case Happening.Shout:
                    if (Does == Doing.Watch && watched.By == n.By) { clock = Mathf.Max(clock, 3f); return; }
                    if (Brave < 0.34f && far < 9f) { Says(Chance(0.5f) ? "scared" : "call_help", 1.4f, true); if (Chance(0.3f)) Cowers(); else Flees(n.At); return; }
                    if (Kind > 0.55f && Brave > 0.6f && Chance(0.5f) && !(n.By is Citizen a && a.Does != Doing.Fight)) { StepsIn(n); return; }
                    Watches(n, null, Roll(6f, 11f));
                    Says(Kind > 0.6f ? "call_help" : "watch", 1.2f);
                    return;
                case Happening.Down:
                    if (Does == Doing.Flee) return;
                    if (Kind > 0.45f && n.To is Citizen hurt && Crowd.Helpers(hurt) < 2) { Helps(hurt); return; }
                    Watches(n, null, Roll(4f, 8f));
                    Says("watch", 1.1f);
                    return;
                case Happening.Death:
                    if (Brave < 0.3f || far < 5f && Brave < 0.5f) { Says("death_seen", 1.5f, true); Flees(n.At); return; }
                    // The kindest kneels down to see whether anything can be done; then stands there like the others.
                    if (Kind > 0.65f && n.By is Citizen gone && Crowd.Helpers(gone) == 0) { Helps(gone); return; }
                    if (Kind > 0.5f) { Mourns(n); return; }
                    Watches(n, "talk_worried", Roll(6f, 12f));
                    Says("death_seen", 1.3f, true);
                    return;
            }
        }

        News watched;
        string watchMove;
        Vector3 spot;

        /// <summary>Goes near enough to see and stays a while.</summary>
        void Watches(News n, string move, float seconds)
        {
            EndAct();
            Does = Doing.Watch;
            watched = n;
            watchMove = move;
            clock = seconds + 4f;
            var d = Place - n.At;
            d.y = 0f;
            float far = d.magnitude, want = Roll(4.2f, 6.5f);
            goes = false;
            if (far > want + 1.5f && far < 22f && n.What >= Happening.Punch == n.What <= Happening.Crash) Head(n.At + d / far * want, n.What == Happening.Crash ? 1.7f : 2.2f);
            else if (far < 3f && far > 0.1f) Head(Place + d / far * (3.4f - far), 1.8f);
        }

        void StepWatch()
        {
            var at = watched.By != null && !(watched.By is Citizen gone && gone == null) && watched.What != Happening.Crash ? watched.By.Place : watched.At;
            look = at + Vector3.up * 1.4f;
            if (goes) return;
            Face(at, Time.deltaTime, 240f);
            if (!acting && watchMove != null && speed < 0.1f) Act(watchMove, fade: 0.35f);
            if (clock <= 0f) { EndAct(); Stroll(); }
        }

        /// <summary>Goes between two who fight and talks to them until they stop.</summary>
        void StepsIn(News n)
        {
            Watches(n, "talk_worried", Roll(5f, 9f));
            Head(n.At + (Place - n.At).normalized * 1.9f, 2.6f);
            Says("call_help", 1.4f, true);
            if (n.By is Citizen a) a.CoolsDown(Roll(3f, 5f));
            if (n.To is Citizen b) b.CoolsDown(Roll(3f, 5f));
        }

        void CoolsDown(float soon) { if (cools <= 0f) cools = soon; }
        float cools;

        Citizen patient;
        int beside;
        internal bool Tends(Citizen who) => Does == Doing.Help && patient == who;
        /// <summary>For how long they have been down on their knees beside somebody.</summary>
        internal float Knelt;
        internal bool KneelsAt(Citizen who) => Does == Doing.Help && patient == who && Body.Crouching;

        void Helps(Citizen who)
        {
            EndAct();
            Does = Doing.Help;
            patient = who;
            beside = 0;
            Knelt = 0f;
            clock = 12f;
            var d = Place - who.Place;
            d.y = 0f;
            if (d.magnitude > 2.4f) Head(who.Place + d.normalized * 2.2f, 2.7f); else goes = false;
            Says("help_out", 1.15f);
        }

        void StepHelp()
        {
            if (patient == null || patient.Does != Doing.Down && patient.Does != Doing.Dead || clock <= 0f)
            {
                Body.Crouching = false;
                if (patient != null && patient.Does == Doing.Dead) { Mourns(new News { What = Happening.Death, At = patient.Place, By = patient }); return; }
                // Up from their knees first, then on.
                Does = Doing.Stand;
                goes = false;
                facing = patient;
                clock = 1.8f;
                return;
            }
            if (patient.GetsUp && !goes) { LetsGo(); return; }
            patient.BodyPlace(out var p);
            look = p;
            if (goes) return;
            if (!Body.Crouching)
            {
                // Beside the chest; the second who comes takes the other side.
                patient.Lying(out var head, out var foot);
                var along = head - foot;
                along.y = 0f;
                if (along.magnitude < 0.9f) { Face(p, Time.deltaTime); return; }        // still falling
                float tall = along.magnitude;
                along /= tall;
                var side = new Vector3(along.z, 0f, -along.x);
                if (Vector3.Dot(Place - p, side) < 0f) side = -side;
                if (Crowd.Kneels(patient, p, side, this)) side = -side;
                // Their arms lie out to the side: near enough to look after them, not on them.
                const float Beside = 0.98f, Round = 0.7f;
                var to = foot + along * (tall * 0.6f) + side * Beside;
                // Never over them: first past the head or the feet, then along the right side.
                float up = Vector3.Dot(Place - foot, along), off = Vector3.Dot(Place - foot, side);
                bool clear = off > Beside - 0.3f;
                if (!clear)
                {
                    bool past = up > tall + Round - 0.3f || up < -Round + 0.3f;
                    float end = up > tall * 0.5f ? Mathf.Max(up, tall + Round) : Mathf.Min(up, -Round);
                    to = foot + along * end + side * (past ? Beside : Mathf.Min(off, -Beside + 0.1f));
                }
                to.y = Place.y;
                if ((to - Place).magnitude > 0.3f && beside < 7) { beside++; Head(to, clear ? 1.5f : 2f, 0.22f); return; }
                if (!clear) { Face(p, Time.deltaTime); return; }       // no way round: they stay where they are, on their feet
            }
            Face(p, Time.deltaTime);
            Body.Crouching = true;
            Knelt += Time.deltaTime;
            if (Chance(Time.deltaTime * 0.25f)) Says(patient.Does == Doing.Dead ? "sad" : "help_out");
        }

        /// <summary>On their way up again: whoever looked after them stands up with them, then shows what they make of it.</summary>
        void LetsGo()
        {
            bool knelt = Body.Crouching;
            Body.Crouching = false;
            Does = Doing.Stand;
            goes = false;
            facing = patient;
            // Not two people who rise like one.
            clock = knelt ? Roll(0.7f, 1.3f) : 0.3f;
            ends = () =>
            {
                float next = Kind + Roll(-0.2f, 0.2f);
                Act(next > 0.75f ? "talk_worried" : next > 0.5f ? "talk_tell" : "shrug", fade: 0.4f);
                clock = Roll(3f, 4.5f);
            };
        }

        internal bool GetsUp => Does == Doing.Down && Acts("get_up_back");

        void Mourns(News n)
        {
            EndAct();
            Does = Doing.Mourn;
            Says("death_seen", 1.4f, true);
            clock = Roll(9f, 16f);
            var d = Place - n.At;
            d.y = 0f;
            Head(n.At + d.normalized * Roll(1.6f, 2.8f), 2.6f);
            mourned = n.At;
            sobs = 0f;
            wept = Chance(0.5f);
        }
        Vector3 mourned;
        float sobs;
        bool wept;

        // ---------------------------------------------------------------- fear

        void Flees(Vector3 what)
        {
            EndAct();
            Body.Crouching = false;
            Does = Doing.Flee;
            fears = what;
            clock = Roll(7f, 12f);
            wants = Roll(3.6f, 5f);
            int near = Crowd.Map.Nearest(Place);
            if (near < 0) { Cowers(); return; }
            // To a point that leads away from it, not past it.
            int away = Crowd.Map.Away(near, what);
            from = near;
            Node = away >= 0 ? away : near;
            Aim();
        }
        Vector3 fears;

        void StepFlee()
        {
            if (!goes)
            {
                if (clock <= 0f) { if (Chance(0.35f)) { Phones(); Says("call_help"); } else Stroll(); return; }
                int next = Crowd.Map.Away(Node, fears);
                if (next < 0) { Stroll(); return; }
                from = Node;
                Node = next;
                Aim();
            }
            if (Chance(Time.deltaTime * 0.18f)) Says("scared", 1.4f);
        }

        void Cowers()
        {
            EndAct();
            Does = Doing.Cower;
            clock = Roll(4f, 8f);
            Act("scared", looks: false, fade: 0.2f);
            Says("cower", 1f, true);
        }

        // ---------------------------------------------------------------- cars

        float carSoon;
        Vector3 carWay;

        void Cars(float dt)
        {
            var park = CarPark.Current;
            if (park == null) return;
            foreach (var car in park.Cars)
            {
                if (car == null) continue;
                var going = car.Going;
                going.y = 0f;
                float fast = going.magnitude;
                if (fast < 1.6f) continue;
                BodyPlace(out var me);
                var d = me - car.transform.position;
                if (Mathf.Abs(d.y) > 1.8f) continue;
                var way = going / fast;
                float ahead = d.x * way.x + d.z * way.z, across = d.x * way.z - d.z * way.x, beside = Mathf.Abs(across);
                if (ahead < -2.4f || ahead > 3f + fast * 1.35f || beside > 3.4f) continue;
                if (beside < 1.18f && ahead < 2.45f + fast * dt * 1.6f)
                {
                    if (fast >= StreetRules.Now.carHurtsFrom && !(Does == Doing.Down && ahead < 0f)) { HitBy(car, way, fast, across); return; }
                    // Slowly rolling: they step out of its way, pushed along.
                    if (!Out && feet.enabled) feet.Move(new Vector3(way.z, 0f, -way.x) * ((across >= 0f ? 1f : -1f) * 1.8f * dt) + way * (fast * dt));
                }
                if (Out || carSoon > 0f || ahead < 2f) continue;
                if (beside < 2f && fast > 3.5f)
                {
                    carSoon = 3f;
                    if (!Chance(0.86f)) continue;       // somebody dreams along
                    EndAct();
                    Body.Crouching = false;
                    Does = Doing.Dodge;
                    foe = null;
                    clock = 1.1f;
                    carWay = way;
                    Head(Place + new Vector3(way.z, 0f, -way.x) * ((across >= 0f ? 1f : -1f) * (3.1f - beside)) + way * 0.4f, 5f);
                    speed = Mathf.Max(speed, 2.4f);     // a leap, not a start
                    Says("near_miss", 1.5f, true);
                    Street.Tell(Happening.NearMiss, Place, 14f, this);
                    return;
                }
            }
        }

        void DodgeDone()
        {
            Does = Doing.Stand;
            goes = false;
            facing = null;
            turn = Mathf.Atan2(carWay.x, carWay.z) * Mathf.Rad2Deg;      // looks after it
            clock = Roll(2f, 3.5f);
            glad = -0.8f;
            if (Hot > 0.45f) Act("rant_up", null, looks: false); else if (Brave < 0.4f) { Cowers(); clock = 3f; }
        }

        void HitBy(CarBody car, Vector3 way, float fast, float across)
        {
            float takes = StreetRules.Now.Car(fast);
            BodyPlace(out var me);
            var hit = me + Vector3.up * 0.9f;
            Mayo.Hit(hit, way, Mathf.Clamp01(0.35f + fast * 0.045f), Body);
            Noises.Say("knock_soft", hit, 1f);
            Mayo.Heard(hit, 1f);
            if (car.Rigid != null && !car.Rigid.isKinematic) car.Rigid.linearVelocity *= 0.94f;
            bool lay = Out;
            Health -= lay ? takes * 0.6f : takes;
            Says("hit", 1.6f, true);
            var side = new Vector3(way.z, 0f, -way.x) * (across >= 0f ? 1f : -1f);
            flies = way * (fast * 0.72f) + side * Mathf.Min(2.4f, fast * 0.16f) + Vector3.up * Mathf.Min(5.2f, 1.3f + fast * 0.24f);
            if (lay) flies.y *= 0.3f;
            goes = false;
            Does = Doing.Thrown;
            feet.enabled = false;
            Body.Crouching = false;
            transform.position = me;
            turn = Mathf.Atan2(-way.x, -way.z) * Mathf.Rad2Deg;
            if (!lay || act == null) { act = null; Act("fall_back", null, looks: false, fade: 0.08f, hold: true, quick: 1.35f); }
            carHits++;
            Crowd.CarHits++;
        }
        Vector3 flies;
        int carHits;

        void StepThrown(float dt)
        {
            flies.y -= 9.8f * dt;
            var step = flies * dt;
            var at = act != null ? new Vector3(act.Place.X, act.Place.Y, act.Place.Z) : Place;
            var flat = new Vector3(step.x, 0f, step.z);
            if (flat.sqrMagnitude > 1e-6f && Physics.Raycast(at + Vector3.up * 0.7f, flat.normalized, out var wall, flat.magnitude + 0.45f, ~(1 << LooseThings.Layer | 1 << CarBody.Layer), QueryTriggerInteraction.Ignore))
            {
                // Against a wall: slides down it.
                if (new Vector2(flies.x, flies.z).magnitude > 2f) { Mayo.Lay(wall.point, wall.normal, 0.42f, 0); Mayo.Heard(at, 0.8f); }
                flies.x = flies.z = 0f;
                step.x = step.z = 0f;
            }
            at += step;
            float land = Ground(at);
            if (at.y <= land)
            {
                at.y = land;
                float drag = Mathf.Exp(-3.6f * dt);
                if (flies.y < -2.5f) { Noises.Say("knock_soft", at, 0.7f); Mayo.Hit(at + Vector3.up * 0.15f, Vector3.up, 0.35f); }
                flies = new Vector3(flies.x * drag, flies.y < -4f ? -flies.y * 0.22f : 0f, flies.z * drag);
            }
            transform.position = at;
            if (act != null) act.Place = At(at);
            if (at.y > land + 0.03f || new Vector2(flies.x, flies.z).magnitude > 0.35f) return;
            if (Health <= 0f) Dies(true); else Lies(Roll(2.5f, 5f));
        }

        static float Ground(Vector3 at) =>
            Physics.Raycast(at + Vector3.up * 1.2f, Vector3.down, out var hit, 6f, ~(1 << LooseThings.Layer | 1 << CarBody.Layer), QueryTriggerInteraction.Ignore) && !(hit.collider is CharacterController)
                ? hit.point.y : MapLayout.HeightAt(at.x, at.z);

        /// <summary>Where the body itself is: somebody lying has their middle beside where they stood.</summary>
        public void BodyPlace(out Vector3 at)
        {
            at = Place;
            if (Mover == null || act == null) return;
            var hips = Mover.ShownPlace + Mover.At[Bone.Hips];
            at = new Vector3(hips.X, Place.y, hips.Z);
        }

        // ---------------------------------------------------------------- a fight

        IFighter foe;
        bool punching, met, ducks;
        Punch punch;
        float hitAt, winded;
        int falls;

        /// <summary>Squares up to somebody; the first blow comes after some seconds.</summary>
        public void Fights(IFighter who, float soon)
        {
            if (Out || who == null) return;
            if (Does != Doing.Fight || foe != who) Crowd.Fights++;
            if (foe != who) fought = 0f;
            Does = Doing.Fight;
            Body.Crouching = false;
            foe = who;
            other = null;
            punching = ducks = false;
            cools = 0f;
            goes = false;
            clock = soon;
            if (!Threatens) EndAct();
            Street.Tell(Happening.Fight, Place, 20f, this, who);
        }

        void StepFight(float dt)
        {
            if (foe == null || foe is Citizen c && c == null) { Stroll(); return; }
            LookAt(foe);
            var d = foe.Place - Place;
            d.y = 0f;
            float far = d.magnitude;
            if (foe.Out)
            {
                if (punching && acting) return;
                // Won. Nobody goes on hitting somebody who lies there.
                var won = foe;
                EndAct();
                Does = Doing.Stand;
                foe = null;
                facing = won;
                clock = 4f;
                Says(won is Citizen dead && dead.Does == Doing.Dead ? "sorry" : "win", 1.2f, true);
                if (won is Citizen dead2 && dead2.Does == Doing.Dead) { Flees(Place + d); return; }
                Act(Chance(0.5f) ? "cheer" : "rant_up", null);
                return;
            }
            if (cools > 0f && (cools -= dt) <= 0f && !punching) { Says("give_up"); EndAct(); Act("rant_away", Stroll); Does = Doing.Stand; clock = 5f; foe = null; return; }
            if (far > 13f) { Says("taunt", 1.5f); Stroll(); return; }
            // Two equals would go on until both could hardly stand: by then the one who is worse off has had enough.
            if ((fought += dt) > 40f && !punching && !ducks && foe is Citizen rival && Health <= rival.Health) { Says("give_up", 1.3f, true); Flees(foe.Place); return; }
            if (punching || ducks)
            {
                if (!acting) { punching = ducks = false; return; }
                Face(foe.Place, dt, met ? 60f : 360f);
                float room = punch.Room(this);
                if (punching && !met && far > room)        // the step into it
                {
                    var into = d / far * Mathf.Min(1.6f * dt, far - room);
                    act.Place = new Vec(act.Place.X + into.x, act.Place.Y, act.Place.Z + into.z);
                }
                else if (punching && !met && far < room - 0.05f)        // no room for a fist: half a step back
                {
                    var off = d / Mathf.Max(0.01f, far) * -Mathf.Min(1.4f * dt, room - far);
                    act.Place = new Vec(act.Place.X + off.x, act.Place.Y, act.Place.Z + off.z);
                }
                if (ducks && far < DuckRoom)        // down and back, out of reach, not into the other's belt
                {
                    var away = d / Mathf.Max(0.01f, far) * -Mathf.Min(3.2f * dt, DuckRoom - far);
                    act.Place = new Vec(act.Place.X + away.x, act.Place.Y, act.Place.Z + away.z);
                }
                if (punching && !met && act.Time >= hitAt)
                {
                    met = true;
                    var rules = StreetRules.Now;
                    if (punch.Meet(this, foe, foe == Crowd.PlayerFighter ? rules.punchOnPlayer * (0.6f + punch.Hard) : punch.Hard > 0.7f ? rules.heavyPunch : rules.punch))
                        Street.Tell(Happening.Punch, Place, 16f, this, foe);
                    else if (Chance(0.3f)) Says("taunt");
                }
                return;
            }
            if (far > 1.75f)
            {
                if (acting && !Threatens) EndAct();
                if (Threatens && clock > 0f) { Face(foe.Place, dt); return; }
                EndAct();
                Head(foe.Place - d / far * 1.2f, far > 3.5f ? 3.9f : 1.7f);
                return;
            }
            goes = false;
            Face(foe.Place, dt, 400f);
            if (Threatens) { if (clock > 0f) return; EndAct(); }
            if (!acting) { Act("guard", fade: 0.2f); clock = Mathf.Max(clock, Roll(0.25f, 0.9f)); }
            // Small steps to the right distance.
            if (acting && (far > 1.35f || far < 1.1f))
            {
                var step = d / Mathf.Max(0.01f, far) * (Mathf.Sign(far - 1.2f) * 1f * dt);
                act.Place = new Vec(act.Place.X + step.x, act.Place.Y, act.Place.Z + step.z);
            }
            if (foe.Swings && !saw)
            {
                saw = true;
                // Never twice in a row: two who only dodge would fight all day. After it they hit back at once.
                if (Time.time > dodge && Chance(0.12f + 0.3f * Brave)) { ducks = true; dodge = Time.time + 5f; clock = 0.1f; Act("duck", null, fade: 0.1f, quick: 1.5f); return; }
            }
            else if (!foe.Swings) saw = false;
            if (clock > 0f || foe is Citizen o && o.Swings) return;
            punch = Punch.All[dice.Next(Punch.All.Length)];
            Act(punch.Move, null, fade: 0.12f, quick: Roll(0.95f, 1.15f), aim: punch.Aim);
            if (!acting) { clock = 1f; return; }
            punching = true;
            met = false;
            hitAt = act.Motion.Land / act.Motion.Fps;
            clock = Roll(0.5f, 1.7f) - 0.4f * Hot;
            if (Chance(0.2f)) Says("taunt", 1.3f);
        }
        bool saw;
        float dodge, fought;
        internal const float DuckRoom = 1.55f;
        /// <summary>Is going under a blow: whoever throws it stays where they are.</summary>
        internal bool Ducks => ducks && acting;

        /// <summary>A blow meets them.</summary>
        public void Struck(in Blow blow)
        {
            if (Out || Mover == null) return;
            // Ducked under it; or both arms were up.
            if (ducks && act != null && act.Time > 0.3f && act.Time < 1.4f && !blow.Low) { Says("taunt"); return; }
            float share = 1f;
            if (Does == Doing.Fight && Acts("guard") && Chance(0.12f + 0.22f * Brave)) share = 0.3f;
            Body.BonePlace(blow.Low ? Bone.Spine : Bone.Head, out var at, out _);
            if (!blow.Low) at += Vector3.up * 0.06f;
            Mover.Jolt(At(blow.Low ? -blow.Way : blow.Way), (0.65f + 0.6f * blow.Strong) * share, -blow.Side * 0.9f * share);
            Noises.Say(share < 1f ? "knock_ball" : "punch_" + (1 + dice.Next(3)), at, 0.5f + 0.4f * blow.Strong);
            if (share == 1f) { Mayo.Hit(at, blow.Into(at), 0.12f + 0.3f * blow.Strong, Body); Mayo.Heard(at, 0.35f + 0.4f * blow.Strong); }
            Health -= blow.Takes * share;
            Crowd.Blows++;
            var from = blow.From;
            if (Health <= 0f) { if (Chance(0.35f)) Says("last_words", 1f, true); turn = Mathf.Atan2(-blow.Way.x, -blow.Way.z) * Mathf.Rad2Deg; goes = false; Dies(false); Crowd.Death(this, from); return; }
            if (share == 1f && (blow.Strong > 0.8f && Chance(0.45f) || Health < 0.42f && falls == 0)) { falls++; Says("hit", 1.4f, true); Falls(blow.Way); revenge = from; return; }
            if (Chance(0.75f)) Says(share == 1f && Chance(0.35f) ? "mayo_me" : "hit", 1.3f, true);
            if (Does == Doing.Fight)
            {
                if (Health < 0.32f && Brave < 0.72f) { Says("give_up", 1.3f, true); Flees(from.Place); return; }
                foe = from;
                if (share == 1f) { carry = new Vector3(blow.Way.x, 0f, blow.Way.z) * (0.7f + 0.8f * blow.Strong); carryIn = 0f; carryLeft = 0.24f; }       // half a step back
                if (punching && !met && blow.Strong > 0.5f) { EndAct(); punching = false; clock = Roll(0.3f, 0.8f); }
                return;
            }
            Answer(from);
        }
        IFighter revenge;

        /// <summary>Somebody has hit them out of nowhere: back, away, or hands over the head.</summary>
        void Answer(IFighter from)
        {
            if (from == null) { Stroll(); return; }
            float nerve = Brave * 0.65f + Hot * 0.5f;
            if (nerve > Roll(0.3f, 0.75f)) { if (Chance(0.5f)) Says("provoke", 1.4f); Fights(from, Roll(0.1f, 0.6f)); }
            else if (Chance(0.25f)) Cowers();
            else { Flees(from.Place); Says("scared", 1.4f); }
        }

        // ---------------------------------------------------------------- down and dead

        float downFor;

        void Falls(Vector3 way)
        {
            punching = ducks = false;
            goes = false;
            Does = Doing.Down;
            feet.enabled = false;
            turn = Mathf.Atan2(-way.x, -way.z) * Mathf.Rad2Deg;
            Act("fall_back", null, looks: false, fade: 0.1f, hold: true, quick: 1.15f);
            clock = downFor = (act != null ? act.Motion.Seconds : 0f) + Roll(2f, 4.5f);
            thud = false;
            waits = 7f;
            Street.Tell(Happening.Down, Place, 14f, this, this);
        }
        bool thud = true;
        float waits;

        void Lies(float seconds)
        {
            Does = Doing.Down;
            clock = downFor = seconds;
            thud = true;
            Street.Tell(Happening.Down, Place, 20f, this, this);
        }

        void StepDown()
        {
            if (act == null) { feet.enabled = true; Stroll(); return; }
            if (!thud && act.Motion.Land > 0 && act.Time > act.Motion.Land / act.Motion.Fps)
            {
                thud = true;
                BodyPlace(out var p);
                Noises.Say("knock_soft", p, 0.6f);
                Mayo.Hit(p + Vector3.up * 0.15f, Vector3.up, 0.3f);
            }
            if (clock > 0f) { if (clock < 1.2f && Chance(Time.deltaTime)) Says("down", 0.8f); return; }
            if (Acts("get_up_back")) return;        // its end is Rises
            // Somebody comes to look after them: they stay down until that one has been beside them for a moment.
            if (waits > 0f && Crowd.Comforted(this)) { waits -= Time.deltaTime; return; }
            // From where they lie: the move begins under the hips.
            Says("get_up", 0.9f);
            var lay = Mover.ShownPlace;
            transform.position = new Vector3(lay.X, Place.y, lay.Z);
            turn = Mover.ShownTurn * Mathf.Rad2Deg;
            act = null;
            Act("get_up_back", Rises, looks: false, fade: 0.45f, quick: 1.1f);
        }

        void Rises()
        {
            feet.enabled = true;
            Does = Doing.Stand;
            clock = 1.5f;
            var at = revenge;
            revenge = null;
            if (at != null && !(at is Citizen c && c == null) && !at.Out)
            {
                if (Health > 0.25f && Brave + Hot > 0.95f) Fights(at, 0.5f); else { Says("give_up", 1.2f, true); Flees(at.Place); }
            }
            else if (carHits > 0 && Hot > 0.5f) { carHits = 0; Rages(); clock = 4f; Says("provoke", 1.4f, true); }
        }

        void Dies(bool lies)
        {
            Does = Doing.Dead;
            punching = ducks = false;
            Health = 0f;
            DeadFor = 0f;
            foe = null;
            feet.enabled = false;
            if (!lies) { act = null; Act("crumple", null, looks: false, fade: 0.15f, hold: true); }
            if (lies) Crowd.Death(this, null);
            pooled = false;
        }
        bool pooled;

        void StepDead(float dt)
        {
            DeadFor += dt;
            if (!pooled && DeadFor > 1.6f)
            {
                pooled = true;
                if (Mover != null)
                {
                    Body.BonePlace(Bone.Chest, out var p, out _);
                    p.y = Ground(p + Vector3.up * 0.3f);
                    Mayo.Pool(p, 0.62f);
                }
            }
        }

        internal void Stand(float dt)
        {
            // Whoever stands looks at whom they talk to.
            if (Does == Doing.Stand && backTo != null && !(backTo is Citizen k && k == null)) Face(Place * 2f - backTo.Place, dt, 260f);
            else if (Does == Doing.Stand && facing != null && !(facing is Citizen c && c == null)) { LookAt(facing); Face(facing.Place, dt, 200f); }
            if (Does == Doing.Mourn && !goes)
            {
                look = mourned;
                Face(mourned, dt);
                // A few sobs, then up straight again, hands to the face or a shake of the head: nobody stays bent over for a quarter of a minute.
                sobs -= dt;
                if (sobs <= 0f && acting) { EndAct(); sobs = Roll(0.8f, 1.8f); }
                else if (sobs <= 0f && speed < 0.1f) { bool weeps = wept = !wept; Act(weeps ? "weep" : Chance(0.5f) ? "talk_worried" : "refuse", fade: 0.45f); sobs = weeps ? 3.4f : 2.9f; Says("sad", 0.9f); }
            }
        }
    }
}
