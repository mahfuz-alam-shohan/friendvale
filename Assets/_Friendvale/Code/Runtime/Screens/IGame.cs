using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale
{
    /// <summary>What the screens need from the game. Plain, so the screens can also be drawn and tried without Unity.</summary>
    public interface IGame
    {
        /// <summary>0 to 1 while the world loads at the start; 1 when it can be shown.</summary>
        float Loaded { get; }
        /// <summary>Asked once behind the wipe before a view is uncovered. ViewReady tells when it can be seen.</summary>
        void Go(View view);
        bool ViewReady { get; }
        /// <summary>Moves the view behind a sheet a little to the right, 0 to 1.</summary>
        void MakeRoom(float share);

        string PlayerName { get; }
        /// <summary>Opens the phone's keyboard; the name changes when the player is done.</summary>
        void AskName();

        // Clothes: 0 faces, 1 tops, 2 trousers.
        int Choices(int kind);
        int Chosen(int kind);
        void Choose(int kind, int which);
        /// <summary>Where its picture is on the clothes sheet, 0 to 1 from the upper left. False when it has none.</summary>
        bool ClothesPicture(int kind, int which, out float u0, out float v0, out float u1, out float v1);

        /// <summary>The language of the game, as in Language.</summary>
        int Tongue { get; set; }
        int Quality { get; set; }
        int Frames { get; set; }
        /// <summary>0 slow, 0.5 usual, 1 quick.</summary>
        float LookSpeed { get; set; }
        /// <summary>How far the camera stays behind: 0 near, 0.5 usual, 1 far.</summary>
        float CameraFar { get; set; }
        /// <summary>How loud the game is, 0 to 1.</summary>
        float Loudness { get; set; }
        /// <summary>How loud the music is, 0 to 1.</summary>
        float MusicLoudness { get; set; }

        MapData Map { get; }
        /// <summary>The player on the map: x, z and the way they look in degrees (0 is north).</summary>
        Vector3 Player { get; }

        /// <summary>The player's health, 0 to 1; seconds since something hurt; and how dark the picture is while they come round.</summary>
        float Health { get; }
        float SinceHurt { get; }
        float Faint { get; }

        // Walking.
        bool Walking { get; }
        /// <summary>Where the thumb went down, in pixels from the lower left, and how far it pushes.</summary>
        Vector2 StickCentre { get; }
        Vector2 StickMove { get; }
        bool JumpHeld { get; }
        bool HitHeld { get; }
        bool Crouching { get; }

        /// <summary>The car on the garage's lift; null when there is none.</summary>
        IWorkshop Workshop { get; }

        ITogether Together { get; }
        /// <summary>Where something in the world is on the screen, in pixels from the lower left. False when it is behind or far.</summary>
        bool OnScreen(Vector3 place, out Vector2 at);
        void Send(string text);
        /// <summary>Opens one of the game's web pages in the browser: "privacy", "terms", "support".</summary>
        void OpenPage(string page);
    }

    public enum View { Menu, Clothes, Play, Garage }

    public enum Company { Alone, Joining, Here, ComingBack, Refused, CantReach }

    /// <summary>Playing with friends, as far as the screens care. Filled in by the online module.</summary>
    public interface ITogether
    {
        /// <summary>False while there is no server to play on.</summary>
        bool Open { get; }
        Company State { get; }
        /// <summary>Why joining didn't work or takes long, in the player's words. Empty when there is nothing to say.</summary>
        string Why { get; }
        string Code { get; }
        bool Owner { get; }
        bool Locked { get; }
        int Count { get; }
        string NameOf(int friend);
        /// <summary>The friend's internet dropped. They are not in the world until they come back.</summary>
        bool Away(int friend);
        /// <summary>Something to tell the player while they play, such as who came. Mostly empty.</summary>
        string News { get; }
        /// <summary>The top of the friend's head in the world.</summary>
        Vector3 HeadOf(int friend);
        void Make();
        bool Join(string code);
        void Leave();
        /// <summary>After CantReach: the same once more.</summary>
        void Again();
        void Lock(bool on);
        void Remove(int friend);
        /// <summary>How many here are hidden because the player blocked them. They aren't in Count.</summary>
        int Blocked { get; }
        /// <summary>Hides a friend from this player, here and in every other town.</summary>
        void Block(int friend);
        /// <summary>Shows everyone here again.</summary>
        void Unblock();
        /// <summary>Owner only: the town is deleted for everyone.</summary>
        void Delete();
    }
}
