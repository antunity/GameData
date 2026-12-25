using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

using NUnit.Framework;

using Object = UnityEngine.Object;

namespace antunity.GameData.Tests
{
    /// <summary>What the inspector shows for game data, and what an edit in it does.</summary>
    internal class DrawerTests
    {
        private const string FOLDER = "Assets/DrawerTests";

        [Serializable]
        private class DropdownInstance : GameData<uint, DropdownInfo>
        {
            public float amount;

            public DropdownInstance() : base(1) { }
        }

        [Serializable, GameDataDrawer(GameDataLayout.Horizontal)]
        private struct Columns : IUseGameDataDrawer
        {
            public float width;

            public bool visible;
        }

        [Serializable]
        private class BaseEntry : IUseGameDataDrawer
        {
            [SerializeField] private int inherited;

            [HideInInspector] public int hidden;
        }

        [Serializable]
        private class Entry : BaseEntry
        {
            public Columns columns;
        }

        private interface IShape { }

        [Serializable]
        private class Circle : IShape
        {
            public float radius;
        }

        private class Holder : ScriptableObject
        {
            public GameDataRegistry<TestAsset> registry = new();

            public GameDataValues<TestAsset, float> values = new();

            public EnumDataValues<TestKind, float> kinds = new();

            public TestItem item = new(7);

            public Entry entry = new();

            public Columns columns;

            public TestAsset asset;

            public string text;

            [SerializeReference] public IShape shape;

            [SerializeReference] public IShape noShape;

            [SerializeReference] public DropdownInstance instance;
        }

        private readonly List<Object> created = new();

        private Holder holder;

        private SerializedObject serialized;

        [SetUp]
        public void SetUp()
        {
            holder = Track(ScriptableObject.CreateInstance<Holder>());
            holder.shape = new Circle();
            serialized = new SerializedObject(holder);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var item in created)
                Object.DestroyImmediate(item);
            created.Clear();
            serialized.Dispose();
            AssetDatabase.DeleteAsset(FOLDER);
        }

        private T Track<T>(T item) where T : Object
        {
            created.Add(item);
            return item;
        }

        private TestAsset NewAsset(uint index) => Track(TestAsset.Create<TestAsset>(index));

        private SerializedProperty Property(string path) => serialized.FindProperty(path);

