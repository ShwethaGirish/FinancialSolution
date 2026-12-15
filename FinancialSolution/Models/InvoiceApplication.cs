namespace FinancialSolution.Models
{
    public class InvoiceApplication
    {
        //Unique identifier for the invoice application
        public required string InvoiceId { get; init; }
        //Unique identifier for the supplier who issued the invoice
        public required string SupplierId { get; init; }

        //Identify customer who owes money
        public required string DebtorId { get; init; }

        public decimal Amount { get; init; }
        public string Currency { get; init; } = "GBP";

        public DateOnly InvoiceDate { get; init; }
        public DateOnly DueDate { get; init; }

        public bool IsDebtorAcknowledged { get; init; }
        public bool IsDisputed { get; init; }
        public bool IsDuplicate { get; init; }

        // 1 = Strongest, 5 = Weakest
        // No defaults on purpose: a missing grade or limit must fail validation,
        // not be silently treated as a good credit.
        //Assess customer creditworthiness
        public int DebtorRiskGrade { get; init; }
        //Assess supplier risk
        public int SupplierRiskGrade { get; init; }

        public decimal ExistingDebtorExposure { get; init; }
        public decimal DebtorExposureLimit { get; init; }

        //We shouldn't allow invalid information to enter our decision engine.
        //Example Negative invoice amount,Missing invoice ID,Invalid credit grade
        public List<string> Validate(DateOnly today)
        {
            var errors = new List<string>();

            if (string.IsNullOrWhiteSpace(InvoiceId))
                errors.Add("Invoice ID is required.");

            if (string.IsNullOrWhiteSpace(SupplierId))
                errors.Add("Supplier ID is required.");

            if (string.IsNullOrWhiteSpace(DebtorId))
                errors.Add("Debtor ID is required.");

            if (Amount <= 0)
                  errors.Add("Invoice amount must be greater than zero.");

            if (Currency != "GBP")
                errors.Add("Currency must be GBP.");

            // Missing date binds to 0001-01-01; an invoice can't be issued in the future.
            if (InvoiceDate == default || InvoiceDate > today)
                errors.Add("Invalid invoice date.");        


            if (DueDate <= InvoiceDate)
                errors.Add("Due date must be after the invoice date.");

            if (DebtorRiskGrade < 1 || DebtorRiskGrade > 5)
                errors.Add("Debtor risk grade must be between 1 and 5.");

            if (SupplierRiskGrade < 1 || SupplierRiskGrade > 5)
                errors.Add("Supplier risk grade must be between 1 and 5.");

            if (ExistingDebtorExposure < 0 ||
                DebtorExposureLimit <= 0)
                errors.Add("Debtor exposure values are invalid.");

            return errors;
        }

    }
}
