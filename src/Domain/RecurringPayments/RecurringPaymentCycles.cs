namespace Domain.RecurringPayments;

/// <summary>
/// How often a recurring payment comes due. A non-monthly item is anchored on its StartPeriod and
/// is due every whole number of cycles from it (a yearly item anchored 2026-03 is due each March).
/// </summary>
public static class RecurringPaymentCycles
{
    public const string Monthly = "monthly";
    public const string Quarterly = "quarterly";
    public const string Yearly = "yearly";
    public const int MaxLength = 16;

    public static bool IsValid(string? cycle) => cycle is Monthly or Quarterly or Yearly;

    public static int MonthsIn(string cycle) => cycle switch
    {
        Monthly => 1,
        Quarterly => 3,
        Yearly => 12,
        _ => throw new ArgumentOutOfRangeException(nameof(cycle), cycle, "Unknown recurring payment cycle."),
    };
}
