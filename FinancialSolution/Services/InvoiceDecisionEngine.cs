using FinancialSolution.Models;

namespace FinancialSolution.Services
{
    public class InvoiceDecisionEngine : IInvoiceDecisionEngine
    {
        // Injected so tests can fix "today" instead of depending on the real clock.
        private readonly TimeProvider _timeProvider;

        public InvoiceDecisionEngine(TimeProvider timeProvider)
        {
            _timeProvider = timeProvider;
        }

        public FinanceDecision Decide(InvoiceApplication invoice)
        {
            var reasons = new List<string>();
            var warnings = new List<string>();

            var today = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);
                
            int tenor =
                invoice.DueDate.DayNumber -
                invoice.InvoiceDate.DayNumber;

         
            if (!invoice.IsDebtorAcknowledged)
                reasons.Add("Invoice is not approved.");

            if (invoice.IsDisputed)
                reasons.Add("Invoice is disputed.");

            if (invoice.IsDuplicate)
                reasons.Add("Duplicate invoice detected.");

            if (invoice.DueDate < today)
                reasons.Add("Invoice is overdue.");

            if (tenor > 120)
                reasons.Add("Payment tenor exceeds 120 days.");

            if (invoice.DebtorRiskGrade == 5)
                reasons.Add("Debtor credit risk is unacceptable.");

            if (invoice.SupplierRiskGrade == 5)
                reasons.Add("Supplier credit risk is unacceptable.");

            var totalExposure =
                invoice.ExistingDebtorExposure +
                invoice.Amount;

            if (totalExposure > invoice.DebtorExposureLimit)
                reasons.Add("Debtor exposure limit exceeded.");

            if (reasons.Count > 0)
            {
                return new FinanceDecision
                {
                    InvoiceId = invoice.InvoiceId,
                    Decision = "DECLINE",
                    RiskGrade = "UNACCEPTABLE",
                    Reasons = reasons,
                    Warnings = warnings,
                    TenorDays = tenor
                };
            }

            // ---------- Approval and pricing path ----------

            // We are exposed to both parties, so price on the weaker one.
            int effectiveGrade = Math.Max(invoice.DebtorRiskGrade, invoice.SupplierRiskGrade);
            string riskLabel = RiskLabelByGrade[effectiveGrade];
            // Advance rate: weaker credit or longer wait means a bigger cushion.
            decimal advanceRate = AdvanceRateByGrade[effectiveGrade];
            if (tenor > LongTenorDays)
                advanceRate -= LongTenorAdvanceReduction;

            decimal advanceAmount = Round(invoice.Amount * advanceRate);
            decimal reserveAmount = invoice.Amount - advanceAmount;

            // Discount charge is charged only on the cash we advance, and only
            // for the days it is out (today until due date).
            int daysToDue = Math.Max(invoice.DueDate.DayNumber - today.DayNumber, 0);
            decimal annualRate = BaseAnnualRate + RiskMarginByGrade[effectiveGrade];
            decimal discountCharge = Round(advanceAmount * annualRate * daysToDue / DaysInYear);

            // Service fee covers admin and collection, on the invoice face value.
            decimal serviceFee = Round(invoice.Amount * ServiceFeeRate);

            decimal totalFee = serviceFee + discountCharge;

            // Estimated remaining reserve after deducting the financing fees.
            // This is not the initial advance payment.
            var netSettlementAmount = Round(reserveAmount - totalFee);
            //TO prevents a negative settlement amount from being presented as an acceptable offer.
            if (netSettlementAmount < 0)
            {
                return new FinanceDecision
                {
                    InvoiceId = invoice.InvoiceId,
                    Decision = "DECLINE",
                    RiskGrade = riskLabel,
                    Reasons = ["Estimated fees exceed the reserve amount."],
                    Warnings = warnings,
                    TenorDays = tenor
                };
            }
            // Non-blocking concerns.
            if (totalExposure > invoice.DebtorExposureLimit * HighExposureThreshold)
                warnings.Add("Debtor exposure will exceed 80% of the limit after this invoice.");

            if (tenor > LongTenorDays)
                warnings.Add($"Long tenor ({tenor} days); advance rate reduced.");

            if (effectiveGrade == 4)
                warnings.Add("Weak credit grade (4) on debtor or supplier.");

            if (daysToDue <= ShortDueDays)
                warnings.Add("Invoice is due within 7 days.");

            string? conditions = effectiveGrade == 4
                ? "Debtor verification of the invoice required before funding."
                : null;

            return new FinanceDecision
            {
                InvoiceId = invoice.InvoiceId,
                Decision = "FINANCE",
                RiskGrade = RiskLabelByGrade[effectiveGrade],
                Reasons = reasons,
                Warnings = warnings,
                TenorDays = tenor,
                AdvanceRate = advanceRate,
                AdvanceAmount = advanceAmount,
                ReserveAmount = reserveAmount,
                ServiceFee = serviceFee,
                DiscountCharge = discountCharge,
                TotalEstimatedFee = totalFee,
                NetSettlementAmount = netSettlementAmount,
                Conditions = conditions
            };
        }

        private static decimal Round(decimal value) =>
            Math.Round(value, 2, MidpointRounding.AwayFromZero);

        // ---------- Pricing assumptions (illustrative, not market rates) ----------
        // Keyed by effective risk grade 1-4 (grade 5 is always declined above).

        private static readonly Dictionary<int, decimal> AdvanceRateByGrade = new()
        {
            [1] = 0.90m, [2] = 0.85m, [3] = 0.80m, [4] = 0.70m
        };

        // Added on top of the base rate to compensate for credit risk.
        private static readonly Dictionary<int, decimal> RiskMarginByGrade = new()
        {
            [1] = 0.00m, [2] = 0.01m, [3] = 0.03m, [4] = 0.06m
        };

        private static readonly Dictionary<int, string> RiskLabelByGrade = new()
        {
            [1] = "LOW", [2] = "LOW", [3] = "MEDIUM", [4] = "HIGH", [5] = "UNACCEPTABLE"
        };

        private const decimal BaseAnnualRate = 0.08m;            // our cost of funds + margin
        private const decimal ServiceFeeRate = 0.005m;           // 0.5% of face value
        private const int LongTenorDays = 90;
        private const decimal LongTenorAdvanceReduction = 0.05m;
        private const decimal HighExposureThreshold = 0.80m;
        private const int ShortDueDays = 7;
        private const int DaysInYear = 365;
    }
}

