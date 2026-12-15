# Invoice Finance Decision Tool

## 1. Overview

A small ASP.NET Core Web API (.NET 10) that looks at an invoice and decides whether to finance it and, if so, on what terms.

**The domain in short:** a **supplier** has invoiced a **debtor** (its customer) and is waiting to be paid. We pay the supplier most of the invoice today (the **advance**) and hold back the rest (the **reserve**). When the debtor pays, we take our fees out of the reserve and pay the supplier what's left. Our risks are that the debtor doesn't pay, or that the invoice turns out to be bad (disputed, a duplicate or fake). The reserve is our cushion against those risks, and the fees pay for the money we put out and the risk we take.

There are three possible outcomes:

| Outcome | HTTP | Meaning |
|---|---|---|
| Invalid request | `400` | Input is missing or malformed. No decision is made |
| `DECLINE` | `200` | Input is valid, but at least one financing rule fails. Every reason is returned |
| `FINANCE` | `200` | All the rules pass. Proposed terms are returned, along with any warnings |

All rates and thresholds here are **illustrative assumptions** made for this exercise. They are not real credit policy or market pricing.

## 2. How a decision is made

```
POST /api/InvoiceFinance/decision
  → InvoiceApplication.Validate()   → 400 { errors: [...] } if the input is malformed
  → InvoiceDecisionEngine.Decide()  → hard-decline rules → DECLINE with all reasons
                                    → pricing            → FINANCE with terms, warnings, conditions
```

The rules are checked in two separate places:

- **Validation** (on the model) asks: *is this request well formed?*
- **Business rules** (in the engine) ask: *should we lend against it?*

## 3. Main components

| Component | Responsibility |
|---|---|
| `InvoiceFinanceController` | Receives the request, runs validation, calls the engine |
| `InvoiceApplication` | The request model, plus `Validate(today)` |
| `IInvoiceDecisionEngine` / `InvoiceDecisionEngine` | Decline rules and pricing. Stateless, registered as a singleton |
| `FinanceDecision` | Immutable response. Financial fields are `null` when the decision is DECLINE |
| `TimeProvider` | Supplies "today" through dependency injection, so tests can freeze the date |

### Request: `InvoiceApplication`

| Field | Meaning |
|---|---|
| `InvoiceId`, `SupplierId`, `DebtorId` | Identifiers (required) |
| `Amount` | Invoice face value (> 0) |
| `Currency` | Only `GBP` is accepted |
| `InvoiceDate`, `DueDate` | Issue date (not in the future) and payment date (after the issue date) |
| `IsDebtorAcknowledged` | The debtor has confirmed it owes this invoice |
| `IsDisputed` | The debtor disputes the invoice |
| `IsDuplicate` | The invoice has already been presented to us |
| `DebtorRiskGrade`, `SupplierRiskGrade` | 1 (strongest) to 5 (weakest). **No default:** if a grade is missing, the request gets a 400 |
| `ExistingDebtorExposure` | How much we already have outstanding with this debtor (≥ 0) |
| `DebtorExposureLimit` | The most we're willing to have outstanding with this debtor (> 0) |

### Response: `FinanceDecision`

`InvoiceId`, `Decision`, `RiskGrade`, `Reasons`, `Warnings`, `TenorDays`, and, when the decision is FINANCE, `AdvanceRate`, `AdvanceAmount`, `ReserveAmount`, `ServiceFee`, `DiscountCharge`, `TotalEstimatedFee`, `NetSettlementAmount` and `Conditions`.

## 4. Decision rules

### Hard declines

Every rule is checked and every rule that fails is reported, so the caller can fix them all at once.

| Rule | Why |
|---|---|
| Debtor hasn't acknowledged the invoice | We'd be lending against a claim nobody has confirmed |
| Disputed | A disputed invoice is often paid late, paid in part, or not paid at all |
| Duplicate | Financing the same invoice twice is the classic invoice fraud |
| Overdue (due date before today) | The debtor has already failed to pay on time |
| Tenor over 120 days | Risk grows with time, and very long terms are unusual |
| Debtor or supplier at grade 5 | Too weak to take on at any price |
| Existing exposure + invoice amount > debtor limit | Concentration: too much would depend on a single debtor |
| Fees would exceed the reserve | Safety net, so we never offer terms where the supplier ends up owing us. It can't trigger with the current constants |

### Warnings (financing still goes ahead, but a person should look)

- Debtor exposure will be over 80% of the limit
- Tenor over 90 days
- Grade 4 on either side
- Due within 7 days

### Conditions

- **Grade 4:** before we pay out, we must verify the invoice directly with the debtor. `IsDebtorAcknowledged` is a flag the caller supplies. For a weak credit we confirm it ourselves instead of relying on the flag.

## 5. Pricing

Pricing uses the **effective grade**, which is the **worse** of the debtor and supplier grades. We lose money if either party fails: the debtor by not paying, the supplier through fraud or disputes.

