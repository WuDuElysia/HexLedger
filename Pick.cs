using System;
using System.Collections.Generic;

namespace HexLedger;

// Shared "三选一" roll helper: pick `take` distinct indexes from `count`
// (fewer when the pool is smaller). nextInt must return a non-negative int.
internal static class Pick
{
    internal static List<int> Indexes(int count, int take, Func<int> nextInt) {
        var result=new List<int>(Math.Min(count,take));
        var pool=new List<int>(count);
        for (int i=0;i<count;i++) pool.Add(i);
        for (int i=0;i<take && i<count;i++) {
            int span=pool.Count-i;
            int j=i+Math.Abs(nextInt()%span)%span;
            (pool[i],pool[j])=(pool[j],pool[i]);
            result.Add(pool[i]);
        }
        return result;
    }
}
