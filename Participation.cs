using System.Collections.Generic;

namespace HexLedger;

// No last-hitter field. Any number of parts and players can contribute.
internal sealed class Participation
{
    private readonly HashSet<int> involved=new();
    private readonly HashSet<int> deaths=new();
    internal void Hit(int slot) => involved.Add(slot);
    internal void Died(int slot) => deaths.Add(slot);
    internal bool Participated(int slot) => involved.Contains(slot);
    internal bool Clean(int slot) => !deaths.Contains(slot);
    internal void Disconnect(int slot) { involved.Remove(slot); deaths.Remove(slot); }
}
