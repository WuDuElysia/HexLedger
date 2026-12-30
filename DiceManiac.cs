using System;

namespace HexLedger;

// Pure drop rules for 掷骰狂人: every counted enemy kill has a 3% chance to drop
// a forge item; after 50 consecutive non-drops the next kill is guaranteed.
// Tier roll: 10% prismatic, 20% gold, 70% silver. No game types so Checks can cover it.
internal sealed class DiceManiac
{
    internal const double DropChance=0.03;
    internal const int PityKills=50;
    internal const double PrismaticChance=0.10;
    internal const double GoldChance=0.20;
    internal const double GoldThreshold=0.30;
    internal const int None=-1, Silver=0, Gold=1, Prismatic=2;
    internal int Failures { get; private set; }
    internal int RemainingToPity => PityKills-Failures;
    internal bool IsPityNext => Failures+1>=PityKills;

    // procRoll decides whether a forge drops; tierRoll picks its tier.
    // Returns None, Silver, Gold or Prismatic.
    internal int Kill(double procRoll,double tierRoll) {
        bool drop=IsPityNext || procRoll<DropChance;
        if (!drop) { Failures++; return None; }
        Failures=0;
        if (tierRoll<PrismaticChance) return Prismatic;
        if (tierRoll<GoldThreshold) return Gold;
        return Silver;
    }
    internal void Load(int failures) => Failures=Math.Clamp(failures,0,PityKills-1);
}
