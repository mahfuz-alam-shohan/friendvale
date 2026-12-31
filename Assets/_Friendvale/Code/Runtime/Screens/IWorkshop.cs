using UnityEngine;

namespace Friendvale
{
    /// <summary>What the garage's screen needs to know about the car on the lift and may do to it. Plain, so the screen can be drawn without Unity.</summary>
    public interface IWorkshop
    {
        /// <summary>The car's name.</summary>
        string Name { get; }
        int Colours { get; }
        Color32 Colour(int i);
        /// <summary>-1 when the car has a colour that isn't among them.</summary>
        int ColourNow { get; set; }
        /// <summary>0 matt, 1 satin, 2 gloss.</summary>
        int FinishNow { get; set; }
        int Rims { get; }
        int RimNow { get; set; }
        /// <summary>How much of each is hurt, 0 whole to 1 gone: body, glass, tyres, engine, lights.</summary>
        float Hurt(int part);
        /// <summary>0 to 1 while the work goes on; 1 when nobody works.</summary>
        float Work { get; }
        void Repair();
    }
}
