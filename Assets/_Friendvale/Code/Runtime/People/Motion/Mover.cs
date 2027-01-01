using System;

namespace Friendvale.People
{
    /// <summary>What the body is doing in the game this frame. The movement is drawn from this alone, so the player, friends and townspeople all move the same way.</summary>
    public struct MoveInput
    {
        /// <summary>The spot on the ground the body stands on (the bottom of its capsule).</summary>
        public Vec Place;
        /// <summary>Which way it faces, in radians: 0 along z, growing towards x.</summary>
        public float Turn;
        public bool OnGround;
        /// <summary>Metres a second upwards.</summary>
        public float Rise;
        /// <summary>True from the moment it should sit down. The seat is behind it (Mover.SeatBehind) and about 0.45 m high.</summary>
        public bool Sitting;
        /// <summary>Low, knees bent: under something, or quiet.</summary>
        public bool Crouching;
        /// <summary>On something narrow: arms out.</summary>
        public bool Balancing;
        /// <summary>On a ladder: Place is the foot of the ladder's middle, Turn faces it, and this is how high (m) the feet are. Below 0: not on one.</summary>
        public float? Ladder;
        /// <summary>Something to look at, or null to look where it goes.</summary>
        public Vec? LookAt;
    }

    /// <summary>Tells how high the ground is under a foot.</summary>
    public interface IGround
    {
        bool Under(float x, float y, float z, out float height, out Vec up);
    }

    /// <summary>A one-off move for a story scene: who plays what, where, and from when.</summary>
    public sealed class StoryMove
    {
        public Motion Motion;
        /// <summary>Where the move starts and which way it faces. Two people who share a move get the same place and time.</summary>
        public Vec Place;
        public float Turn;
        /// <summary>Seconds into the move. The scene sets it, so everything in a scene runs on one clock.</summary>
        public float Time;
        public float Speed = 1f;
        /// <summary>True: Step moves Time on by itself. False: the scene sets Time.</summary>
        public bool RunsByItself = true;
        /// <summary>Stay in the last pose until stopped.</summary>
        public bool Hold;
        public float FadeIn = 0.3f, FadeOut = 0.35f;
        /// <summary>The body in the game moves by itself and the move only shows on it (a roll that a wall can stop).</summary>
        public bool OnTheBody;
        /// <summary>Head and eyes follow LookAt during the move: somebody who talks or fights keeps an eye on the other.</summary>
        public bool Looks;
        /// <summary>Stands and talks: when the body is carried a step, the feet follow one after the other instead of trailing.</summary>
        public bool Stands;
        /// <summary>For climbs: how high this edge is. The recorded move is fitted to it.</summary>
        public float Height;
        /// <summary>Turned by so much while it runs, and back at its end: a recorded punch goes past the way the hips face, this brings it straight ahead.</summary>
        public float Aim;
    }

    /// <summary>
    /// Makes a body walk, run, turn, jump, sit and stand. It picks and mixes recorded movements from how the body really moves,
    /// keeps a foot still from the moment it touches the ground until it lifts, fits the feet to slopes and steps, and leans into turns.
    /// Plain C#: tested and filmed without Unity (tools/people/film).
    /// </summary>
    public sealed class Mover
    {
        /// <summary>How far behind the standing spot the hips end up on a seat.</summary>
        public const float SeatBehind = 0.46f;

        enum Mode { Ground, Turning, Ready, Air, SitDown, Sit, StandUp, Story, Ladder }

        struct Foot
        {
            public bool Down, Stepping;
            public float X, Z, Yaw;        // how far the shown foot is from where the recording has it
            public Vec LastToe, LastAnkle; // where the recording had it last frame, in the world
            public float LastYaw, StepTime, Lift, Fit;
            public Vec Up;
            public Vec Target;
            public Turn Spin;
        }

        public readonly Skeleton Skeleton;
        public readonly MotionSet Motions;
        public IGround Ground;

        /// <summary>World turn of every bone. With At, this is all a renderer needs.</summary>
        public readonly Turn[] World = new Turn[Bone.Count];
        /// <summary>Joint of every bone, measured from ShownPlace, not turned.</summary>
        public readonly Vec[] At = new Vec[Bone.Count];
        public Vec ShownPlace;
        public float ShownTurn;

        /// <summary>0 = open hand, 1 = closed round something.</summary>
        public float GripLeft, GripRight;
        /// <summary>Extra turns on top of the movement, for story faces: jaw down 0..1, eyes closed 0..1.</summary>
        public float JawOpen, EyesClosed;
        /// <summary>False for people far away: no feet fitting, no blinking.</summary>
        public bool Fine = true;

        public bool Seated => mode == Mode.Sit;
        /// <summary>How fast (metres a second, straight ahead) a roll or landing carries the body now. For whoever moves the body.</summary>
        public bool Carried(out float speed)
        {
            speed = 0f;
            if (mode != Mode.Story || !Story.OnTheBody) return false;
            var m = Story.Motion;
            m.Root(Story.Time, out _, out float a, out _);
            m.Root(Story.Time + 0.05f, out _, out float b, out _);
            speed = Math.Max(0f, b - a) / 0.05f * Story.Speed;
            return true;
        }

        /// <summary>Climbs onto an edge `height` above the ground. `edge` is the point on the edge (its height isn't used), `turn` faces it.</summary>
        public void ClimbOnto(Vec edge, float turn, float height, float ground)
        {
            var m = Motions.Climb;
            var ahead = Turn.AboutUp(turn) * new Vec(0f, 0f, m.Edge);
            Play(new StoryMove { Motion = m, Place = new Vec(edge.X - ahead.X, ground, edge.Z - ahead.Z), Turn = turn, Height = height, Speed = Bend.Clamp(2.1f - 0.35f * height, 1.35f, 2f), FadeIn = 0.28f, FadeOut = 0.4f });
        }

        public bool Busy => mode == Mode.Story || mode == Mode.SitDown || mode == Mode.StandUp;
        public StoryMove Story { get; private set; }
        /// <summary>Where the stride is, 0..1: the left foot lands just after 0, the right just after a half. For footstep sounds.</summary>
        public float Phase => phase;
        public float Speed => gait;

        readonly Pose pose = new Pose(), other = new Pose(), shown = new Pose();
        readonly Turn[] offTurns = new Turn[Bone.Count];
        Vec offHips;
        float offTime, offLength;
        bool startFade, begun;

        Mode mode = Mode.Ground;
        MoveInput last;
        Vec velocity;
        float gait, walking, phase, turnRate, leanSide, leanFront;
        float idleTime, stillTime, fidgetIn = 7f, fidgetTime, fidgetMix, leaving, swinging;
        int fidget = -1, lastFidget;
        bool arrived;
        const float FidgetFade = 1.1f;
        float modeTime, riseStart = 4f, impact, landTime = 9f, landShare, dip, hipDrop;
        bool leaping, footTurn;
        readonly float ownStride;
        readonly bool mirrored;
        Motion turning, landing;
        float turnFrom, turnScale;
        readonly Gaze gaze;
        /// <summary>What the face shows; `Mood` is how somebody feels: -1 angry, 0 as it comes, 1 glad.</summary>
        public Face Face => gaze.Face;
        public float Mood { get => gaze.Mood; set => gaze.Mood = value; }
        /// <summary>How somebody stands about just now (Motion.Stance).</summary>
        public int Stance => fidget < 0 ? 0 : Motions.Fidgets[fidget].Stance;
        /// <summary>Whether somebody close by stands about like that already: three in a row with their hands on their hips look like a drill.</summary>
        public Func<int, bool> Taken;
        uint dice;
        readonly Foot[] feet = new Foot[2];

