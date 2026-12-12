# Invoice Generation User Guide

This guide explains how a **Society Administrator** and a **Treasurer** configure and generate
monthly maintenance invoices, and how to include a one-time society charge such as a function,
festival, celebration, or event contribution.

## Roles and responsibilities

### Society Administrator

The Society Administrator:

- creates and maintains charge rules;
- creates billing cycles;
- reviews the configured rules and available cycles;
- can view issued invoices and download invoice PDFs.

In the application sidebar, these functions are available under **Charge rules**, **Billing
cycles**, and **Invoices** in the Finance section.

### Treasurer

The Treasurer:

- selects an existing billing cycle;
- generates invoices for all flats or for one selected flat;
- reviews the result for every flat;
- views issued invoices and downloads invoice PDFs.

In the application sidebar, select **Invoices**.

> If a Treasurer cannot generate invoices, confirm that the account has an active Treasurer
> membership for the correct society and that the required invoice and flat permissions are
> assigned.

## How the billing model works

Invoice generation uses three items:

1. **Charge rule**: Defines what is charged, the amount, the applicable flats, and the date
   period in which the rule is effective.
2. **Billing cycle**: Defines the period being billed and the payment due date.
3. **Invoice group**: Separates charges that must appear on independent invoices, such as
   `Maintenance` and `Festival`.
4. **Invoice**: Applies every charge rule in the selected invoice group that covers the complete
   selected billing cycle to the chosen flat or flats.

A billing cycle cannot overlap another cycle for the same society. A second invoice cannot be
created for the same flat, billing cycle, and invoice group; retrying the operation skips the
existing invoice for that group.

### Recurring monthly maintenance

The application does not automatically create a new rule or cycle every month. Monthly
maintenance is recurring because the same long-term rule remains effective, while the
administrator creates a separate billing cycle for each month.

### Invoice groups and one-time charges

There is no separate `one-time` frequency field. To bill a one-time event:

- create a separate charge rule with a distinctive name and category;
- set a fixed or area-based rate;
- set its effective dates to exactly cover the intended billing cycle;
- select `Festival` as the invoice group;
- generate the festival invoice for that cycle.

The one-time amount appears on a separate festival invoice. It does not appear on the monthly
maintenance invoice. Each invoice group is generated independently using the same billing cycle.
To generate both groups, run invoice generation twice: once with `Maintenance`, then again with
`Festival`. Do not enter two values in the one Invoice group field.

### Shared-parking charges

For a charge that applies only to flats using shared parking:

1. Open **Society administration → Flats**.
2. Select **Uses shared parking** for each applicable flat and enter the parking allocation count.
   Flats not using shared parking remain unchecked and use an allocation of zero.
3. Open **Charge rules** and select:
   - **Applicability**: `Flats using shared parking`
   - **Quantity source**: `Fixed quantity` for one charge per participating flat, or
     `Parking allocation` for a per-allocation charge.
   - **Calculation basis**: `Fixed amount` for a fixed rate.

The rule is ignored for flats that are not marked as using shared parking. Existing flats with a
parking allocation greater than zero are treated as using shared parking during the database
migration.

## Before starting

Confirm the following:

- the society already contains the flats that must be billed;
- the flat areas are correct if an area-based rate will be used;
- the charge amount, category, tax rate, and effective dates are approved;
- no invoice has already been generated for the intended flat and cycle.

## Procedure 1: Configure recurring monthly maintenance

These steps are normally completed by the **Society Administrator**.

### A. Create the maintenance charge rule once

1. Sign in and select the society.
2. Open **Charge rules** from the Finance section.
3. In **Approved charge rules**, enter:
   - **Rule name**: For example, `Monthly Maintenance 2026`.
   - **Category**: `Maintenance`.
   - **Calculation basis**:
     - select **Fixed amount** if every flat pays the same amount; or
     - select **Rate per square foot** to calculate `flat area × rate`.
   - **Rate (INR)**: Enter the fixed amount or the approved rate per square foot.
   - **Tax rate (%)**: Enter the approved tax percentage, or `0` when no tax applies.
   - **Specific flat**:
     - select **All flats** for society-wide monthly maintenance; or
     - select a flat only when a special flat-specific rule is intended.
   - **Effective from**: Select the first date on which the recurring rule applies.
   - **Effective until**: Leave blank for an open-ended recurring rule. Supply a date only when
     the rule must stop after a known period.
4. Select **Create charge rule**.
5. Confirm that the rule appears in **Configured rules**.

> For a monthly cycle, the rule must be effective on or before the cycle start date and remain
> effective through or after the cycle end date. A rule beginning halfway through the month does
> not cover that month's complete cycle.

### B. Create a billing cycle every month

1. Open **Billing cycles**.
2. In **Billing cycles**, enter:
   - **Cycle name**: For example, `Maintenance - January 2027`.
   - **Start date**: The first day of the month, for example `2027-01-01`.
   - **End date**: The last day of the month, for example `2027-01-31`.
   - **Due date**: A date on or after the cycle end date.
3. Select **Create billing cycle**.
4. Confirm that the cycle appears under **Available cycles**.

Repeat this cycle-creation step for each month. Do not create overlapping monthly periods.

## Procedure 2: Generate the monthly invoices

These steps are completed by the **Treasurer**.

1. Open **Invoices** from the Finance section.
2. Under **Generate invoices**, select the required monthly billing cycle.
3. Under **Target flats**:
   - choose **All flats** for a complete society billing run; or
   - select one flat for an individual invoice.
