using System.Collections.Generic;
using UnityEngine;

namespace Friendvale.Places
{
    /// <summary>On a plot whose house one can walk into: where the shut doors and dark windows are, that stand in while the inside isn't loaded. Set by the town's builder.</summary>
    public sealed class PlaceShell : MonoBehaviour
    {
        public int plot;
        public MeshRenderer shut;

        static readonly Dictionary<int, PlaceShell> here = new Dictionary<int, PlaceShell>();

        public static PlaceShell Of(int plot) => here.TryGetValue(plot, out var s) ? s : null;

        void OnEnable() => here[plot] = this;
        void OnDisable() { if (here.TryGetValue(plot, out var s) && s == this) here.Remove(plot); }
    }
}