        public Mover(Skeleton skeleton, MotionSet motions, uint seed = 1)
        {
            Skeleton = skeleton;
            Motions = motions;
            dice = seed * 2654435761u + 1u;
            gaze = new Gaze(seed);
            idleTime = Chance() * motions.Idle.Seconds;
            fidgetIn = 0.8f + Chance() * 4f;
            lastFidget = Math.Min(motions.Fidgets.Length - 1, (int)(Chance() * motions.Fidgets.Length));
            // One leans on the left leg, the next on the right, and most are in the middle of something when they are first seen.
            mirrored = Chance() < 0.5f;
            if (Chance() < 0.7f)
            {
                fidget = lastFidget;
                fidgetTime = FidgetFade + Chance() * Math.Max(0f, motions.Fidgets[fidget].Seconds - 2f * FidgetFade);
                fidgetMix = 1f;
            }
            // Everybody has a rhythm of their own, so a group never walks in step.
            footTurn = Chance() < 0.5f;
            ownStride = 0.95f + Chance() * 0.1f;
            for (int i = 0; i < 2; i++) { feet[i].Up = new Vec(0, 1, 0); feet[i].Spin = Friendvale.People.Turn.None; }
        }

        float Chance()
        {
            dice ^= dice << 13; dice ^= dice >> 17; dice ^= dice << 5;
            return (dice & 0xFFFFFF) / 16777216f;
        }

        /// <summary>Puts the body somewhere at once, standing still.</summary>
        public void Reset(in MoveInput now)
        {
            last = now;
            ShownPlace = now.Place;
            ShownTurn = now.Turn;
            velocity = default;
            gait = walking = turnRate = leanSide = leanFront = dip = hipDrop = 0f;
            landTime = 9f;
            mode = now.Sitting ? Mode.Sit : Mode.Ground;
            begun = false;
            arrived = true;
            offLength = 0f;
            for (int i = 0; i < 2; i++) { feet[i].X = feet[i].Z = feet[i].Yaw = feet[i].Fit = 0f; feet[i].Stepping = false; }
        }

        /// <summary>The small crouch before a standing jump. Call it when the button is pressed; leave the ground when it is over.</summary>
        public void GetReady(float seconds = ReadyTime)
        {
            if (mode != Mode.Ground && mode != Mode.Turning) return;
            mode = Mode.Ready;
            modeTime = 0f;
            readyLength = Math.Max(0.03f, seconds);
            Fade(0.08f);
        }
        float readyLength = ReadyTime;
        /// <summary>From the tap to the feet leaving the ground, standing and running. The knees start to bend in the first frame.</summary>
        public const float ReadyTime = 0.18f, ReadyTimeRunning = 0.04f;

        public void Play(StoryMove move)
        {
            Story = move;
            mode = Mode.Story;
            Fade(move.FadeIn);
            // From wherever the body stands to where the move begins: the gap melts away, nobody jumps there.
            storyGap = ShownPlace - move.Place;
            storyTurn = Bend.Wrap(ShownTurn - move.Turn - move.Aim);
            if (storyGap.Length > 1.5f) { storyGap = default; storyTurn = 0f; }
            storyFor = 0f;
        }

        /// <summary>Ends a story move and goes back to normal play from wherever it brought the body (ShownPlace, ShownTurn).</summary>
        public void StopStory()
        {
            if (mode != Mode.Story) return;
            Fade(Story.FadeOut);
            Story = null;
            mode = Mode.Ground;
            last.Place = ShownPlace;
            last.Turn = ShownTurn;
            velocity = default;
        }

        /// <summary>From the rungs to the middle of the body, and from rung to rung.</summary>
        public const float LadderReach = 0.37f, Rung = 0.30f;
        float rungs;

        /// <summary>How much of ShownTurn is only the aim of a punch (StoryMove.Aim).</summary>
        public float Aimed { get; private set; }

        Vec storyGap;
        float storyTurn, storyFor;

        void Fade(float seconds)
        {
            startFade = true;
            offLength = seconds;
        }

        public void Step(float dt, in MoveInput now)
        {
            if (dt <= 0f) return;
            if (!begun) { last = now; ShownPlace = now.Place; ShownTurn = now.Turn; }
            var gone = now.Place - last.Place;
            if (mode != Mode.Story && gone.Flat > 3f + 40f * dt) { Reset(now); gone = default; }

            // How it really moves.
            var v = new Vec(gone.X / dt, 0f, gone.Z / dt);
            float before = velocity.Flat;
            velocity = Vec.Lerp(velocity, v, Bend.Ease(dt, 0.035f));
            float speed = velocity.Flat;
            float pull = (speed - before) / dt;

            if (mode == Mode.Story && Story.OnTheBody)
            {
                ShownPlace = now.Place;
                FaceTowards(dt, now, 0f);
                Story.Time += dt * Story.Speed;
                if (Story.Time >= Story.Motion.Seconds - Story.FadeOut * 0.5f * Story.Speed) StopStory();
            }
            else if (mode == Mode.Story) StepStory(dt);
            else if (now.Ladder is float high)
            {
                if (mode != Mode.Ladder) { Go(Mode.Ladder, 0.3f); storyGap = ShownPlace - now.Place; storyFor = 0f; }
                rungs = high;
                storyFor += dt;
                // The body hangs back from the rungs.
                ShownPlace = now.Place + Turn.AboutUp(now.Turn) * new Vec(0f, high, -LadderReach) + storyGap * (1f - Bend.Smooth(storyFor / 0.35f));
                FaceTowards(dt, now, 1f);
            }
            else
            {
                if (mode == Mode.Ladder) { Go(Mode.Ground, 0.3f); climbed = true; }
                ShownPlace = now.Place;
                ChooseMode(dt, now, speed);
                FaceTowards(dt, now, speed);
            }

            StepGait(dt, speed, (float)Math.Sqrt(gone.X * gone.X + gone.Z * gone.Z));
            MakePose(dt, now);
            Lean(dt, speed, pull, now.OnGround);
            Build(dt, now);
            last = now;
            begun = true;
        }

        // ---------------------------------------------------------------- what to do

        void ChooseMode(float dt, in MoveInput now, float speed)
        {
            modeTime += dt;
            landTime += dt;
            switch (mode)
            {
                case Mode.Ground:
                case Mode.Turning:
                case Mode.Ready:
                    if (now.Sitting) { Go(Mode.SitDown, 0.25f); return; }
                    if (!now.OnGround && (now.Rise > 1f || airTime > 0.14f))
                    {
                        riseStart = Math.Max(2.5f, now.Rise > 1f ? now.Rise : 4f);
                        leaping = speed > 2.2f;
                        // The front foot of the next stride is the one that lands.
                        leapFrom = phase;
                        leapTo = (float)Math.Ceiling(phase * 2f + 0.25f) * 0.5f;
                        Go(Mode.Air, leaping ? 0.2f : mode == Mode.Ready ? 0.07f : 0.14f);
                        return;
                    }
                    airTime = now.OnGround ? 0f : airTime + dt;
                    if (mode == Mode.Ready && modeTime > readyLength + 0.12f) Go(Mode.Ground, 0.2f);
                    if (mode == Mode.Ground && speed < 0.1f && now.OnGround && stillTime > 0.12f)
                    {
                        float d = Bend.Wrap(now.Turn - ShownTurn);
                        if (Math.Abs(d) > 0.95f)
                        {
                            turning = Motions[(d < 0f ? "turn_left_" : "turn_right_") + (Math.Abs(d) > 2.2f ? "180" : "90")];
                            turning.Root(turning.Seconds, out _, out _, out float whole);
                            turnScale = d / whole;
                            turnFrom = ShownTurn;
                            Go(Mode.Turning, 0.18f);
                        }
                    }
                    else if (mode == Mode.Turning && (speed > 0.25f || modeTime * TurnSpeed >= turning.Seconds)) Go(Mode.Ground, 0.25f);
                    break;
                case Mode.Air:
                    if (now.OnGround)
                    {
                        impact = Bend.Clamp01(-Math.Min(last.Rise, 0f) / 6f);
                        if (last.Rise < -6.6f)
                        {
                            // From high up: roll on when moving, else go deep into the knees.
                            bool rolls = speed > 2f || last.Rise < -9f;
                            var hard = rolls ? Motions.Roll : Motions.LandHard;
                            airTime = 0f;
                            Play(new StoryMove { Motion = hard, OnTheBody = true, Time = rolls ? 0f : hard.Land / hard.Fps, Speed = rolls ? 1.25f : 1.5f, FadeIn = 0.1f, FadeOut = 0.35f });
                            return;
                        }
                        landing = leaping ? Motions.Leap : Motions.Jump;
                        landTime = 0f;
                        landShare = speed > 1f ? 0.25f + 0.3f * impact : 0.45f + 0.5f * impact;
                        if (leaping) { phase = leapTo + 0.03f; phase -= (float)Math.Floor(phase); landShare *= 0.55f; }
                        else if (speed > 1f) phase = 0.02f + (Forward(landing) == 0 ? 0f : 0.5f);
                        Go(Mode.Ground, leaping ? 0.16f : 0.09f);
                        airTime = 0f;
                    }
                    break;
                case Mode.SitDown:
                    if (!now.Sitting) Go(Mode.StandUp, 0.3f);
                    else if (modeTime >= Motions.SitDown.Seconds) Go(Mode.Sit, 0.3f);
                    break;
                case Mode.Sit:
                    if (!now.Sitting) Go(Mode.StandUp, 0.25f);
                    break;
                case Mode.StandUp:
                    if (now.Sitting) Go(Mode.SitDown, 0.3f);
                    else if (modeTime >= Motions.StandUp.Seconds || speed > 0.6f) Go(Mode.Ground, 0.25f);
                    break;
            }
        }
        float airTime, crouch, balance;
        const float TurnSpeed = 1.45f;

