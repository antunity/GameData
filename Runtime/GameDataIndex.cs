using System;
using System.Collections.Generic;
using Unity.Collections.LowLevel.Unsafe;

namespace antunity.GameData
{
    /// <summary>
    /// Converts index values between index types without boxing. The same type passes through unchanged; integral types
    /// (and enums, by their underlying type) convert when the value fits. Anything else is reported as incompatible.
    /// </summary>
    internal static class IndexConvert
    {
        private static class Code<T>
        {
            // Enums report the type code of their underlying type
            public static readonly TypeCode Value = Type.GetTypeCode(typeof(T));
        }

        public static bool TryConvert<TFrom, TTo>(TFrom value, out TTo result) where TFrom : struct where TTo : struct
        {
            if (typeof(TFrom) == typeof(TTo))
            {
                result = UnsafeUtility.As<TFrom, TTo>(ref value);
                return true;
            }

            if (TryToInt64(value, out long number) && TryFromInt64(number, out result))
                return true;

            result = default;
            return false;
        }

        /// <summary>Whether the type is an integral type or an enum, i.e. whether it takes part in lenient index conversion.</summary>
        public static bool IsIntegral<T>() where T : struct => Code<T>.Value is >= TypeCode.SByte and <= TypeCode.UInt64;

        public static TTo Convert<TFrom, TTo>(TFrom value) where TFrom : struct where TTo : struct
        {
            if (TryConvert(value, out TTo result))
                return result;

            throw new InvalidCastException($"Index `{value}` of type `{typeof(TFrom).Name}` cannot be used as an index of type `{typeof(TTo).Name}`.");
        }

        private static bool TryToInt64<T>(T value, out long result) where T : struct
        {
            switch (Code<T>.Value)
            {
                case TypeCode.SByte: result = UnsafeUtility.As<T, sbyte>(ref value); return true;
                case TypeCode.Byte: result = UnsafeUtility.As<T, byte>(ref value); return true;
                case TypeCode.Int16: result = UnsafeUtility.As<T, short>(ref value); return true;
                case TypeCode.UInt16: result = UnsafeUtility.As<T, ushort>(ref value); return true;
                case TypeCode.Int32: result = UnsafeUtility.As<T, int>(ref value); return true;
                case TypeCode.UInt32: result = UnsafeUtility.As<T, uint>(ref value); return true;
                case TypeCode.Int64: result = UnsafeUtility.As<T, long>(ref value); return true;
                case TypeCode.UInt64:
                    ulong unsigned = UnsafeUtility.As<T, ulong>(ref value);
                    result = (long)unsigned;
                    return unsigned <= long.MaxValue;
                default: result = 0; return false;
            }
        }

        private static bool TryFromInt64<T>(long value, out T result) where T : struct
        {
            result = default;
            switch (Code<T>.Value)
            {
                case TypeCode.SByte: if (value < sbyte.MinValue || value > sbyte.MaxValue) return false; sbyte i8 = (sbyte)value; result = UnsafeUtility.As<sbyte, T>(ref i8); return true;
                case TypeCode.Byte: if (value < byte.MinValue || value > byte.MaxValue) return false; byte u8 = (byte)value; result = UnsafeUtility.As<byte, T>(ref u8); return true;
                case TypeCode.Int16: if (value < short.MinValue || value > short.MaxValue) return false; short i16 = (short)value; result = UnsafeUtility.As<short, T>(ref i16); return true;
                case TypeCode.UInt16: if (value < ushort.MinValue || value > ushort.MaxValue) return false; ushort u16 = (ushort)value; result = UnsafeUtility.As<ushort, T>(ref u16); return true;
                case TypeCode.Int32: if (value < int.MinValue || value > int.MaxValue) return false; int i32 = (int)value; result = UnsafeUtility.As<int, T>(ref i32); return true;
                case TypeCode.UInt32: if (value < uint.MinValue || value > uint.MaxValue) return false; uint u32 = (uint)value; result = UnsafeUtility.As<uint, T>(ref u32); return true;
                case TypeCode.Int64: result = UnsafeUtility.As<long, T>(ref value); return true;
                case TypeCode.UInt64: if (value < 0) return false; ulong u64 = (ulong)value; result = UnsafeUtility.As<ulong, T>(ref u64); return true;
                default: return false;
            }
        }
    }

    /// <summary>Implemented by game data that knows its index type, so collections can build a typed lookup without reflection.</summary>
    internal interface IIndexSource
    {
        IndexMap CreateIndexMap();
    }

    /// <summary>A lookup from index to list position, typed by the index type of the entries it was created from.</summary>
    internal abstract class IndexMap
    {
        public abstract Type IndexType { get; }

        public abstract int Count { get; }

        public abstract void Clear();

        /// <summary>Adds an entry's index at a position; false if the index is already taken.</summary>
        public abstract bool TryAdd(IGameDataBase source, int position);

        /// <summary>Whether the entry's index is mapped to exactly this position (i.e. it is not a skipped duplicate).</summary>
        public abstract bool IsAt(IGameDataBase source, int position);

        public abstract bool TryGet<TKey>(TKey key, out int position) where TKey : struct;

        /// <summary>The position of the entry with the same index as the given data.</summary>
        public abstract bool Find(IGameDataBase source, out int position);

        public abstract bool Matches<TKey>(TKey key, IGameDataBase source) where TKey : struct;

        public static IndexMap For(IGameDataBase source) => source is IIndexSource indexed
            ? indexed.CreateIndexMap()
            : throw new NotSupportedException($"`{source.GetType().Name}` must derive from GameData<TIndex> or GameDataAsset<TIndex> to be held in a game data collection.");
    }

    internal sealed class IndexMap<TIndex> : IndexMap where TIndex : struct
    {
        private readonly Dictionary<TIndex, int> positions = new();

        public override Type IndexType => typeof(TIndex);

        public override int Count => positions.Count;

        public override void Clear() => positions.Clear();

        public override bool TryAdd(IGameDataBase source, int position) => positions.TryAdd(source.GetIndex<TIndex>(), position);

        public override bool IsAt(IGameDataBase source, int position) => positions.TryGetValue(source.GetIndex<TIndex>(), out int mapped) && mapped == position;

        public override bool Find(IGameDataBase source, out int position) => positions.TryGetValue(source.GetIndex<TIndex>(), out position);

        public override bool TryGet<TKey>(TKey key, out int position)
        {
            if (IndexConvert.TryConvert(key, out TIndex index))
                return positions.TryGetValue(index, out position);

            // An integral key that is out of range cannot be in the map; any other type is a usage error
            position = -1;
            if (IndexConvert.IsIntegral<TKey>())
                return false;

            throw new InvalidCastException($"A key of type `{typeof(TKey).Name}` cannot look up entries indexed by `{typeof(TIndex).Name}`.");
        }

        public override bool Matches<TKey>(TKey key, IGameDataBase source) =>
            IndexConvert.TryConvert(key, out TIndex index) && EqualityComparer<TIndex>.Default.Equals(index, source.GetIndex<TIndex>());
    }
}
