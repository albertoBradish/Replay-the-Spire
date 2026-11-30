using System.Globalization;
using MegaCrit.Sts2.Core.Localization;

namespace SpireReplay.Interface;

internal static class ReplayText
{
    private static readonly Lazy<Dictionary<string, string[]>> Translations = new(() =>
    {
        using var stream = typeof(ReplayText).Assembly.GetManifestResourceStream("SpireReplay.ReplayStrings.tsv")!;
        using var reader = new StreamReader(stream);
        var result = new Dictionary<string, string[]>(StringComparer.Ordinal);
        while (reader.ReadLine() is { } row)
        {
            var cells = row.Split('\t');
            result.Add(cells[0], cells);
        }
        return result;
    });

    private static string Language => LocManager.Instance?.Language ?? "eng";

    internal static CultureInfo Culture => LocManager.Instance?.CultureInfo ?? CultureInfo.InvariantCulture;

    internal static string Translate(string chinese, string english)
    {
        (string table, string key)? native = english switch
        {
            "Cancel" => ("main_menu_ui", "MODDING_POPUP.cancel"),
            "Block" => ("static_hover_tips", "BLOCK.title"),
            "Boss" => ("map", "LEGEND_BOSS.title"), "Elite" => ("map", "LEGEND_ELITE.title"),
            "Event" => ("map", "EVENT.title"), "Map" => ("map", "LEGEND_MAP.hoverTip.title"),
            "Shop" or "Merchant" => ("map", "LEGEND_MERCHANT.title"),
            "Treasure" => ("map", "LEGEND_TREASURE.title"), "Rest site" => ("static_hover_tips", "ROOM_REST.title"),
            _ => null
        };
        if (native is { } key && LocManager.Instance != null && LocString.GetIfExists(key.table, key.key) is { } term)
            return term.GetFormattedText();
        var lang = Language;
        if (lang == "zhs") return chinese;
        int column = lang switch { "zht" => 1, "jpn" => 2, "deu" => 3, _ => 0 };
        return column != 0 && Translations.Value.TryGetValue(english, out var values) ? values[column] : english;
    }
}
