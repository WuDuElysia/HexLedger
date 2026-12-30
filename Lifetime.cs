using System;
using System.Collections.Generic;

namespace HexLedger;

// A lease belongs to exactly one player and one activation. Closing a scope
// cancels subscriptions, temporary tags and timers in reverse registration order.
internal sealed class Lifetime : IDisposable
{
    private readonly Stack<Action> cleanup = new();
    internal bool Closed { get; private set; }
    internal void Own(Action release) {
        ArgumentNullException.ThrowIfNull(release);
        if (Closed) { release(); return; }
        cleanup.Push(release);
    }
    public void Dispose() {
        if (Closed) return;
        Closed=true;
        List<Exception> errors=null;
        while (cleanup.TryPop(out var release)) {
            try { release(); }
            catch(Exception ex) { (errors??=new()).Add(ex); }
        }
        if (errors!=null) throw new AggregateException(errors);
    }
}

// Each player owns this set. Overlapping tag sources release independently.
internal sealed class PlayerTags
{
    internal const string ProtectDeath="Hex.State.Protected.Death";
    private readonly HashSet<(string Tag,string Source)> tokens=new();
    internal bool Has(string tag) {
        foreach(var token in tokens) if (token.Tag==tag) return true;
        return false;
    }
    // Hierarchical lookup: "Hex.State" matches "Hex.State" and "Hex.State.Anything".
    internal bool HasUnder(string prefix) {
        foreach(var token in tokens)
            if (token.Tag==prefix || token.Tag.StartsWith(prefix+".",StringComparison.Ordinal)) return true;
        return false;
    }
    internal void Set(string tag,string source,bool on) {
        if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(tag))
            throw new ArgumentException("A tag and source are required.");
        if (on) tokens.Add((tag,source)); else tokens.Remove((tag,source));
    }
    internal void Clear() => tokens.Clear();
}
