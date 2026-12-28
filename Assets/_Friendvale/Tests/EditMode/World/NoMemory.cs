using System;
using NUnit.Framework;
#if UNITY_5_3_OR_NEWER
using UnityEngine.TestTools.Constraints;
#endif

namespace Friendvale.Tests
{
    /// <summary>Checks that code makes no memory. Works in Unity and in a plain .NET test run.</summary>
    public static class NoMemory
    {
        public static void AssertNone(Action code)
        {
            code(); // the first run may load types
#if UNITY_5_3_OR_NEWER
            Assert.That(new TestDelegate(code), NUnit.Framework.Is.Not.AllocatingGCMemory());
#else
            long before = GC.GetAllocatedBytesForCurrentThread();
            code();
            long made = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(0, made);
#endif
        }
    }
}
