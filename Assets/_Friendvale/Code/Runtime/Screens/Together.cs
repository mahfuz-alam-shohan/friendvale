using UnityEngine;

namespace Friendvale
{
    /// <summary>Where the online module puts itself for the screens. Until then nobody can play together, and the screens say so.</summary>
    public static class Together
    {
        public static ITogether Link { get; set; } = new Nobody();

        sealed class Nobody : ITogether
        {
            public bool Open => false;
            public Company State => Company.Alone;
            public string Why => "";
            public string Code => "";
            public bool Owner => false;
            public bool Locked => false;
            public int Count => 0;
            public string NameOf(int friend) => "";
            public bool Away(int friend) => false;
            public string News => "";
            public Vector3 HeadOf(int friend) => Vector3.zero;
            public void Make() { }
            public bool Join(string code) => false;
            public void Leave() { }
            public void Again() { }
            public void Lock(bool on) { }
            public void Remove(int friend) { }
            public int Blocked => 0;
            public void Block(int friend) { }
            public void Unblock() { }
            public void Delete() { }
        }
    }
}
