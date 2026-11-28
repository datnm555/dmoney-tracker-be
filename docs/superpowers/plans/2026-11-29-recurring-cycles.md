# Recurring Payment Cycles Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Recurring payments (Lịch thanh toán) can repeat monthly, quarterly or yearly; quarterly/yearly items appear in a month's schedule only in their due months.

**Architecture:** A `Cycle` string code on `RecurringPayment`; the existing `StartPeriod` is the anchor month. The schedule query keeps an item for month M only when `item.IsDueIn(M)`. Every web consumer reads that schedule, so only the item form and two labels change on the web.

**Tech Stack:** .NET 10, EF Core + Npgsql, xUnit (+ Testcontainers for integration); React 19 + TS, Vitest + Testing Library.

**Spec:** `docs/superpowers/specs/2026-11-29-recurring-cycles-design.md`

## Global Constraints

- Cycle codes exactly `monthly`, `quarterly`, `yearly`; intervals 1, 3, 12 months; default `monthly`.
- Non-monthly requires `StartPeriod` → 400 `RecurringPayments.StartPeriodRequired`; unknown cycle → 400 `RecurringPayments.InvalidCycle`.
- Existing rows become `monthly` (migration default); monthly behaviour unchanged.
- Amount is per cycle (a yearly item stores the yearly price).
- Every new user-facing key goes into BOTH `SharedResource.vi.resx` and `.en.resx`.
- Migrations: `--output-dir Database/Migrations`; `dotnet build` must stay at 0 warnings.
- Branch `feature/recurring-cycles` in both repos; commits without Claude attribution.

## Review Focus

1. A monthly item that already has paid records is switched to yearly: it leaves non-due months' schedules; its old records stay (no crash, history intact). → Task 2 integration test `Update_MonthlyWithRecords_ToYearly_HidesNonDueMonths`.
2. Yearly anchored in February with day 31: due date clamps to 28/29 Feb; quarterly anchored 2026-11 is due 2027-02 across the year boundary. → Task 1 unit tests.
3. An item saved by the old web (no `cycle` in the body) or read back by the old shape: treated as monthly. → Task 2 `Create_WithoutCycle_IsMonthly`; Task 3 dialog uses `editing?.cycle ?? 'monthly'`.
4. Switching yearly → monthly keeps `StartPeriod`; the item appears every month from it. → Task 1 test `IsDueIn_Monthly_EveryMonthFromStart`.
5. Inactive yearly item in its due month stays hidden. → Task 2 schedule test.

---

### Task 1: Domain — cycle codes, due-month rule, validation

**Files:**
- Create: `src/Domain/RecurringPayments/RecurringPaymentCycles.cs`
- Modify: `src/Domain/RecurringPayments/RecurringPayment.cs` (property, `Create`/`Update`/`Apply` param, `IsDueIn`)
- Modify: `src/Domain/RecurringPayments/RecurringPaymentErrors.cs`
- Test: `tests/Application.UnitTests/RecurringPayments/RecurringPaymentCycleTests.cs`

**Interfaces:**
- Produces: `RecurringPaymentCycles.Monthly|Quarterly|Yearly` (const string), `static bool IsValid(string? cycle)`, `static int MonthsIn(string cycle)` (1/3/12).
- Produces: `RecurringPayment.Cycle { get; private set; }` (string, default `monthly`); `Create(..., Guid? accountId = null, string? cycle = null)` and `Update(..., Guid? accountId = null, string? cycle = null)` — `cycle` appended LAST, null/blank → `monthly`.
- Produces: `public bool IsDueIn(DateOnly monthStart)` — false before `StartPeriod`; true when `StartPeriod` is null (monthly only); else `monthsBetween(start, monthStart) % MonthsIn(Cycle) == 0`.
- Produces: `RecurringPaymentErrors.InvalidCycle` (Validation, code `RecurringPayments.InvalidCycle`), `RecurringPaymentErrors.StartPeriodRequired` (Validation, code `RecurringPayments.StartPeriodRequired`).

- [ ] **Step 1: Write the failing tests** (`RecurringPaymentCycleTests`), building items with `RecurringPayment.Create(Guid.NewGuid(), "X", null, null, 100, false, day, null, null, null, true, startPeriod, null, null, cycle).Value`:
  - `IsDueIn_Monthly_EveryMonthFromStart`: start `2026-03`, monthly → due 2026-03, 2026-04, 2027-01; not 2026-02.
  - `IsDueIn_Monthly_NoStart_AlwaysDue`: start null → due 2020-01.
  - `IsDueIn_Quarterly_EveryThirdMonth`: start `2026-01` → due 01, 04, 07, 10 of 2026 and 2027-01; not 2026-02, 2026-03.
  - `IsDueIn_Quarterly_CrossesYear`: start `2026-11` → due 2027-02; not 2027-01.
  - `IsDueIn_Yearly_SameMonthEachYear`: start `2026-03` → due 2026-03, 2027-03; not 2027-02, 2026-02.
  - `Create_NonMonthlyWithoutStart_Fails`: quarterly/yearly with start null → `RecurringPaymentErrors.StartPeriodRequired`.
  - `Create_InvalidCycle_Fails`: cycle `"weekly"` → `RecurringPaymentErrors.InvalidCycle`.
  - `Create_NullCycle_IsMonthly`: `Cycle == "monthly"`.
  - `Update_ChangesCycle`: monthly item updated to yearly with start `2026-03` → `Cycle == "yearly"`.