        void Go(Mode next, float fade)
        {
            mode = next;
            modeTime = 0f;
            Fade(fade);
        }

        /// <summary>Which foot is in front when a jump touches down.</summary>
        int Forward(Motion m)
        {
            m.Sample(m.Land / m.Fps, other);
            float l = (other.Local[Bone.Hips] * other.Local[Bone.ThighL] * new Vec(0, -1, 0)).Z, r = (other.Local[Bone.Hips] * other.Local[Bone.ThighR] * new Vec(0, -1, 0)).Z;
            return l > r ? 0 : 1;
        }

        void FaceTowards(float dt, in MoveInput now, float speed)
        {
            float before = ShownTurn;
            if (mode == Mode.Turning)
            {
                turning.Root(modeTime * TurnSpeed, out _, out _, out float t);
                ShownTurn = turnFrom + t * turnScale;
            }
            else
            {
                float d = Bend.Wrap(now.Turn - ShownTurn), step = d * Bend.Ease(dt, speed > 0.3f ? 0.03f : 0.09f);
                float most = 14f * dt;
                ShownTurn += Bend.Clamp(step, -most, most);
            }
            ShownTurn = Bend.Wrap(ShownTurn);
            turnRate = Bend.Lerp(turnRate, Bend.Wrap(ShownTurn - before) / dt, Bend.Ease(dt, 0.05f));
        }

        void StepStory(float dt)
        {
            var s = Story;
            if (s.RunsByItself) s.Time += dt * s.Speed;
            s.Motion.Root(s.Time, out float x, out float z, out float t);
            Aimed = s.Aim == 0f ? 0f : s.Aim * Bend.Smooth((s.Motion.Seconds - s.Time) / 0.35f);
            var carried = Turn.AboutUp(s.Turn + Aimed) * new Vec(x, 0f, z);
            if (s.Motion.Top > 0f) carried.Y = s.Motion.LiftAt(s.Time) * (s.Height > 0f ? s.Height / s.Motion.Top : 1f);
            storyFor += dt;
            float left = s.FadeIn > 0f ? 1f - Bend.Smooth(storyFor / Math.Max(s.FadeIn, 0.25f)) : 0f;
            ShownPlace = s.Place + carried + storyGap * left;
            ShownTurn = Bend.Wrap(s.Turn + Aimed + t + storyTurn * left);
            if (!s.Hold && !s.Motion.Loop && s.Time >= s.Motion.Seconds) StopStory();
        }

        // ---------------------------------------------------------------- the stride

        void StepGait(float dt, float speed, float gone)
        {
            var g = Motions.Gaits;
            bool moves = mode == Mode.Ground && speed > 0.09f;
            if (moves && walking < 0.02f && stillTime > 0.2f)
            {
                // From standing: start with one foot already passing the other, and take turns which one.
                phase = footTurn ? 0.16f : 0.66f;
                footTurn = !footTurn;
                gait = speed;
            }
            crouch = Bend.Clamp01(crouch + (last.Crouching ? dt : -dt) / 0.28f);
            balance = Bend.Clamp01(balance + (last.Balancing ? dt : -dt) / 0.45f);
            stillTime = speed < 0.09f ? stillTime + dt : 0f;
            // The kind of stride follows the speed, but never so fast that arms jump from a walk to a run. The feet still keep up, only the rhythm changes for a moment.
            gait += Bend.Clamp((speed - gait) * Bend.Ease(dt, 0.05f), -7f * dt, 6f * dt);
            float want = !moves ? 0f : Bend.Clamp(speed / g[0].Travel * 1.15f, 0.4f, 1f);
            walking = Bend.Lerp(walking, want, Bend.Ease(dt, want > walking ? 0.05f : 0.09f));
            if (walking < 0.003f) walking = 0f;

            WalkOrRun(dt, speed);
            PickGait(out int i, out float w, out int j, out float u, out float share);
            // Shorter steps on a slope, up and down.
            float stride = ownStride * (1f - 0.38f * Math.Min(0.7f, Math.Abs(Climb))) * Bend.Lerp(Bend.Lerp(g[i].Stride, g[i + 1].Stride, w), Bend.Lerp(g[j].Stride, g[j + 1].Stride, u), share) * Bend.Lerp(0.5f, 1f, walking);
            if (crouch > 0f) stride = Bend.Lerp(stride, Motions.CrouchWalk.Stride * Bend.Lerp(0.5f, 1f, walking), Bend.Smooth(crouch));
            if (gait > g[g.Length - 1].Travel) stride *= Math.Min(1.25f, gait / g[g.Length - 1].Travel);
            if (mode == Mode.Ground || mode == Mode.Ready) phase += gone / Math.Max(0.3f, stride);
            if (mode != Mode.Air) phase -= (float)Math.Floor(phase);

            idleTime += dt;
            if (mode == Mode.Ground && walking < 0.05f)
            {
                fidgetIn -= dt;
                if (fidget < 0 && fidgetIn <= 0f)
                {
                    fidget = Another();
                    fidgetTime = 0f;
                }
                else if (arrived && fidget >= 0 && Free(fidget) == false)
                {
                    fidget = Another();
                    fidgetTime = Bend.Lerp(FidgetFade, Motions.Fidgets[fidget].Seconds - FidgetFade, Chance());
                }
                arrived = false;
            }
            // The legs set off at once, the arms join in over the first step.
            swinging = walking <= 0f ? 0f : Bend.Clamp01(swinging + Math.Max(-dt / 0.2f, Math.Min(dt / 0.42f, walking - swinging)));
            // Whoever walks off lets go of it from where it is: skipping to its end would make the hands snap.
            if (fidget >= 0 && (leaving > 0f || mode != Mode.Ground || walking >= 0.05f)) leaving += dt / 0.45f;
            if (fidget >= 0)
            {
                fidgetTime += dt;
                float left = Motions.Fidgets[fidget].Seconds - fidgetTime;
                fidgetMix = Bend.Smooth(Math.Min(fidgetTime, left) / FidgetFade) * Bend.Smooth(1f - leaving);
                if (left <= 0f || leaving >= 1f) { fidget = -1; fidgetMix = leaving = 0f; fidgetIn = 1.5f + Chance() * 5f; }
            }
        }

