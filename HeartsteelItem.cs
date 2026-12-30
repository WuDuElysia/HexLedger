using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace HexLedger;

// 心之钢: the accessory granted by 钢化你心. +200 max life and +50% base life
// regen while equipped; the steel gathering itself lives in SteelHeartEffect.
public sealed class HeartsteelItem : ModItem
{
    public override string Texture => "HexLedger/Assets/Textures/Heartsteel";
    public override void SetDefaults() {
        Item.width=30; Item.height=30;
        Item.accessory=true;
        Item.rare=ItemRarityID.Red;
        Item.value=Item.sellPrice(gold:8);
    }
    public override void UpdateAccessory(Player player,bool hideVisual) {
        player.GetModPlayer<Engine>().HeartsteelEquipped=true;
        player.statLifeMax2+=SteelHeartEffect.AccessoryLife;
    }
    public override void ModifyTooltips(List<TooltipLine> tooltips) {
        var engine=Main.LocalPlayer.GetModPlayer<Engine>();
        var fx=engine.Effect<SteelHeartEffect>();
        tooltips.Add(new TooltipLine(Mod,"HeartsteelLife","最大生命 +200"));
        tooltips.Add(new TooltipLine(Mod,"HeartsteelRegen","基础生命回复 +50%"));
        string line=fx!=null && fx.Active
            ? $"心之钢层数 {fx.Stacks}（下次收集 +{fx.Gain} 最大生命）{(fx.Ascended ? " · 已三重" : "")}"
            : "需要海克斯「钢化你心」";
        tooltips.Add(new TooltipLine(Mod,"HeartsteelStacks",line));
    }
}
