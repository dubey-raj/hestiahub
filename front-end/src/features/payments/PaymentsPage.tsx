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

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null
}

function valueString(item: Record<string, unknown>, key: string, fallback = ''): string {
  const value = item[key]
  return typeof value === 'string' ? value : typeof value === 'number' ? String(value) : fallback
}

function items(value: unknown): Record<string, unknown>[] {
  if (!isRecord(value) || !Array.isArray(value.items)) throw new Error('Invalid response.')
  return value.items.map((item) => {
    if (!isRecord(item)) throw new Error('Invalid response.')
    return item
  })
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
