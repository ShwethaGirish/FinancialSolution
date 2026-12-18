using FinancialSolution.Models;
using FinancialSolution.Services;
using static FinancialSolution.Tests.TestData;

namespace FinancialSolution.Tests;

public class InvoiceDecisionEngineTests
{
    private readonly InvoiceDecisionEngine _engine = new(Clock);

    // ---------- Hard declines ----------

    public static TheoryData<string, InvoiceApplication, string> DeclineCases => new()
    {
        { "not approved", Invoice(IsDebtorAcknowledged: false), "Invoice is not approved." },
        { "disputed", Invoice(isDisputed: true), "Invoice is disputed." },
        { "duplicate", Invoice(isDuplicate: true), "Duplicate invoice detected." },
        { "overdue", Invoice(invoiceDate: new(2026, 11, 1), dueDate: new(2026, 12, 14)), "Invoice is overdue." },
        { "180-day tenor", Invoice(dueDate: new(2027, 6, 8)), "Payment tenor exceeds 120 days." },
        { "debtor grade 5", Invoice(debtorGrade: 5), "Debtor credit risk is unacceptable." },
        { "supplier grade 5", Invoice(supplierGrade: 5), "Supplier credit risk is unacceptable." },
        { "exposure over limit", Invoice(existingExposure: 120_000m, exposureLimit: 150_000m, amount: 50_000m), "Debtor exposure limit exceeded." },
    };

    [Theory]
    [MemberData(nameof(DeclineCases))]
    public void Declines_with_reason(string _, InvoiceApplication invoice, string expectedReason)
    {
        var result = _engine.Decide(invoice);

        Assert.Equal("DECLINE", result.Decision);
        //UNACCEPTABLE
        Assert.Equal("UNACCEPTABLE", result.RiskGrade);
        Assert.Contains(expectedReason, result.Reasons);
    }
    [Fact]
    public void Grade_5_is_labelled_unacceptable()
    {
        var result = _engine.Decide(Invoice(debtorGrade: 5));

        Assert.Equal("UNACCEPTABLE", result.RiskGrade);
    }

    [Fact]
    public void Decline_returns_no_financial_terms()
    {
        var result = _engine.Decide(Invoice(isDisputed: true));

        Assert.Null(result.AdvanceRate);
        Assert.Null(result.AdvanceAmount);
        Assert.Null(result.ReserveAmount);
        Assert.Null(result.ServiceFee);
        Assert.Null(result.DiscountCharge);
        Assert.Null(result.TotalEstimatedFee);
        Assert.Null(result.NetSettlementAmount);
        Assert.Null(result.Conditions);
    }

    [Fact]
    public void All_decline_reasons_are_reported_together()
    {
        var result = _engine.Decide(Invoice(isDisputed: true, isDuplicate: true, debtorGrade: 5));

        Assert.Equal(3, result.Reasons.Count);
    }

    // ---------- Boundaries ----------

    [Fact]
    public void Tenor_of_exactly_120_days_is_financed()
    {
        var result = _engine.Decide(Invoice(invoiceDate: new(2026, 12, 10), dueDate: new(2027, 4, 9)));

        Assert.Equal(120, result.TenorDays);
        Assert.Equal("FINANCE", result.Decision);
    }

    [Fact]
    public void Exposure_exactly_at_limit_is_financed()
    {
        var result = _engine.Decide(Invoice(amount: 50_000m, existingExposure: 100_000m, exposureLimit: 150_000m));

        Assert.Equal("FINANCE", result.Decision);
    }

    [Fact]
    public void Invoice_due_today_is_financed_with_no_discount_charge()
    {
        var result = _engine.Decide(Invoice(invoiceDate: new(2026, 11, 15), dueDate: Today));

        Assert.Equal("FINANCE", result.Decision);
        Assert.Equal(0m, result.DiscountCharge);
    }

    // ---------- Pricing ----------

    [Fact]
    public void Prices_a_clean_grade_2_invoice()
    {
        var result = _engine.Decide(Invoice());

        Assert.Equal("FINANCE", result.Decision);
        Assert.Equal("LOW", result.RiskGrade);
        Assert.Equal(0.85m, result.AdvanceRate);
        Assert.Equal(85_000m, result.AdvanceAmount);
        Assert.Equal(15_000m, result.ReserveAmount);
        Assert.Equal(500m, result.ServiceFee);                  // 0.5% of 100,000
        Assert.Equal(1_152.74m, result.DiscountCharge);         // 85,000 x 9% x 55 / 365
        Assert.Equal(1_652.74m, result.TotalEstimatedFee);
        Assert.Empty(result.Warnings);
    }

    [Theory]
    [InlineData(1, 0.90, "LOW")]
    [InlineData(2, 0.85, "LOW")]
    [InlineData(3, 0.80, "MEDIUM")]
    [InlineData(4, 0.70, "HIGH")]
    public void Advance_rate_falls_as_grade_weakens(int grade, double expectedRate, string expectedLabel)
    {
        var result = _engine.Decide(Invoice(debtorGrade: grade, supplierGrade: 1));

        Assert.Equal((decimal)expectedRate, result.AdvanceRate);
        Assert.Equal(expectedLabel, result.RiskGrade);
    }

    [Fact]
    public void Prices_on_the_weaker_of_debtor_and_supplier()
    {
        var result = _engine.Decide(Invoice(debtorGrade: 1, supplierGrade: 3));

        Assert.Equal(0.80m, result.AdvanceRate);
    }

    [Fact]
    public void Discount_charge_uses_days_left_not_original_tenor()
    {
        // 60-day tenor, but only 1 day left until due.
        var result = _engine.Decide(Invoice(invoiceDate: new(2026, 10, 17), dueDate: new(2026, 12, 16)));

        Assert.Equal(60, result.TenorDays);
        Assert.Equal(20.96m, result.DiscountCharge);            // 85,000 x 9% x 1 / 365
    }

    [Fact]
    public void Advance_plus_reserve_equals_invoice_amount()
    {
        var result = _engine.Decide(Invoice(amount: 12_345.67m, debtorGrade: 3));

        Assert.Equal(12_345.67m, result.AdvanceAmount + result.ReserveAmount);
    }

    // ---------- Warnings and conditions ----------

    [Fact]
    public void Long_tenor_cuts_advance_rate_and_warns()
    {
        var result = _engine.Decide(Invoice(invoiceDate: new(2026, 12, 1), dueDate: new(2027, 3, 2)));

        Assert.Equal(91, result.TenorDays);
        Assert.Equal(0.80m, result.AdvanceRate);                // 85% - 5 points
        Assert.Contains(result.Warnings, w => w.Contains("Long tenor"));
    }

    [Fact]
    public void Grade_4_adds_condition_and_warning()
    {
        var result = _engine.Decide(Invoice(debtorGrade: 4));

        Assert.Equal("FINANCE", result.Decision);
        Assert.NotNull(result.Conditions);
        Assert.Contains(result.Warnings, w => w.Contains("grade (4)"));
    }

    [Fact]
    public void Warns_when_exposure_goes_above_80_percent_of_limit()
    {
        var result = _engine.Decide(Invoice(amount: 15_000m, existingExposure: 70_000m, exposureLimit: 100_000m));

        Assert.Equal("FINANCE", result.Decision);
        Assert.Contains(result.Warnings, w => w.Contains("80%"));
    }

    [Fact]
    public void Warns_when_due_within_7_days()
    {
        var result = _engine.Decide(Invoice(invoiceDate: new(2026, 11, 20), dueDate: new(2026, 12, 20)));

        Assert.Contains(result.Warnings, w => w.Contains("within 7 days"));
    }
}
