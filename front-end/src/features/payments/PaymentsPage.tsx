import { useCallback, useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import {
  Alert,
  Button,
  MenuItem,
  Stack,
  TableBody,
  TableCell,
  TableHead,
  TableRow,
  TextField,
} from '@mui/material'
import { apiRequest, describeRequestError, useSession } from '../../auth/SessionProvider'
import FormActions from '../../components/ui/FormActions'
import PageState from '../../components/ui/PageState'
import ResponsiveTable from '../../components/ui/ResponsiveTable'
import SectionCard from '../../components/ui/SectionCard'

type Flat = { id: string; identifier: string }
type Balance = {
  flatId: string
  flatIdentifier: string
  originalOutstanding: string
  penaltyDue: string
  penaltyTaxDue: string
  outstanding: string
  advance: string
  currency: string
}
type Payment = {
  id: string
  flatId: string
  flatIdentifier: string
  paymentDate: string
  amount: string
  mode: string
  payerReference: string
  externalReference: string | null
  advanceAmount: string
  penaltySettled: string
  resultingBalance: string
  currency: string
}

type UpiReferenceLookup = {
  request: {
    requestId: string
    invoiceId: string
    flatId: string
    reference: string
    amount: string
    currency: string
    recipientVpa: string
    isCurrent: boolean
    createdAt: string
  }
  invoice: {
    id: string
    flatId: string
    status: string
    outstanding: string
    currency: string
  }
  flatBalance: {
    outstanding: string
    advance: string
    currency: string
  }
}

type UpiReconciliation = {
  paymentId: string
  invoiceId: string
  requestReference: string
  bankTransactionId: string
  amount: string
  invoiceOutstanding: string
  flatCreditCreated: string
  createdBy: string
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null
}

function valueString(item: Record<string, unknown>, key: string, fallback = ''): string {
  const value = item[key]
  return typeof value === 'string' ? value : typeof value === 'number' ? String(value) : fallback
}

function normalizeMoney(value: string): string | null {
  const match = /^(\d+)(?:\.(\d{1,2}))?$/.exec(value.trim())
  if (!match) return null
  return `${match[1]}.${(match[2] ?? '').padEnd(2, '0')}`
}

function items(value: unknown): Record<string, unknown>[] {
  if (!isRecord(value) || !Array.isArray(value.items)) throw new Error('Invalid response.')
  return value.items.map((item) => {
    if (!isRecord(item)) throw new Error('Invalid response.')
    return item
  })
}

function parseUpiReferenceLookup(value: unknown): UpiReferenceLookup {
  if (!isRecord(value) || !isRecord(value.request) ||
    !isRecord(value.invoice) || !isRecord(value.flatBalance) ||
    typeof value.request.isCurrent !== 'boolean')
    throw new Error('Invalid UPI reference response.')
  return {
    request: {
      requestId: valueString(value.request, 'requestId'),
      invoiceId: valueString(value.request, 'invoiceId'),
      flatId: valueString(value.request, 'flatId'),
      reference: valueString(value.request, 'reference'),
      amount: valueString(value.request, 'amount'),
      currency: valueString(value.request, 'currency'),
      recipientVpa: valueString(value.request, 'recipientVpa'),
      isCurrent: value.request.isCurrent,
      createdAt: valueString(value.request, 'createdAt'),
    },
    invoice: {
      id: valueString(value.invoice, 'id'),
      flatId: valueString(value.invoice, 'flatId'),
      status: valueString(value.invoice, 'status'),
      outstanding: valueString(value.invoice, 'outstanding'),
      currency: valueString(value.invoice, 'currency'),
    },
    flatBalance: {
      outstanding: valueString(value.flatBalance, 'outstanding'),
      advance: valueString(value.flatBalance, 'advance'),
      currency: valueString(value.flatBalance, 'currency'),
    },
  }
}

function parseUpiReconciliation(value: unknown): UpiReconciliation {
  if (!isRecord(value)) throw new Error('Invalid UPI reconciliation response.')
  const result = {
    paymentId: valueString(value, 'paymentId'),
    invoiceId: valueString(value, 'invoiceId'),
    requestReference: valueString(value, 'requestReference'),
    bankTransactionId: valueString(value, 'bankTransactionId'),
    amount: valueString(value, 'amount'),
    invoiceOutstanding: valueString(value, 'invoiceOutstanding'),
    flatCreditCreated: valueString(value, 'flatCreditCreated'),
    createdBy: valueString(value, 'createdBy'),
  }
  if (!result.paymentId || !result.invoiceId || !result.requestReference)
    throw new Error('Invalid UPI reconciliation response.')
  return result
}

async function requestJson(token: string, path: string, init: RequestInit = {}) {
  const response = await apiRequest(path, {
    ...init,
    headers: { Authorization: `Bearer ${token}`, ...init.headers },
  })
  return response.status === 204 ? null : response.json()
}

export default function PaymentsPage({
  societyId,
  canRecord = true,
}: {
  societyId: string
  canRecord?: boolean
}) {
  const { session } = useSession()
  const [flats, setFlats] = useState<Flat[]>([])
  const [payments, setPayments] = useState<Payment[]>([])
  const [balance, setBalance] = useState<Balance | null>(null)
  const [form, setForm] = useState({
    flatId: '',
    amount: '',
    paymentDate: new Date().toISOString().slice(0, 10),
    mode: 'Cash',
    payerReference: '',
    externalReference: '',
  })
  const [loading, setLoading] = useState(true)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [success, setSuccess] = useState<string | null>(null)
  const [attempt, setAttempt] = useState(0)
  const [upiReference, setUpiReference] = useState('')
  const [upiLookup, setUpiLookup] = useState<UpiReferenceLookup | null>(null)
  const [lookupBusy, setLookupBusy] = useState(false)
  const [reconciliationBusy, setReconciliationBusy] = useState(false)
  const [reconciliation, setReconciliation] = useState<UpiReconciliation | null>(null)
  const [statementEntry, setStatementEntry] = useState({
    bankTransactionId: '',
    statementDate: new Date().toISOString().slice(0, 10),
    amount: '',
  })

  const load = useCallback(async () => {
    if (!session) return
    setLoading(true)
    setError(null)
    try {
      const paymentsValue = await requestJson(
        session.accessToken, `/societies/${societyId}/payments?page=1&pageSize=100`,
      )
      setPayments(items(paymentsValue).map((item) => ({
        id: valueString(item, 'id'),
        flatId: valueString(item, 'flatId'),
        flatIdentifier: valueString(item, 'flatIdentifier'),
        paymentDate: valueString(item, 'date'),
        amount: valueString(item, 'amount'),
        mode: valueString(item, 'mode'),
        payerReference: valueString(item, 'payerReference'),
        externalReference: typeof item.externalReference === 'string' ? item.externalReference : null,
        advanceAmount: valueString(item, 'advance', '0.00'),
        penaltySettled: valueString(item, 'penaltySettled', '0.00'),
        resultingBalance: valueString(item, 'resultingBalance', '0.00'),
        currency: valueString(item, 'currency', 'INR'),
      })))
      if (canRecord) {
        const flatsValue = await requestJson(
          session.accessToken, `/societies/${societyId}/flats?page=1&pageSize=100`,
        )
        setFlats(items(flatsValue).map((item) => ({
          id: valueString(item, 'id'),
          identifier: valueString(item, 'identifier'),
        })))
        if (form.flatId) await loadBalance(form.flatId)
      } else {
        setFlats([])
        setBalance(null)
      }
    } catch (reason) {
      setError(describeRequestError(reason))
    } finally {
      setLoading(false)
    }
  // Balance loading is kept explicit to avoid reloading every payment field change.
  // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [session, societyId, attempt, canRecord])

  async function loadBalance(flatId: string) {
    if (!session || !flatId) {
      setBalance(null)
      return
    }
    const value = await requestJson(
      session.accessToken, `/societies/${societyId}/flats/${flatId}/balance`,
    )
    if (!isRecord(value)) throw new Error('Invalid balance response.')
    setBalance({
      flatId: valueString(value, 'flatId'),
      flatIdentifier: valueString(value, 'flatIdentifier'),
      outstanding: valueString(value, 'outstanding'),
      originalOutstanding: valueString(value, 'originalOutstanding', valueString(value, 'outstanding')),
      penaltyDue: valueString(value, 'penaltyDue', '0.00'),
      penaltyTaxDue: valueString(value, 'penaltyTaxDue', '0.00'),
      advance: valueString(value, 'advance'),
      currency: valueString(value, 'currency', 'INR'),
    })
  }

  useEffect(() => { void load() }, [load])

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!session) return
    if (!window.confirm(
      `Record INR ${form.amount} for the selected flat on ${form.paymentDate}? Financial records are append-only and corrections require a reasoned adjustment.`,
    )) return
    setBusy(true)
    setError(null)
    setSuccess(null)
    try {
      const value = await requestJson(session.accessToken, `/societies/${societyId}/payments`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          ...form,
          externalReference: form.externalReference || null,
          submissionIdentifier: crypto.randomUUID(),
        }),
      })
      if (!isRecord(value)) throw new Error('Invalid payment response.')
      setSuccess(`Payment recorded. New outstanding balance: INR ${valueString(value, 'resultingBalance')}.`)
      setForm((current) => ({
        ...current,
        amount: '',
        payerReference: '',
        externalReference: '',
      }))
      setAttempt((current) => current + 1)
    } catch (reason) {
      setError(describeRequestError(reason))
    } finally {
      setBusy(false)
    }
  }

  async function lookupUpiReference(reference = upiReference, preserveResult = false) {
    if (!session || !reference.trim()) return
    setLookupBusy(true)
    setError(null)
    if (!preserveResult) {
      setSuccess(null)
      setReconciliation(null)
    }
    try {
      const value = await requestJson(
        session.accessToken,
        `/societies/${societyId}/upi-payment-requests/${encodeURIComponent(reference.trim())}`,
      )
      setUpiLookup(parseUpiReferenceLookup(value))
      setUpiReference(reference.trim())
    } catch (reason) {
      setUpiLookup(null)
      setError(describeRequestError(reason))
    } finally {
      setLookupBusy(false)
    }
  }

  async function reconcileUpiPayment(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!session || !upiLookup) return
    const amount = normalizeMoney(statementEntry.amount)
    if (!amount || Number(amount) <= 0) {
      setError('Enter a positive verified amount with no more than two decimal places.')
      return
    }
    if (!window.confirm(
      `Confirm the verified bank statement entry of INR ${statementEntry.amount} ` +
      `for ${upiLookup.request.reference}, transaction ${statementEntry.bankTransactionId}, ` +
      `dated ${statementEntry.statementDate}?`,
    )) return
    setReconciliationBusy(true)
    setError(null)
    setSuccess(null)
    try {
      const value = await requestJson(
        session.accessToken, `/societies/${societyId}/payment-reconciliations`,
        {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({
            requestReference: upiLookup.request.reference,
            bankTransactionId: statementEntry.bankTransactionId,
            statementDate: statementEntry.statementDate,
            amount,
          }),
        },
      )
      const result = parseUpiReconciliation(value)
      setReconciliation(result)
      setSuccess(
        `UPI payment recorded. Invoice outstanding: INR ${result.invoiceOutstanding}; ` +
        `flat credit created: INR ${result.flatCreditCreated}.`,
      )
      setStatementEntry((current) => ({ ...current, bankTransactionId: '', amount: '' }))
      setAttempt((current) => current + 1)
      await loadBalance(upiLookup.request.flatId)
      await lookupUpiReference(upiLookup.request.reference, true)
    } catch (reason) {
      setError(describeRequestError(reason))
    } finally {
      setReconciliationBusy(false)
    }
  }

  async function download(payment: Payment) {
    if (!session) return
    setError(null)
    try {
      const response = await apiRequest(
        `/societies/${societyId}/payments/${payment.id}/receipt`,
        { headers: { Authorization: `Bearer ${session.accessToken}` } },
      )
      const blob = await response.blob()
      const url = URL.createObjectURL(blob)
      const link = document.createElement('a')
      link.href = url
      link.download = `receipt-${payment.flatIdentifier}-${payment.id}.pdf`
      link.click()
      URL.revokeObjectURL(url)
    } catch (reason) {
      setError(describeRequestError(reason))
    }
  }

  return (
    <Stack spacing={3}>
      {error && <PageState kind="error" message={error} />}
      {success && <PageState kind="success" message={success} />}
      {canRecord && <SectionCard
        title="Reconcile a UPI statement entry"
        description="Look up the invoice reference, verify the bank statement, and record each transfer with its unique bank transaction ID."
      >
        <Stack spacing={2.5}>
          <Stack component="form" direction={{ xs: 'column', sm: 'row' }} spacing={2}
            onSubmit={(event) => {
              event.preventDefault()
              void lookupUpiReference()
            }}>
            <TextField label="UPI request reference" required fullWidth
              value={upiReference}
              onChange={(event) => setUpiReference(event.target.value)} />
            <Button type="submit" variant="outlined" disabled={lookupBusy}>
              {lookupBusy ? 'Looking up...' : 'Look up reference'}
            </Button>
          </Stack>
          {upiLookup && (
            <>
              <Alert severity={upiLookup.request.isCurrent ? 'info' : 'warning'}>
                {upiLookup.request.isCurrent ? 'Current' : 'Superseded'} request{' '}
                {upiLookup.request.reference}: {upiLookup.request.currency}{' '}
                {upiLookup.request.amount} to {upiLookup.request.recipientVpa}.
                {' '}Invoice {upiLookup.invoice.id} is {upiLookup.invoice.status} with current
                {' '}outstanding {upiLookup.invoice.currency} {upiLookup.invoice.outstanding}.
                {' '}Flat balance: {upiLookup.flatBalance.currency}{' '}
                {upiLookup.flatBalance.outstanding}; available credit:{' '}
                {upiLookup.flatBalance.currency} {upiLookup.flatBalance.advance}.
              </Alert>
              <Stack component="form" spacing={2.5} onSubmit={reconcileUpiPayment}
                className="setup-form">
                <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
                  <TextField label="Bank transaction ID" required fullWidth
                    inputProps={{ maxLength: 200 }}
                    value={statementEntry.bankTransactionId}
                    onChange={(event) => setStatementEntry({
                      ...statementEntry, bankTransactionId: event.target.value,
                    })} />
                  <TextField label="Statement date" type="date" required fullWidth
                    InputLabelProps={{ shrink: true }}
                    value={statementEntry.statementDate}
                    onChange={(event) => setStatementEntry({
                      ...statementEntry, statementDate: event.target.value,
                    })} />
                  <TextField label="Verified amount (INR)" type="number" required fullWidth
                    inputProps={{ min: 0.01, step: '0.01' }}
                    value={statementEntry.amount}
                    onChange={(event) => setStatementEntry({
                      ...statementEntry, amount: event.target.value,
                    })} />
                </Stack>
                <FormActions>
                  <Button type="submit" variant="contained"
                    disabled={reconciliationBusy || !statementEntry.bankTransactionId.trim()}>
                    {reconciliationBusy ? 'Recording...' : 'Confirm and record transfer'}
                  </Button>
                </FormActions>
              </Stack>
            </>
          )}
          {reconciliation && (
            <Alert severity="success">
              Payment {reconciliation.paymentId} recorded for {reconciliation.requestReference}.
              {' '}Bank transaction {reconciliation.bankTransactionId}; current invoice balance
              {' '}INR {reconciliation.invoiceOutstanding}; flat credit created
              {' '}INR {reconciliation.flatCreditCreated}.
            </Alert>
          )}
        </Stack>
      </SectionCard>}
      {canRecord && <SectionCard
        title="Record a payment"
        description={
          <>
            Payments are allocated to oldest dues first. Excess remains as a flat advance, and
            retries use a unique submission identifier. Runtime penalty is settled before original
            invoice charges; corrections reverse its original settlement atomically.
          </>
        }
      >
        <Stack component="form" spacing={2.5} onSubmit={submit} className="setup-form">
          <TextField select label="Flat" required value={form.flatId}
            onChange={async (event) => {
              const flatId = event.target.value
              setForm({ ...form, flatId })
              try {
                await loadBalance(flatId)
              } catch (reason) {
                setError(describeRequestError(reason))
              }
            }}>
            {flats.map((flat) => <MenuItem key={flat.id} value={flat.id}>{flat.identifier}</MenuItem>)}
          </TextField>
          {balance && <Alert severity="info">
            {balance.flatIdentifier}: original outstanding {balance.currency} {balance.originalOutstanding};
            runtime penalty {balance.currency} {balance.penaltyDue}
            {balance.penaltyTaxDue !== '0.00' ? ` plus tax ${balance.currency} ${balance.penaltyTaxDue}` : ''};
            total payable {balance.currency} {balance.outstanding}; advance {balance.currency} {balance.advance}
          </Alert>}
          <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
            <TextField label="Amount (INR)" type="number" required fullWidth
              inputProps={{ min: 0.01, step: '0.01' }} value={form.amount}
              onChange={(event) => setForm({ ...form, amount: event.target.value })} />
            <TextField label="Payment date" type="date" required fullWidth
              InputLabelProps={{ shrink: true }} value={form.paymentDate}
              onChange={(event) => setForm({ ...form, paymentDate: event.target.value })} />
            <TextField select label="Mode" required fullWidth value={form.mode}
              onChange={(event) => setForm({ ...form, mode: event.target.value })}>
              {['Cash', 'Cheque', 'BankTransfer', 'Card', 'Other'].map((mode) =>
                <MenuItem key={mode} value={mode}>{mode}</MenuItem>)}
            </TextField>
          </Stack>
          <TextField label="Payer reference" required value={form.payerReference}
            helperText="Name or reference recorded with the collection."
            onChange={(event) => setForm({ ...form, payerReference: event.target.value })} />
          <TextField label="External reference (optional)" value={form.externalReference}
            helperText="Cheque, bank transaction, or other reference."
            onChange={(event) => setForm({ ...form, externalReference: event.target.value })} />
          <FormActions>
            <Button type="submit" variant="contained" disabled={busy || !form.flatId}>
              {busy ? 'Recording...' : 'Record payment'}
            </Button>
          </FormActions>
        </Stack>
      </SectionCard>}
      {!canRecord && (
        <Alert severity="info">
          Payment history and receipts below contain only records permitted for your linked flats.
        </Alert>
      )}
      <SectionCard title="Payment history">
        {loading ? <PageState kind="loading" message="Loading payment history..." />
          : !payments.length ? <PageState kind="empty" message="No payments recorded." />
            : <ResponsiveTable label="Payment history"><TableHead><TableRow>
              <TableCell>Flat</TableCell><TableCell>Date</TableCell><TableCell>Payer</TableCell>
              <TableCell>Mode</TableCell><TableCell align="right">Amount</TableCell>
              <TableCell align="right">Penalty settled</TableCell>
              <TableCell align="right">Advance</TableCell><TableCell aria-label="Actions" />
            </TableRow></TableHead><TableBody>
              {payments.map((payment) => <TableRow key={payment.id}>
                <TableCell>{payment.flatIdentifier}</TableCell>
                <TableCell>{payment.paymentDate}</TableCell>
                <TableCell>{payment.payerReference}</TableCell>
                <TableCell>{payment.mode}</TableCell>
                <TableCell align="right">{payment.currency} {payment.amount}</TableCell>
                <TableCell align="right">{payment.currency} {payment.penaltySettled}</TableCell>
                <TableCell align="right">{payment.currency} {payment.advanceAmount}</TableCell>
                <TableCell align="right">
                  <Stack direction="row" spacing={1} justifyContent="flex-end">
                    <Button size="small" onClick={() => void download(payment)}>Receipt</Button>
                  </Stack>
                </TableCell>
              </TableRow>)}
            </TableBody></ResponsiveTable>}
      </SectionCard>
    </Stack>
  )
}
