using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

using UnityEngine;
using UnityEngine.TestTools;

using NUnit.Framework;

namespace antunity.GameData.Tests
{
    internal class GameDataRegistryTests
    {
        private readonly List<UnityEngine.Object> created = new();

        private T Track<T>(T asset) where T : UnityEngine.Object
        {
            created.Add(asset);
            return asset;
        }

        [TearDown]
        public void DestroyCreated()
        {
            foreach (var asset in created)
                UnityEngine.Object.DestroyImmediate(asset);
            created.Clear();
        }

        private static GameDataRegistry<TestItem> Registry(params uint[] indices)
        {
            var registry = new GameDataRegistry<TestItem>();
            foreach (uint index in indices)
                registry.Add(new TestItem(index));
            return registry;
        }

        private static uint[] Indices(GameDataRegistry<TestItem> registry) => registry.GetKeys<uint>().ToArray();

        [Test]
        public void EmptyRegistryFindsNothing()
        {
            var registry = Registry();

            Assert.AreEqual(0, registry.Count);
            Assert.IsFalse(registry.ContainsIndex(1u));
            Assert.IsFalse(registry.Remove(1u));
            Assert.IsEmpty(registry.Data);
            Assert.IsEmpty(registry);
        }

        [Test]
        public void DataIsFoundByAnyIntegralKeyType()
        {
            var registry = Registry(7);
            TestItem item = registry.Data[0];

            Assert.AreSame(item, registry[(byte)7]);
            Assert.AreSame(item, registry[(sbyte)7]);
            Assert.AreSame(item, registry[(short)7]);
            Assert.AreSame(item, registry[(ushort)7]);
            Assert.AreSame(item, registry[7]);
            Assert.AreSame(item, registry[7u]);
            Assert.AreSame(item, registry[7L]);
            Assert.AreSame(item, registry[7UL]);
        }

        [Test]
        public void KeysOutsideTheIndexRangeAreNotFound()
        {
            var registry = Registry(0, uint.MaxValue);

            Assert.IsFalse(registry.ContainsIndex(-1), "-1 must not wrap to uint.MaxValue.");
            Assert.IsFalse(registry.ContainsIndex(1L << 32), "2^32 must not wrap to 0.");
            Assert.IsFalse(registry.ContainsIndex(ulong.MaxValue));
        }

        [Test]
        public void KeysOfAnotherKindAreAnError() => Assert.Throws<InvalidCastException>(() => Registry(1).ContainsIndex(1f));

        [Test]
        public void MissingIndexThrows() => Assert.Throws<KeyNotFoundException>(() => { _ = Registry(1)[2u]; });

        [Test]
        public void AddRejectsADuplicateAndKeepsTheFirst()
        {
            var registry = Registry(1);
            TestItem first = registry[1u];

            Assert.Throws<ArgumentException>(() => registry.Add(new TestItem(1)));
            Assert.AreEqual(1, registry.Count);
            Assert.AreSame(first, registry[1u]);
        }

        [Test]
        public void AddRejectsNull() => Assert.Throws<ArgumentNullException>(() => Registry().Add(null));

        [Test]
        public void SetAddsThenReplacesInPlace()
        {
            var registry = Registry(1, 2);
            var replacement = new TestItem(1);

            registry.Set(replacement);
            registry.Set(new TestItem(3));

            Assert.AreSame(replacement, registry[1u]);
            CollectionAssert.AreEqual(new uint[] { 1, 2, 3 }, Indices(registry));
        }

        [Test]
        public void KeyedWriteRejectsDataWithAnotherIndex()
        {
            var registry = Registry(1);

            Assert.Throws<ArgumentException>(() => registry[1u] = new TestItem(2));
            Assert.Throws<ArgumentNullException>(() => registry[1u] = null);
            CollectionAssert.AreEqual(new uint[] { 1 }, Indices(registry));
        }

        [Test]
        public void EntriesAfterARemovedOneAreStillFound()
        {
            var registry = Registry(1, 2, 3);
            TestItem last = registry[3u];

            Assert.IsTrue(registry.Remove(1u));
            Assert.IsTrue(registry.Remove(new TestItem(2)), "Data is matched by index.");

            Assert.AreEqual(1, registry.Count);
            Assert.AreSame(last, registry[3u]);
            Assert.IsFalse(registry.Remove(1u));
        }

        [Test]
        public void ClearedRegistryCanBeFilledAgain()
        {
            var registry = Registry(1, 2);
            registry.Clear();

            Assert.AreEqual(0, registry.Count);
            registry.Add(new TestItem(1));
            CollectionAssert.AreEqual(new uint[] { 1 }, Indices(registry));
        }

        [Test]
        public void CopyDoesNotShareEntries()
        {
            var original = Registry(1, 2);
            var copy = original.Copy();

            copy.Remove(1u);
            original.Add(new TestItem(3));

            CollectionAssert.AreEqual(new uint[] { 1, 2, 3 }, Indices(original));
            CollectionAssert.AreEqual(new uint[] { 2 }, Indices(copy));
        }

        [Test]
        public void ChangingEntriesWhileEnumeratingThrows()
        {
            var registry = Registry(1, 2);

            Assert.Throws<InvalidOperationException>(() =>
            {
                foreach (var item in registry)
                    registry.Remove(item);
            });
        }

        [Test]
        public void EntriesCanBeChangedWhileEnumeratingTheSnapshot()
        {
            var registry = Registry(1, 2, 3);
            var snapshot = registry.Data;

            foreach (var item in snapshot)
                registry.Remove(item);

            Assert.AreEqual(0, registry.Count);
            Assert.AreEqual(3, snapshot.Count, "A snapshot already handed out must not change.");
            Assert.IsEmpty(registry.Data);
        }

        [Test]
        public void SerializedNullsAndDuplicatesAreSkippedButKept()
        {
            var holder = Track(ScriptableObject.CreateInstance<RegistryHolder>());
            var first = Track(TestAsset.Create<TestAsset>(1));
            var duplicate = Track(TestAsset.Create<TestAsset>(1));
            var second = Track(TestAsset.Create<TestAsset>(2));

            holder.SetItems(null, first, duplicate, second);
            LogAssert.Expect(LogType.Warning, new Regex("duplicate index at position 2"));

            CollectionAssert.AreEqual(new[] { first, second }, holder.registry.ToArray());
            Assert.AreEqual(2, holder.registry.Count);
            Assert.AreSame(first, holder.registry[1u]);
            Assert.AreEqual(4, holder.SerializedCount, "The inspector may be editing the skipped entries.");
        }

        [Test]
        public void LookupFollowsInspectorEdits()
        {
            var holder = Track(ScriptableObject.CreateInstance<RegistryHolder>());
            var first = Track(TestAsset.Create<TestAsset>(1));
            var second = Track(TestAsset.Create<TestAsset>(2));

            holder.SetItems(first);
            Assert.IsTrue(holder.registry.ContainsIndex(1u));

            holder.SetItems(second);
            Assert.IsFalse(holder.registry.ContainsIndex(1u));
            Assert.AreSame(second, holder.registry[2u]);
        }
    }
}
