using System;
using UnityEngine;

namespace Friendvale.People
{
    /// <summary>What hurts and how it comes back, from Resources/Health/health.json.</summary>
    [Serializable]
    public sealed class HealthRules
    {
        /// <summary>Metres a second straight into it: from where a crash or a landing hurts, and where it takes everything.</summary>
        public float crashFrom = 8f, crashAll = 27f, fallFrom = 9f, fallAll = 19f;
        /// <summary>Seconds without a knock before it comes back, and seconds from empty to full.</summary>
        public float restSeconds = 10f, fullSeconds = 150f;
        /// <summary>What somebody wakes up with.</summary>
        public float wakesWith = 0.45f;

        static HealthRules now;
        public static HealthRules Now => now ??= Read();

        static HealthRules Read()
        {
            var file = Resources.Load<TextAsset>("Health/health");
            return file != null ? JsonUtility.FromJson<HealthRules>(file.text) : new HealthRules();
        }

        /// <summary>What a crash takes, 0 to 1: nothing from a bump, then more than twice as much at twice the speed.</summary>
        public float Crash(float speed) => Share(speed, crashFrom, crashAll);
        public float Fall(float speed) => Share(speed, fallFrom, fallAll);

        static float Share(float speed, float from, float all)
        {
            float t = Mathf.Clamp01((speed - from) / Mathf.Max(0.1f, all - from));
            return t <= 0f ? 0f : 0.04f + 0.96f * Mathf.Pow(t, 1.4f);
        }
    }

    /// <summary>One person's health, 0 to 1. Plain numbers: saved on the phone, one byte for friends.</summary>
    public sealed class Health
    {
        public float Value { get; private set; } = 1f;
        public bool Down => Value <= 0f;
        /// <summary>Seconds since the last thing that hurt.</summary>
        public float Quiet { get; private set; } = 1000f;

        /// <summary>Takes a share away. True when that was the last of it.</summary>
        public bool Hurt(float share)
        {
            if (share <= 0f || Down) return false;
            Value = Mathf.Max(0f, Value - share);
            if (Value < 0.01f) Value = 0f;
            Quiet = 0f;
            return Down;
        }

        /// <summary>Time heals, slowly, once it has been quiet for a while.</summary>
        public void Step(float dt)
        {
            Quiet += dt;
            if (Down || Value >= 1f) return;
            var r = HealthRules.Now;
            if (Quiet > r.restSeconds) Value = Mathf.Min(1f, Value + dt / Mathf.Max(1f, r.fullSeconds));
        }

        public void Set(float value) => Value = Mathf.Clamp01(value);

        public byte Packed => (byte)Mathf.CeilToInt(Value * 255f);
        public static float Unpack(byte b) => b / 255f;
    }
}
