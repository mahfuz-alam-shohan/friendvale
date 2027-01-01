using System;
using System.Collections.Generic;
using Friendvale.Cars;
using Friendvale.People;
using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale.Townsfolk
{
    /// <summary>
    /// The people about in the street near the player: a handful who are always there, appear out of sight and are let go when far
    /// away. Sits on the player. Every phone has its own people; friends online don't see each other's.
    /// </summary>
    public sealed class Crowd : MonoBehaviour
    {
        public static Crowd Current { get; private set; }

        public readonly List<Citizen> All = new List<Citizen>();
        public WalkMap Map { get; private set; }
        /// <summary>Whether new people appear by themselves. Tests and pictures put them where they want them.</summary>
        public bool Fills;

        /// <summary>For tests: what has happened so far.</summary>
        public int Words, Fights, Blows, Slips, CarHits, Deaths;
        /// <summary>For tests: seconds of work all of them took in the last frame, their movement included.</summary>
        public double Took;

        public Transform Player => transform;
        public IFighter PlayerFighter { get; private set; }
        public Vector3 PlayerGoing { get; private set; }
        /// <summary>Walks against somebody or something, who stops them: that is a shove too.</summary>
        public bool PlayerPushes => player.HeldMove.sqrMagnitude > 0.12f;
        /// <summary>In a car, climbing or waking up: nobody to greet or bump into.</summary>
        public bool PlayerAway => !player.enabled || PlayerHealth.Current != null && PlayerHealth.Current.Waking;
        public bool PlayerMessy => messy > 0f;
        internal void Mess(float seconds) => messy = Mathf.Max(messy, seconds);

        PlayerController player;
        System.Random dice = new System.Random();
        Vector3 before;
        float messy, nextTry, quarrel = 60f, hornFor;
        /// <summary>The first moments in a place: the street is full already, nobody has to walk in from its end.</summary>
        float settles = 3f;
        CarBody car;
        Camera eyes;
        readonly List<int> near = new List<int>();

        void Awake()
        {
            Current = this;
            Fills = !Application.isBatchMode;
            player = GetComponent<PlayerController>();
            PlayerFighter = GetComponent<Fists>();
            before = transform.position;
        }

        void OnEnable() { Street.Heard += Hear; Ride.Changed += Rides; }
        void OnDisable() { Street.Heard -= Hear; Ride.Changed -= Rides; Rides(null); }
        void OnDestroy() { Clear(); if (Current == this) Current = null; }

        /// <summary>For tests and pictures: the same people every time.</summary>
        public void Begin(int seed) { dice = new System.Random(seed); settles = 3f; }

        public void Clear()
        {
            foreach (var c in All) if (c != null) Destroy(c.gameObject);
            All.Clear();
        }

        void Rides(CarBody now)
        {
            if (car != null) car.Hit -= Crashed;
            car = now;
            if (car != null) car.Hit += Crashed;
        }

        void Crashed(Crash c) { if (!c.Light && c.Fast > 5f) Street.Tell(Happening.Crash, c.At, 38f); }

        void Hear(Happening what, Vector3 at, float reach, IFighter by, IFighter to)
        {
            foreach (var c in All) c.Hear(what, at, reach, by, to);
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (dt <= 0f) return;
            Map ??= MapLayout.Current != null ? new WalkMap(MapLayout.Current) : null;
            if (Map == null) return;
            var at = transform.position;
            var went = (at - before) / dt;
            went.y = 0f;
            before = at;
            PlayerGoing = went.sqrMagnitude > 400f ? Vector3.zero : went;       // put somewhere, not walked
            if (went.sqrMagnitude > 400f && !Wheel.Driving) settles = 3f; else settles -= dt;
            messy -= dt; quarrel -= dt; hornFor -= dt;
            if (Wheel.Horn && Wheel.Driving && hornFor <= 0f) { hornFor = 2f; Street.Tell(Happening.Horn, at, 16f); }

            long begun = System.Diagnostics.Stopwatch.GetTimestamp();
            Room(dt);
            for (int i = All.Count - 1; i >= 0; i--)
            {
                var c = All[i];
                float far = Flat(c.Place - at);
                bool shown = InView(c.Place + Vector3.up);
                c.Unseen = shown ? 0f : c.Unseen + dt;
                // Behind the player's back and a few steps off, a walk is taken in longer steps: nobody sees it, and it costs a third.
                c.Owed += dt;
                if (shown || far < 12f || !c.Calm || (Time.frameCount + i) % 3 == 0)
                {
                    float owed = Mathf.Min(c.Owed, 0.12f);
                    c.Owed = 0f;
                    c.Step(owed);
                    c.Stand(owed);
                }
                bool old = c.Does == Citizen.Doing.Dead && c.DeadFor > StreetRules.Now.liesDead;
                // The street lives where the player goes: whoever was left behind makes room for somebody ahead.
                bool left = Fills && far > StreetRules.Now.left && c.Unseen > 4f && c.Calm && c.Body.Dressed;
                if (far > StreetRules.Now.gone || left || Fills && (c.Lost || old) && (far > 40f || !Seen(c.Place + Vector3.up)) || c.Lost && c.Place.y < -50f)
                {
                    All.RemoveAt(i);
                    Destroy(c.gameObject);
                }
            }
            Captions.Clear();
            foreach (var c in All) if (c.Talk.Words != null && Flat(c.Place - at) < 16f) Captions.Add(c.Talk.Words, c.Second);
            if (floor == null) rests -= dt;
            else if (!floor.Plays) { floor = null; rests = Mathf.Max(rests, 2f + 4f * (float)dice.NextDouble()); }
            Took = (System.Diagnostics.Stopwatch.GetTimestamp() - begun) / (double)System.Diagnostics.Stopwatch.Frequency;
            if (!Fills) return;
            Eases();
            if (All.Count >= most || (nextTry -= dt) > 0f) return;
            nextTry = settles > 0f ? 0f : All.Count < most / 2 ? 0.15f : 0.4f;
            Appear(at);
        }

        /// <summary>A phone that can't keep its pace has fewer people about, until it can; those who are there stay until they are out of sight.</summary>
        void Eases()
        {
            var rules = StreetRules.Now;
            if (most < rules.fewest) most = rules.many;
            if (!Application.isPlaying || Application.isBatchMode) return;
            pace = Mathf.Lerp(pace, Mathf.Min(Time.unscaledDeltaTime, 0.1f), 0.02f);
            if ((judged += Time.unscaledDeltaTime) < 6f) return;
            if (pace > 0.0365f && most > rules.fewest) { most--; judged = 0f; }
            else if (pace < 0.0342f && most < rules.many) { most++; judged = -14f; }
        }
        int most;
        float pace = 0.033f, judged;

        /// <summary>How many don't walk on just now: in a talk, on the phone, looking round. A street where most of them stand looks asleep.</summary>
        internal bool EnoughStand
        {
            get
            {
                int n = 0;
                foreach (var c in All) if (c.Does != Citizen.Doing.Walk) n++;
                return n * 3 > All.Count && All.Count > 4;
            }
        }

        /// <summary>Nobody stands in somebody else: two who stand too near part, and whoever stands makes room for one who lies there.</summary>
        void Room(float dt)
        {
            for (int i = 0; i < All.Count; i++)
                for (int j = i + 1; j < All.Count; j++)
                {
                    Citizen a = All[i], b = All[j];
                    if (a.Out && b.Out || (a.Place - b.Place).sqrMagnitude > 9f) continue;
                    if (a.Out || b.Out)
                    {
                        if (b.Out) (a, b) = (b, a);
                        a.Lying(out var head, out var foot);
                        var along = foot - head;
                        along.y = 0f;
                        var from = b.Place - head;
                        from.y = 0f;
                        var off = from - along * Mathf.Clamp01(Vector3.Dot(from, along) / Mathf.Max(0.01f, along.sqrMagnitude));
                        Part(b, off, 0.46f, along, dt, 1f);
                    }
                    else
                    {
                        var off = b.Place - a.Place;
                        off.y = 0f;
                        var side = new Vector3(off.z + 0.01f, 0f, -off.x);
                        Part(b, off, 0.6f, side, dt, 0.5f);
                        Part(a, -off, 0.6f, -side, dt, 0.5f);
                    }
                }
        }

        static void Part(Citizen who, Vector3 off, float room, Vector3 side, float dt, float share)
        {
            float far = off.magnitude;
            if (far >= room) return;
            var way = far > 0.02f ? off / far : new Vector3(side.z, 0f, -side.x).normalized;
            who.Aside(way * (Mathf.Min((room - far) * 6f, 1.3f) * share * dt));
        }

        /// <summary>A number for somebody new who isn't dressed like anybody here and, if it can be, has another face.</summary>
        public int Unlike(string sex = null)
        {
            int best = 0, least = int.MaxValue;
            var mine = PlayerBody.Current != null ? PlayerBody.Current.Person : null;
            for (int tries = 0; tries < 14; tries++)
            {
                int n = dice.Next(1 << 20);
                var look = Wardrobe.Catalog.FromNumber(n);
                if (sex != null && look.Sex != sex) continue;
                // Nor like the player: meeting oneself in the street looks like a mistake.
                int same = mine != null && mine.Outfit != null ? Same(mine.Look, look) : 0;
                foreach (var o in All) same += Same(o.Body.Look, look);
                if (same >= least) continue;
                least = same;
                best = n;
                if (same == 0) break;
            }
            return best;
        }

        static int Same(Look a, Look b) => (a.Top == b.Top ? 3 : 0) + (a.Head == b.Head ? 2 : 0) + (a.Bottom == b.Bottom ? 1 : 0);

        static float Flat(Vector3 d) => Mathf.Sqrt(d.x * d.x + d.z * d.z);

        void Appear(Vector3 at)
        {
            var rules = StreetRules.Now;
            Map.Near(at, rules.furthest, near);
            var ahead = eyes != null ? eyes.transform.forward : transform.forward;
            ahead.y = 0f;
            ahead.Normalize();
            for (int tries = 0; tries < 16 && near.Count > 0; tries++)
            {
                int n = near[dice.Next(near.Count)];
                var p = Map.At[n];
                float far = Flat(p - at);
                // Most of them where the player looks or goes; behind, only as far as they may stay.
                bool behind = Vector3.Dot(p - at, ahead) < far * 0.2f;
                if (behind && (tries < 10 && settles <= 0f || far > rules.left - 4f)) continue;
                // And in the street the player walks along, on this pavement before the one over the road: who walks behind the houses fills nothing.
                float aside = Mathf.Abs(Vector3.Dot(p - at, new Vector3(ahead.z, 0f, -ahead.x)));
                if (tries < 12 && aside > (tries < 6 ? 6f : 16f)) continue;
                if (far < 9f || settles <= 0f && far < 40f && Seen(p + Vector3.up)) continue;
                var c = Put(p, n);
                if (c == null) continue;
                if (dice.NextDouble() < 0.6) c.Comes(at);
                return;
            }
        }

        /// <summary>Puts somebody at a place, on whatever ground is there. Null when it isn't loaded yet or taken.</summary>
        public Citizen Put(Vector3 p, int node = -1, int number = -1, float turn = float.NaN)
        {
            float land = MapLayout.HeightAt(p.x, p.z);
            if (!Physics.Raycast(new Vector3(p.x, land + 2.5f, p.z), Vector3.down, out var hit, 5f, CarBody.Ground, QueryTriggerInteraction.Ignore)) return null;
            p = hit.point;
            if (Physics.CheckCapsule(p + Vector3.up * 0.45f, p + Vector3.up * 1.45f, 0.3f, ~0, QueryTriggerInteraction.Ignore)) return null;
            foreach (var o in All) if (Flat(o.Place - p) < (number < 0 ? 4f : 0.5f)) return null;
            var c = Citizen.Make(this, number >= 0 ? number : Unlike(), p + Vector3.up * 0.02f, float.IsNaN(turn) ? dice.Next(360) : turn, dice);
            if (node >= 0) c.Node = node;
            All.Add(c);
            return c;
        }

        /// <summary>In the picture or just beside it, whatever stands in front.</summary>
        bool InView(Vector3 p)
        {
            if (eyes == null) return true;
            var v = eyes.WorldToViewportPoint(p);
            return v.z > -1f && (v.z < 2f || v.x > -0.15f && v.x < 1.15f && v.y > -0.3f && v.y < 1.3f);
        }

        /// <summary>In the picture, with nothing in front.</summary>
        bool Seen(Vector3 p)
        {
            if (eyes == null) eyes = player.cameraTransform != null ? player.cameraTransform.GetComponent<Camera>() : Camera.main;
            if (eyes == null) return false;
            var v = eyes.WorldToViewportPoint(p);
            if (v.z < 0f || v.x < -0.08f || v.x > 1.08f || v.y < -0.15f || v.y > 1.15f) return false;
            return !Physics.Linecast(eyes.transform.position, p, CarBody.Ground, QueryTriggerInteraction.Ignore);
        }

        // ---------------------------------------------------------------- what the people ask

        internal Citizen Nearest(Vector3 from, float reach, Func<Citizen, bool> fits)
        {
            Citizen best = null;
            foreach (var c in All)
            {
                float d = Flat(c.Place - from);
                if (d >= reach || Mathf.Abs(c.Place.y - from.y) > 1.5f || !fits(c)) continue;
                reach = d; best = c;
            }
            return best;
        }

        /// <summary>Nobody, the player included, is that near to them.</summary>
        internal bool Clear(Citizen who, float round)
        {
            if (Flat(transform.position - who.Place) < 1f) return false;
            foreach (var o in All) if (o != who && Flat(o.Place - who.Place) < round) return false;
            return true;
        }

        /// <summary>How many look after somebody.</summary>
        internal int Helpers(Citizen patient)
        {
            int n = 0;
            foreach (var o in All) if (o.Tends(patient)) n++;
            return n;
        }

        /// <summary>Somebody is on their way to one who lies there, or has only just knelt down beside them.</summary>
        internal bool Comforted(Citizen patient)
        {
            foreach (var o in All) if (o.Tends(patient) && o.Knelt < 2.5f && Flat(o.Place - patient.Place) < 9f) return true;
            return false;
        }

        /// <summary>Somebody else kneels on that side of one who lies there.</summary>
        internal bool Kneels(Citizen patient, Vector3 middle, Vector3 side, Citizen but)
        {
            foreach (var o in All) if (o != but && o.KneelsAt(patient) && Vector3.Dot(o.Place - middle, side) > 0f) return true;
            return false;
        }

        // One talk is heard at a time: the pair that has the floor. The others go on without a sound until it is theirs.
        Citizen floor;
        float rests;
        readonly Dictionary<string, float> told = new Dictionary<string, float>();

        /// <summary>A talk for these two, or a call for one, that wasn't heard lately, when nobody else is talking. Null: not now.</summary>
        internal Dialogue Floor(Citizen who, Citizen with, out bool turned)
        {
            turned = false;
            if (floor == who) floor = null;
            if (floor != null || rests > 0f || Flat(who.Place - transform.position) > 18f) return null;
            foreach (var c in All) if (c.Talk.Now) return null;
            var from = Dialogue.All(Language.Now);
            if (from.Count == 0) return null;
            int start = dice.Next(from.Count);
            for (int i = 0; i < from.Count; i++)
            {
                var d = from[(start + i) % from.Count];
                if (told.TryGetValue(d.Name, out float when) && Time.time - when < 600f) continue;
                if (with == null ? !d.Call || d.VoiceA[0] != who.Voice[0] : !d.Fits(who.Voice, with.Voice, out turned)) continue;
                told[d.Name] = Time.time;
                floor = who;
                return d;
            }
            return null;
        }
        /// <summary>For films and tests: everything may be told again, at once.</summary>
        public void Afresh() { told.Clear(); floor = null; rests = 0f; }

        /// <summary>He swears at the player: a talk near him breaks off, and no new one starts for a while. Two voices at once are only noise.</summary>
        internal void Interrupts(Citizen who)
        {
            if (floor != null && floor != who && floor.Plays && Flat(floor.Place - who.Place) < 16f) floor.Breaks(who);
            rests = Mathf.Max(rests, 9f);
        }

        /// <summary>Only words somebody could hear are said, one at a time, and none into a talk that is heard; a cry comes through.</summary>
        internal bool MaySpeak(Citizen who, bool cry)
        {
            if (Flat(who.Place - transform.position) > (cry ? 45f : 26f)) return false;
            if (!cry && floor != null && floor.Plays) return false;
            int talking = 0;
            foreach (var c in All) if (c != who && c.Talk.Now) talking++;
            return talking < (cry ? 2 : 1);
        }

        internal bool MayQuarrel => quarrel <= 0f;
        internal void Quarrelled() => quarrel = 150f + 200f * (float)dice.NextDouble();

        internal void Death(Citizen who, IFighter by)
        {
            Deaths++;
            Street.Tell(Happening.Death, who.Place, 26f, who, by);
        }
    }
}
