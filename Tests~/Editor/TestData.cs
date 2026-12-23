using System;
using System.Collections.Generic;

using UnityEditor;
using UnityEngine;

namespace antunity.GameData.Tests
{
    [Serializable]
    internal class TestItem : GameData<uint>
    {
        public TestItem(uint index) : base(index) { }
    }

    internal enum TestKind : byte { None, First, Second }

    [Serializable]
    internal struct TestInfo : ICopyable<TestInfo>
    {
        public int amount;

        public List<int> list;

        public TestInfo(int amount, params int[] list)
        {
            this.amount = amount;
            this.list = new(list);
        }

        public TestInfo Copy() => new() { amount = amount, list = list != null ? new(list) : null };
    }

    internal class TestAsset : GameDataAsset<uint, TestInfo>
    {
        public static T Create<T>(uint index, TestInfo info = default) where T : TestAsset
        {
            var asset = ScriptableObject.CreateInstance<T>();
            asset.name = $"{typeof(T).Name}{index}";
            asset.index = index;
            asset.template = info;
            return asset;
        }
    }

    internal class OtherTestAsset : TestAsset { }

    internal class TestInstance : GameData<uint, TestInfo>
    {
        public TestInstance(uint index) : base(index) { }

        public TestInstance(TestAsset asset) : base(asset) { }
    }

    /// <summary>Holds a registry as an asset or component would, so Unity serializes it.</summary>
    internal class RegistryHolder : ScriptableObject
    {
        public GameDataRegistry<TestAsset> registry = new();

        /// <summary>Changes the serialized list as the inspector does.</summary>
        public void SetItems(params TestAsset[] assets)
        {
            var serialized = new SerializedObject(this);
            var items = serialized.FindProperty("registry.items");
            items.arraySize = assets.Length;
            for (int i = 0; i < assets.Length; i++)
                items.GetArrayElementAtIndex(i).objectReferenceValue = assets[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public int SerializedCount => new SerializedObject(this).FindProperty("registry.items").arraySize;
    }
}
