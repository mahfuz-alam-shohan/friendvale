using System.Threading;
using Friendvale.Online;
using NUnit.Framework;

namespace Friendvale.Tests
{
    public class MessageQueueTests
    {
        [Test]
        public void KeepsOrderAndTime_AlsoRoundTheEnd()
        {
            var queue = new MessageQueue(100);
            var into = new byte[100];
            for (int i = 0; i < 1000; i++)
            {
                var message = new byte[1 + i % 40];
                message[message.Length - 1] = (byte)i;
                Assert.IsTrue(queue.TryAdd(message, message.Length, i * 1000003L));
                Assert.IsTrue(queue.TryAdd(new byte[] { 7 }, 1, -i));
                Assert.IsTrue(queue.TryTake(into, out int length, out long tick));
                Assert.AreEqual((message.Length, i * 1000003L, (byte)i), (length, tick, into[length - 1]));
                Assert.IsTrue(queue.TryTake(into, out length, out tick));
                Assert.AreEqual((1, (long)-i, (byte)7), (length, tick, into[0]));
                Assert.IsFalse(queue.TryTake(into, out _, out _));
            }
        }

        [Test]
        public void SaysNoWhenFull_AndLosesNothing()
        {
            var queue = new MessageQueue(100);
            var into = new byte[100];
            Assert.IsTrue(queue.TryAdd(new byte[60], 60, 1));
            Assert.IsTrue(queue.HalfFull);
            Assert.IsFalse(queue.TryAdd(new byte[60], 60, 2));
            Assert.IsTrue(queue.TryTake(into, out int length, out _));
            Assert.AreEqual(60, length);
            Assert.IsFalse(queue.TryTake(into, out _, out _));
        }

        [Test]
        public void TwoThreads_GetEverythingOnce()
        {
            const int Messages = 50000;
            var queue = new MessageQueue(1000);
            var writer = new Thread(() =>
            {
                var message = new byte[4];
                for (int i = 0; i < Messages;)
                {
                    message[0] = (byte)i;
                    message[1] = (byte)(i >> 8);
                    message[2] = (byte)(i >> 16);
                    if (queue.TryAdd(message, 1 + 2 + i % 2, i)) i++;
                    else Thread.Yield();
                }
            });
            writer.Start();
            var into = new byte[16];
            for (int i = 0; i < Messages;)
            {
                if (!queue.TryTake(into, out int length, out long tick)) continue;
                Assert.AreEqual((3 + i % 2, (long)i), (length, tick));
                Assert.AreEqual(i, into[0] | into[1] << 8 | into[2] << 16);
                i++;
            }
            writer.Join();
        }

        [Test]
        public void MakesNoMemory()
        {
            var queue = new MessageQueue(1000);
            var bytes = new byte[100];
            NoMemory.AssertNone(() =>
            {
                for (int i = 0; i < 100; i++)
                {
                    queue.TryAdd(bytes, 90, i);
                    queue.TryTake(bytes, out _, out _);
                }
            });
        }
    }
}