        bool Free(int which) => Taken == null || Motions.Fidgets[which].Stance == 0 || !Taken(Motions.Fidgets[which].Stance);

        /// <summary>Something else than last time, and than what those close by are doing. Some let their hands hang, so there is always one.</summary>
        int Another()
        {
            int all = Motions.Fidgets.Length, next = Math.Min(all - 2, (int)(Chance() * (all - 1)));
            if (next >= lastFidget) next++;
            for (int i = 0; i < all && (next == lastFidget || !Free(next)); i++) next = (next + 1) % all;
            return lastFidget = next;
        }

        /// <summary>Which walk and which run fit the speed, and how much of it is running (0 or 1, except for the moment it changes over).</summary>
        void PickGait(out int i, out float w, out int j, out float v, out float share)
        {
            var g = Motions.Gaits;
            i = gait > g[1].Travel ? 1 : 0;
            w = Bend.Clamp01((gait - g[i].Travel) / (g[i + 1].Travel - g[i].Travel));
            j = gait > g[4].Travel ? 4 : 3;
            v = Bend.Clamp01((gait - g[j].Travel) / (g[j + 1].Travel - g[j].Travel));
            share = Bend.Smooth(running);
        }

        /// <summary>A person breaks into a run at one speed and back into a walk at a slightly lower one; half walking and half running looks wrong, so it is always on its way to one of them.</summary>
        void WalkOrRun(float dt, float speed)
        {
            var g = Motions.Gaits;
            float middle = (g[2].Travel + g[3].Travel) * 0.5f;
            if (runs ? speed < middle - 0.12f : speed > middle + 0.12f) runs = !runs;
            float step = dt / 0.32f;
            running = walking < 0.02f ? (runs ? 1f : 0f) : Bend.Clamp01(running + (runs ? step : -step));
        }
        bool runs;
        float running;

        // ---------------------------------------------------------------- the pose

        void MakePose(float dt, in MoveInput now)
        {
            switch (mode)
            {
                case Mode.Story: Story.Motion.Sample(Story.Time, pose); break;
                case Mode.Turning: turning.Sample(modeTime * TurnSpeed, pose); break;
                case Mode.SitDown: Motions.SitDown.Sample(modeTime, pose); break;
                case Mode.Sit: Motions.Sit.Sample(idleTime, pose); break;
                case Mode.StandUp: Motions.StandUp.Sample(modeTime, pose); break;
                case Mode.Ladder: Motions.Ladder.Sample(rungs / (2f * Rung) * Motions.Ladder.Seconds, pose); break;
                case Mode.Air:
                {
                    if (leaping) { Leap(now); break; }
                    var m = Motions.Jump;
                    float u = now.Rise > 0f ? Bend.Clamp01(1f - now.Rise / riseStart) : Bend.Clamp01(-now.Rise / riseStart);
                    float frame = now.Rise > 0f ? Bend.Lerp(m.Off + 0.5f, m.Apex, u) : Bend.Lerp(m.Apex, m.Land - 0.5f, u);
                    m.Sample(frame / m.Fps, pose);
                    break;
                }
                default:
                {
                    Motions.Idle.Sample(idleTime, pose);
                    if (fidget >= 0) { Motions.Fidgets[fidget].Sample(fidgetTime, other); pose.MixIn(other, fidgetMix); }
                    if (mirrored) pose.Mirror();
                    if (walking > 0f)
                    {
                        PickGait(out int i, out float w, out int j, out float u, out float share);
                        var g = Motions.Gaits;
                        if (share < 1f)
                        {
                            g[i].Sample(phase * g[i].Seconds, walk);
                            if (w > 0f) { g[i + 1].Sample(phase * g[i + 1].Seconds, other); walk.MixIn(other, w); }
                        }
                        if (share > 0f)
                        {
                            var to = share < 1f ? run : walk;
                            g[j].Sample(phase * g[j].Seconds, to);
                            if (u > 0f) { g[j + 1].Sample(phase * g[j + 1].Seconds, other); to.MixIn(other, u); }
                            if (share < 1f) walk.MixIn(run, share);
                        }
                        pose.MixIn(walk, walking, Bend.Smooth(swinging));
                    }
                    if (crouch > 0f)
                    {
                        Motions.Crouch.Sample(idleTime, run);
                        if (walking > 0f) { Motions.CrouchWalk.Sample(phase * Motions.CrouchWalk.Seconds, other); run.MixIn(other, walking); }
                        run.Local[Bone.Spine] = Turn.About(new Vec(1, 0, 0), -0.16f) * run.Local[Bone.Spine];
                        run.Local[Bone.Chest] = Turn.About(new Vec(1, 0, 0), -0.10f) * run.Local[Bone.Chest];
                        pose.MixIn(run, Bend.Smooth(crouch));
                    }
                    if (balance > 0f)
                    {
                        Motions.Balance.Sample(idleTime, other);
                        pose.MixIn(other, 0f, 0.85f * Bend.Smooth(balance));
                    }
                    if (mode == Mode.Ready)
                    {
                        // Down into the knees, then up through them.
                        float u = Bend.Clamp01(modeTime / readyLength);
                        Motions.Jump.Sample(Bend.Clamp01((u - 0.3f) / 0.7f) * Motions.Jump.Off / Motions.Jump.Fps, other);
                        pose.MixIn(other, 0.62f * Bend.Smooth(u / 0.5f) * (1f - walking));
                    }
                    if (landTime < 1f && landing != null)
                    {
                        float at = landing.Land / landing.Fps + landTime, end = landing.Seconds;
                        float share = landShare * (1f - Bend.Smooth((landTime - 0.08f) / (landShare > 0.44f ? 0.55f : 0.22f)));
                        if (share > 0f) { landing.Sample(Math.Min(at, end), other); pose.MixIn(other, share); }
                    }
                    break;
                }
            }

            // Between two different moves: start from the pose that was showing and let the difference melt away.
            if (startFade && begun)
            {
                startFade = false;
                offTime = 0f;
                for (int i = 0; i < Bone.Count; i++) offTurns[i] = (shown.Local[i] * pose.Local[i].Back).Unit;
                offHips = shown.Hips - pose.Hips;
            }
            startFade = false;
            if (offLength > 0f)
            {
                offTime += dt;
                float k = 1f - Bend.Smooth(offTime / offLength);
                if (k <= 0f) offLength = 0f;
                else
                {
                    for (int i = 0; i < Bone.Count; i++) pose.Local[i] = Turn.Mix(Friendvale.People.Turn.None, offTurns[i], k) * pose.Local[i];
                    pose.Hips = pose.Hips + offHips * k;
                }
            }
            shown.CopyFrom(pose);
        }
        readonly Pose walk = new Pose(), run = new Pose();

        /// <summary>
        /// A jump out of a run: the stride opens up and hangs in the air until the front foot comes down and runs on.
        /// A little of a recorded leap draws the knees up; the arms keep the run's swing.
        /// </summary>
        void Leap(in MoveInput now)
        {
            float u = now.Rise > 0f ? 0.5f * Bend.Clamp01(1f - now.Rise / riseStart) : 0.5f + 0.5f * Bend.Clamp01(-now.Rise / riseStart);
            phase = leapFrom + (leapTo - leapFrom) * (1f - (1f - u) * (1f - u));
            float at = phase - (float)Math.Floor(phase);
            PickGait(out _, out _, out int j, out float v, out _);
            var g = Motions.Gaits;
            g[j].Sample(at * g[j].Seconds, pose);
            g[j + 1].Sample(at * g[j + 1].Seconds, other);
            pose.MixIn(other, v);
            var m = Motions.Leap;
            m.Sample((u < 0.5f ? Bend.Lerp(m.Off + 0.5f, m.Apex, u * 2f) : Bend.Lerp(m.Apex, m.Land - 0.5f, u * 2f - 1f)) / m.Fps, other);
            pose.MixIn(other, 0.35f * (float)Math.Sin(Math.PI * u), 0.12f);
        }
        float leapFrom, leapTo;

