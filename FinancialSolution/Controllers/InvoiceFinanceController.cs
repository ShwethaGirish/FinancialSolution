using FinancialSolution.Models;
using FinancialSolution.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FinancialSolution.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class InvoiceFinanceController : ControllerBase
    {
        private readonly IInvoiceDecisionEngine _decisionEngine;
        private readonly TimeProvider _timeProvider;

        public InvoiceFinanceController(IInvoiceDecisionEngine decisionEngine, TimeProvider timeProvider)
        {
            _decisionEngine = decisionEngine;
            _timeProvider = timeProvider;
        }

        [HttpPost("decision")]
        public IActionResult GetDecision([FromBody] InvoiceApplication request)
        {
            var today = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);

            var errors = request.Validate(today);

            if (errors.Count > 0)
            {
                return BadRequest(new
                {
                    Errors = errors
                });
            }

            var result = _decisionEngine.Decide(request);

            return Ok(result);
        }
    }
}
