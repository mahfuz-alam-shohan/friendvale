using System;
using Friendvale.People;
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
        public string Joined = "";
        public View? Asked;

        public float Loaded { get; set; } = 1f;
        public void Go(View view) => Asked = view;
        public bool ViewReady => true;
        public void MakeRoom(float share) { }
        public string PlayerName => Name;
        public void AskName() { }
        /// <summary>The game's own closet, so pictures of the clothes screen show what players see.</summary>
        public readonly Closet Closet = Full();
        static Closet Full()
        {
            var c = new Closet(Wardrobe.Catalog, Resources.Load<TextAsset>("Screens/clothes").text);
            c.Open(new Look("m", "m03", "red_henley", "indigo_jeans"));
            return c;
        }
        public int Choices(int kind) => Closet.Things(kind).Length;
        public int Chosen(int kind) => Closet.Chosen(kind);
        public void Choose(int kind, int which) => Closet.Choose(kind, which);
        public bool ClothesPicture(int kind, int which, out float u0, out float v0, out float u1, out float v1)
        {
            var p = Closet.Picture(kind, which);
            u0 = p.u0; v0 = p.v0; u1 = p.u1; v1 = p.v1;
            return true;
        }
        public int Tongue { get => Language.Now; set => Language.Now = value; }
        public int Quality { get; set; } = 1;
        public int Frames { get; set; } = 30;
        public float LookSpeed { get; set; } = 0.5f;
        public float CameraFar { get; set; } = 0.5f;
        public float Loudness { get; set; } = 0.8f;
        public float MusicLoudness { get; set; } = 0.65f;
        public MapData Map => MapLayout.Current;
        public float Health { get; set; } = 1f; public float SinceHurt { get; set; } = 1000f; public float Faint { get; set; }
        public IWorkshop Workshop { get; set; } = new PretendWorkshop();
        public Vector3 Player { get; set; } = new Vector3(1024f, 987f, 0f);
        public bool Walking { get; set; }
        public Vector2 StickCentre => new Vector2(400f, 300f);
        public Vector2 StickMove => new Vector2(0.2f, 0.8f);
        public bool JumpHeld => false;
        public bool HitHeld => false;
        public bool Crouching => false;
        public ITogether Together => this;
        public bool OnScreen(Vector3 place, out Vector2 at) { at = new Vector2(place.x, place.y); return true; }
        public void Send(string text) { }
        public string Page = "";
        public void OpenPage(string page) => Page = page;

        bool ITogether.Open => Online;
        Company ITogether.State => With;
        string ITogether.Why => "No town has this code";
        string ITogether.Code => "KR7M4D";
        public bool Owns = true;
        bool ITogether.Owner => Owns;
        bool ITogether.Locked => false;
        int ITogether.Count => With == Company.Here ? 3 - Hidden : 0;
        string ITogether.NameOf(int friend) => new[] { "Amina", "Daniel", "Lucy" }[friend];
        Vector3 ITogether.HeadOf(int friend) => new Vector3(700f + friend * 260f, 560f + friend * 20f, 0f);
        public int Gone = -1;
        public string Tells = "";
        bool ITogether.Away(int friend) => friend == Gone;
        string ITogether.News => Tells;
        void ITogether.Make() { }
        bool ITogether.Join(string code) { Joined = code; return true; }
        void ITogether.Leave() { }
        public int Tries;
        void ITogether.Again() => Tries++;
        void ITogether.Lock(bool on) { }
        public int Removed = -1, Hidden, Deletes;
        void ITogether.Remove(int friend) => Removed = friend;
        int ITogether.Blocked => Hidden;
        void ITogether.Block(int friend) => Hidden++;
        void ITogether.Unblock() => Hidden = 0;
        void ITogether.Delete() => Deletes++;
    }

    /// <summary>A garage without a car, with everything broken a little.</summary>
    public sealed class PretendWorkshop : IWorkshop
    {
        public string Name => "Aldren";
        public int Colours => Cars.CarKinds.Paints.Length;
        public Color32 Colour(int i) => Cars.CarKinds.Paint(i);
        public int ColourNow { get; set; } = 4;
        public int FinishNow { get; set; }
        public int Rims => 5;
        public int RimNow { get; set; }
        public float Hurt(int part) => 0.2f + part * 0.15f;
        public float Work { get; set; } = 1f;
        public void Repair() => Work = 0f;
    }
}
