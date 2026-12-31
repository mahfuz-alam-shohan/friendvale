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

        /// <summary>The most the view moves in one frame while it swings, from the edge of a wall that leaves 2 m, over it, and on.</summary>
        static float Swing(float rate, float wide, float side = 1f)
        {
            var view = new Follow(6.5f);
            float last = 6.5f, most = 0f, nearest = 6.5f, at = -100f;
            for (int i = -20; i < 200 && at < wide + 60f; i++)
            {
                float turn = i < 0 ? 0f : rate * System.Math.Min(1f, i / 3f);
                at += turn * Dt;
                System.Func<float, float> free = d => at + side * d > 0f && at + side * d < wide ? 2f : 6.5f;
                float now = view.Back(free(0f), 6.5f, view.Beside(free, 6.5f, free(0f), side * turn, 0f, Dt), Dt);
                Assert.LessOrEqual(now, free(0f) + 1e-4f, "never behind a wall");
                most = System.Math.Max(most, System.Math.Abs(last - now));
                nearest = System.Math.Min(nearest, last = now);
            }
            Assert.AreEqual(2f, nearest, 0.05f);
            return most;
        }

        [Test]
        public void AWallThatComesNear_IsMetSoftly()
        {
            // 4.5 m at once without looking ahead.
            foreach (float rate in new[] { 60f, 150f, 250f }) Assert.Less(Swing(rate, 120f), 0.95f, rate + " degrees a second");
            Assert.AreEqual(Swing(150f, 120f), Swing(150f, 120f, -1f), 0.01f, "the same to the left");
            Assert.Less(Swing(400f, 160f), 1.1f, "a hard flick");
        }

        [Test]
        public void APostBeside_DoesNotMoveIt()
        {
            var view = new Follow(6.5f);
            for (float at = 45f; at > 8f; at -= 1f)
                Assert.Greater(view.Beside(d => System.Math.Abs(d - at) < 3f ? 2f : 6.5f, 6.5f, 6.5f, 30f, 0f, Dt), 6.4f);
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
