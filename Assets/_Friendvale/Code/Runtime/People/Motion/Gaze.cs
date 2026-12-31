using System;

namespace Friendvale.People
{
    /// <summary>
    /// Where somebody's eyes are. Living eyes are never still and never glide: they rest on a point, hop to the next one, and
    /// stay on it while the head moves under them. On a longer glance the eyes go first and the head comes after.
    /// Angles are radians from straight ahead of the body: yaw to the right, pitch down.
    /// </summary>
    public sealed class Gaze
    {
        /// <summary>How far eyes turn in the head before the head has to help.</summary>
        const float EyeYaw = 0.44f, EyePitch = 0.26f;
        /// <summary>Lids as the heads were modelled stand wide open, which looks startled. This much (m) lower is a calm eye.</summary>
        const float LidRest = 0.0018f, LidClosed = 0.0105f;

        /// <summary>What the head should add to the recorded movement.</summary>
        public float HeadYaw { get; private set; }
        public float HeadPitch { get; private set; }
        /// <summary>The eyes in the head.</summary>
        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        /// <summary>How far (m) the upper lids are down.</summary>
        public float Lids { get; private set; }

        /// <summary>What the face shows now: a small smile for somebody they look at, hardly anything otherwise.</summary>
        public Face Face { get; private set; }
        /// <summary>How somebody feels, for scenes and quarrels: -1 angry, 0 as it comes, 1 glad.</summary>
        public float Mood;

        uint dice;
        float smile, smileFor, smileIn = -1f, greeting;
        bool sawSomebody;
        float glanceYaw, glancePitch, glanceIn, dartYaw, dartPitch, dartIn;
        float pointYaw, pointPitch, shownYaw, shownPitch, headYawSpeed, headPitchSpeed;
        float blinkIn, blink = 1f;
        bool away, twice, begun;

        public Gaze(uint seed)
        {
            dice = seed * 2246822519u + 3u;
            if (dice == 0u) dice = 1u;
            Chance();
            glanceIn = 0.5f + Chance() * 3f;
            blinkIn = Chance() * 4f;
        }

        float Chance()
        {
            dice ^= dice << 13; dice ^= dice >> 17; dice ^= dice << 5;
            return (dice & 0xFFFFFF) / 16777216f;
        }

        /// <summary>
        /// The first half: decides on what to look at and turns the head. `onto`: something to look at (yaw, pitch), or null.
        /// `ahead`: where the way leads when turning. `calm`: 1 standing, less the faster one goes, 0 for looking only ahead. `held`: 1 keeps the head still, for a hand that lies on it.
        /// `ledYaw`, `ledPitch`: where the recorded movement points the head already.
        /// </summary>
        public void Turn(float dt, bool looksAt, float yaw, float pitch, float ahead, float calm, float held = 0f, float ledYaw = 0f, float ledPitch = 0f)
        {
            glanceIn -= dt;
            if (looksAt && !sawSomebody)
            {
                // Somebody new: the look comes back from wherever it was and stays on them first.
                away = false;
                glanceIn = 1.6f + Chance() * 2.5f;
                Glance(0f, 0f);
            }
            if (glanceIn <= 0f)
            {
                away = !away;
                if (looksAt)
                {
                    // Nobody looks into another's face all the time.
                    glanceIn = away ? 0.5f + Chance() * 1.1f : 2.2f + Chance() * 4f;
                    Glance(away ? 0.16f + Chance() * 0.2f : 0f, away ? Chance() * 0.16f - 0.02f : 0f);
                }
                else
                {
                    if (!away && Chance() < 0.35f) away = true;          // on to another spot before coming back
                    glanceIn = away ? 0.8f + Chance() * 2.4f : 1.2f + Chance() * 3.6f;
                    Glance((away ? 0.16f + Chance() * 0.5f : Chance() * 0.06f) * calm, (away ? Chance() * 0.2f - 0.07f : 0.03f) * calm);
                }
            }
            float wantYaw, wantPitch;
            if (looksAt) { wantYaw = yaw + glanceYaw * 0.25f; wantPitch = pitch + glancePitch * 0.3f; }
            else
            {
                wantYaw = ahead + glanceYaw * (Math.Abs(glanceYaw) > 0.2f ? 0.72f : 0.3f);
                wantPitch = glancePitch * 0.45f;
            }
            float headYaw = HeadYaw, headPitch = HeadPitch;
            Spring(ref headYaw, ref headYawSpeed, (looksAt ? wantYaw * 0.85f - ledYaw : wantYaw) * (1f - held), dt);
            Spring(ref headPitch, ref headPitchSpeed, (looksAt ? wantPitch * 0.8f - ledPitch : wantPitch * 0.8f) * (1f - held), dt);
            HeadYaw = headYaw; HeadPitch = headPitch;
        }

