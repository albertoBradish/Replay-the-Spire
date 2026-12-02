using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Merchant;

namespace SpireReplay;

internal static class MerchantStock
{
    // The getter returns IEnumerable on older builds and List on newer builds.
    private static readonly System.Reflection.PropertyInfo Stock = AccessTools.Property(typeof(MerchantInventory), "AllEntries");
    internal static IEnumerable<MerchantEntry> Entries(MerchantInventory inventory) =>
        (IEnumerable<MerchantEntry>)Stock.GetValue(inventory)!;
}
