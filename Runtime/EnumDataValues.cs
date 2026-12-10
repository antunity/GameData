using System;
using System.Collections.Generic;

namespace antunity.GameData
{
    /// <summary>An enum entry wrapped in the form of game data.</summary>
    /// <typeparam name="TEnum">the type of the enum</typeparam>
    [Serializable]
    public class EnumData<TEnum> : GameData<TEnum> where TEnum : struct
    {
        public EnumData(TEnum index) : base(index) { }
    }

    /// <summary>A serializable dictionary-style list of enum-value-pairs. This structure is Unity inspector-friendly.</summary>
    /// <typeparam name="TEnum">the enum type</typeparam>
    /// <typeparam name="TValue">the value type</typeparam>
    [Serializable]
    public class EnumDataValues<TEnum, TValue> : GameDataValues<EnumData<TEnum>, TValue> where TEnum : struct
    {
        #region ICopyable

        public new EnumDataValues<TEnum, TValue> Copy()
        {
            var copy = new EnumDataValues<TEnum, TValue>();
            copy.CopyEntriesFrom(this);
            return copy;
        }

        #endregion ICopyable

        /// <summary>Can be used to get or set values in the list by enum index. Setting changes the value of an existing entry.</summary>
        /// <param name="index">the enum index</param>
        /// <returns>the associated value</returns>
        public TValue this[TEnum index]
        {
            get => GetValue(index);
            set => SetValue(index, value);
        }

        /// <summary>A snapshot of the enum indices in the list.</summary>
        public IReadOnlyList<TEnum> Keys => GetKeys<TEnum>();

        /// <summary>Adds an entry to the list.</summary>
        /// <param name="index">the enum index</param>
        /// <param name="value">the value</param>
        public void Add(TEnum index, TValue value) => base.Add(new(index), value);
    }
}