
namespace FinancialSolution.Models
{
    public sealed class FinanceDecision
    {
        public required string InvoiceId { get; init; }

        public required string Decision { get; init; }

        public required string RiskGrade { get; init; }

        public required IReadOnlyList<string> Reasons { get; init; }

        public required IReadOnlyList<string> Warnings { get; init; }
       /* If an invoice is declined, there is no reason to return an advance
        * amount or financing fee so we have other as nullable.*/
        public decimal? AdvanceRate { get; init; }

        public decimal? AdvanceAmount { get; init; }

        public decimal? ReserveAmount { get; init; }

        public decimal? ServiceFee { get; init; }

        public decimal? DiscountCharge { get; init; }

        public decimal? TotalEstimatedFee { get; init; }
        public decimal? NetSettlementAmount { get; init; }
        public int? TenorDays { get; init; }

        public string? Conditions { get; init; }


    }
}