        /// <summary>How steep the ground is in the way the body faces: 0.3 = 30 cm up for every metre.</summary>
        public float Climb { get; private set; }

        void Lean(float dt, float speed, float pull, bool onGround)
        {
            float steep = 0f;
            if (Fine && onGround && mode != Mode.Air)
            {
                var n = feet[0].Up + feet[1].Up;
                steep = Bend.Clamp(-(n.X * (float)Math.Sin(ShownTurn) + n.Z * (float)Math.Cos(ShownTurn)) / Math.Max(0.5f, n.Y), -0.8f, 0.8f);
            }
            Climb = Bend.Lerp(Climb, steep, Bend.Ease(dt, 0.12f));
            float side = 0f, front = 0f;
            if (mode == Mode.Ground && onGround)
            {
                side = Bend.Clamp(-turnRate * speed / 9.8f * 0.55f, -0.22f, 0.22f) * Bend.Clamp01((speed - 0.8f) / 1.5f);
                front = Bend.Clamp(pull * 0.012f, -0.10f, 0.10f);
                // Uphill the chest goes forward, downhill the weight stays back; more so the faster one goes. Standing, one stands upright on any ground.
                front += Climb * (Climb > 0f ? 0.42f : 0.22f) * Bend.Clamp01(speed * 0.45f);
            }
            leanSide = Bend.Lerp(leanSide, side, Bend.Ease(dt, 0.08f));
            leanFront = Bend.Lerp(leanFront, front, Bend.Ease(dt, 0.09f));
        }

        // ---------------------------------------------------------------- bones in the world

        void Build(float dt, in MoveInput now)
        {
            var face = Turn.AboutUp(ShownTurn);
            var lean = face * (Turn.About(new Vec(0, 0, 1), leanSide) * Turn.About(new Vec(1, 0, 0), leanFront));

            Look(dt, now, face);
            float left = GripLeft, right = GripRight;
            if (mode == Mode.Ladder) left = right = 1f;
            if (left > 0f) Grip(Bone.ThumbL, left, 1f);
            if (right > 0f) Grip(Bone.ThumbR, right, -1f);
            Shake(dt);
            if (JawOpen > 0f) pose.Local[Bone.Jaw] = pose.Local[Bone.Jaw] * Turn.About(new Vec(1, 0, 0), JawOpen * 0.35f);

            var parent = Skeleton.Parent;
            var offset = Skeleton.Offset;
            World[0] = lean * pose.Local[0];
            At[0] = lean * pose.Hips;
            for (int i = 1; i < Bone.Count; i++)
            {
                int p = parent[i];
                World[i] = World[p] * pose.Local[i];
                At[i] = At[p] + World[p] * offset[i];
            }
            if (mode == Mode.Story && Story.Motion.Top > 0f) { FitClimb(); climbed = true; }
            else if (mode == Mode.Ladder) { FitLadder(); climbed = true; }
            else if (Fine)
            {
                if (climbed) { climbed = false; ForgetFeet(); }
                FitFeet(dt, now);
                if (Against) StopFists(dt);
            }
            else climbed = true;    // far away feet aren't fitted; coming nearer they begin afresh
            Lids();
        }

        void Grip(int thumb, float k, float side)
        {
            // Fingers curl towards the palm, which faces the body.
            var curl = Turn.About(new Vec(0, 0, 1), side * k * 1.15f);
            pose.Local[thumb + 1] = Turn.Mix(pose.Local[thumb + 1], curl, k);
            pose.Local[thumb + 2] = Turn.Mix(pose.Local[thumb + 2], Turn.About(new Vec(0, 0, 1), side * k * 1.5f), k);
        }

        // ---------------------------------------------------------------- a blow

        /// <summary>Somebody is fought: their hips, chest and head in the world. A fist stops at them instead of going through.</summary>
        public bool Against;
        public Vec FoeHips, FoeChest, FoeHead;

        /// <summary>The hand that hits now and how far it is drawn to what it is meant for, 0 to 1: the head, or the belly.</summary>
        public int StrikeHand = Bone.HandL;
        public float Strike;
        public bool StrikeLow;
        readonly float[] held = new float[2];

        void StopFists(float dt)
        {
            if (Strike > 0f)
            {
                var meant = (StrikeLow ? Vec.Lerp(FoeHips, FoeChest, 0.55f) : FoeHead) - ShownPlace;
                Arm(StrikeHand - 2, At[StrikeHand] + (meant - At[StrikeHand + 2]) * Strike);
            }
            for (int f = 0; f < 2; f++)
            {
                int hand = f == 0 ? Bone.HandL : Bone.HandR;
                // Along the line from the shoulder to the knuckles: the first point that lies in the other's body.
                Vec shoulder = ShownPlace + At[hand - 2], knuckles = ShownPlace + At[hand + 2], way = knuckles - shoulder;
                const int Parts = 24;
                int k = 8;
                while (k <= Parts && !InFoe(shoulder + way * ((float)k / Parts))) k++;
                // Let go a little at a time: an arm that was held back doesn't jump forward.
                held[f] = Math.Max(0f, held[f] - dt * 4f);
                if (k > Parts) { if (held[f] > 0f) Arm(hand - 2, At[hand] - way * held[f]); continue; }
                // Finer between the last point outside and the first inside.
                float low = (k - 1f) / Parts, high = (float)k / Parts;
                for (int i = 0; i < 5; i++) { float m = (low + high) * 0.5f; if (InFoe(shoulder + way * m)) high = m; else low = m; }
                held[f] = Math.Max(held[f], 1f - low);
                Arm(hand - 2, At[hand] - way * held[f]);
            }
        }

        bool InFoe(in Vec p)
        {
            var up = FoeChest - FoeHips;
            float u = Bend.Clamp01(Vec.Dot(p - FoeHips, up) / Math.Max(0.01f, Vec.Dot(up, up)));
            return (p - (FoeHips + up * u)).Length < 0.15f || (p - FoeHead).Length < 0.125f;
        }

        float bowed, bowing, tipped, tipping, twisted, twisting;     // forward, sideways, round; and how fast

        /// <summary>
        /// Something hits the upper body: it gives way and springs back, whatever else it is doing. `way` in the world, strong 0 to 1;
        /// `twist` turns the head and shoulders, 1 to the right.
        /// </summary>
        public void Jolt(Vec way, float strong, float twist = 0f)
        {
            var w = Turn.AboutUp(ShownTurn).Back * way;
            float far = Math.Max(0.001f, (float)Math.Sqrt(w.X * w.X + w.Z * w.Z));
            bowing += w.Z / far * strong * 9f;
            tipping -= w.X / far * strong * 9f;
            twisting += twist * strong * 11f;
        }

        void Shake(float dt)
        {
            if (bowed == 0f && bowing == 0f && tipped == 0f && tipping == 0f && twisted == 0f && twisting == 0f) return;
            // A loose spring: out within a tenth of a second, back in half a second, hardly beyond.
            for (float left = Math.Min(dt, 0.1f); left > 0f; left -= 0.01f)
            {
                float t = Math.Min(left, 0.01f);
                bowing += (-150f * bowed - 15f * bowing) * t; bowed += bowing * t;
                tipping += (-150f * tipped - 15f * tipping) * t; tipped += tipping * t;
                twisting += (-150f * twisted - 15f * twisting) * t; twisted += twisting * t;
            }
            if (Math.Abs(bowed) + Math.Abs(tipped) + Math.Abs(twisted) < 0.002f && Math.Abs(bowing) + Math.Abs(tipping) + Math.Abs(twisting) < 0.02f)
                bowed = bowing = tipped = tipping = twisted = twisting = 0f;
            float bow = Bend.Clamp(bowed, -0.5f, 0.5f), tip = Bend.Clamp(tipped, -0.5f, 0.5f), twist = Bend.Clamp(twisted, -0.7f, 0.7f);
            Bent(Bone.Spine, bow * 0.35f, tip * 0.35f, twist * 0.15f);
            Bent(Bone.Chest, bow * 0.35f, tip * 0.35f, twist * 0.25f);
            Bent(Bone.Neck, bow * 0.45f, tip * 0.4f, twist * 0.4f);
            Bent(Bone.Head, bow * 0.5f, tip * 0.4f, twist * 0.6f);
        }

