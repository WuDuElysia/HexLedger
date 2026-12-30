using System;
using System.Collections.Generic;

namespace HexLedger;

internal sealed class CueInfo
{
    internal readonly string Id;
    internal readonly bool Replicate;
    internal readonly long Cooldown;
    internal CueInfo(string id,bool replicate,long cooldown) {
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A cue needs an id.");
        if (cooldown<0) throw new ArgumentException("Negative cue cooldown: "+id);
        Id=id; Replicate=replicate; Cooldown=cooldown;
    }
}

// Registry and throttle bookkeeping for cosmetic cues. Playback lives outside
// this class so the rules can be checked without the game assembly.
internal sealed class CueBook
{
    private readonly List<CueInfo> cues = new();
    private readonly Dictionary<string,int> byId = new(StringComparer.Ordinal);
    private readonly Dictionary<(int Cue,int Slot),long> last = new();
    internal int Count => cues.Count;
    internal CueInfo this[int index] => cues[index];
    internal int Register(CueInfo cue) {
        if (byId.ContainsKey(cue.Id)) throw new ArgumentException("Duplicate cue: "+cue.Id);
        cues.Add(cue);
        byId.Add(cue.Id,cues.Count-1);
        return cues.Count-1;
    }
    internal bool TryIndex(string id,out int index) => byId.TryGetValue(id,out index);
    internal bool ValidIndex(int index) => index>=0 && index<cues.Count;
    internal bool Replicate(int index) => ValidIndex(index) && cues[index].Replicate;
    // One throttle window per (cue, player slot). A non-positive cooldown never blocks.
    internal bool Allow(int index,int slot,long tick) {
        if (!ValidIndex(index)) return false;
        var key=(index,slot);
        if (last.TryGetValue(key,out long prev) && tick-prev<cues[index].Cooldown) return false;
        last[key]=tick;
        return true;
    }
    internal void Forget(int slot) {
        var dead=new List<(int Cue,int Slot)>();
        foreach (var k in last.Keys) if (k.Slot==slot) dead.Add(k);
        foreach (var k in dead) last.Remove(k);
    }
    internal void Reset() => last.Clear();
}
