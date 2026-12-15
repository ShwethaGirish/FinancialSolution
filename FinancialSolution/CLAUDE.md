# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Overview

ASP.NET Core Web API (.NET 10, `net10.0`, nullable + implicit usings enabled) implementing an **invoice finance decision engine**: a supplier submits an invoice owed by a debtor, and the API decides whether to finance it (advance against the invoice) and on what terms. Currency is GBP only. The solution file is `../FinancialSolution.slnx`.

## Commands

Run from this directory (the project folder):

- Build: `dotnet build`
- Run (http, port 5091): `dotnet run --launch-profile http`
- Run (https 7237 + http 5091): `dotnet run --launch-profile https`
- Swagger UI (Development only): `http://localhost:5091/swagger`

- Test: `dotnet test ../FinancialSolution.slnx` (xUnit project in `../FinancialSolution.Tests`; tests freeze the clock via a `FixedTimeProvider` and build inputs with `TestData.Invoice(...)`).

The endpoint is `POST /api/InvoiceFinance/decision`; `FinancialSolution.http` has sample requests. Domain explanation and flagged assumptions are in `../README.md` — keep it in sync when rules change.

## Architecture

Request flow: `InvoiceFinanceController` → `InvoiceApplication.Validate()` → `IInvoiceDecisionEngine.Decide()` → `FinanceDecision`.

- **Validation lives on the model** (`Models/InvoiceApplication.cs`). `Validate()` returns a list of offending field names; the controller returns `400 { Errors = [...] }` if non-empty. Keep input-shape checks (required IDs, positive amount, GBP, DueDate > InvoiceDate, risk grades 1–5, exposure values) here, not in the engine.
- **Business rules live in the engine** (`Services/InvoiceDecisionEngine.cs`), registered as a singleton in `Program.cs` — keep it stateless.
  - Hard-decline rules accumulate into `reasons`; any reason ⇒ `Decision = "DECLINE"`, `RiskGrade = "UNACCEPTABLE"`, financial fields left null. Current rules: not approved, disputed, duplicate, overdue (DueDate < today UTC), tenor > 120 days, debtor or supplier risk grade 5, existing exposure + amount > exposure limit.
  - `warnings` is collected for non-blocking concerns.
  - Otherwise `Decision = "FINANCE"`, priced on the worse of debtor/supplier grade: advance rate by grade (minus 5 pts if tenor > 90), discount charge on the advance for days remaining to due date, 0.5% service fee. All pricing numbers are named constants at the bottom of the engine.
  - The clock comes from an injected `TimeProvider` (registered in `Program.cs`); `Validate(today)` takes the date from the controller. Never call `DateTime.UtcNow` directly.
- Risk grades are integers where **1 = strongest, 5 = weakest**. Tenor = `DueDate.DayNumber - InvoiceDate.DayNumber`.
- Models use `required` / `init` properties; `FinanceDecision` is sealed and immutable. Decision and risk-grade values are plain strings (no enums yet).
