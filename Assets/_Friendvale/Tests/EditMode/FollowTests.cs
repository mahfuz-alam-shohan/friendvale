using NUnit.Framework;

namespace Friendvale.Tests
{
    /// <summary>The walking camera: walls at once, posts softly, trees not at all, kerbs without a hop.</summary>
    public class FollowTests
    {
        const float Dt = 1f / 30f;

        [Test]
        public void AWall_BringsTheCameraInAtOnce()
        {
            var view = new Follow(6.5f);
            Assert.AreEqual(2f, view.Back(2f, 6.5f, 6.5f, Dt), 1e-4f);
            Assert.Less(view.Back(6.5f, 6.5f, 6.5f, Dt), 2.5f, "back out gently");
        }

        [Test]
        public void APostThatPasses_DoesNotMoveIt_OneThatStaysDoes()
        {
            var view = new Follow(6.5f);
            for (int i = 0; i < 4; i++) Assert.AreEqual(6.5f, view.Back(6.5f, 2.5f, 6.5f, Dt), 1e-4f);
            float last = view.Back(6.5f, 6.5f, 6.5f, Dt);
            for (int i = 0; i < 45; i++)
            {
                float now = view.Back(6.5f, 2.5f, 6.5f, Dt);
                Assert.Less(last - now, 1.6f, "no jump");
                last = now;
            }
            Assert.AreEqual(2.5f, last, 0.02f);
        }

        [Test]
        public void AWallThatComesNear_IsMetSoftly()
        {
            // The thumb swings the view 90 degrees a second toward a wall that will leave 2 m.
            var view = new Follow(6.5f);
            float last = 6.5f, most = 0f;
            for (float left = 45f; left > -10f; left -= 3f)
            {
                float a = left < 10f ? 2f : 6.5f, b = left < 20f ? 2f : 6.5f, c = left < 30f ? 2f : 6.5f;
                float now = view.Back(left < 0f ? 2f : 6.5f, 6.5f, Follow.Beside(6.5f, System.Math.Max(a, b), System.Math.Max(b, c)), Dt);
                most = System.Math.Max(most, last - now);
                last = now;
            }
            Assert.Less(most, 1.6f, "4.5 m without looking ahead");
            Assert.AreEqual(2f, last, 0.01f);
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
