using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

using UnityEngine;
using UnityEngine.TestTools;

using NUnit.Framework;

using Cache = antunity.GameData.GameDataCache<uint, antunity.GameData.Tests.TestInfo>;

namespace antunity.GameData.Tests
{
    internal class GameDataCacheTests
    {
        private TestAsset asset;

        private OtherTestAsset other;

        [SetUp]
        public void SetUp()
        {
            Cache.Clear();
            asset = TestAsset.Create<TestAsset>(1, new TestInfo(10, 1, 2));
            other = TestAsset.Create<OtherTestAsset>(1, new TestInfo(99));
        }

        [TearDown]
        public void TearDown()
        {
            Cache.Clear();
            UnityEngine.Object.DestroyImmediate(asset);
            UnityEngine.Object.DestroyImmediate(other);
        }

        [Test]
        public void InstanceOfAnUnregisteredIndexThrows() => Assert.Throws<KeyNotFoundException>(() => new TestInstance(1));

        [Test]
        public void InstanceOfAMissingAssetThrows() => Assert.Throws<ArgumentNullException>(() => new TestInstance(null));

        [Test]
        public void CreatingFromAnAssetRegistersIt()
        {
            Assert.AreEqual(10, new TestInstance(asset).Template.amount);
            Assert.IsTrue(Cache.IsRegistered(1));
            Assert.AreEqual(10, new TestInstance(1).Template.amount);
        }

        [Test]
        public void RegisterNeverReplaces()
        {
            Assert.IsTrue(Cache.Register(1, new TestInfo(5)));
            Assert.IsFalse(Cache.Register(1, new TestInfo(6)));
            Assert.IsFalse(asset.Register());
            Assert.IsTrue(Cache.TryGetTemplate(1, out var template));
            Assert.AreEqual(5, template.amount);
        }

        [Test]
        public void OverrideReachesExistingInstances()
        {
            var instance = new TestInstance(asset);

            Cache.Override(1, new TestInfo(50));

            Assert.AreEqual(50, instance.Template.amount);
            Assert.AreEqual(50, new TestInstance(asset).Template.amount, "The asset must not undo the override.");
            Assert.AreEqual(10, asset.Template.amount, "The asset itself must not change.");
        }

        [Test]
        public void TemplatesAreCopied()
        {
            asset.Register();
            asset.Template.list.Add(3);

            Cache.TryGetTemplate(1, out var template);
            CollectionAssert.AreEqual(new[] { 1, 2 }, template.list);
        }

        [Test]
        public void ChangingAnInstanceIndexChangesItsTemplate()
        {
            Cache.Register(1, new TestInfo(1));
            Cache.Register(2, new TestInfo(2));

            var instance = new TestInstance(1);
            instance.Index = 2;

            Assert.AreEqual(2, instance.Template.amount);
        }

        [Test]
        public void IndexSharedByTwoAssetTypesIsReported()
        {
            asset.Register();
            LogAssert.Expect(LogType.Error, new Regex("already registered by `TestAsset`"));

            Assert.IsFalse(other.Register());
            Cache.TryGetTemplate(1, out var template);
            Assert.AreEqual(10, template.amount);
        }

        [Test]
        public void ClearAllForgetsTemplatesAndTheCacheStillWorks()
        {
            asset.Register();
            GameDataCacheManager.ClearAll();

            Assert.IsFalse(Cache.IsRegistered(1));
            Assert.IsTrue(asset.Register());
            GameDataCacheManager.ClearAll();
            Assert.IsFalse(Cache.IsRegistered(1), "The cache must stay registered with the manager.");
        }
    }
}
