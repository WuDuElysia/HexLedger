using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace HexLedger;

// Gameplay cues: the only place hex effects emit sound, screen or chat feedback.
// Every cue is registered here with a unique id; effects call Host.Cue(id, value, text).
// Replicate=false stays on the local client. Replicate=true sends one small packet
// that the server relays to everyone else with the true sender's slot.
internal static class HexCues
{
    internal const string TankGain="Hex/Tank/Gain";
    internal const string TankLose="Hex/Tank/Lose";
    internal const string HeartsteelGain="Hex/Heartsteel/Gain";
    internal const string DiceDrop="Hex/Dice/Drop";
    internal const string BlackFlash="Hex/Curse/BlackFlash";
    // The Heartsteel collection sound is a mod asset (Assets/Sounds/Heartsteel.ogg).
    private static readonly SoundStyle HeartsteelSound=new("HexLedger/Assets/Sounds/Heartsteel");
    private static readonly CueBook book=new();
    private static readonly List<Action<Player,int,string>> play=new();
    internal static int Count => book.Count;
    static HexCues() {
        Register(TankGain,false,8,PlayTankGain);
        Register(TankLose,false,8,PlayTankLose);
        Register(HeartsteelGain,false,0,PlayHeartsteelGain);
        Register(DiceDrop,false,0,PlayDiceDrop);
        Register(BlackFlash,false,0,PlayBlackFlash);
    }
    private static void Register(string id,bool replicate,long cooldown,Action<Player,int,string> action) {
        int index=book.Register(new CueInfo(id,replicate,cooldown));
        if (index!=play.Count) throw new InvalidOperationException("Cue table out of sync.");
        play.Add(action);
    }
    internal static bool TryIndex(string id,out int index) => book.TryIndex(id,out index);
    internal static bool Replicate(int index) => book.Replicate(index);
    internal static bool Allow(int index,Player player,long tick) => book.Allow(index,player.whoAmI,tick);
    internal static void Play(int index,Player player,int value,string text) {
        if (book.ValidIndex(index) && index<play.Count) play[index](player,value,text);
    }
    internal static void Forget(int slot) => book.Forget(slot);
    internal static void Reset() => book.Reset();

    private static void PlayTankGain(Player p,int count,string text) {
        if (!string.IsNullOrEmpty(text)) Main.NewText(text,new Color(100,233,193));
        SoundEngine.PlaySound(SoundID.Item4,p.Center);
    }
    private static void PlayTankLose(Player p,int count,string text) {
        if (!string.IsNullOrEmpty(text)) Main.NewText(text,new Color(255,168,106));
        SoundEngine.PlaySound(SoundID.Item15,p.Center);
    }
    private static void PlayHeartsteelGain(Player p,int stacks,string text) {
        if (!string.IsNullOrEmpty(text)) Main.NewText(text,new Color(255,196,96));
        SoundEngine.PlaySound(HeartsteelSound,p.Center);
    }
    private static void PlayBlackFlash(Player p,int extra,string text) {
        if (!string.IsNullOrEmpty(text)) Main.NewText(text,new Color(178,102,255));
        SoundEngine.PlaySound(SoundID.Item14,p.Center);
    }
    private static void PlayDiceDrop(Player p,int tier,string text) {
        if (!string.IsNullOrEmpty(text)) Main.NewText(text,new Color(255,226,150));
        SoundEngine.PlaySound(SoundID.Item4,p.Center);
    }
}
