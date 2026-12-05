namespace Sepet.Components;

internal sealed class ListCollection(List<ShoppingBoard> entries, string activeCode)
{
    public List<ShoppingBoard> Entries { get; } = entries;
    public string ActiveCode { get; set; } = activeCode;

    public static ListCollection WithSample() => new(
        [new ShoppingBoard("EV2026", "Ev alışverişi",
            [Sample("Domates"), Sample("Yumurta"), Sample("Süt"), Sample("Zeytinyağı", true)])],
        "EV2026");

    private static ShoppingItem Sample(string name, bool isPurchased = false) =>
        new(Guid.NewGuid(), name, isPurchased);
}

internal sealed record ShoppingBoard(string Code, string Name, List<ShoppingItem> Items);

internal sealed class ShoppingItem(Guid id, string name, bool isPurchased, ProductDetails? details = null)
{
    public Guid Id { get; } = id;
    public string Name { get; } = name;
    public bool IsPurchased { get; set; } = isPurchased;
    public ProductDetails? Details { get; } = details;
}

internal sealed record ProductDetails(decimal? Amount, string? Unit, string? Brand, string? Note)
{
    public static IReadOnlyList<string> Units { get; } = ["g", "kg", "ml", "L", "adet", "paket"];
    public static bool IsValidAmount(decimal amount) =>
        amount is > 0 and <= 99999 && Math.Round(amount, 3) == amount;

    public bool TryNormalize(out ProductDetails? normalized)
    {
        var brand = Clean(Brand);
        var note = Clean(Note);
        var unit = Clean(Unit);
        normalized = null;
        if (brand is { Length: > 60 } || note is { Length: > 120 } ||
            (Amount is { } amount && (!IsValidAmount(amount) || !Units.Contains(unit))) ||
            (Amount is null && unit is not null))
        {
            return false;
        }

        if (Amount is not null || brand is not null || note is not null)
        {
            normalized = new(Amount, unit, brand, note);
        }
        return true;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