- [ ] **Step 2: Run** `dotnet test tests/Application.UnitTests --filter FullyQualifiedName~RecurringPaymentCycleTests` → FAIL (does not compile: `Cycle`, `IsDueIn`, new errors missing).

- [ ] **Step 3: Implement** the Interfaces above. In `Apply`, validate after the start-period parse: normalize cycle (trim, lower-invariant, blank → monthly), reject unknown with `InvalidCycle`, reject non-monthly with `start is null` with `StartPeriodRequired`. Parse `StartPeriod` in `IsDueIn` with the existing `RecurringPaymentRecord.TryParsePeriod`. `MonthsIn` of an unknown code throws `ArgumentOutOfRangeException` (validation guarantees it never happens).

- [ ] **Step 4: Run** the same filter → PASS; then `dotnet build DMoney.slnx` → 0 warnings, 0 errors.

- [ ] **Step 5: Commit** `feat(recurring): quarterly and yearly cycles in the domain`.

### Task 2: Persistence, API, schedule, labels

**Files:**
- Modify: `src/Infrastructure/RecurringPayments/RecurringPaymentConfiguration.cs` (`Cycle` max length 16, required, default `monthly`)
- Create: migration `AddRecurringCycle` (`dotnet dotnet-ef migrations add AddRecurringCycle --project src/Infrastructure --startup-project src/Web.Api --output-dir Database/Migrations`)
- Modify: `src/Application/RecurringPayments/RecurringPaymentCommands.cs` (both commands: append `string? Cycle = null`)
- Modify: `Create…/Update…CommandHandler.cs` (pass `command.Cycle` as the last argument)
- Modify: `src/Application/RecurringPayments/Data/RecurringPaymentResponse.cs` (append `string Cycle = RecurringPaymentCycles.Monthly`), `RecurringPaymentMapping.cs` (`item.Cycle`)
- Modify: `src/Web.Api/Endpoints/RecurringPayments/RecurringPaymentEndpoints.cs` (`UpdateRecurringPaymentRequest` append `string? Cycle = null`, forwarded)
- Modify: `src/Application/RecurringPayments/GetRecurringScheduleQueryHandler.cs` (replace the `StartPeriod` ordinal filter with `.Where(item => item.IsDueIn(monthStart))`)
- Modify: `src/Web.Api/Resources/SharedResource.{vi,en}.resx`
- Test: `tests/Api.IntegrationTests/RecurringPayments/RecurringScheduleEndpointsTests.cs`, `RecurringPaymentsEndpointsTests.cs`

