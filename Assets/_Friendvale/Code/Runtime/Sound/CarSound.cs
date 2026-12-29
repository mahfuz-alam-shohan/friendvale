using Friendvale.Cars;
using UnityEngine;

namespace Friendvale.Sound
{
    /// <summary>The car the player uses: its engine through the gears, tyres, doors and the horn.</summary>
    sealed class CarSound
    {
        static readonly float[] Rpm = { 800f, 1700f, 3000f, 4800f };
        static readonly float[] Gears = { 0.21f, 0.36f, 0.56f, 0.78f, 1.02f };   // each gear's end, as a share of the top speed
        const float Idle = 800f, Most = 4700f;

        readonly AudioSource[] pull = new AudioSource[4], coast = new AudioSource[4];
        readonly AudioSource electric, tyres, skid, horn, door;
        readonly AudioClip opens, shuts;
        CarBody car;
        float on, rpm = Idle, load, shift, left, right, sliding, horning;
        int gear;

        /// <summary>0 outside, 1 in the car: the world outside is heard less.</summary>
        public float Inside => on;

        public CarSound(SoundStage stage)
        {
            for (int i = 0; i < 4; i++)
            {
                pull[i] = stage.Voice("engine_" + (int)Rpm[i] + "_pull");
                coast[i] = stage.Voice("engine_" + (int)Rpm[i] + "_coast");
            }
            electric = stage.Voice("engine_electric");
            tyres = stage.Voice("tyres");
            skid = stage.Voice("skid");
            horn = stage.Voice("horn");
            door = stage.Voice(null, false);
            opens = stage.Clip("door_open");
            shuts = stage.Clip("door_close");
            Wheel.HasHorn = horn.clip != null;
        }

        public void Step(float dt)
        {
            var ride = Ride.Current;
            if (ride != null && ride.In != null && ride.In != car) { car = ride.In; left = right = 0f; gear = 0; rpm = Idle; }
            if (car == null) { Rest(dt); return; }
            Door(car.Car.LeftDoor, ref left);
            Door(car.Car.RightDoor, ref right);

            bool runs = car.Driven;
            on = Mathf.MoveTowards(on, runs ? 1f : 0f, dt / (runs ? 0.5f : 0.35f));
            if (on <= 0f) { Rest(dt); return; }

            float speed = Mathf.Abs(car.Speed), top = Mathf.Max(5f, car.Car.Kind.topSpeed);
            bool backwards = car.Speed < -0.3f;
            float gas = !runs ? 0f : backwards ? car.Brake : car.Gas;
            load = Mathf.Lerp(load, gas, 1f - Mathf.Exp(-9f * dt));
            Turn(speed, top, gas, backwards, dt);
            bool silent = car.Car.Kind.file == "electric" || car.Car.Kind.id == "electric";
            Engine(silent ? 0f : on);

            float fast = Mathf.Clamp01(speed / 28f), touching = car.Touching / 4f;
            electric.pitch = 0.35f + speed * 0.055f;
            SoundStage.Set(electric, silent ? on * Mathf.Clamp01(speed * 0.4f) * (0.035f + 0.09f * load) : 0f);
            tyres.pitch = 0.75f + 0.45f * fast;
            SoundStage.Set(tyres, on * 0.42f * Mathf.Pow(fast, 0.8f) * touching);

            // Sliding sideways, or wheels that brake hard on a fast car.
            var v = car.Rigid.isKinematic ? Vector3.zero : car.Rigid.linearVelocity;
            float across = Mathf.Abs(Vector3.Dot(v, car.transform.right));
            float slide = Mathf.Clamp01((across - 2.4f) / 4f);
            if (car.Speed > 9f && car.Brake > 0.92f) slide = Mathf.Max(slide, 0.3f);
            sliding = Mathf.MoveTowards(sliding, slide * touching, dt * (slide > sliding ? 5f : 3.5f));
            skid.pitch = 0.88f + 0.12f * Mathf.Clamp01(speed / 20f);
            SoundStage.Set(skid, on * 0.3f * sliding);

            horning = Mathf.MoveTowards(horning, Wheel.Horn && Wheel.Driving ? 1f : 0f, dt / 0.04f);
            SoundStage.Set(horn, 0.5f * horning);
        }

        void Turn(float speed, float top, float gas, bool backwards, float dt)
        {
            if (backwards) gear = 0;
            else
            {
                float here = speed / top;
                float up = Mathf.Lerp(0.62f, 0.97f, gas);           // a light foot changes up early
                if (gear < Gears.Length - 1 && here > Gears[gear] * up && shift <= 0f) { gear++; shift = 0.28f; }
                else if (gear > 0 && here < Gears[gear - 1] * (0.45f + 0.2f * gas) && shift <= 0f) { gear--; shift = 0.22f; }
            }
            shift -= dt;
            float end = Gears[gear] * top, want = Mathf.Max(Idle, Most * speed / end);
            // Pulling away the clutch slips, so the engine is ahead of the wheels.
            if (gear == 0) want = Mathf.Max(want, Mathf.Lerp(Idle, 1900f, gas));
            rpm = Mathf.Lerp(rpm, Mathf.Min(want, Most), 1f - Mathf.Exp(-(shift > 0f ? 11f : 7f) * dt));
        }

        /// <summary>Two neighbouring loops, each with and without gas: at most four voices at once.</summary>
        void Engine(float loud)
        {
            int k = 0;
            while (k < Rpm.Length - 2 && rpm > Rpm[k + 1]) k++;
            float t = Mathf.Clamp01(Mathf.Log(rpm / Rpm[k]) / Mathf.Log(Rpm[k + 1] / Rpm[k]));
            float gas = load * (shift > 0f ? 0.45f : 1f);
            for (int i = 0; i < Rpm.Length; i++)
            {
                float part = i == k ? Mathf.Sqrt(1f - t) : i == k + 1 ? Mathf.Sqrt(t) : 0f;
                pull[i].pitch = coast[i].pitch = rpm / Rpm[i];
                SoundStage.Set(pull[i], loud * part * Mathf.Sqrt(gas) * 0.42f);
                SoundStage.Set(coast[i], loud * part * Mathf.Sqrt(1f - gas) * 0.25f);
            }
        }

        void Door(float open, ref float was)
        {
            if (was <= 0f && open > 0f) SoundStage.Play(door, opens, 0.6f);
            else if (was > 0f && open <= 0f) SoundStage.Play(door, shuts, 0.8f);
            was = open;
        }

        void Rest(float dt)
        {
            on = sliding = horning = 0f;
            Engine(0f);
            SoundStage.Set(electric, 0f);
            SoundStage.Set(tyres, 0f);
            SoundStage.Set(skid, 0f);
            SoundStage.Set(horn, 0f);
        }
    }
}
