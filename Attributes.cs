using System;
using System.Collections.Generic;

namespace HexLedger;

// Declared attribute keys. The numeric value is the snapshot/wire index and
// must stay stable: append new keys at the end, never reorder or reuse a value.
internal enum Attr
{
    MaxLifePct = 0,
    MaxLifeFlat = 1
}

internal enum ModOp { AddPercent, Multiply, AddFlat }

internal static class AttrLimits
{
    internal static int Min(Attr attr) => 0;
    internal static int Max(Attr attr) => attr switch {
        Attr.MaxLifePct => 1_000_000,
        Attr.MaxLifeFlat => 1_000_000,
        _ => 0
    };
}

// One contribution owned by one activation. Magnitude is evaluated when the
// attribute is aggregated, so it may read the owning effect's live state.
internal sealed class Modifier
{
    internal readonly Attr Attr;
    internal readonly ModOp Op;
    internal readonly Func<int> Magnitude;
    internal Modifier(Attr attr, ModOp op, Func<int> magnitude) {
        Attr=attr; Op=op; Magnitude=magnitude ?? throw new ArgumentNullException(nameof(magnitude));
    }
}

// Per-player modifier list. The result for an attribute does not depend on
// registration order: additive percents are summed first, then products apply.
// The net percent is what this player broadcasts and what AttrMath scales by.
internal sealed class AttributeSet
{
    private readonly List<Modifier> items = new();
    internal static readonly Attr[] Keys = (Attr[])Enum.GetValues(typeof(Attr));
    internal static int KeyCount => Keys.Length;
    internal int Count => items.Count;
    internal void Add(Modifier m) => items.Add(m);
    internal bool Remove(Modifier m) => items.Remove(m);
    internal void Clear() => items.Clear();

    internal int NetPercent(Attr attr) {
        long add=0, mul=100;
        for (int i=0;i<items.Count;i++) {
            var m=items[i];
            if (m.Attr!=attr) continue;
            long v=m.Magnitude();
            if (m.Op==ModOp.AddPercent) add+=v;
            else if (m.Op==ModOp.Multiply) mul=mul*v/100;
        }
        long pct=(100+add)*mul/100-100;
        return (int)Math.Clamp(pct,AttrLimits.Min(attr),AttrLimits.Max(attr));
    }
    // Flat attributes sum their AddFlat modifiers directly (no percent algebra).
    internal int NetFlat(Attr attr) {
        long sum=0;
        for (int i=0;i<items.Count;i++) {
            var m=items[i];
            if (m.Attr!=attr || m.Op!=ModOp.AddFlat) continue;
            sum+=m.Magnitude();
        }
        return (int)Math.Clamp(sum,AttrLimits.Min(attr),AttrLimits.Max(attr));
    }
    // One wire value per Attr: percent attributes carry their net percent,
    // flat attributes carry their summed flat amount.
    internal int Value(Attr attr) => attr==Attr.MaxLifePct ? NetPercent(attr) : NetFlat(attr);
    internal int[] Snapshot() {
        var result=new int[KeyCount];
        for (int i=0;i<result.Length;i++) result[i]=Value(Keys[i]);
        return result;
    }
}

internal static class AttrMath
{
    // Same rounding as Ledger.Scale: floor(value * (100 + percent) / 100).
    internal static int Scale(int value,int percent) {
        long result=(long)value*(100+percent)/100;
        return (int)Math.Clamp(result,0,int.MaxValue);
    }
}

// Wire-side validation for an attribute snapshot received from another client.
internal static class SnapshotRules
{
    internal static bool Valid(int[] values) {
        if (values==null || values.Length!=AttributeSet.KeyCount) return false;
        for (int i=0;i<values.Length;i++) {
            var a=AttributeSet.Keys[i];
            if (values[i]<AttrLimits.Min(a) || values[i]>AttrLimits.Max(a)) return false;
        }
        return true;
    }
}
