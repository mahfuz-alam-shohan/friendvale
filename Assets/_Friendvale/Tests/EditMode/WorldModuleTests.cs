using NUnit.Framework;

namespace Friendvale.Tests
{
    public class WorldModuleTests
    {
        [Test]
        public void TimeOfDay_ValuesNeverChange()
        {
            // These numbers are sent between phones and saved; renumbering breaks online play.
            Assert.AreEqual(0, (int)Friendvale.World.TimeOfDay.Morning);
            Assert.AreEqual(1, (int)Friendvale.World.TimeOfDay.Noon);
            Assert.AreEqual(2, (int)Friendvale.World.TimeOfDay.Evening);
            Assert.AreEqual(3, (int)Friendvale.World.TimeOfDay.Night);
        }

        [Test]
        public void WorldData_HasAVersion()
        {
            Assert.GreaterOrEqual(Friendvale.World.WorldData.Version, 1);
        }

        [Test]
        public void GameCode_DoesNotDependOnOnline()
        {
            // The game must run with online play switched off.
            foreach (var reference in typeof(Friendvale.SkyMood).Assembly.GetReferencedAssemblies())
            {
                Assert.AreNotEqual("Friendvale.Online", reference.Name);
            }
        }
    }
}
