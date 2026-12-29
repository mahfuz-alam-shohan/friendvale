using System;
using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale.EditorTools
{
    /// <summary>A game that isn't running, for pictures and tests of the screens.</summary>
    public sealed class PretendGame : IGame, ITogether
    {
        public string Name = "Mahfuz";
        public bool Online;
        public Company With = Company.Alone;
        public int Things = 8;
        public readonly int[] Picked = { 0, 3, 5 };
        public string Joined = "";
        public View? Asked;

        public float Loaded { get; set; } = 1f;
        public void Go(View view) => Asked = view;
        public bool ViewReady => true;
        public void MakeRoom(float share) { }
        public string PlayerName => Name;
        public void AskName() { }
        public int Choices(int kind) => Things;
        public int Chosen(int kind) => Picked[kind];
        public void Choose(int kind, int which) => Picked[kind] = which;
        public bool ClothesPicture(int kind, int which, out float u0, out float v0, out float u1, out float v1)
        {
            u0 = which / 8f; u1 = u0 + 0.12f; v0 = kind * 0.2f; v1 = v0 + 0.19f;
            return true;
        }
        public int Quality { get; set; } = 1;
        public int Frames { get; set; } = 30;
        public float LookSpeed { get; set; } = 0.5f;
        public float Loudness { get; set; } = 0.8f;
        public MapData Map => MapLayout.Current;
        public Vector3 Player { get; set; } = new Vector3(1024f, 987f, 0f);
        public bool Walking { get; set; }
        public Vector2 StickCentre => new Vector2(400f, 300f);
        public Vector2 StickMove => new Vector2(0.2f, 0.8f);
        public bool JumpHeld => false;
        public bool Crouching => false;
        public ITogether Together => this;
        public bool OnScreen(Vector3 place, out Vector2 at) { at = new Vector2(place.x, place.y); return true; }
        public void Send(string text) { }

        bool ITogether.Open => Online;
        Company ITogether.State => With;
        string ITogether.Why => "No town has this code";
        string ITogether.Code => "KR7M4D";
        bool ITogether.Owner => true;
        bool ITogether.Locked => false;
        int ITogether.Count => With == Company.Here ? 3 : 0;
        string ITogether.NameOf(int friend) => new[] { "Amina", "Daniel", "Lucy" }[friend];
        Vector3 ITogether.HeadOf(int friend) => new Vector3(700f + friend * 260f, 560f + friend * 20f, 0f);
        void ITogether.Make() { }
        bool ITogether.Join(string code) { Joined = code; return true; }
        void ITogether.Leave() { }
        public int Tries;
        void ITogether.Again() => Tries++;
        void ITogether.Lock(bool on) { }
        void ITogether.Remove(int friend) { }
    }
}