| Effective grade | Advance rate | Annual rate (8% base + margin) | Risk label |
|---|---|---|---|
| 1 | 90% | 8% | LOW |
| 2 | 85% | 9% | LOW |
| 3 | 80% | 11% | MEDIUM |
| 4 | 70% | 14% | HIGH |
| 5 | (declined) | (declined) | UNACCEPTABLE |

The terms are calculated as follows:

- **Tenor** = `DueDate − InvoiceDate` in calendar days
- **Advance rate** = the rate for the grade, minus 5 points if the tenor is over 90 days
- **Advance** = amount × advance rate
- **Reserve** = amount − advance
- **Discount charge** = advance × annual rate × days from today to the due date / 365
- **Service fee** = 0.5% of the face value
- **Total fee** = discount charge + service fee
- **Net settlement** = reserve − total fee (paid to the supplier once the debtor pays)

Money is `decimal`, rounded to 2 dp with `MidpointRounding.AwayFromZero`. `RiskGrade` always shows the credit label, on declines too. A grade-2 invoice declined because it is disputed is still labelled `LOW`, because the decline is about the invoice, not the credit.

### Worked example

This is sample request 1 in `FinancialSolution.http`, assessed on 15 Dec 2026: £100,000, due 8 Feb 2027 (55 days left), debtor grade 2, supplier grade 3, so the effective grade is 3.

| | |
|---|---|
| Advance paid today (80%) | £80,000.00 |
| Reserve held back | £20,000.00 |
| Discount charge (£80,000 × 11% × 55 / 365) | £1,326.03 |
| Service fee (0.5% of £100,000) | £500.00 |
| **Paid to the supplier when the debtor pays** | **£18,173.97** |

## 6. Assumptions (flagged: reasoned, not market-verified)

| Area | Assumption | Reason |
|---|---|---|
| Numbers | Rates, fees and thresholds are illustrative | They're named constants at the bottom of `InvoiceDecisionEngine.cs`, so they're easy to change |
| Currency | GBP only | Multiple currencies bring FX risk and per-currency limits. I left that out rather than half-do it |
| Risk grades | Supplied by the caller | Credit scoring (bureaus, payment history) is out of scope |
| Exposure | Supplied by the caller, counted on the **full face value** | The conservative choice: in a default, the whole invoice is at stake |
| Over the limit | Decline, not a partial advance | A partial offer would change the response shape |
| Disputes | Any dispute means decline | We don't know which part of the invoice is undisputed |
| Tenor cap | Based on the original terms, not the days remaining | A 180-day invoice is unusual whenever it reaches us |
| Discount charge | From today to the due date only | It doesn't cover late payment after the due date |
| Recourse | All finance is with recourse (the supplier stays liable) | This is why supplier grade matters at all |

## 7. Edge cases

| Case | Behaviour |
|---|---|
| Disputed invoice | DECLINE: "Invoice is disputed." |
| 180-day tenor | DECLINE. Exactly 120 days is still financed (tested at the boundary) |
| Debtor we're heavily exposed to | Over the limit: DECLINE. Within the limit but above 80%: FINANCE with a warning |
| Due today | FINANCE with a £0 discount charge and a warning. Due yesterday: DECLINE (overdue) |
| Old invoice with little time left | Charged only for the days remaining |
| Several problems at once | Every reason is returned |
| Grade or limit left out | 400. It is never treated as a good credit |
| ID field missing from the JSON | 400 from ASP.NET model binding (`required`), in ProblemDetails format instead of `{ errors }` |

## 8. Running it

```bash
cd FinancialSolution
dotnet run --launch-profile http        # Swagger: http://localhost:5091/swagger
```

```bash
dotnet test FinancialSolution.slnx      # from the solution root
```

`FinancialSolution/FinancialSolution.http` has sample requests for: a clean approval, a disputed invoice, a 180-day tenor, heavy exposure to one debtor, and missing input.

## 9. Testing

xUnit tests in `FinancialSolution.Tests` cover:

- each decline rule, and several reasons reported together
- the boundaries: a tenor of exactly 120 days, exposure exactly at the limit, an invoice due today
- the pricing arithmetic, the grade-to-rate table, and pricing on the weaker party
- the warnings and the grade 4 condition
- validation of every input field

The clock is frozen with a `FixedTimeProvider`, so results don't depend on the day the tests run.

## 10. What I'd do next

1. Load the pricing constants from configuration (`IOptions`), so they can be tuned without redeploying.
2. Store applications and decisions, so the duplicate check and exposure come from our own data instead of trusting the request.
3. Handle concurrent requests, so two decisions at the same time can't together break a debtor limit.
4. Offer a partial advance instead of declining when the limit would be breached.
5. Return rule IDs and a calculation breakdown for audit ("why 11%?").
6. Replace the `Decision` and `RiskGrade` strings with enums.

## 11. What I learned

At first I thought of invoice finance as "lend against an unpaid invoice". In practice the decision depends less on the invoice amount and more on **who** has to pay and **how reliable the claim is**: the debtor's credit, the supplier's honesty, disputes, how long the money is out, and how much we already have riding on that debtor. Making each assumption explicit mattered as much as the code.
