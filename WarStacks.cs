namespace HexLedger;

// Pure stack bookkeeping for 战争交响乐: one stack of each on every hit,
// capped independently, cleared on death. No game types so Checks can cover it.
internal sealed class WarStacks
{
    internal const int MaxConqueror=40;
    internal const int MaxTempo=20;
    internal const int PercentPerStack=2;
    internal int Conqueror { get; private set; }
    internal int Tempo { get; private set; }
    internal int ConquerorBonus => Conqueror*PercentPerStack;
    internal int TempoBonus => Tempo*PercentPerStack;
    internal bool Add() {
        bool changed=false;
        if (Conqueror<MaxConqueror) { Conqueror++; changed=true; }
        if (Tempo<MaxTempo) { Tempo++; changed=true; }
        return changed;
    }
    internal bool Reset() {
        if (Conqueror==0 && Tempo==0) return false;
        Conqueror=Tempo=0;
        return true;
    }
}
