using FinancialSolution.Models;

namespace FinancialSolution.Services
{
    public interface IInvoiceDecisionEngine
    {
        FinanceDecision Decide(InvoiceApplication invoice);
    }
}