4. Select **Generate invoices**.
5. Confirm the generation prompt.
6. Review **Billing run outcomes**:
   - **Created**: The invoice was generated successfully.
   - **Skipped**: An invoice already exists for that flat and cycle.
   - **Failed**: Read the displayed reason and correct the configuration before retrying.
7. Review the row in **Issued invoices**. Confirm the flat, cycle, issue date, due date, status, and
   total.
8. Select **Download PDF** when a printable invoice is required.

Safe retries do not create duplicate invoices for the same flat and cycle.

## Procedure 3: Add a one-time function or festive charge

Use this procedure when a society event must be billed once, for example a festival celebration,
clubhouse function contribution, or one-time cultural programme charge.

### Example: Festival contribution for January 2027

Assume the society has an existing maintenance rule for the period and a January billing cycle
from `2027-01-01` to `2027-01-31`.

The Society Administrator should:

1. Open **Charge rules**.
2. Enter:
   - **Rule name**: `Republic Day Celebration Contribution`.
   - **Category**: `Festival`.
   - **Calculation basis**: **Fixed amount**.
   - **Rate (INR)**: The approved contribution, for example `500`.
   - **Tax rate (%)**: The approved rate, normally `0` for this example.
   - **Specific flat**: **All flats**, unless the charge is for one selected flat.
   - **Effective from**: `2027-01-01`.
   - **Effective until**: `2027-01-31`.
3. Select **Create charge rule**.
4. Confirm that the January event rule is listed.

The Treasurer should then generate the groups as separate runs:

1. Open **Invoices**.
2. Select the `Maintenance - January 2027` billing cycle.
3. Enter `Maintenance` in **Invoice group**.
4. Choose **All flats** or the intended flat and select **Generate invoices**.
5. Keep the same January billing cycle, change **Invoice group** to `Festival`, and generate again.
6. Review every outcome in both runs.

The two runs create:

- one `Maintenance` invoice per selected flat containing recurring maintenance lines; and
- one `Festival` invoice per selected flat containing the one-time contribution line.

The event charge stops applying after its effective-until date and is therefore not included in
the February invoice, provided February falls outside the event rule's date range.

If the society intentionally wants maintenance and festival charges on one invoice, assign both
charge rules to the same invoice group, such as `Maintenance`. In that case only one invoice is
generated for the flat, cycle and group, while the festival rule still stops applying after its
effective-until date.

## One-time charge applied to one flat

If the approved one-time charge applies to only one flat:

1. Create the event rule with the same date coverage as the relevant cycle.
2. Select that flat under **Specific flat**.
3. Use a unique category that does not conflict with an existing society-wide rule.
4. Generate invoices:
   - either for all flats, in which case the selected flat receives the extra line; or
   - only for the selected flat, if that is the intended billing run.

If different flats have different one-time amounts, create a separate flat-specific rule for each
flat and use distinct categories where needed.

## Important calculation rules

- **Fixed amount**: Quantity is `1`; the invoice line amount equals the entered rate.
- **Rate per square foot**: Quantity is the flat's recorded area; the invoice line amount equals
  `flat area × rate`.
- **Tax**: Tax is calculated separately for each applicable charge line.
- Amounts are rounded to two decimals using half-up rounding.
- A society-wide and flat-specific rule with the same category are not both applied to the same
  flat. The flat-specific rule takes precedence for that category.

Use separate categories for charges that should all appear, such as `Maintenance`, `Festival`, and
`Clubhouse Event`.

## Common errors and corrective actions

### `No approved charge rules cover the cycle`

Check that:

- a charge rule exists for the society;
- **Effective from** is on or before the cycle start date;
- **Effective until** is blank or on or after the cycle end date;
- a flat-specific rule belongs to the intended flat;
- the billing cycle selected in **Invoices** is the intended cycle.

For a complete January cycle, a rule starting on `2027-01-15` will not be accepted even if it is
currently active.

### `The billing cycle name or period is already in use`

Use another non-overlapping date period and a unique cycle name. Do not recreate an existing
monthly cycle.

### `An overlapping effective rule exists for this category`

For the same society, category, and flat scope, the effective periods cannot overlap. Use a
different category for a separate charge, or set dates that do not overlap.

### `An invoice already exists` / `Skipped`

The same flat already has an invoice for that cycle. Do not retry to force a new invoice. Review
the existing invoice under **Issued invoices** instead.

## Monthly operating checklist

Before invoice generation:

- [ ] Confirm the recurring maintenance rule remains effective for the full month.
- [ ] Confirm flat areas are current when area-based billing is used.
- [ ] Confirm any one-time event rule has the correct category, amount, scope, and date range.
- [ ] Create one non-overlapping billing cycle for the month.
- [ ] Confirm the cycle start date, end date, and due date.

After invoice generation:

- [ ] Review every result as **Created**, **Skipped**, or **Failed**.
- [ ] Confirm the totals and PDF invoices for representative flats.
- [ ] Resolve failed outcomes before closing the billing run.
- [ ] Archive or export the required billing records according to the society's financial policy.

## Year change

No annual reset is required. The flat ledger, invoices, payments, balances, and advances continue
across calendar or financial years.

At a year boundary:

1. create the next month's billing cycle with dates in the new year;
2. keep the existing open-ended charge rule when the rate is unchanged; or
3. for a planned rate change, create the original rule with an ending date in advance, then create
   the new rule from the next cycle's start date.

Charge rules cannot be edited in the current screens. If an existing open-ended rule must be
changed, contact the system administrator for an approved data correction before generating the
next invoice. Do not create an overlapping rule with the same category and flat scope.

Do not change a historical rule to reinterpret invoices that were already issued.
