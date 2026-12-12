using Morphflex.Core;

namespace Morphflex.Platform;

public sealed record SeatBlueprint(string Alias, string Name, string Provider, string Adapter, string Badge, string BadgeColor);
public sealed record MetadataBackup(int Schema, IReadOnlyList<SeatBlueprint> Seats, Settings Settings);

public sealed class ProfileMetadataBackup(RegistryStore store)
{
    public void ExportMetadata(string file) => RuntimePaths.WriteJson(file, new MetadataBackup(1,
        store.Catalog().Seats.Select(x => new SeatBlueprint(x.Alias, x.Name, x.Provider, x.Adapter, x.Badge, x.BadgeColor)).ToArray(),
        store.LoadSettings()), overwrite: false);

    public int ImportMetadata(string file, Adapters adapters)
    {
        var backup = RuntimePaths.ReadJson<MetadataBackup>(file, 131072);
        if (backup.Schema != 1 || backup.Seats is null || backup.Seats.Count > 500)
            throw new InputException("Unsupported metadata backup.");
        var existing = store.Catalog().Seats.Select(x => x.Alias).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var now = DateTimeOffset.UtcNow;
        var add = new List<Seat>();
        foreach (var item in backup.Seats)
        {
            if (!existing.Add(item.Alias) || item.Adapter == "custom-web") continue;
            var seat = new Seat(Guid.NewGuid(), item.Alias, item.Name, item.Provider, item.Adapter, null, null, null,
                null, [], [], item.Badge, item.BadgeColor, now, now);
            adapters.Validate(seat);
            add.Add(seat);
        }
        foreach (var seat in add) store.SaveSeat(seat);
        if (backup.Settings is { Language: "en" or "vi" }) store.SaveSettings(backup.Settings);
        return add.Count;
    }
}
