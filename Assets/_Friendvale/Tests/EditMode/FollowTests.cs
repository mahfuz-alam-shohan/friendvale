using NUnit.Framework;

namespace Friendvale.Tests
{
    /// <summary>The walking camera: walls at once, trunks and posts softly, kerbs without a hop.</summary>
    public class FollowTests
    {
        const float Dt = 1f / 30f;

        [Test]
        public void AWall_BringsTheCameraInAtOnce()
        {
            var view = new Follow(6.5f);
            Assert.AreEqual(2f, view.Back(2f, 6.5f, Dt), 1e-4f);
            Assert.Less(view.Back(6.5f, 6.5f, Dt), 2.5f, "back out gently");
        }

        [Test]
        public void ATrunkThatPasses_DoesNotMoveIt_OneThatStaysDoes()
        {
            var view = new Follow(6.5f);
            for (int i = 0; i < 4; i++) Assert.AreEqual(6.5f, view.Back(6.5f, 2.5f, Dt), 1e-4f);
            float last = view.Back(6.5f, 6.5f, Dt);
            for (int i = 0; i < 45; i++)
            {
                float now = view.Back(6.5f, 2.5f, Dt);
                Assert.Less(last - now, 1.2f, "no jump");
                last = now;
            }
            Assert.AreEqual(2.5f, last, 0.02f);
        }

        [Test]
        public void AKerb_DoesNotMakeTheViewHop()
        {
            var view = new Follow(6.5f);
            float last = view.Up(0f, true, Dt);
            for (int i = 0; i < 30; i++)
            {
                float now = view.Up(0.15f, true, Dt);
                Assert.Less(now - last, 0.07f);
                last = now;
            }
            Assert.AreEqual(0.15f, last, 1e-3f);
            Assert.AreEqual(1.15f, view.Up(1.15f, false, Dt), 0.01f, "a jump is followed as it is");
            Assert.AreEqual(9f, view.Up(9f, true, Dt), 1e-4f, "put somewhere else");
        }
    }
}