        void Bent(int bone, float bow, float tip, float twist) =>
            pose.Local[bone] = Turn.AboutUp(twist) * (Turn.About(new Vec(1, 0, 0), bow) * Turn.About(new Vec(0, 0, 1), tip)) * pose.Local[bone];

        void Look(float dt, in MoveInput now, in Turn face)
        {
            // In a story, on a ladder or in the air the recorded movement knows best where the head goes; the eyes live all the same.
            bool free = mode == Mode.Ground || mode == Mode.Turning || mode == Mode.Sit || mode == Mode.Story && Story.Looks, looksAt = false;
            float yaw = 0f, pitch = 0f;
            if (now.LookAt is Vec target && mode != Mode.Air)
            {
                var d = face.Back * (target - ShownPlace - new Vec(0f, pose.Hips.Y + Skeleton.Rest[Bone.Head].Y - Skeleton.Rest[Bone.Hips].Y + 0.08f, 0f));
                yaw = (float)Math.Atan2(d.X, d.Z);
                pitch = Bend.Clamp(-(float)Math.Atan2(d.Y, d.Flat), -0.5f, 0.5f);
                looksAt = Math.Abs(yaw) < 1.35f;     // further round than a neck goes: let it be
            }
            float calm = !free ? 0f : gait * walking < 0.1f ? 1f : Bend.Clamp01(1.05f - gait * walking * 0.32f) * 0.75f;
            // With a hand at the face the head stays with the hand.
            float held = fidget >= 0 && Motions.Fidgets[fidget].HandAtHead ? fidgetMix : 0f;
            if (held > 0.2f) looksAt = false;
            calm *= 1f - held;
            // Where the recorded movement points the head by itself: somebody who greets turns back from there.
            var own = Turn.None;
            if (looksAt)
            {
                own = pose.Local[Bone.Hips];
                for (int i = Bone.Spine; i <= Bone.Head; i++) own = own * pose.Local[i];
            }
            var led = own * new Vec(0f, 0f, 1f);
            gaze.Turn(dt, looksAt, yaw, pitch, Bend.Clamp(turnRate * 0.10f, -0.35f, 0.35f), calm, held, (float)Math.Atan2(led.X, led.Z), -(float)Math.Atan2(led.Y, led.Flat));
            var part = Turn.AboutUp(gaze.HeadYaw * 0.5f) * Turn.About(new Vec(1, 0, 0), gaze.HeadPitch * 0.5f);
            pose.Local[Bone.Neck] = part * pose.Local[Bone.Neck];
            pose.Local[Bone.Head] = part * pose.Local[Bone.Head];
            if (!Fine) return;
            var head = pose.Local[Bone.Hips];
            for (int i = Bone.Spine; i <= Bone.Head; i++) head = head * pose.Local[i];
            var ahead = head * new Vec(0f, 0f, 1f);
            gaze.Rest(dt, looksAt, yaw, pitch, (float)Math.Atan2(ahead.X, ahead.Z), -(float)Math.Atan2(ahead.Y, ahead.Flat), EyesClosed);
            pose.Local[Bone.EyeL] = pose.Local[Bone.EyeR] = Turn.AboutUp(gaze.Yaw) * Turn.About(new Vec(1, 0, 0), gaze.Pitch);
        }

        void Lids()
        {
            var down = World[Bone.Head] * new Vec(0f, -gaze.Lids, 0.14f * gaze.Lids);
            At[Bone.LidL] += down;
            At[Bone.LidR] += down;
        }

        // ---------------------------------------------------------------- feet

        bool FootDown(int f)
        {
            switch (mode)
            {
                case Mode.Air: return false;
                case Mode.Ladder: return false;
                case Mode.Story: return Story.Motion.FootDown(Story.Time, f);
                case Mode.Turning: return turning.FootDown(modeTime * TurnSpeed, f);
                case Mode.SitDown: return Motions.SitDown.FootDown(modeTime, f);
                case Mode.StandUp: return Motions.StandUp.FootDown(modeTime, f);
                case Mode.Sit: return true;
            }
            if (walking < 0.3f) return true;
            if (crouch > 0.5f) return Motions.CrouchWalk.FootDown(phase * Motions.CrouchWalk.Seconds, f);
            PickGait(out int i, out float w, out int j, out float u, out float share);
            var g = Motions.Gaits[share < 0.5f ? (w < 0.5f ? i : i + 1) : (u < 0.5f ? j : j + 1)];
            return g.FootDown(phase * g.Seconds, f);
        }