        private void SetArray(string path, int size, Action<SerializedProperty, int> set)
        {
            var array = Property(path);
            array.arraySize = size;
            for (int i = 0; i < size; i++)
                set(array.GetArrayElementAtIndex(i), i);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        #region Helpers

        [Test]
        public void ChildrenAreTheVisibleOnesDirectlyUnder()
        {
            string Children(string path) => string.Join(" ", GameDataDrawerUtility.VisibleChildren(Property(path)).Select(child => child.name));
            Assert.AreEqual("inherited columns", Children("entry"));
            Assert.AreEqual("width visible", Children("entry.columns"));
            Assert.AreEqual("radius", Children("shape"));
            Assert.AreEqual("", Children("noShape"));
        }

        [Test]
        public void TypeOfAChildIsThatOfItsField()
        {
            Assert.AreEqual(typeof(Columns), GameDataDrawerUtility.ResolveChildType(typeof(Entry), Property("entry.columns")));
            Assert.AreEqual(typeof(int), GameDataDrawerUtility.ResolveChildType(typeof(Entry), Property("entry.inherited")), "private, in a base class");
            Assert.AreEqual(typeof(Circle), GameDataDrawerUtility.ResolveChildType(typeof(Holder), Property("shape")), "the type of its value");
            Assert.IsNull(GameDataDrawerUtility.ResolveChildType(typeof(Holder), Property("noShape")));
            Assert.IsNull(GameDataDrawerUtility.ResolveChildType(typeof(Columns), Property("text")));
            Assert.IsNull(GameDataDrawerUtility.ResolveChildType(null, Property("text")));
        }

        [Test]
        public void LayoutIsThatOfTheAttribute()
        {
            Assert.AreEqual(GameDataLayout.Horizontal, GameDataDrawerUtility.GetLayout(typeof(Columns)));
            Assert.AreEqual(GameDataLayout.None, GameDataDrawerUtility.GetLayout(typeof(Entry)));
            Assert.AreEqual(GameDataLayout.None, GameDataDrawerUtility.GetLayout(null));
        }

        [TestCase(typeof(GameDataRegistry<TestAsset>), true)]
        [TestCase(typeof(GameDataValues<TestAsset, float>), true)]
        [TestCase(typeof(EnumDataValues<TestKind, float>), true)]
        [TestCase(typeof(TestItem), false)]
        [TestCase(typeof(Columns), false)]
        [TestCase(null, false)]
        public void OwnDrawerIsKnown(Type type, bool expected) => Assert.AreEqual(expected, GameDataDrawerUtility.HasCustomDrawer(type));

        [Test]
        public void SerializedObjectLivesAsLongAsItsTarget()
        {
            Assert.IsFalse(GameDataDrawerUtility.IsAlive(null));
            Assert.IsTrue(GameDataDrawerUtility.IsAlive(serialized));
            var other = new SerializedObject(NewAsset(1));
            other.Dispose();
            Assert.IsFalse(GameDataDrawerUtility.IsAlive(other));
            Object.DestroyImmediate(holder);
            Assert.IsFalse(GameDataDrawerUtility.IsAlive(serialized));
        }

        [Test]
        public void IndexIsRead()
        {
            object Index(string path) => GameDataDrawerUtility.TryGetIndex(Property(path), out object index) ? index : null;
            Assert.AreEqual(7, Index("item"));
            Assert.IsNull(Index("asset"));
            Assert.IsNull(Index("text"));
            Assert.IsNull(Index("columns"));
            Assert.IsFalse(GameDataDrawerUtility.TryGetIndex(null, out _));

            Property("asset").objectReferenceValue = NewAsset(12);
            Assert.AreEqual(12, Index("asset"));

            SetArray("kinds.dataValuePairs", 1, (pair, i) => pair.FindPropertyRelative("data.index").enumValueIndex = 2);
            Assert.IsNotNull(Index("kinds.dataValuePairs.Array.data[0].data"));
        }

        [Test]
        public void EntryIsNamedAfterItsData()
        {
            string Describe(string path) => GameDataDrawerUtility.DescribeEntry(Property(path));
            Assert.AreEqual("[7]", Describe("item"));
            Assert.IsNull(Describe("asset"));
            Assert.IsNull(Describe("columns"));

            SetArray("values.dataValuePairs", 1, (pair, i) => pair.FindPropertyRelative("data").objectReferenceValue = NewAsset(12));
            Assert.AreEqual("TestAsset12", Describe("values.dataValuePairs.Array.data[0]"));
            SetArray("kinds.dataValuePairs", 1, (pair, i) => pair.FindPropertyRelative("data.index").enumValueIndex = 2);
            Assert.AreEqual("Second", Describe("kinds.dataValuePairs.Array.data[0]"));
        }

        #endregion Helpers

        #region In a window

        /// <summary>On a slow PC the editor would leave part of a binding for later frames: while this is in use it finishes at once.</summary>
        private class WholeBinding : IDisposable
        {
            private static readonly PropertyInfo setting = typeof(PropertyField).Assembly.GetTypes().Concat(typeof(VisualElement).Assembly.GetTypes())
                .Select(type => type.GetProperty("disableBindingsThrottling", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                .First(property => property != null);

            private readonly object before = setting.GetValue(null);

            public WholeBinding() => setting.SetValue(null, true);

            public void Dispose() => setting.SetValue(null, before);
        }

        /// <summary>Shows a property in a window, where it is bound and takes input as in the inspector.</summary>
        private PropertyField Show(string path)
        {
            var field = new PropertyField(Property(path));
            var window = Track(ScriptableObject.CreateInstance<EditorWindow>());
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) // In batch mode: only the drawing is missing
            {
                LogAssert.Expect(LogType.Error, "No graphic device is available to initialize the view.");
                LogAssert.Expect(LogType.Error, "No graphic device is available to show the window.");
                LogAssert.Expect(LogType.Error, "No graphic device is available to initialize the view.");
            }
            window.ShowPopup();
            window.rootVisualElement.Add(field);
            using (new WholeBinding())
                window.rootVisualElement.Bind(serialized);
            return field;
        }

        private static string Labels(VisualElement element) =>
            string.Join(", ", element.Query<Label>().ToList().Select(label => label.text).Where(text => !string.IsNullOrEmpty(text)));

        private string Warning(string path)
        {
            var box = Show(path).Q<HelpBox>();
            return box.style.display == DisplayStyle.None ? null : box.text.Replace("\r", "");
        }

        [Test]
        public void WrapperAroundOneFieldIsThatField()
        {
            var field = Show("item");
            Assert.IsNull(field.Q<Foldout>());
            Assert.AreEqual("Item", Labels(field));
        }

        [Test]
        public void VerticalEntryIsAFoldout()
        {
            Property("entry").isExpanded = false;
            var foldout = Show("entry").Q<Foldout>();
            Assert.AreEqual("Entry", foldout.text);
            Assert.IsFalse(foldout.value);
            foldout.value = true;
            Assert.IsTrue(Property("entry").isExpanded);

            // What a toggle among its fields sends when it is switched off
            var visible = foldout.Query<PropertyField>().Where(field => field.bindingPath == "entry.columns.visible").First();
            using (var change = ChangeEvent<bool>.GetPooled(true, false))
            {
                change.target = visible;
                visible.SendEvent(change);
            }
            Assert.IsTrue(Property("entry").isExpanded, "a toggle inside it is not its own");
        }

        [Test]
        public void HorizontalEntryIsAColumnPerField() => Assert.AreEqual("Columns, Width, Visible", Labels(Show("columns")));

        [Test]
        public void ListReportsWhatTheGameIgnores()
        {
            var one = NewAsset(1);
            SetArray("registry.items", 2, (item, i) => item.objectReferenceValue = i == 0 ? one : NewAsset(2));
            Assert.IsNull(Warning("registry"));

            SetArray("registry.items", 3, (item, i) => item.objectReferenceValue = i == 1 ? null : one);
            Assert.AreEqual("Element 1 has no game data.\nElement 2 duplicates index 1 of element 0.\nThese elements are ignored at runtime.", Warning("registry"));

            SetArray("registry.items", 9, (item, i) => item.objectReferenceValue = null);
            string[] lines = Warning("registry").Split('\n');
            Assert.AreEqual(7, lines.Length);
            Assert.AreEqual("...and 4 more.", lines[5]);
        }

        [Test]
        public void ValuesReportTheirData()
        {
            SetArray("kinds.dataValuePairs", 2, (pair, i) => pair.FindPropertyRelative("data.index").enumValueIndex = i);
            Assert.IsNull(Warning("kinds"));
            SetArray("kinds.dataValuePairs", 2, (pair, i) => pair.FindPropertyRelative("data.index").enumValueIndex = 1);
            StringAssert.StartsWith("Element 1 duplicates index", Warning("kinds"));
        }

        [Test]
        public void NewElementIsNotACopyOfTheLast()
        {
            var one = NewAsset(1);
            SetArray("registry.items", 1, (item, i) => item.objectReferenceValue = one);
            Show("registry").Q<ListView>().viewController.AddItems(1);
            serialized.Update();
            Assert.AreEqual(2, Property("registry.items").arraySize);
            Assert.AreSame(one, Property("registry.items.Array.data[0]").objectReferenceValue);
            Assert.IsNull(Property("registry.items.Array.data[1]").objectReferenceValue);
        }

        [Test]
        public void ListEntryIsHeadedByItsData()
        {
            SetArray("values.dataValuePairs", 1, (pair, i) => pair.FindPropertyRelative("data").objectReferenceValue = NewAsset(1));
            const string ENTRY = "values.dataValuePairs.Array.data[0]";
            Property(ENTRY).isExpanded = false;
            var foldout = Show(ENTRY).Q<Foldout>();
            string Fields(VisualElement element) => string.Join(" ", element.Query<PropertyField>().ToList().Select(field => field.bindingPath.Substring(ENTRY.Length)));
            Assert.AreEqual(".data .value", Fields(foldout));
            Assert.AreEqual(".value", Fields(foldout.contentContainer), "what the foldout hides");
            Assert.IsFalse(foldout.value);
            foldout.value = true;
            Assert.IsTrue(Property(ENTRY).isExpanded);
        }

        private static DropdownAsset NewDropdownAsset(uint index)
        {
            var asset = ScriptableObject.CreateInstance<DropdownAsset>();
            asset.Set(index);
            return asset;
        }

        [Test]
        public void IndexIsPickedByTheNameOfItsAsset()
        {
            AssetDatabase.CreateFolder("Assets", "DrawerTests");
            foreach (var (index, name) in new[] { (10u, "Axe"), (2u, "Bow"), (30u, "Club"), (4u, "Dagger") }) // Unity finds them by name
                AssetDatabase.CreateAsset(NewDropdownAsset(index), $"{FOLDER}/{name}.asset");
            Track(NewDropdownAsset(1)).Register(); // An instance needs its template

            holder.instance = new DropdownInstance();
            serialized.Update();
            var dropdown = Show("instance").Q<DropdownField>();
            CollectionAssert.AreEqual(new[] { "1: (no asset)", "2: Bow", "4: Dagger", "10: Axe", "30: Club" }, dropdown.choices);
            Assert.AreEqual("1: (no asset)", dropdown.value);

            dropdown.value = "10: Axe";
            Assert.AreEqual(10u, holder.instance.Index);
        }

        #endregion In a window
    }
}
