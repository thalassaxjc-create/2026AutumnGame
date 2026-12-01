using System;

/// <summary>Snapshot validation has no gameplay side effects. Never repair corrupt data by awarding materials.</summary>
internal static class SnapshotGuard
{
    internal static void Require(bool condition, string field)
    {
        if (!condition) throw new ArgumentException("Invalid snapshot: " + field);
    }

    internal static void Range(int value, int min, int max, string field) => Require(value >= min && value <= max, field);
    internal static void Finite(float value, string field) => Require(!float.IsNaN(value) && !float.IsInfinity(value), field);
    internal static void EnumValue<T>(T value) where T : struct, Enum => Require(Enum.IsDefined(typeof(T), value), typeof(T).Name);
    internal static void Length<T>(T[] array, int length, string field) => Require(array != null && array.Length == length, field);
}