        void FitFeet(float dt, in MoveInput now)
        {
            bool still = (mode == Mode.Ground && walking < 0.06f && stillTime > 0.22f) || mode == Mode.Sit;
            float under = 0f, climbed = begun ? Bend.Clamp(ShownPlace.Y - lastY, -0.3f, 0.3f) : 0f;
            lastY = ShownPlace.Y;
            int carrying = 0;
            bool onGround = mode != Mode.Air && (now.OnGround || mode == Mode.Story);
            for (int f = 0; f < 2; f++)
            {
                ref var foot = ref feet[f];
                int ankle = f == 0 ? Bone.FootL : Bone.FootR, toe = ankle + 1;
                var a = ShownPlace + At[ankle];
                var t = ShownPlace + At[toe];
                var ahead = World[ankle] * new Vec(0, 0, 1);
                float yaw = (float)Math.Atan2(ahead.X, ahead.Z);
                bool down = FootDown(f);
                if (!begun) { foot.LastAnkle = a; foot.LastToe = t; foot.LastYaw = yaw; }

                if (foot.Stepping)
                {
                    // A small step to bring a foot back under the body after stopping or turning.
                    float share = dt / (still ? 0.30f : 0.20f);
                    foot.StepTime += share;
                    float k = 1f - Bend.Smooth(foot.StepTime), old = 1f - Bend.Smooth(foot.StepTime - share), r = old > 1e-3f ? k / old : 0f;
                    foot.X *= r; foot.Z *= r; foot.Yaw *= r;
                    foot.Lift = (float)Math.Sin(Math.PI * Bend.Clamp01(foot.StepTime)) * 0.045f;
                    if (foot.StepTime >= 1f || (!still && !down)) foot.Stepping = false;
                }
                else if (down && onGround)
                {
                    // Whatever the recording does with the part that carries the weight is taken back, so it stays where it stands.
                    bool onToe = At[toe].Y - Skeleton.Rest[toe].Y <= At[ankle].Y - Skeleton.Rest[ankle].Y + 0.004f;
                    // The point is the shown one, with the foot's own extra turn in it.
                    var was = foot.LastAnkle + new Vec(foot.X, 0f, foot.Z);
                    var tilt = Turn.Between(new Vec(0, 1, 0), foot.Up);
                    if (onToe) was += tilt * Turn.AboutUp(foot.Yaw) * (foot.LastToe - foot.LastAnkle);
                    foot.Yaw -= Bend.Wrap(yaw - foot.LastYaw);
                    var here = a + new Vec(foot.X, 0f, foot.Z);
                    if (onToe) here += tilt * Turn.AboutUp(foot.Yaw) * (t - a);
                    foot.X += was.X - here.X; foot.Z += was.Z - here.Z;
                    float far = (float)Math.Sqrt(foot.X * foot.X + foot.Z * foot.Z), most = still ? 0.45f : 0.30f;
                    // Too far to reach (a hard stop, a sharp turn): lift it and set it down again, never drag it.
                    bool must = far > most || Math.Abs(foot.Yaw) > 0.85f;
                    if (mode == Mode.Story && Story.Stands && far > 0.11f && !feet[1 - f].Stepping) must = true;
                    if (must || (still && !feet[1 - f].Stepping && (far > 0.035f || Math.Abs(foot.Yaw) > 0.16f))) { foot.Stepping = true; foot.StepTime = 0f; }
                }
                else
                {
                    float keep = 1f - Bend.Ease(dt, 0.045f);
                    foot.X *= keep; foot.Z *= keep; foot.Yaw *= keep;
                }
                if (!foot.Stepping) foot.Lift = Bend.Lerp(foot.Lift, 0f, Bend.Ease(dt, 0.03f));
                foot.Down = down;
                foot.LastAnkle = a; foot.LastToe = t; foot.LastYaw = yaw;

                // The ground under it.
                float fit = 0f;
                var up = new Vec(0, 1, 0);
                // A foot in the air already looks at where it is going, so it clears a step.
                float reach = down ? 0f : 0.09f;
                if (onGround && Ground != null && Ground.Under(t.X + foot.X + velocity.X * reach, ShownPlace.Y, t.Z + foot.Z + velocity.Z * reach, out float h, out var n))
                {
                    // Downhill the ground right under it is the higher one.
                    if (!down && Climb < -0.02f && Ground.Under(t.X + foot.X, ShownPlace.Y, t.Z + foot.Z, out float below, out _)) h = Math.Max(h, below);
                    fit = Bend.Clamp(h - ShownPlace.Y, -0.42f, 0.42f);
                    if (n.Y > 0.6f) up = n;
                }
                float quick = Bend.Ease(dt, down ? 0.03f : 0.06f);
                foot.Fit -= climbed;     // the body went up, the ground didn't
                foot.Fit = Bend.Lerp(foot.Fit, fit, fit > foot.Fit ? Bend.Ease(dt, 0.022f) : quick);
                // On a slope the ground comes up steadily: follow it closely. A kerb comes at once: give the foot its moment.
                if (fit - foot.Fit < 0.07f) foot.Fit = Math.Max(foot.Fit, fit - 0.01f);
                foot.Up = Vec.Lerp(foot.Up, up, quick).Unit;
                foot.Spin = Turn.Between(new Vec(0, 1, 0), foot.Up) * Turn.AboutUp(foot.Yaw);
                // The ground was looked up under the toes, so tilting the foot to it moves the heel, not the toes.
                var toes = At[toe] - At[ankle];
                foot.Target = At[ankle] + new Vec(foot.X, foot.Fit + foot.Lift + toes.Y - (foot.Spin * toes).Y, foot.Z);
                if (mode != Mode.Air)
                {
                    // Toes never dip into the ground.
                    float toeAt = foot.Target.Y + (foot.Spin * toes).Y - foot.Fit, low = Skeleton.Rest[toe].Y - 0.004f - toeAt;
                    if (low > 0f) foot.Target.Y += low;
                }
                if (down) { under += foot.Fit; carrying++; }
            }

            // The hips stand over the feet that carry, so the standing leg stays long on a slope, then come down as far as the other leg needs to reach.
            float over = carrying > 0 ? under / carrying : 0f;
            // Running, the body doesn't sink into every step.
            float fast = Bend.Clamp01((gait - 1.8f) / 1.2f);
            hipDrop = Bend.Lerp(hipDrop, mode == Mode.Air ? 0f : Bend.Clamp(over, -0.35f, 0.16f) * Bend.Lerp(1f, 0.8f, fast) + Math.Min(0f, Climb) * 0.03f, Bend.Ease(dt, 0.04f));
            float leg = Skeleton.Thigh + Skeleton.Calf - 0.004f, need = 0f;
            for (int f = 0; f < 2; f++)
            {
                if (!feet[f].Down && mode != Mode.Turning) continue;
                var hip = At[f == 0 ? Bone.ThighL : Bone.ThighR] + new Vec(0, hipDrop, 0);
                var d = feet[f].Target - hip;
                float flat = d.X * d.X + d.Z * d.Z;
                if (flat >= leg * leg) continue;
                need = Math.Max(need, -d.Y - (float)Math.Sqrt(leg * leg - flat));
            }
            need = Math.Min(need, Bend.Lerp(0.16f, 0.11f, fast));
            dip = Bend.Lerp(dip, need, Bend.Ease(dt, need > dip ? 0.012f : Bend.Lerp(0.05f, 0.03f, fast)));
            // Crouching goes lower than it was recorded; the knees take it.
            var shift = new Vec(0f, hipDrop - Math.Min(0.16f, dip) - 0.13f * Bend.Smooth(crouch), 0f);
            if (Math.Abs(shift.Y) > 1e-5f)
                for (int i = 0; i < Bone.Count; i++) At[i] += shift;
            for (int f = 0; f < 2; f++) Leg(f == 0 ? Bone.ThighL : Bone.ThighR, feet[f]);
        }

        float lastY;
        bool climbed;

        void ForgetFeet()
        {
            lastY = ShownPlace.Y;
            hipDrop = dip = 0f;
            for (int f = 0; f < 2; f++)
            {
                ref var foot = ref feet[f];
                int ankle = f == 0 ? Bone.FootL : Bone.FootR;
                foot.X = foot.Z = foot.Yaw = foot.Fit = foot.Lift = 0f;
                foot.Stepping = false;
                if (foot.Up.Y < 0.5f) foot.Up = new Vec(0f, 1f, 0f);
                foot.LastAnkle = ShownPlace + At[ankle];
                foot.LastToe = ShownPlace + At[ankle + 1];
                var ahead = World[ankle] * new Vec(0, 0, 1);
                foot.LastYaw = (float)Math.Atan2(ahead.X, ahead.Z);
            }
        }

        /// <summary>
        /// Fits the recorded climb to an edge of another height: what touched the edge touches this one, what was above stays as
        /// far above, and what was below spreads over the new height.
        /// </summary>
        void FitClimb()
        {
            float top = Story.Motion.Top, height = Story.Height > 0f ? Story.Height : top, lift = Story.Motion.LiftAt(Story.Time), shownLift = lift * height / top;
            float Fitted(float y) { y += lift; return (y <= top ? y * height / top : y - top + height) - shownLift; }
            // How far ahead the wall is, along the way the body faces.
            var ahead = Turn.AboutUp(Story.Turn) * new Vec(0f, 0f, 1f);
            var toWall = Story.Place + ahead * Story.Motion.Edge - ShownPlace;
            float wall = toWall.X * ahead.X + toWall.Z * ahead.Z;
            // While the chest is still below the edge it stays in front of the wall.
            float chest = Vec.Dot(At[Bone.UpperChest], ahead), below = Bend.Smooth((height - shownLift - At[Bone.UpperChest].Y + 0.02f) / 0.25f);
            float back = Math.Max(0f, chest - (wall - 0.24f)) * below;
            if (back > 0f) for (int i = 0; i < Bone.Count; i++) At[i] = At[i] - ahead * back;
            float hang = Bend.Smooth((height - shownLift - At[Bone.Hips].Y + 0.25f) / 0.3f);
            for (int f = 0; f < 2; f++)
            {
                int ankle = f == 0 ? Bone.FootL : Bone.FootR;
                // Once the hips are over the edge the last foot is drawn up close under it.
                float y = At[ankle + 1].Y, to = Bend.Lerp(y + lift - top + height - shownLift, Fitted(y), hang), under = Bend.Smooth((height - shownLift - to) / 0.08f);
                float past = Math.Max(0f, Vec.Dot(At[ankle + 1], ahead) - (wall - 0.09f)) * under;
                var foot = new Foot { Target = At[ankle] + new Vec(0f, to - y, 0f) - ahead * past, Spin = Turn.None };
                // In front of a wall the knees go up and out to the side.
                var beside = new Vec(ahead.Z, 0f, -ahead.X) * (f == 0 ? -1f : 1f);
                Leg(ankle - 2, foot, ahead * 0.45f + beside * 0.6f + new Vec(0f, 0.35f, 0f), below);
                int hand = f == 0 ? Bone.HandL : Bone.HandR;
                y = At[hand + 2].Y;
                to = Fitted(y);
                // Hands hold the edge itself until the body is up.
                past = Math.Max(0f, Vec.Dot(At[hand + 2], ahead) - (wall + 0.05f)) * below;
                Arm(hand - 2, At[hand] + new Vec(0f, to - y, 0f) - ahead * past);
            }
        }

