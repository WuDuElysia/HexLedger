using System;

namespace HexLedger;

// Pure bookkeeping for 钢化你心 / 心之钢: a boss in range refreshes one layer of
// steel on a 10 s cooldown, a melee hit on the boss collects it for +2 max
// health and resets the cooldown. Above 500 stacks the stacks triple once and
// every later collection gives +6. No game types so Checks can cover it.
internal sealed class SteelHeart
{
    internal const int TriggerStacks=500;
    internal const int BaseGain=2;
    internal const int TripledGain=6;
    internal const int RefreshTicks=600; // 10 s at 60 ticks per second
    internal int Stacks { get; private set; }
    internal bool Ascended { get; private set; }
    internal bool Ready { get; private set; }
    internal int Cooldown { get; private set; }
    internal int Gain => Ascended ? TripledGain : BaseGain;
    internal int RemainingToTriple => Ascended ? 0 : Math.Max(0,TriggerStacks+1-Stacks);

    // Once per tick while a boss is in range. When the cooldown reaches zero a
    // layer of steel is refreshed and waits for a melee hit to collect it.
    internal bool Tick(bool inFight) {
        if (!inFight || Ready) return false;
        if (Cooldown>0) { Cooldown--; return false; }
        Ready=true;
        Cooldown=RefreshTicks;
        return true;
    }
    // Collecting needs a refreshed layer and a melee hit on the boss.
    internal bool Collect(bool melee,out bool tripled) {
        tripled=false;
        if (!melee || !Ready) return false;
        Ready=false;
        Stacks+=Gain;
        if (!Ascended && Stacks>TriggerStacks) {
            Ascended=true;
            Stacks*=3;
            tripled=true;
        }
        Cooldown=RefreshTicks;
        return true;
    }
    internal void Load(int stacks,bool ascended) {
        Stacks=Math.Max(0,stacks);
        Ascended=ascended || Stacks>TriggerStacks;
    }
    // Pending steel and its timer belong to one activation, not the save.
    internal void ClearTransient() { Ready=false; Cooldown=0; }
}