**Interfaces:**
- Consumes: Task 1 (`Cycle`, `IsDueIn`, errors, `Create/Update(..., cycle)`).
- Produces: JSON `cycle` on `RecurringPaymentResponse` (and so on each schedule item's `item`); `cycle` accepted on `POST /recurring-payments` and `PUT /recurring-payments/{id}`.
- Produces resx keys (vi / en): `RecurringPayments.InvalidCycle` (Chu kỳ không hợp lệ. / Invalid cycle.), `RecurringPayments.StartPeriodRequired` (Chu kỳ quý hoặc năm cần tháng bắt đầu. / A quarterly or yearly cycle needs a start month.), `recurring.cycle` (Chu kỳ / Cycle), `recurring.cycle.monthly` (Hằng tháng / Monthly), `recurring.cycle.quarterly` (Hằng quý / Quarterly), `recurring.cycle.yearly` (Hằng năm / Yearly), `recurring.nextDue` (Đến hạn / Due). Change the value of `recurring.dayOfMonth` to "Ngày trả trong tháng" / "Day of month" (it is no longer always monthly).

- [ ] **Step 1: Write the failing integration tests** (reuse the file's `CreateAuthenticatedClientAsync`/`ScheduleAsync` helpers; add a `cycle`/`startPeriod` overload to `CreateItemAsync`):
  - `Schedule_YearlyItem_OnlyInAnchorMonthEachYear`: yearly, start `2026-03`, day 15 → present in `2026-03` (due `2026-03-15`) and `2027-03`; absent in `2026-04` and `2027-02`.
  - `Schedule_QuarterlyItem_EveryThirdMonth`: start `2026-01` → present `2026-04`, absent `2026-05`.
  - `Schedule_InactiveYearly_Hidden`: inactive yearly in its anchor month → absent.
  - `Update_MonthlyWithRecords_ToYearly_HidesNonDueMonths`: monthly item from `2026-01`, record paid for `2026-02`; update to yearly start `2026-01` → absent in `2026-02` schedule, `GET /records` still returns the `2026-02` record.
  - `Create_WithoutCycle_IsMonthly`: body without `cycle` → `GET /recurring-payments` returns `cycle: "monthly"`.
  - `Create_YearlyWithoutStart_400`: → `RecurringPayments.StartPeriodRequired`; `Create_InvalidCycle_400` (`"weekly"`) → `RecurringPayments.InvalidCycle`.

- [ ] **Step 2: Run** `dotnet test tests/Api.IntegrationTests --filter FullyQualifiedName~RecurringP` → new tests FAIL.

- [ ] **Step 3: Implement** the Files list; generate the migration (do not hand-edit it); confirm the migration adds `Cycle` with default `'monthly'`.

- [ ] **Step 4: Run** `dotnet build DMoney.slnx` (0 warnings), `dotnet test DMoney.slnx` → all unit, architecture and integration tests PASS.

- [ ] **Step 5: Commit** `feat(recurring): cycle in API and schedule; vi/en labels`.

### Task 3: Web — cycle in the form, due hint, badge

**Files:**
- Modify: `src/api/types.ts` (`RecurringPaymentResponse`, `RecurringPaymentInput`)
- Modify: `src/utils/recurring.ts` (+ test in `src/utils/recurring.test.ts`)
- Modify: `src/recurring/RecurringItemDialog.tsx`
- Modify: `src/recurring/RecurringManageDialog.tsx`, `src/recurring/ScheduleRow.tsx`
- Test: `src/pages/RecurringPage.test.tsx` (dialog/badge cases), `src/utils/recurring.test.ts`

**Interfaces:**
- Consumes: Task 2 JSON `cycle` and resx keys.
- Produces: `export type RecurringCycle = 'monthly' | 'quarterly' | 'yearly'`; `cycle: RecurringCycle` on `RecurringPaymentResponse` and `RecurringPaymentInput`.
- Produces: `export function upcomingDueDates(cycle: RecurringCycle, startPeriod: string, dayOfMonth: number, count = 2): string[]` in `utils/recurring.ts` — ISO `YYYY-MM-DD` dates from the anchor month, stepping 1/3/12 months, day clamped to month end.

- [ ] **Step 1: Write failing tests:**
  - `upcomingDueDates('yearly', '2026-03', 15)` → `['2026-03-15', '2027-03-15']`; `('quarterly', '2026-11', 31)` → `['2026-11-30', '2027-02-28']`; `('monthly', '2026-01', 31, 3)` → `['2026-01-31', '2026-02-28', '2026-03-31']`.
  - Dialog: choosing `recurring.cycle.yearly` with an empty start month prefills the current month and sends `cycle: 'yearly'` + that `startPeriod` on save; with the start month cleared, save is disabled.
  - Dialog: editing an item without `cycle` opens on `recurring.cycle.monthly`.
  - Manage list / schedule row: a yearly item shows the `recurring.cycle.yearly` badge; a monthly item shows none.

- [ ] **Step 2: Run** `npx vitest run src/utils/recurring.test.ts src/pages/RecurringPage.test.tsx` → FAIL.

- [ ] **Step 3: Implement.** Dialog: a "Chu kỳ" three-option toggle (follow the dialog's existing chip/toggle style) above the day/start row; state `cycle` initialised from `editing?.cycle ?? 'monthly'`; `valid` additionally requires `startPeriod` when `cycle !== 'monthly'`; selecting a non-monthly cycle with empty start sets `dayjs().format('YYYY-MM')`; when valid and non-monthly, show `t('recurring.nextDue')`: the two `upcomingDueDates` formatted `DD/MM/YYYY`, then `…`. Send `cycle` in the input. Badge: small muted pill with `t(\`recurring.cycle.${cycle}\`)` next to the name, only when `cycle !== 'monthly'`.

- [ ] **Step 4: Run** `npm test` (all pass), `npm run build` (ok), `npm run lint` (no new findings).

- [ ] **Step 5: Commit** `feat(recurring): quarterly and yearly cycle in the item form`.

### Task 4: Contract, PRs, deploy

**Files:**
- Modify (orchestrator): `.claude/skills/dmoney-tracker-be/references/contracts.md` — Recurring payments row: `cycle` (`monthly|quarterly|yearly`, default monthly), anchor = `startPeriod`, due when whole cycles from it, errors `InvalidCycle`/`StartPeriodRequired`.

- [ ] **Step 1:** Commit spec + plan with Task 1 branch history; open PR be (merge first), then web; each PR body lists the commands and results from Tasks 1–3. No CI: merge after local green.
- [ ] **Step 2:** Orchestrator PR for `contracts.md`; merge.
- [ ] **Step 3:** Rebuild the local stack: `docker compose up -d --build --no-deps api web` in `dmoney-tracker-orchestrator` (Postgres untouched; the migration runs via `Database__AutoMigrate`). Verify `GET /resources?lang=vi` has `recurring.cycle.yearly` and the web returns 200.
