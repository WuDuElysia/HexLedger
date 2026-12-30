using System;
using System.Collections.Generic;
using System.Linq;

namespace HexLedger;

// One choice node: defeating any listed boss counts this node once and earns one
// pick from its stage's hex pool. Boss ids are the stable encounter ids from
// Encounters.cs ("Terraria/<NPCID name>" or "CalamityMod/<ModNPC class name>").
internal sealed class Node
{
    internal readonly string[] Bosses;
    internal Node(params string[] bosses) {
        if (bosses==null || bosses.Length==0 || bosses.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("A node needs at least one boss.");
        Bosses=bosses;
    }
    internal bool Met(IReadOnlySet<string> defeated) {
        foreach (var id in Bosses) if (defeated.Contains(id)) return true;
        return false;
    }
}

// Stages, unlocks and choices are independent, permanent character milestones.
// A stage with Nodes is a hex pool: each satisfied node grants one pick from it.
// Conditions are pure; a stage and an offer can unlock on the same signal.
internal sealed record Stage<T>(string Id, Func<T,bool> Ready, int? Limit = null, IReadOnlyList<Node> Nodes = null);
internal sealed record Offer<T>(string Id, string StageId, Func<T,bool> Ready, bool Automatic = false);

internal sealed class Progression<T>
{
    private readonly Stage<T>[] stages;
    private readonly Offer<T>[] offers;
    private readonly Dictionary<string, Stage<T>> byStage;
    private readonly Dictionary<string, Offer<T>> byId;
    private readonly HashSet<string> opened = new();
    private readonly HashSet<string> unlocked = new();
    private readonly Dictionary<string,string> selected = new();
    private readonly HashSet<string> defeated = new();
    internal IEnumerable<string> Stages => opened;
    internal IEnumerable<string> Unlocked => unlocked;
    internal IEnumerable<KeyValuePair<string,string>> Choices => selected;
    internal IEnumerable<string> Defeated => defeated;

    internal Progression(IEnumerable<Stage<T>> stages, IEnumerable<Offer<T>> offers) {
        this.stages = stages.ToArray();
        this.offers = offers.ToArray();
        byStage = this.stages.ToDictionary(x=>x.Id);
        byId = this.offers.ToDictionary(x=>x.Id);
        foreach (var stage in this.stages)
            if (string.IsNullOrWhiteSpace(stage.Id) || stage.Limit is <= 0 || stage.Ready == null
                || (stage.Nodes != null && stage.Nodes.Count==0))
                throw new ArgumentException("Invalid stage: " + stage.Id);
        foreach (var offer in this.offers)
            if (string.IsNullOrWhiteSpace(offer.Id) || !byStage.ContainsKey(offer.StageId) || offer.Ready == null)
                throw new ArgumentException("Invalid offer: " + offer.Id);
    }

    internal bool IsChosen(string id) => selected.ContainsKey(id);
    internal bool IsAvailable(string id) => byId.TryGetValue(id,out var o)
        && opened.Contains(o.StageId) && unlocked.Contains(id);
    // Satisfied nodes of a node stage = picks earned from it.
    internal int Credits(string stageId) {
        var s=byStage[stageId];
        if (s.Nodes==null) return 0;
        int earned=0;
        foreach (var n in s.Nodes) if (n.Met(defeated)) earned++;
        return s.Limit is int cap ? Math.Min(earned,cap) : earned;
    }
    internal int Used(string stageId) => selected.Values.Count(s=>s==stageId);
    internal bool CanChoose(string id) {
        if (!IsAvailable(id) || IsChosen(id)) return false;
        var stage = byStage[byId[id].StageId];
        if (stage.Nodes!=null) return Used(stage.Id) < Credits(stage.Id);
        return stage.Limit is not int cap || Used(stage.Id) < cap;
    }
    internal bool Choose(string id) {
        if (!CanChoose(id)) return false;
        selected.Add(id,byId[id].StageId);
        return true;
    }
    // Records a boss this character participated in defeating. Call before Advance
    // so its node can count on the same kill.
    internal void Defeat(string id) {
        if (!string.IsNullOrWhiteSpace(id)) defeated.Add(id);
    }
    internal bool HasDefeated(string id) => defeated.Contains(id);
    internal bool Advance(T context) {
        bool changed=false;
        foreach (var s in stages)
            if (!opened.Contains(s.Id) && s.Ready(context) && (s.Nodes==null || Credits(s.Id)>0))
                changed |= opened.Add(s.Id);
        foreach (var o in offers) {
            if (!opened.Contains(o.StageId)) continue;
            if (!unlocked.Contains(o.Id) && o.Ready(context)) changed |= unlocked.Add(o.Id);
            if (o.Automatic && !IsChosen(o.Id)) changed |= Choose(o.Id);
        }
        return changed;
    }
    // Preserve unknown entries on round trips, including their consumed slots.
    internal void Restore(IEnumerable<string> stages, IEnumerable<string> unlocks,
        IEnumerable<KeyValuePair<string,string>> choices, IEnumerable<string> knownDefeated = null) {
        opened.Clear(); unlocked.Clear(); selected.Clear(); defeated.Clear();
        opened.UnionWith(stages); unlocked.UnionWith(unlocks);
        if (knownDefeated!=null)
            foreach (var id in knownDefeated) if (!string.IsNullOrWhiteSpace(id)) defeated.Add(id);
        foreach (var (id,stage) in choices) {
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(stage)) continue;
            opened.Add(stage); unlocked.Add(id); selected.TryAdd(id,stage);
        }
    }
}
