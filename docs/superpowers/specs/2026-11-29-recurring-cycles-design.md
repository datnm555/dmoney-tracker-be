# Recurring payments: quarterly and yearly cycles

Date: 2026-11-29 · Status: proposed · Repos: dmoney-tracker-be, dmoney-tracker-web

## Why

Lịch thanh toán only knows monthly items. Some subscriptions are paid per quarter or per year
(e.g. an FPT Play plan bought yearly), so they cannot be tracked or reminded there today. A
separate "subscriptions" page was considered and dropped: Lịch thanh toán already holds name,
amount, day, pay-with account, category and active state, so the only real gap is the cycle.

## Goals

- An item can repeat every month, every quarter or every year.
- A quarterly/yearly item appears in a month's schedule only in its due months, so every
  consumer of `GET /recurring-payments/schedule?month=` (Lịch thanh toán, its totals, the
  dashboard banner, "Ghi nhận") is right without changes of its own.
- Existing items behave exactly as before.

## Non-goals

- A separate subscriptions page or entity.
- Monthly-equivalent totals ("yearly 1.200.000 = 100.000/tháng").
- Arbitrary month lists ("March and September"), weekly cycles, foreign currencies.

## Approaches

1. **Cycle + anchor month (chosen).** Add a cycle (`monthly` | `quarterly` | `yearly`) and use
   the existing `StartPeriod` (first `YYYY-MM` the item appears) as the anchor: due when the
   month is on/after the anchor and a whole number of cycles from it. Small change; any month,
   past or future, can be browsed; records stay keyed by period.
2. **Explicit list of due months.** More flexible, heavier form, not needed for quarter/year.
3. **Stored "next due date" rolled forward on payment.** Only knows the next occurrence, so
   browsing other months breaks. Rejected.

## Design

### Backend (dmoney-tracker-be)

- `RecurringPayment.Cycle`: string code, `RecurringPaymentCycles` constants
  `monthly` (1 month), `quarterly` (3), `yearly` (12); default `monthly`. Unknown code → 400
  `RecurringPayments.InvalidCycle`.
- Non-monthly items require `StartPeriod` (the anchor) → else 400
  `RecurringPayments.StartPeriodRequired`. Monthly items keep `StartPeriod` optional.
- Migration `AddRecurringCycle`: column `Cycle` varchar(16) not null default `'monthly'`;
  existing rows become monthly.
- Schedule (`GetRecurringScheduleQueryHandler`): an active item is in month M when
  `StartPeriod` is null or ≤ M, **and** `monthsBetween(StartPeriod, M) % interval == 0`
  (always true for monthly). Due date = `DayOfMonth` clamped to the month end, as today.
- Records unchanged: one per item per period (the due month); 409 `AlreadyPaid` as today.
- Create/update bodies and `RecurringPaymentResponse` gain `cycle`; the schedule item embeds
  the response, so it carries it too. New resx keys (vi + en) for labels and both errors.

### Web (dmoney-tracker-web)

- `RecurringItemDialog`: a "Chu kỳ" choice next to "Ngày trong tháng":
  `[ Hằng tháng | Hằng quý | Hằng năm ]`. Choosing quarterly/yearly makes "Tháng bắt đầu"
  required (prefilled with the current month) and shows the next due months as a hint,
  e.g. "Đến hạn: 03/2026, 03/2027".
- `RecurringManageDialog` and schedule rows: a small badge "Hằng quý" / "Hằng năm" on
  non-monthly items; monthly items show nothing new.
- Types/API: `cycle` on `RecurringPaymentResponse` and the create/update payload.

```text
Chu kỳ      [ Hằng tháng ] [ Hằng quý ] [•Hằng năm ]
Ngày        [ 15 ]          Tháng bắt đầu [ 03/2026 ]
            Đến hạn: 15/03/2026, 15/03/2027, …
```

### Contract

`dmoney-tracker-be/references/contracts.md` (orchestrator skill), Recurring payments row:
`cycle` field, anchor rule, the two new error codes.

## Tests

- Unit (schedule rule): monthly unchanged; quarterly anchored 01 → due 1/4/7/10, not 2;
  yearly anchored 03/2026 → due 03/2026 and 03/2027, not 02/2027 or before the anchor;
  day 31 in a 30-day or February month clamps; crossing a year boundary for quarterly.
- Validation: invalid cycle; non-monthly without `StartPeriod`.
- Integration: create a yearly item, `GET schedule` for the anchor month (present), the next
  month (absent), the anchor + 12 (present); record a payment in its due month.
- Web: dialog sends `cycle` and requires the start month for quarterly/yearly; badge renders.

## Left to the builder

Exact component for the cycle choice (follow the dialog's existing toggle style), label
wording beyond the keys above, and test file placement.
