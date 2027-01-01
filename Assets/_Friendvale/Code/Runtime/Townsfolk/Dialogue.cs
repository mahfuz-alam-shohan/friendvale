using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Friendvale.Townsfolk
{
    /// <summary>
    /// A talk of two, written and recorded as one piece, so that every answer fits what was just said. Read from
    /// Resources/Townsfolk/talks_en and talks_bn (tools/voices/talks.py makes them): "= name voiceA voiceB pace", then a row for every
    /// line: who (A, B, with ! for what comes after the fall), pause before it (below 0: cuts in that long before the other has finished), seconds,
    /// move, loudness, words. With "-" for voiceB it is one half of a telephone call, and the pauses are the other half.
    /// </summary>
    public sealed class Dialogue
    {
        public sealed class Turn
        {
            public bool First;
            /// <summary>Seconds of silence before it: a good joke waits.</summary>
            public float Pause;
            /// <summary>The move that goes with it; empty for any.</summary>
            public string Move;
            public Speech.Line Line;
        }

        public string Name, VoiceA, VoiceB;
        /// <summary>How fast A leaves in the end, m/s; 0 where they part in peace.</summary>
        public float Pace;
        public readonly List<Turn> Turns = new List<Turn>();
        /// <summary>What A cries while slipping, and what B says to that. Null where the talk ends in peace.</summary>
        public Turn Fall, Last;
        /// <summary>A quarrel: they stand with their hands on their hips and throw their arms about.</summary>
        public bool Angry;

        static readonly List<Dialogue>[] all = new List<Dialogue>[2];

        public static IReadOnlyList<Dialogue> All(int language) => all[language] ??= Read(language == Language.Bangla ? "bn" : "en");

        static List<Dialogue> Read(string code)
        {
            var list = new List<Dialogue>();
            var file = Resources.Load<TextAsset>("Townsfolk/talks_" + code);
            if (file == null) return list;
            Dialogue now = null;
            int n = 0;
            foreach (string raw in file.text.Split('\n'))
            {
                string row = raw.Trim();
                if (row.Length == 0 || row[0] == '#') continue;
                if (row[0] == '=')
                {
                    var h = row.Split(' ');
                    now = new Dialogue { Name = h[1], VoiceA = h[2], VoiceB = h[3], Pace = Number(h[4]) };
                    list.Add(now);
                    n = 0;
                    continue;
                }
                var p = row.Split(new[] { ' ' }, 6);
                var turn = new Turn
                {
                    First = p[0][0] == 'A', Pause = Number(p[1]), Move = p[3] == "-" ? "" : p[3],
                    Line = new Speech.Line { Name = $"talks_{code}/{now.Name}_{++n:00}", Seconds = Number(p[2]), Loud = p[4], Text = p[5] },
                };
                now.Angry |= Citizen.InAnger(turn.Move);
                if (!p[0].EndsWith("!")) now.Turns.Add(turn); else if (now.Fall == null) now.Fall = turn; else now.Last = turn;
            }
            return list;
        }

        static float Number(string s) => float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);

        /// <summary>Half a telephone call.</summary>
        public bool Call => VoiceB == "-";

        /// <summary>Whether two people of these voices ("m2", "f1") can play it, and which of them is A.</summary>
        public bool Fits(string one, string two, out bool turned)
        {
            turned = false;
            if (Call) return false;
            turned = !(VoiceA[0] == one[0] && VoiceB[0] == two[0]);
            return !turned || VoiceA[0] == two[0] && VoiceB[0] == one[0];
        }
    }

    /// <summary>Two people playing a Dialogue.</summary>
    sealed class Scene
    {
        public Dialogue What;
        public Citizen A, B;
        public int Next;
        public float Wait;
        /// <summary>The mayonnaise that A will find.</summary>
        public Vector3 Spill;
        public bool Spilt;
    }
}
