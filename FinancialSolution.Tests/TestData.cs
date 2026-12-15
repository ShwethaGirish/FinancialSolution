using FinancialSolution.Models;

namespace FinancialSolution.Tests;

// Clock frozen at a known date so tests never depend on when they run.
internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}

internal static class TestData
{
    public static readonly DateOnly Today = new(2026, 12, 15);

    public static TimeProvider Clock =>
        new FixedTimeProvider(new DateTimeOffset(Today.ToDateTime(new TimeOnly(10, 0)), TimeSpan.Zero));

    // A clean, financeable invoice by default; each test overrides only what it is about.
    // Defaults: 60-day tenor, 55 days left to due date, grade 2 / 2, plenty of exposure headroom.
    public static InvoiceApplication Invoice(
        decimal amount = 100_000m,
        string currency = "GBP",
        DateOnly? invoiceDate = null,
        DateOnly? dueDate = null,
        bool IsDebtorAcknowledged = true,
        bool isDisputed = false,
        bool isDuplicate = false,
        int debtorGrade = 2,
        int supplierGrade = 2,
        decimal existingExposure = 0m,
        decimal exposureLimit = 1_000_000m) => new()
    {
        InvoiceId = "INV-TEST",
        SupplierId = "SUP-1",
        DebtorId = "DEB-1",
        Amount = amount,
        Currency = currency,
        InvoiceDate = invoiceDate ?? new DateOnly(2026, 12, 10),
        DueDate = dueDate ?? new DateOnly(2027, 2, 8),
        IsDebtorAcknowledged   = IsDebtorAcknowledged,
        IsDisputed = isDisputed,
        IsDuplicate = isDuplicate,
        DebtorRiskGrade = debtorGrade,
        SupplierRiskGrade = supplierGrade,
        ExistingDebtorExposure = existingExposure,
        DebtorExposureLimit = exposureLimit
    };
}
