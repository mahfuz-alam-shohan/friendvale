using UnityEngine;

namespace Friendvale.Townsfolk
{
    /// <summary>How many people are about and what hurts them, from Data/Townsfolk/Resources/Townsfolk/townsfolk.json.</summary>
    public sealed class StreetRules
    {
        public int many = 14;
        /// <summary>And on a phone that can't keep its pace with that many.</summary>
        public int fewest = 7;
        /// <summary>Metres from the player: where somebody new may appear, where they are let go out of sight, and where in any case.</summary>
        public float nearest = 22f, furthest = 58f, left = 46f, gone = 76f;
        /// <summary>What a blow takes, of 1: between townspeople, a heavy one, the player's, and one that meets the player.</summary>
        public float punch = 0.11f, heavyPunch = 0.18f, playerPunch = 0.14f, punchOnPlayer = 0.07f;
        /// <summary>A car's speed in metres a second: from where it knocks somebody over, and where nobody survives it.</summary>
        public float carHurtsFrom = 2.5f, carTakesAll = 15f;
        public float liesDead = 45f;

        static StreetRules now;
        public static StreetRules Now => now ??= Read();

        static StreetRules Read()
        {
            var file = Resources.Load<TextAsset>("Townsfolk/townsfolk");
            return file != null ? JsonUtility.FromJson<StreetRules>(file.text) : new StreetRules();
        }

        /// <summary>What a car takes from somebody it meets, 0 to 1 and over.</summary>
        public float Car(float speed) => Mathf.Max(0f, 0.12f + 0.88f * Mathf.Pow(Mathf.Max(0f, speed - carHurtsFrom) / Mathf.Max(0.1f, carTakesAll - carHurtsFrom), 1.3f));
    }
}
