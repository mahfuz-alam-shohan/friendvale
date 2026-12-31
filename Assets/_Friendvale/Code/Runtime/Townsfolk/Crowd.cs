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

        public Transform Player => transform;
        public IFighter PlayerFighter { get; private set; }
        public Vector3 PlayerGoing { get; private set; }
        /// <summary>In a car, climbing or waking up: nobody to greet or bump into.</summary>
        public bool PlayerAway => !player.enabled || PlayerHealth.Current != null && PlayerHealth.Current.Waking;
        public bool PlayerMessy => messy > 0f;
        internal void Mess(float seconds) => messy = Mathf.Max(messy, seconds);

        PlayerController player;
        System.Random dice = new System.Random();
        Vector3 before;
        float messy, nextTry, quarrel = 60f, hornFor;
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
        public void Begin(int seed) => dice = new System.Random(seed);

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
            messy -= dt; quarrel -= dt; hornFor -= dt;
            if (Wheel.Horn && Wheel.Driving && hornFor <= 0f) { hornFor = 2f; Street.Tell(Happening.Horn, at, 16f); }

            for (int i = All.Count - 1; i >= 0; i--)
            {
                var c = All[i];
                c.Step(dt);
                c.Stand(dt);
                float far = Flat(c.Place - at);
                bool old = c.Does == Citizen.Doing.Dead && c.DeadFor > StreetRules.Now.liesDead;
                if (far > StreetRules.Now.gone || Fills && (c.Lost || old) && (far > 40f || !Seen(c.Place + Vector3.up)) || c.Lost && c.Place.y < -50f)
                {
                    All.RemoveAt(i);
                    Destroy(c.gameObject);
                }
            }
            if (!Fills || All.Count >= StreetRules.Now.many || (nextTry -= dt) > 0f) return;
            nextTry = 0.4f;
            Appear(at);
        }

        static float Flat(Vector3 d) => Mathf.Sqrt(d.x * d.x + d.z * d.z);

        void Appear(Vector3 at)
        {
            var rules = StreetRules.Now;
            Map.Near(at, rules.furthest, near);
            for (int tries = 0; tries < 4 && near.Count > 0; tries++)
            {
                int n = near[dice.Next(near.Count)];
                var p = Map.At[n];
                float far = Flat(p - at);
                if (far < 9f || far < rules.nearest && Seen(p + Vector3.up)) continue;
                if (far >= rules.nearest && far < 42f && Seen(p + Vector3.up)) continue;
                if (Put(p, n) != null) return;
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
            var c = Citizen.Make(this, number >= 0 ? number : dice.Next(1 << 20), p + Vector3.up * 0.02f, float.IsNaN(turn) ? dice.Next(360) : turn, dice);
            if (node >= 0) c.Node = node;
            All.Add(c);
            return c;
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

        /// <summary>Only words somebody could hear are said, and no more than two at once; a cry comes through one more.</summary>
        internal bool MaySpeak(Citizen who, bool cry)
        {
            if (Flat(who.Place - transform.position) > (cry ? 45f : 26f)) return false;
            int talking = 0;
            foreach (var c in All) if (c != who && c.Talk.Now) talking++;
            return talking < (cry ? 3 : 2);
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
