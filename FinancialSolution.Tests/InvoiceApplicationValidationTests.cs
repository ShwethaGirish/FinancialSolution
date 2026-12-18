using FinancialSolution.Models;
using static FinancialSolution.Tests.TestData;

namespace FinancialSolution.Tests;

public class InvoiceApplicationValidationTests
{
    [Fact]
    public void Valid_invoice_has_no_errors()
    {
        Assert.Empty(Invoice().Validate(Today));
    }

    public static TheoryData<string, InvoiceApplication, string> InvalidCases => new()
    {
        { "zero amount", Invoice(amount: 0m), "amount" },
        { "negative amount", Invoice(amount: -1m), "amount" },
        { "non-GBP", Invoice(currency: "EUR"), "Currency" },
        { "missing invoice date", Invoice(invoiceDate: default(DateOnly)), "invoice date" },
        { "future invoice date", Invoice(invoiceDate: new(2026, 12, 16), dueDate: new(2027, 1, 31)), "invoice date" },
        { "due before invoice", Invoice(invoiceDate: new(2026, 12, 10), dueDate: new(2026, 12, 1)), "Due date" },
        { "due same day as invoice", Invoice(invoiceDate: new(2026, 12, 10), dueDate: new(2026, 12, 10)), "Due date" },
        { "missing debtor grade", Invoice(debtorGrade: 0), "Debtor risk grade" },
        { "debtor grade 6", Invoice(debtorGrade: 6), "Debtor risk grade" },
        { "missing supplier grade", Invoice(supplierGrade: 0), "Supplier risk grade" },
        { "negative exposure", Invoice(existingExposure: -1m), "exposure" },
        { "missing exposure limit", Invoice(exposureLimit: 0m), "exposure" },
    };

    [Theory]
    [MemberData(nameof(InvalidCases))]
    public void Rejects_invalid_input(string _, InvoiceApplication invoice, string expectedMessage)
    {
        Assert.Contains(invoice.Validate(Today), e => e.Contains(expectedMessage, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Missing_ids_are_rejected()
    {
        var invoice = new InvoiceApplication
        {
            InvoiceId = "",
            SupplierId = " ",
            DebtorId = "",
            Amount = 100m,
            InvoiceDate = new(2026, 12, 10),
            DueDate = new(2027, 1, 10),
            DebtorRiskGrade = 2,
            SupplierRiskGrade = 2,
            DebtorExposureLimit = 1_000m
        };

        var errors = invoice.Validate(Today);

        Assert.Contains(errors, e => e.Contains("Invoice ID"));
        Assert.Contains(errors, e => e.Contains("Supplier ID"));
        Assert.Contains(errors, e => e.Contains("Debtor ID"));
    }
}
