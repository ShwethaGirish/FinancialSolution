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
        { "zero amount", Invoice(amount: 0m), "Amount" },
        { "negative amount", Invoice(amount: -1m), "Amount" },
        { "non-GBP", Invoice(currency: "EUR"), "Currency" },
        { "missing invoice date", Invoice(invoiceDate: default(DateOnly)), "InvoiceDate" },
        { "future invoice date", Invoice(invoiceDate: new(2026, 12, 16), dueDate: new(2027, 1, 31)), "InvoiceDate" },
        { "due before invoice", Invoice(invoiceDate: new(2026, 12, 10), dueDate: new(2026, 12, 1)), "DueDate" },
        { "due same day as invoice", Invoice(invoiceDate: new(2026, 12, 10), dueDate: new(2026, 12, 10)), "DueDate" },
        { "missing debtor grade", Invoice(debtorGrade: 0), "DebtorRiskGrade" },
        { "debtor grade 6", Invoice(debtorGrade: 6), "DebtorRiskGrade" },
        { "missing supplier grade", Invoice(supplierGrade: 0), "SupplierRiskGrade" },
        { "negative exposure", Invoice(existingExposure: -1m), "DebtorExposure" },
        { "missing exposure limit", Invoice(exposureLimit: 0m), "DebtorExposure" },
    };

    [Theory]
    [MemberData(nameof(InvalidCases))]
    public void Rejects_invalid_input(string _, InvoiceApplication invoice, string expectedMessage)
    {
        Assert.Contains(invoice.Validate(Today), e => e.Contains(expectedMessage));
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
