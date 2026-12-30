using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale.Cars
{
    /// <summary>
    /// A car that a friend drives: their phone says where it is, ten times a second, and here it goes along. The rest is worked out from
    /// that, so it costs no data: how it leans on the ground, which way its front wheels point, its brake lights and how hard the engine works.
    /// </summary>
    public sealed partial class CarBody
    {
        const float Jump = 12f;         // further than this in one frame it was put there, not driven
        const float SlideTime = 0.45f;
        const float FineTurn = 1.6f;    // degrees: the way it was told is rounded to nearly three

        /// <summary>A friend drives it, on their own phone.</summary>
        public bool Followed { get; private set; }
        /// <summary>The engine is on, whoever drives.</summary>
        public bool Runs => Driven || Followed;
        /// <summary>Metres a second in the world.</summary>
        public Vector3 Going => Followed ? going : Rigid == null || Rigid.isKinematic ? Vector3.zero : Rigid.linearVelocity;

        Vector3 told, going, apart;
        float pace, facing, turning, apartTurn, onGround, nose, side;
        bool sliding;
        /// <summary>On its way to where a friend's phone left it.</summary>
        public bool Sliding => sliding;
        Vector3 slideFrom, slideTo;
        float slide, slideTurn, slideBack;

        /// <summary>Where the friend's phone says the car is now. Call it every frame.</summary>
        public void Follow(Vector3 place, float turn, float dt)
        {
            if (Driven || held) return;
            dt = Mathf.Max(dt, 1e-4f);
            if (!Followed)
            {
                Followed = true;
                sliding = false;
                Rigid.isKinematic = true;
                Rigid.interpolation = RigidbodyInterpolation.None;
                Motion.Forget();
                apart = transform.position - place;
                apartTurn = Mathf.DeltaAngle(turn, transform.eulerAngles.y);
                told = place;
                going = Vector3.zero;
                pace = turning = onGround = nose = side = Pull = 0f;
                facing = turn;
                Car.Drop = Vector4.zero;
            }
            var step = place - told;
            told = place;
            if (step.sqrMagnitude > Jump * Jump || apart.sqrMagnitude > Jump * Jump) { going = apart = Vector3.zero; pace = apartTurn = turning = 0f; facing = turn; }
            else going = Vector3.Lerp(going, step / dt, 1f - Mathf.Exp(-10f * dt));
            float gone = Mathf.Exp(-6f * dt);
            apart *= gone;
            apartTurn *= gone;

            // Driving along, the way it goes tells its direction finer than the message does.
            var ahead = Quaternion.Euler(0f, facing, 0f) * Vector3.forward;
            float was = pace, before = facing, fast = Flat(going), along = going.x * ahead.x + going.z * ahead.z;
            pace = along < -0.3f ? -fast : fast;
            float want = turn;
            if (fast > 4f)
            {
                float way = Mathf.Atan2(going.x, going.z) * Mathf.Rad2Deg + (pace < 0f ? 180f : 0f);
                want += Mathf.Clamp(Mathf.DeltaAngle(turn, way), -FineTurn, FineTurn);
            }
            facing = Mathf.LerpAngle(facing, want, 1f - Mathf.Exp(-14f * dt));
            turning = Mathf.Lerp(turning, Mathf.DeltaAngle(before, facing) / dt, 1f - Mathf.Exp(-8f * dt));

            var axles = Car.Model.Axles;
            float length = axles.z - axles.w;
            if (Mathf.Abs(pace) > 0.8f)
            {
                float steer = Mathf.Atan(length * turning * Mathf.Deg2Rad / pace) * Mathf.Rad2Deg, most = MostSteer(Mathf.Abs(pace), length);
                Car.Steer = Mathf.Lerp(Car.Steer, Mathf.Clamp(steer, -most, most), 1f - Mathf.Exp(-9f * dt));
            }
            float roll = pace / Car.Model.WheelRadius * dt;
            Car.FrontRoll += roll;
            Car.RearRoll += roll;
            Pull = Mathf.Lerp(Pull, Mathf.Clamp((pace - was) / dt, -12f, 8f), 1f - Mathf.Exp(-5f * dt));
            float slower = pace < 0f ? Pull : -Pull;
            Car.Braking = fast > 0.4f && slower > (Car.Braking ? 1f : 2.2f);
            float pushes = Mathf.Clamp01(0.2f * -slower + 0.7f * fast / Mathf.Max(5f, Car.Kind.topSpeed));
            Gas = pace < 0f ? 0f : pushes;
            Brake = pace < 0f ? pushes : 0f;

            Lean(place + apart, facing + apartTurn, dt);
        }

        /// <summary>Puts it on its wheels, on whatever is there on this phone.</summary>
        void Lean(Vector3 at, float turn, float dt)
        {
            var axles = Car.Model.Axles;
            var flat = Quaternion.Euler(0f, turn, 0f);
            float length = axles.z - axles.w, lift = 0f, up = 0f, over = 0f;
            var eye = Camera.main;
            if (eye == null || (eye.transform.position - at).sqrMagnitude < 70f * 70f)
            {
                float fl = Under(at, flat, 0), fr = Under(at, flat, 1), rl = Under(at, flat, 2), rr = Under(at, flat, 3);
                float front = (fl + fr) * 0.5f, rear = (rl + rr) * 0.5f, mid = Mathf.Lerp(rear, front, -axles.w / length);
                // Further away from the ground it is in the air, and there the message knows best.
                if (mid - at.y > -0.4f && mid - at.y < 0.6f)
                {
                    lift = mid - at.y;
                    up = Mathf.Atan2(front - rear, length) * Mathf.Rad2Deg;
                    over = Mathf.Atan2((fr + rr - fl - rl) * 0.5f, axles.x * 2f) * Mathf.Rad2Deg;
                }
                else { up = nose; over = side; }
            }
            else if (Mathf.Abs(pace) > 2f) up = Mathf.Atan2(going.y, pace) * Mathf.Rad2Deg;
            float soon = 1f - Mathf.Exp(-13f * dt);
            onGround = Mathf.Lerp(onGround, lift, soon);
            nose = Mathf.Lerp(nose, Mathf.Clamp(up, -30f, 30f), soon);
            side = Mathf.Lerp(side, Mathf.Clamp(over, -30f, 30f), soon);
            at.y += onGround;
            transform.SetPositionAndRotation(at, flat * Quaternion.Euler(-nose, 0f, side));
        }

        float Under(Vector3 at, Quaternion flat, int wheel)
        {
            var axles = Car.Model.Axles;
            var p = at + flat * new Vector3((wheel & 1) == 0 ? -axles.x : axles.x, 0f, wheel < 2 ? axles.z : axles.w);
            float y = Physics.Raycast(p + Vector3.up * 0.9f, Vector3.down, out var hit, 2.2f, Ground, QueryTriggerInteraction.Ignore) ? hit.point.y : MapLayout.HeightAt(p.x, p.z);
            return y - Motion.Low[wheel];       // a flat tyre or a lost wheel
        }

        /// <summary>The friend doesn't drive it any more. rolls: their phone was lost on the way, so it rolls out by itself.</summary>
        public void Unfollow(bool rolls)
        {
            if (!Followed) return;
            Followed = false;
            Gas = Brake = 0f;
            Car.Braking = false;
            if (!rolls) { pace = 0f; return; }
            Wake();
            Rigid.linearVelocity = going;
            Rigid.angularVelocity = new Vector3(0f, turning * Mathf.Deg2Rad, 0f);
            pace = 0f;
        }

        /// <summary>A friend's car pushed it, or it was left somewhere else: it moves there, quickly but not at once.</summary>
        public void Slide(Vector3 place, float turn)
        {
            if (Driven || Followed || held) return;
            float far = (place - transform.position).sqrMagnitude;
            if (far > Jump * Jump) { Rigid.isKinematic = true; Stand(place, turn); return; }
            if (far < 0.0025f && Mathf.Abs(Mathf.DeltaAngle(turn, transform.eulerAngles.y)) < 1f) return;
            Rigid.isKinematic = true;
            Rigid.interpolation = RigidbodyInterpolation.None;
            Car.Drop = Vector4.zero;
            sliding = true;
            slide = 0f;
            slideFrom = transform.position; slideBack = transform.eulerAngles.y;
            slideTo = place; slideTurn = turn;
        }

        void SlideOn()
        {
            slide += Time.deltaTime / SlideTime;
            if (slide >= 1f) { Stand(slideTo, slideTurn); if (Damage.Hurt.wheels != 0) Wake(); return; }
            float s = slide * (2f - slide);
            transform.SetPositionAndRotation(Vector3.Lerp(slideFrom, slideTo, s), Quaternion.Euler(0f, Mathf.LerpAngle(slideBack, slideTurn, s), 0f));
        }

        /// <summary>A knock that this car took on a friend's phone: whoever sits in it feels it here too.</summary>
        internal void Felt(Crash c) => Hit?.Invoke(c);
    }
}
