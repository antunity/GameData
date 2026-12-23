using System;
using System.Collections.Generic;

using NUnit.Framework;

namespace antunity.GameData.Tests
{
    internal class GameDataValuesTests
    {
        [Test]
        public void ValuesAreReadAndChangedByIndexOrData()
        {
            var item = new TestItem(1);
            var values = new GameDataValues<TestItem, float> { { item, 10f } };

            values[1u] = 20f;
            Assert.AreEqual(20f, values[item]);

            values[item] = 30f;
            Assert.AreEqual(30f, values[1]);
            Assert.AreSame(item, values.Data[0]);
        }

        [Test]
        public void WritingByDataAddsButWritingByIndexDoesNot()
        {
            var values = new GameDataValues<TestItem, float>();

            Assert.Throws<KeyNotFoundException>(() => values[1u] = 1f);
            values[new TestItem(1)] = 1f;

            Assert.AreEqual(1, values.Count);
        }

        [Test]
        public void MissingValues()
        {
            var values = new GameDataValues<TestItem, float> { { new TestItem(1), 10f } };

            Assert.IsFalse(values.TryGetValue(2u, out float value));
            Assert.AreEqual(0f, value);
            Assert.Throws<KeyNotFoundException>(() => { _ = values[2u]; });
            Assert.Throws<KeyNotFoundException>(() => { _ = values[new TestItem(2)]; });
        }

        [Test]
        public void ValuesMayChangeWhileEnumerating()
        {
            var values = new GameDataValues<TestItem, float> { { new TestItem(1), 1f }, { new TestItem(2), 2f } };

            foreach (var pair in values)
                values[pair.Data] = pair.Value * 10f;

            CollectionAssert.AreEqual(new[] { 10f, 20f }, values.Values);
        }

        [Test]
        public void CopyDoesNotShareValues()
        {
            var original = new GameDataValues<TestItem, float> { { new TestItem(1), 1f } };
            var copy = original.Copy();

            copy[1u] = 5f;

            Assert.AreEqual(1f, original[1u]);
            Assert.AreEqual(5f, copy[1u]);
        }

        [Test]
        public void EnumValuesAreKeyedByTheEnum()
        {
            var values = new EnumDataValues<TestKind, string> { { TestKind.Second, "b" }, { TestKind.First, "a" } };

            Assert.AreEqual("a", values[TestKind.First]);
            CollectionAssert.AreEqual(new[] { TestKind.Second, TestKind.First }, values.Keys, "Keys keep the list's order.");
            Assert.IsFalse(values.ContainsIndex(TestKind.None));
            Assert.Throws<ArgumentException>(() => values.Add(TestKind.First, "again"));

            var copy = values.Copy();
            copy[TestKind.First] = "changed";
            Assert.AreEqual("a", values[TestKind.First]);
        }

        [Test]
        public void EnumKeysConvertToAndFromNumbers()
        {
            var values = new EnumDataValues<TestKind, string> { { TestKind.Second, "b" } };

            Assert.AreEqual("b", values[2]);
            CollectionAssert.AreEqual(new[] { 2 }, values.GetKeys<int>());
            Assert.IsFalse(values.ContainsIndex(258), "258 must not wrap to 2 in a byte enum.");
        }
    }
}