        void Glance(float yaw, float pitch)
        {
            // Mostly over to the other side: somebody who looks left and then further left turns away.
            bool right = glanceYaw > 0.05f ? Chance() < 0.25f : glanceYaw < -0.05f ? Chance() < 0.75f : Chance() < 0.5f;
            glanceYaw = right ? yaw : -yaw;
            glancePitch = pitch;
            dartIn = 0f;
        }

        static void Spring(ref float at, ref float speed, float to, float dt)
        {
            // Starts and ends softly, without ever swinging past: about 0.45 s for most of the way.
            const float w = 8.5f;
            float d = at - to, k = (speed + w * d) * dt, e = (float)Math.Exp(-w * dt);
            at = to + (d + k) * e;
            speed = (speed - w * k) * e;
        }

        /// <summary>The second half: `headYaw`, `headPitch` is where the head really points now, recorded movement and all.</summary>
        public void Rest(float dt, bool looksAt, float yaw, float pitch, float headYaw, float headPitch, float shut)
        {
            float toYaw = looksAt ? yaw + glanceYaw : headYaw - HeadYaw + glanceYaw, toPitch = looksAt ? pitch + glancePitch : headPitch - HeadPitch + glancePitch;
            dartIn -= dt;
            float tight = looksAt ? 0.05f : 0.13f;
            if (!begun || dartIn <= 0f || Math.Abs(toYaw + dartYaw - pointYaw) + Math.Abs(toPitch + dartPitch - pointPitch) > tight)
            {
                // Small hops: from eye to eye in a face, a little further over a view.
                float wide = looksAt ? 0.028f : 0.075f;
                dartYaw = (Chance() * 2f - 1f) * wide;
                dartPitch = (Chance() * 2f - 1f) * wide * 0.5f;
                dartIn = 0.25f + Chance() * Chance() * 2.2f;
                float hop = Math.Abs(toYaw + dartYaw - pointYaw);
                pointYaw = toYaw + dartYaw;
                pointPitch = toPitch + dartPitch;
                // With a long hop people blink.
                if (hop > 0.22f && blink >= 1f && blinkIn > 0.4f && Chance() < 0.6f) blinkIn = 0f;
            }
            float quick = begun ? Bend.Ease(dt, 0.014f) : 1f;
            begun = true;
            shownYaw = Bend.Lerp(shownYaw, pointYaw, quick);
            shownPitch = Bend.Lerp(shownPitch, pointPitch, quick);
            Yaw = Bend.Clamp(Bend.Wrap(shownYaw - headYaw), -EyeYaw, EyeYaw);
            Pitch = Bend.Clamp(shownPitch - headPitch, -EyePitch, EyePitch);

            Feel(dt, looksAt);
            blinkIn -= dt;
            if (blinkIn <= 0f)
            {
                blink = 0f;
                twice = !twice && Chance() < 0.14f;
                blinkIn = twice ? 0.3f : 1.6f + Chance() * 4.6f;
            }
            if (blink < 1f) blink = Math.Min(1f, blink + dt / 0.24f);
            // Down at once, up again more slowly.
            float down = blink < 0.3f ? Bend.Smooth(blink / 0.3f) : 1f - Bend.Smooth((blink - 0.3f) / 0.7f);
            // The lid goes with the eye, up and down.
            float open = Bend.Clamp(LidRest + Pitch * 0.0095f + Math.Abs(Face.Smile) * 0.0007f - Math.Max(0f, Face.Brows) * 0.0006f, 0f, 0.006f);
            Lids = Bend.Lerp(open, LidClosed, Math.Max(shut, down));
        }

        void Feel(float dt, bool looksAt)
        {
            if (looksAt && !sawSomebody)
            {
                // Seeing somebody: the brows go up for a moment. About every second one smiles, each in their own time; a smile the
                // whole street puts on at once is a mask. The others stay as they are: at ease.
                greeting = 0.45f;
                smileIn = Chance() < 0.55f ? 0.25f + Chance() * 1.9f : -1f;
            }
            if (!looksAt) smileIn = -1f;
            else if (smileIn >= 0f && (smileIn -= dt) < 0f)
            {
                smile = 0.5f + Chance() * 0.45f;
                smileFor = 1.5f + Chance() * 2.2f;
            }
            sawSomebody = looksAt;
            greeting -= dt;
            smileFor -= dt;
            if (smileFor <= 0f)
            {
                // Then it fades to nearly nothing, and a face is never quite the same for long.
                smile = (looksAt ? 0.05f : -0.05f) + Chance() * 0.17f;
                smileFor = 2f + Chance() * 4f;
            }
            var f = Face;
            float feel = Bend.Clamp(Mood, -1f, 1f), calm = 1f - Math.Abs(feel);
            f.Smile = Bend.Lerp(f.Smile, smile * calm + feel, Bend.Ease(dt, 0.28f));
            float brows = (greeting > 0f ? 0.5f : 0f) + Bend.Clamp(-Pitch * 1.5f, -0.2f, 0.35f);
            f.Brows = Bend.Lerp(f.Brows, brows * calm + Math.Min(0f, feel), Bend.Ease(dt, 0.12f));
            Face = f;
        }
    }
}
