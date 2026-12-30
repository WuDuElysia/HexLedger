using System;
using System.Collections.Generic;
using System.Linq;

namespace HexLedger;

// One entry per stable encounter ID. Lost entries remain visible until reclaimed.
internal sealed class Ledger
{
    internal readonly Dictionary<string,string> Names = new();
    internal readonly HashSet<string> Held = new();
    internal bool Earn(string id, string name,bool clean=true) {
        if (!clean && Names.ContainsKey(id)) return false;
        if (!Held.Add(id)) return false;
        Names[id] = name;
        return true;
    }
    internal int Scale(int life) => Scale(life,Held.Count);
    internal static int Scale(int life,int stacks) => (int)Math.Min(int.MaxValue,(long)life*(10+stacks)/10);
    internal string[] Lose(bool enabled, Func<int,int,int> next) {
        if (!enabled || Held.Count < 2) return Array.Empty<string>();
        string[] ids = Held.OrderBy(id => id, StringComparer.Ordinal).ToArray();
        int count = ids.Length / 2;
        for (int i = 0; i < count; i++) {
            int j = next(i, ids.Length);
            (ids[i], ids[j]) = (ids[j], ids[i]);
            Held.Remove(ids[i]);
        }
        return ids[..count];
    }
}
