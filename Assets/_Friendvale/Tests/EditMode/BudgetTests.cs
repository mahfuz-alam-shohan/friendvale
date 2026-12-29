using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Friendvale.Tests
{
    /// <summary>
    /// Holds what the world builder measured (Builds/costs.csv) against the shares in docs/speed-budget.md.
    /// A view over its share fails the build, so the room kept for people, cars and menus stays free.
    /// </summary>
    public class BudgetTests
    {
        const int LandDraws = 60, LandTriangles = 85000, TownDraws = 60, TownTriangles = 60000;

        static string[][] Rows(string kind)
        {
            const string file = "Builds/costs.csv";
            if (!File.Exists(file)) Assert.Ignore("No world was built yet");
            return File.ReadAllLines(file).Select(l => l.Split(',')).Where(c => c[0] == kind).ToArray();
        }

        static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        [Test]
        public void EveryView_StaysInsideTheShares()
        {
            var over = Rows("view").Where(c => F(c[2]) > LandDraws || F(c[3]) > LandTriangles || F(c[4]) > TownDraws || F(c[5]) > TownTriangles)
                .Select(c => $"{c[1]}: land {c[2]} draws {c[3]} triangles, town {c[4]} draws {c[5]} triangles").ToArray();
            Assert.IsEmpty(over, "Over the share in docs/speed-budget.md:\n" + string.Join("\n", over));
        }

        [Test]
        public void NothingFlickers_OnASlowWalk()
        {
            // Single pixels on the rims of leaves may differ; a whole spot that flashes may not.
            var bad = Rows("motion").Where(c => F(c[2]) > 0.10f || F(c[3]) > 24).Select(c => $"{c[1]}: {c[2]}% flashes, worst spot {c[3]} of 64").ToArray();
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }
    }
}
