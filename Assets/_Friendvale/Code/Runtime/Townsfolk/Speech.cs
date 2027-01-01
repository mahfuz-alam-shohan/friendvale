using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Friendvale.Townsfolk
{
    /// <summary>
    /// What people can say: which recordings there are of every speaker for every situation, how long they last and how loud they
    /// are from moment to moment, so that a jaw moves with the words even where nothing is heard. The street's words are written and spoken anew
    /// for each language (street_en, street_bn: tools/voices/talks.py); English falls back on the older recordings (tools/voices/pack.py).
    /// </summary>
    public static class Speech
    {
        public sealed class Line
        {
            /// <summary>The recording: Resources/Say/ and this.</summary>
            public string Name;
            public float Seconds;
            /// <summary>25 a second, 'A' silent to 'Z' loud.</summary>
            public string Loud;
            /// <summary>The words, for the foot of the screen. Null where nobody wrote them down.</summary>
            public string Text;
        }

        const string Folder = "Townsfolk/speech";
        static readonly Dictionary<string, List<Line>>[] streets = new Dictionary<string, List<Line>>[2];
        static Dictionary<string, List<Line>> all;
        static readonly Queue<string> lately = new Queue<string>();

        /// <summary>Told when somebody begins to speak. The sound's side plays it; without one (tests, pictures) the words are only seen.</summary>
        public static event Action<Talk> Said;

        static void Read()
        {
            all = new Dictionary<string, List<Line>>();
            var file = Resources.Load<TextAsset>(Folder);
            if (file == null) return;
            foreach (string row in file.text.Split('\n'))
            {
                var p = row.Split(' ');
                if (p.Length != 3) continue;
                int cut = p[0].LastIndexOf('_');
                if (cut < 0 || !float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float seconds)) continue;
                string key = p[0].Substring(0, cut);
                if (!all.TryGetValue(key, out var list)) all[key] = list = new List<Line>();
                list.Add(new Line { Name = p[0], Seconds = seconds, Loud = p[2].TrimEnd('\r') });
            }
        }

        /// <summary>Rows "m3/bump_00 seconds loudness words"; the recording is Say/street_en/m3_bump_00.</summary>
        static Dictionary<string, List<Line>> Street(int language)
        {
            if (streets[language] != null) return streets[language];
            var bank = streets[language] = new Dictionary<string, List<Line>>();
            string code = language == Language.Bangla ? "bn" : "en";
            var file = Resources.Load<TextAsset>("Townsfolk/street_" + code);
            if (file == null) return bank;
            foreach (string raw in file.text.Split('\n'))
            {
                var p = raw.Trim().Split(new[] { ' ' }, 4);
                if (p.Length != 4) continue;
                string key = p[0].Substring(0, p[0].LastIndexOf('_'));
                if (!bank.TryGetValue(key, out var list)) bank[key] = list = new List<Line>();
                list.Add(new Line { Name = $"street_{code}/{p[0].Replace('/', '_')}", Seconds = float.Parse(p[1], CultureInfo.InvariantCulture), Loud = p[2], Text = p[3] });
            }
            return bank;
        }

        /// <summary>Everything written for the street in a language, for the tests.</summary>
        internal static IEnumerable<Line> Written(int language) { foreach (var list in Street(language).Values) foreach (var line in list) yield return line; }

        /// <summary>For films: none of the older recordings.</summary>
        internal static bool OnlyNew;

        /// <summary>Speakers are "m1" to "f4". What isn't recorded yet in a language is left unsaid, rather than said in another.</summary>
        public static IReadOnlyList<Line> Of(string speaker, string situation)
        {
            if (Street(Language.Now).TryGetValue(speaker + "/" + situation, out var said)) return said;
            if (OnlyNew || Language.Now != Language.English) return Array.Empty<Line>();
            if (all == null) Read();
            // The older recordings have three voices of a kind.
            if (speaker[1] == '4') speaker = speaker[0] + "1";
            return all.TryGetValue(speaker + "/" + situation, out var list) ? list : (IReadOnlyList<Line>)Array.Empty<Line>();
        }

        /// <summary>One that wasn't heard lately, by nobody: with six speakers the same sentence soon comes back otherwise.</summary>
        internal static Line Pick(string speaker, string situation, System.Random dice)
        {
            var from = Of(speaker, situation);
            if (from.Count == 0) return null;
            int start = dice.Next(from.Count);
            for (int i = 0; i < from.Count; i++)
            {
                var line = from[(start + i) % from.Count];
                string what = line.Name.Substring(line.Name.IndexOf('/') + 1);
                if (lately.Contains(what)) continue;
                lately.Enqueue(what);
                if (lately.Count > 60) lately.Dequeue();
                return line;
            }
            return from[start];
        }

        internal static void Tell(Talk talk) => Said?.Invoke(talk);
        internal static bool Listens => Said != null;
    }

    /// <summary>One person's mouth.</summary>
    public sealed class Talk
    {
        public Speech.Line Line { get; private set; }
        /// <summary>Seconds into the words; below 0 while the recording is still being fetched.</summary>
        public float At { get; private set; }
        public float Pitch = 1f;
        /// <summary>0.4 to oneself, 1 as one talks, 1.6 a shout across the street.</summary>
        public float Loudness { get; private set; }
        public Vector3 Place;
        public bool Now => Line != null;
        /// <summary>Seconds until they have finished.</summary>
        public float Left => Line == null ? 0f : (Line.Seconds - Mathf.Max(At, 0f)) / Pitch + Mathf.Max(-At, 0f);
        /// <summary>The words that are heard right now, or null.</summary>
        public string Words => Line != null && At >= 0f ? Line.Text : null;
        /// <summary>How far the jaw drops now, 0 to 1.</summary>
        public float Jaw { get; private set; }

        public float Say(string speaker, string situation, float loudness, System.Random dice)
        {
            var line = Speech.Pick(speaker, situation, dice);
            return line == null ? 0f : Say(line, loudness);
        }

        /// <summary>One line and no other.</summary>
        public float Say(Speech.Line line, float loudness)
        {
            Line = line;
            Loudness = loudness;
            At = Speech.Listens ? -0.6f : 0f;
            Speech.Tell(this);
            return line.Seconds / Pitch;
        }

        /// <summary>The recording has begun to sound.</summary>
        public void Begins(Speech.Line which) { if (which == Line && At < 0f) At = 0f; }

        public void Hush() => Line = null;

        public void Step(float dt)
        {
            float want = 0f;
            if (Line != null)
            {
                // A recording that doesn't come in time is let go: the words are lost, the talk goes on.
                At += At < 0f ? dt : dt * Pitch;
                if (At >= Line.Seconds) Line = null;
                else if (At >= 0f && Line.Loud.Length > 0) want = Mathf.Clamp01((Line.Loud[Mathf.Min((int)(At * 25f), Line.Loud.Length - 1)] - 'A') / 25f);
            }
            Jaw = Mathf.MoveTowards(Jaw, want, dt * 11f);
        }
    }
}
