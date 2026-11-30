using MegaCrit.Sts2.Core.Models;

namespace SpireReplay.Interface;

internal static class ReplayNames
{
    private static T? Model<T>(string? id, string category) where T : AbstractModel
    {
        if (id == null || !id.StartsWith(category + ".", StringComparison.Ordinal)) return null;
        var entry = id[(category.Length + 1)..];
        if (entry.Length == 0 || entry.Contains('.')) return null;
        return ModelDb.GetByIdOrNull<T>(new ModelId(category, entry));
    }

    internal static CardModel? CardModel(string id) => Model<CardModel>(id, "CARD");
    internal static string Card(string id, string recorded) => CardModel(id)?.Title ?? recorded;
    internal static string Character(RunInfo run) =>
        Model<CharacterModel>(run.CharacterId, "CHARACTER")?.Title.GetFormattedText() ?? run.Character;
    internal static string Room(RoomInfo room) =>
        Model<EncounterModel>(room.ModelId, "ENCOUNTER")?.Title.GetFormattedText() ??
        Model<EventModel>(room.ModelId, "EVENT")?.Title.GetFormattedText() ?? ReplayBrowser.RoomName(room.Name);
    internal static string Event(ReplayEvent entry) =>
        entry.Kind is "play" or "auto" or "draw" or "block" or "blocked" or "damage" || entry.Kind == "choice" && entry.Card.Length > 0
            ? Card(entry.Card, entry.Label == "其他来源" ? ReplayStyle.T("其他来源", "Other source") : entry.Label)
            : entry.Label switch
            {
                "结束回合" => ReplayStyle.T("结束回合", "End turn"),
                "弃置药水" => ReplayStyle.T("弃置药水", "Discard potion"),
                _ => entry.Label
            };
}
