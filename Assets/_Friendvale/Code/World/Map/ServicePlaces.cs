using System;
using System.Collections.Generic;

namespace Friendvale.World.Map
{
    /// <summary>
    /// Where things are on the plots for cars: garage, car wash and petrol station. The town's builder places the houses by it and the game
    /// finds bays, pumps and the wash by it, so both always agree. Everything is said on the plot itself: along its front edge, and back from it.
    /// Turn is added to the plot's own; 0 looks at the street.
    /// </summary>
    public static class ServicePlaces
    {
        public const string Garage = "garage", CarWash = "carwash", Petrol = "petrol";

        public readonly struct Spot
        {
            public readonly float Along, Back, Turn;
            public Spot(float along, float back, float turn = 0f) { Along = along; Back = back; Turn = turn; }
        }

        /// <summary>The middle of each building, and how much higher than its yard it stands.</summary>
        public static readonly Spot GarageHouse = new Spot(2f, 16.8f), WashHouse = new Spot(0f, 19f), Shop = new Spot(0f, 21.4f), Canopy = new Spot(0f, 11f);
        public const float Yard = 0.05f, Floor = 0.05f;

        /// <summary>In the garage's own space: the lift's bay, and how far the two doors stand from its middle.</summary>
        public const float LiftX = -1.35f, LiftZ = -0.6f, SecondBay = 4.95f;
        /// <summary>From the middle of the canopy: the pumps, along the way cars drive.</summary>
        public static readonly float[] Pumps = { -2.65f, 2.65f };
        /// <summary>How far beside a pump a car stands.</summary>
        public const float Lane = 2.1f;
        /// <summary>A painted bay for one car; the one by the charger, its length back from the street.</summary>
        public const float BayWide = 2.5f, BayLong = 5.2f;
        public static readonly Spot ChargeBay = new Spot(15.7f, 14.2f);
        public static readonly Spot Charger = new Spot(17.2f, 15.6f, 0f), Cans = new Spot(-4.6f, 17.35f), Washer = new Spot(3.4f, 14.3f), Prices = new Spot(-19f, 2.2f);
        /// <summary>Half the length of the wash hall; cars go through it from left to right, seen from the street.</summary>
        public const float WashHalf = 6.6f;

        public readonly struct Entry { public readonly float Along, Half; public Entry(float along, float half) { Along = along; Half = half; } }

        /// <summary>Where cars drive on and off a plot.</summary>
        public static IEnumerable<Entry> Drives(PlotData d)
        {
            switch (d.building)
            {
                case Garage: yield return new Entry(3.8f, 5.2f); break;
                case CarWash: yield return new Entry(-17f, 2.7f); yield return new Entry(17f, 2.7f); break;
                case Petrol: yield return new Entry(-14.5f, 3.6f); yield return new Entry(14.5f, 3.6f); break;
            }
        }

        public static bool Is(string building) => building == Garage || building == CarWash || building == Petrol;

        /// <summary>Every such plot of the map.</summary>
        public static IEnumerable<PlotData> All(MapData map)
        {
            foreach (var p in map?.town?.plots ?? Array.Empty<PlotData>()) if (Is(p.building)) yield return p;
        }

        /// <summary>Is this spot, with so much room round it, where cars turn in from the street to one of these plots? Nothing may stand there.</summary>
        public static bool InADrive(MapData map, float x, float z, float margin)
        {
            foreach (var p in All(map))
                foreach (var e in Drives(p))
                {
                    MapLayout.PlotPoint(p, e.Along, 0f, out float gx, out float gz);
                    MapLayout.PlotPoint(p, e.Along, 1f, out float ix, out float iz);
                    float dx = x - gx, dz = z - gz, inX = ix - gx, inZ = iz - gz;
                    float back = dx * inX + dz * inZ, along = dx * inZ - dz * inX;
                    if (Math.Abs(along) < e.Half + margin && back < 2f && back > -8f) return true;
                }
            return false;
        }

        /// <summary>A spot of a plot in the world, and the way it faces in degrees.</summary>
        public static void At(PlotData p, in Spot s, out float x, out float z, out float turn)
        {
            MapLayout.PlotPoint(p, s.Along, s.Back, out x, out z);
            turn = p.yaw + s.Turn;
        }
    }
}