        /// <summary>How a hand is turned round a rung: fingers up and over it, palm away from the face, thumb inwards.</summary>
        Turn HoldRung(int wrist)
        {
            var along = Skeleton.Offset[wrist + 2].Unit;                              // from the wrist to the knuckles in the rest pose
            float side = along.X < 0f ? -1f : 1f;
            var palm = new Vec(along.Y * side, -along.X * side, 0f).Unit;              // the palm looks down there
            Vec over = new Vec(0f, 0.69f, 0.7238f), into = new Vec(0f, -0.7238f, 0.69f);
            var first = Turn.Between(along, over);
            return (Turn.Between(first * palm, into) * first).Unit;
        }

        /// <summary>
        /// Hands and feet go from rung to rung, the left hand with the right foot. Each limb holds its rung while the body
        /// rises past it, then moves two rungs up. Works at any speed, upwards and downwards.
        /// </summary>
        void FitLadder()
        {
            var ahead = Turn.AboutUp(ShownTurn) * new Vec(0f, 0f, 1f);
            var right = new Vec(ahead.Z, 0f, -ahead.X);
            float round = rungs / (2f * Rung);
            float Hold(float shift, float over)
            {
                // Where this limb is, measured from the body, for a rung about `over` above the feet.
                float u = round + shift, k = (float)Math.Floor(u), at = (k + Bend.Smooth((u - k - 0.5f) / 0.5f)) * 2f * Rung;
                float first = (float)Math.Ceiling(over / Rung) * Rung;
                return at - shift * 2f * Rung + first - rungs;
            }
            float away(float shift) { float u = round + shift; u -= (float)Math.Floor(u); return u > 0.5f ? 0.07f * (float)Math.Sin((u - 0.5f) * 2f * Math.PI) : 0f; }
            for (int f = 0; f < 2; f++)
            {
                float side = f == 0 ? -1f : 1f, foot = f == 0 ? 0f : 0.5f, hand = f == 0 ? 0.5f : 0f;
                int ankle = f == 0 ? Bone.FootL : Bone.FootR, wrist = f == 0 ? Bone.HandL : Bone.HandR;
                // The rung lies under the ball of the foot, so the ankle stays a little behind and above.
                var to = right * (side * 0.12f) + ahead * (LadderReach - 0.15f - away(foot)) + new Vec(0f, Hold(foot, 0.15f) + 0.09f, 0f);
                World[ankle] = Turn.AboutUp(ShownTurn);
                World[ankle + 1] = World[ankle];
                Leg(ankle - 2, new Foot { Target = to, Spin = Turn.None }, ahead * 0.5f + right * (side * 0.55f) + new Vec(0f, 0.3f, 0f), 0.8f);
                // The rung lies across the palm: fingers go over it and close, thumbs point inwards.
                World[wrist] = Turn.AboutUp(ShownTurn) * HoldRung(wrist);
                var over = ahead * 0.72f + new Vec(0f, 0.69f, 0f);
                var palm = ahead * 0.69f - new Vec(0f, 0.72f, 0f);
                var rung = right * (side * 0.17f) + ahead * (LadderReach - away(hand)) + new Vec(0f, Hold(hand, 1.74f), 0f);
                Arm(wrist - 2, rung - over * 0.085f - palm * 0.032f, new Vec(0f, -1f, 0f) + right * (side * 0.45f) - ahead * 0.15f, 1f);
                for (int i = wrist + 1; i <= wrist + 3; i++)
                {
                    int p = Skeleton.Parent[i];
                    World[i] = World[p] * pose.Local[i];
                    At[i] = At[p] + World[p] * Skeleton.Offset[i];
                }
            }
        }

        /// <summary>Bends shoulder and elbow so that the hand lands on its target; the hand keeps its own turn.</summary>
        void Arm(int arm, in Vec to, Vec pole = default, float poled = 0f)
        {
            int fore = arm + 1, hand = arm + 2;
            Vec shoulder = At[arm], elbow = At[fore], end = At[hand];
            float a = Skeleton.Offset[fore].Length, b = Skeleton.Offset[hand].Length;
            var way = to - shoulder;
            float d = Bend.Clamp(way.Length, 0.12f, a + b - 0.004f);
            var dir = way.Unit;
            var dir0 = (end - shoulder).Unit;
            var side = (elbow - shoulder) + new Vec(0f, -0.02f, 0f);
            side = Turn.Between(dir0, dir) * (side - dir0 * Vec.Dot(side, dir0)).Unit;
            if (poled > 0f)
            {
                side = Vec.Lerp(side, pole, poled);
                side = (side - dir * Vec.Dot(side, dir)).Unit;
            }
            float x = (a * a + d * d - b * b) / (2f * d), y = (float)Math.Sqrt(Math.Max(0f, a * a - x * x));
            var newElbow = shoulder + dir * x + side * y;
            var newEnd = shoulder + dir * d;
            World[arm] = Turn.Between((elbow - shoulder).Unit, (newElbow - shoulder).Unit) * World[arm];
            World[fore] = Turn.Between((end - elbow).Unit, (newEnd - newElbow).Unit) * World[fore];
            var moved = newEnd - end;
            At[fore] = newElbow;
            for (int i = hand; i <= hand + 3; i++) At[i] += moved;
        }

        /// <summary>Bends hip and knee so that the ankle lands on its target.</summary>
        void Leg(int thigh, in Foot foot, Vec pole = default, float poled = 0f)
        {
            int calf = thigh + 1, ankle = thigh + 2, toe = thigh + 3;
            Vec hip = At[thigh], knee = At[calf], end = At[ankle], to = foot.Target;
            float a = Skeleton.Thigh, b = Skeleton.Calf;
            var way = to - hip;
            float d = Bend.Clamp(way.Length, 0.2f, a + b - 0.002f);
            var dir = way.Unit;
            // The knee keeps pointing where the recording had it; a little of the thigh's own front keeps it steady when the leg is straight.
            // It is taken against the recorded leg and then carried over with it, so it can't flip when a foot is lifted high.
            var dir0 = (end - hip).Unit;
            var side = (knee - hip) + World[thigh] * new Vec(0, 0, 0.03f);
            side = Turn.Between(dir0, dir) * (side - dir0 * Vec.Dot(side, dir0)).Unit;
            if (poled > 0f)
            {
                side = Vec.Lerp(side, pole, poled);
                side = (side - dir * Vec.Dot(side, dir)).Unit;
            }
            float x = (a * a + d * d - b * b) / (2f * d), y = (float)Math.Sqrt(Math.Max(0f, a * a - x * x));
            var newKnee = hip + dir * x + side * y;
            var newEnd = hip + dir * d;
            World[thigh] = Turn.Between((knee - hip).Unit, (newKnee - hip).Unit) * World[thigh];
            World[calf] = Turn.Between((end - knee).Unit, (newEnd - newKnee).Unit) * World[calf];
            World[ankle] = foot.Spin * World[ankle];
            World[toe] = foot.Spin * World[toe];
            At[calf] = newKnee;
            At[ankle] = newEnd;
            At[toe] = newEnd + World[ankle] * Skeleton.Offset[toe];
        }

        /// <summary>For tests: how far a foot that carries weight has slid since the last frame is judged from outside; this says which feet carry.</summary>
        public bool IsDown(int foot) => feet[foot].Down && !feet[foot].Stepping && mode != Mode.Air;
    }
}
