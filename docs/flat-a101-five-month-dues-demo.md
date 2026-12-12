# Manual Customer Demo: Flat A-101 Five-Month Dues

## Purpose

Demonstrate how five unpaid monthly invoices remain separate and how a payment is allocated
to the oldest outstanding dues first.

## Scenario

- Flat: **A-101**
- Monthly maintenance: **INR 1,000**
- Last fully paid month: **December 2025**
- Pending months: **January to May 2026**
- Partial payment: **INR 2,500**
- Expected balance after partial payment: **INR 3,000**, including INR 50 unpaid April penalty

## Preparation

1. Sign in as a Society Administrator or Treasurer.
2. Create or select a demo society.
3. Confirm flat **A-101** exists.
4. Create a recurring Maintenance charge rule:
   - Name: `Monthly Maintenance Demo`
   - Category: `Maintenance`
   - Invoice group: `Maintenance`
   - Calculation basis: **Fixed amount**
   - Rate: `1000`
   - Tax: `0`
   - Applicability: **All flats**
   - Quantity source: **Fixed quantity**
   - Specific flat: **A-101**, or All flats if the other flats are not relevant
   - Effective from: `2025-12-01`
   - Effective until: blank
5. On **Invoices**, save the penalty policy:
   - Monthly penalty: `50`
   - Tax: `0`
   - Effective from: `2026-01-01`

## Create the Billing Cycles

Create the following cycles:

| Cycle | Start | End | Due date |
|---|---|---|---|
| Maintenance - December 2025 | 2025-12-01 | 2025-12-31 | 2026-01-05 |
| Maintenance - January 2026 | 2026-01-01 | 2026-01-31 | 2026-02-05 |
| Maintenance - February 2026 | 2026-02-01 | 2026-02-28 | 2026-03-05 |
| Maintenance - March 2026 | 2026-03-01 | 2026-03-31 | 2026-04-05 |
| Maintenance - April 2026 | 2026-04-01 | 2026-04-30 | 2026-05-05 |
| Maintenance - May 2026 | 2026-05-01 | 2026-05-31 | 2026-06-05 |

## Generate the Invoices

1. Open **Invoices**.
2. Select each cycle in order.
3. Select invoice group **Maintenance**.
4. Select flat **A-101**.
5. Select **Generate invoices**.
6. Confirm that each run reports `Created`.

Generating May does not copy January-April dues into the May invoice. Each invoice remains
INR 1,000 and retains its own due date and status.

## Record the December Payment

1. Open **Payments**.
2. Select flat **A-101**.
3. Enter:
   - Amount: `1000`
   - Payment date: `2025-12-05`
   - Mode: `BankTransfer`
   - Payer reference: `December settlement - demo`
4. Confirm the payment.

December should be settled. Leave January-May unpaid.

## Demonstrate the Outstanding Balance

Open **Payments**, select A-101, and check the balance:

```text
Original outstanding: INR 5,000.00
Penalty due: INR 500.00
Total payable: INR 5,500.00
Advance: INR 0.00
```

Open **Invoices** and filter by flat A-101. Confirm:

| Invoice | Total | Expected status |
|---|---:|---|
| January 2026 | 1,000 | Issued/unpaid |
| February 2026 | 1,000 | Issued/unpaid |
| March 2026 | 1,000 | Issued/unpaid |
| April 2026 | 1,000 | Issued/unpaid |
| May 2026 | 1,000 | Issued/unpaid |

## Record the Partial Payment

With the runtime penalty extension enabled, the flat first displays total payable:

```text
Original outstanding: INR 5,000.00
Penalty due:          INR   500.00
Total payable:        INR 5,500.00
```

Record a payment:

- Flat: **A-101**
- Amount: `2500`
- Payment date: `2026-05-20`
- Mode: `BankTransfer`
- Payer reference: `A101 partial collection - demo`

Expected result:

```text
New outstanding balance: INR 3,000.00
```

The system allocates by oldest invoice. Within each invoice it pays runtime penalty before the
original charge:

```text
January:  INR 200 penalty + INR 1,000 original = INR 1,200
February: INR 150 penalty + INR 1,000 original = INR 1,150
March:    INR 100 penalty + INR    50 original = INR   150
```

Expected remaining invoice balances:

| Invoice | Remaining |
|---|---:|
| January | 0 |
| February | 0 |
| March original | 950 |
| April original | 1,000 |
| April penalty | 50 |
| May original | 1,000 |
| **Total payable** | **3,000** |

## Demonstrate Final Settlement

Record another payment of INR 3,000 for A-101.

Expected balance:

```text
Outstanding: INR 0.00
Advance: INR 0.00
```

## Optional Advance Demonstration

After settlement, record INR 500 for A-101.

Expected balance:

```text
Outstanding: INR 0.00
Advance: INR 500.00
```

When a later invoice is generated for the flat, the available advance is automatically
applied to it under the oldest-due allocation policy.

## Penalty Limitation

Automatic penalty accrual is implemented as runtime projection. The policy formula is:

```text
Cumulative penalty = fixed monthly penalty × completed missed months
```

For a fixed penalty of INR 50:

For the January-May scenario as of May 20, 2026:

| Invoice | Completed missed months | Penalty |
|---|---:|---:|
| January | 4 | 200 |
| February | 3 | 150 |
| March | 2 | 100 |
| April | 1 | 50 |
| May | 0 | 0 |
| **Total** | | **500** |

The May invoice is in its due month and has zero completed missed months. On later monthly
anniversaries, add INR 50 for each still-unpaid invoice.

The UI shows projected penalty and its calculation date. The application never persists this
projected amount as an invoice line. It stores only the penalty actually settled by a payment.
Cancelling or replacing that payment reverses the settlement and recalculates the projection.

## Demo Talking Points

- Previous dues are retained on their original invoices.
- A new invoice does not duplicate or include previous invoice amounts.
- The flat balance aggregates all outstanding invoices.
- A payment settles the oldest dues first.
- Partial payment can split an invoice balance.
- Excess payment becomes an advance.
- Invoice and payment histories remain traceable and auditable.
- Runtime penalty and actual settlement are visible; only actual settled amounts are stored.
