import { useCallback, useEffect, useMemo, useState } from 'react'
import type { FormEvent } from 'react'
import {
  Alert,
  Box,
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

type ChargeRule = {
  id: string
  name: string
  category: string
  basis: string
  rate: string
  taxRate: string
  effectiveFrom: string
  effectiveUntil: string | null
  flatId: string | null
  invoiceGroup: string
  applicability: string
  quantitySource: string
}

type BillingCycle = {
  id: string
  name: string
  startDate: string
  endDate: string
  dueDate: string
}

type Flat = { id: string; identifier: string; area: string }

type Invoice = {
  id: string
  flatId: string
  flatIdentifier: string
  cycleId: string
  cycleName: string
  issueDate: string
  dueDate: string
  status: string
  total: string
  originalOutstanding: string
  penaltyDue: string
  totalPayable: string
  currency: string
  invoiceGroup: string
  penalty: {
    monthlyAmount: string
    missedMonths: number
    accrued: string
    settled: string
    due: string
    tax: string
    asOfDate: string
  }
}

type PenaltyPolicy = {
  monthlyAmount: string
  taxRate: string
  effectiveFrom: string
  effectiveUntil: string | null
}

type InvoiceResult = {
  flatId: string
  flatIdentifier: string
  status: string
  reason: string | null
  invoiceId: string | null
}

type UpiPaymentRequest = {
  requestId: string
  invoiceId: string
  reference: string
  amount: string
  currency: string
  recipientVpa: string
  upiUri: string
  qrCodeSvg: string
}

type UpiPaymentAvailability = {
  available: boolean
  reason: string | null
  request: UpiPaymentRequest | null
}

type Collection<T> = { items: T[]; page: number; pageSize: number; total: number }

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null
}

function stringValue(item: Record<string, unknown>, key: string, fallback = ''): string {
  const value = item[key]
  return typeof value === 'string' ? value : typeof value === 'number' ? String(value) : fallback
}

function currencySymbol(currency: string): string {
  return currency.toUpperCase() === 'INR' ? '₹' : currency
}

function parseUpiPaymentAvailability(value: unknown): UpiPaymentAvailability {
  if (!isRecord(value) || typeof value.available !== 'boolean')
    throw new Error('Invalid UPI payment response.')
  if (!value.available) {
    if (typeof value.reason !== 'string') throw new Error('Invalid UPI payment response.')
    return { available: false, reason: value.reason, request: null }
  }
  if (!isRecord(value.request)) throw new Error('Invalid UPI payment response.')
  const request = {
    requestId: stringValue(value.request, 'requestId'),
    invoiceId: stringValue(value.request, 'invoiceId'),
    reference: stringValue(value.request, 'reference'),
    amount: stringValue(value.request, 'amount'),
    currency: stringValue(value.request, 'currency'),
    recipientVpa: stringValue(value.request, 'recipientVpa'),
    upiUri: stringValue(value.request, 'upiUri'),
    qrCodeSvg: stringValue(value.request, 'qrCodeSvg'),
  }
  if (!request.requestId || !request.invoiceId || !request.reference ||
    !request.amount || request.currency.toUpperCase() !== 'INR' ||
    !request.recipientVpa || !request.upiUri.startsWith('upi://pay?') ||
    !request.qrCodeSvg.trimStart().startsWith('<svg'))
    throw new Error('Invalid UPI payment response.')
  return { available: true, reason: null, request }
}

function isInvoicePayable(invoice: Invoice): boolean {
  return invoice.currency.toUpperCase() === 'INR' &&
    Number(invoice.totalPayable) > 0 &&
    !['paid', 'cancelled'].includes(invoice.status.toLowerCase())
}

function collection<T>(
  value: unknown,
  parse: (item: Record<string, unknown>) => T,
): Collection<T> {
  if (!isRecord(value) || !Array.isArray(value.items)) throw new Error('Invalid response.')
  return {
    items: value.items.map((item) => {
      if (!isRecord(item)) throw new Error('Invalid response.')
      return parse(item)
    }),
    page: typeof value.page === 'number' ? value.page : 1,
    pageSize: typeof value.pageSize === 'number' ? value.pageSize : value.items.length || 20,
    total: typeof value.total === 'number' ? value.total : value.items.length,
  }
}

async function requestJson(token: string, path: string, init: RequestInit = {}) {
  const response = await apiRequest(path, {
    ...init,
    headers: { Authorization: `Bearer ${token}`, ...init.headers },
  })
  return response.status === 204 ? null : response.json()
}

function Feedback({ error, success }: { error: string | null; success: string | null }) {
  return (
    <>
      {error && <PageState kind="error" message={error} />}
      {success && <PageState kind="success" message={success} />}
    </>
  )
}

function ChargeRulesPanel({ societyId }: { societyId: string }) {
  const { session } = useSession()
  const [items, setItems] = useState<ChargeRule[]>([])
  const [flats, setFlats] = useState<Flat[]>([])
  const [penaltyPolicy, setPenaltyPolicy] = useState<PenaltyPolicy | null>(null)
  const [penaltyForm, setPenaltyForm] = useState({
    monthlyAmount: '', taxRate: '0', effectiveFrom: '',
  })
  const [loading, setLoading] = useState(true)
  const [busy, setBusy] = useState(false)
  const [savingPolicy, setSavingPolicy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [success, setSuccess] = useState<string | null>(null)
  const [attempt, setAttempt] = useState(0)
  const [form, setForm] = useState({
    name: '', category: 'Maintenance', basis: 'Area', rate: '', taxRate: '0',
    effectiveFrom: '', effectiveUntil: '', flatId: '',
    invoiceGroup: 'Maintenance', applicability: 'All', quantitySource: 'FlatArea',
  })

  const load = useCallback(async () => {
    if (!session) return
    setLoading(true)
    setError(null)
    try {
      const [rulesValue, flatsValue, policyValue] = await Promise.all([
        requestJson(session.accessToken, `/societies/${societyId}/charge-rules?page=1&pageSize=100`),
        requestJson(session.accessToken, `/societies/${societyId}/flats?page=1&pageSize=100`),
        requestJson(session.accessToken, `/societies/${societyId}/penalty-policy`).catch(() => null),
      ])
      setItems(collection(rulesValue, (item) => ({
        id: stringValue(item, 'id'),
        name: stringValue(item, 'name'),
        category: stringValue(item, 'category'),
        basis: stringValue(item, 'basis'),
        rate: stringValue(item, 'rate'),
        taxRate: stringValue(item, 'taxRate'),
        effectiveFrom: stringValue(item, 'effectiveFrom'),
        effectiveUntil: typeof item.effectiveUntil === 'string' ? item.effectiveUntil : null,
        flatId: typeof item.flatId === 'string' ? item.flatId : null,
        invoiceGroup: stringValue(item, 'invoiceGroup', 'Maintenance'),
        applicability: stringValue(item, 'applicability', 'All'),
        quantitySource: stringValue(item, 'quantitySource', 'FlatArea'),
      })).items)
      setFlats(collection(flatsValue, (item) => ({
        id: stringValue(item, 'id'),
        identifier: stringValue(item, 'identifier'),
        area: stringValue(item, 'area'),
      })).items)
      if (isRecord(policyValue)) {
        const policy = {
          monthlyAmount: stringValue(policyValue, 'monthlyAmount'),
          taxRate: stringValue(policyValue, 'taxRate'),
          effectiveFrom: stringValue(policyValue, 'effectiveFrom'),
          effectiveUntil: typeof policyValue.effectiveUntil === 'string'
            ? policyValue.effectiveUntil : null,
        }
        setPenaltyPolicy(policy)
        setPenaltyForm({
          monthlyAmount: policy.monthlyAmount,
          taxRate: policy.taxRate,
          effectiveFrom: policy.effectiveFrom,
        })
      } else {
        setPenaltyPolicy(null)
      }
    } catch (reason) {
      setError(describeRequestError(reason))
    } finally {
      setLoading(false)
    }
  }, [session, societyId])

  useEffect(() => { void load() }, [load, attempt])

  async function savePenaltyPolicy(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!session) return
    setSavingPolicy(true)
    setError(null)
    setSuccess(null)
    try {
      const value = await requestJson(session.accessToken, `/societies/${societyId}/penalty-policy`, {
        method: 'PUT',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          monthlyAmount: Number(penaltyForm.monthlyAmount),
          taxRate: Number(penaltyForm.taxRate),
          effectiveFrom: penaltyForm.effectiveFrom,
          submissionIdentifier: crypto.randomUUID(),
        }),
      })
      if (!isRecord(value)) throw new Error('Invalid penalty policy response.')
      setPenaltyPolicy({
        monthlyAmount: stringValue(value, 'monthlyAmount'),
        taxRate: stringValue(value, 'taxRate'),
        effectiveFrom: stringValue(value, 'effectiveFrom'),
        effectiveUntil: typeof value.effectiveUntil === 'string' ? value.effectiveUntil : null,
      })
      setSuccess('Penalty policy saved. Existing invoices are recalculated at runtime.')
      setAttempt((current) => current + 1)
    } catch (reason) {
      setError(describeRequestError(reason))
    } finally {
      setSavingPolicy(false)
    }
  }

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!session) return
    setBusy(true)
    setError(null)
    setSuccess(null)
    try {
      await requestJson(session.accessToken, `/societies/${societyId}/charge-rules`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          ...form,
          effectiveUntil: form.effectiveUntil || null,
          flatId: form.flatId || null,
        }),
      })
      setForm({
        name: '', category: 'Maintenance', basis: 'Area', rate: '', taxRate: '0',
        effectiveFrom: '', effectiveUntil: '', flatId: '',
        invoiceGroup: 'Maintenance', applicability: 'All', quantitySource: 'FlatArea',
      })
      setSuccess('Charge rule created.')
      setAttempt((value) => value + 1)
    } catch (reason) {
      setError(describeRequestError(reason))
    } finally {
      setBusy(false)
    }
  }

  return (
    <Stack spacing={3}>
      <SectionCard
        title="Monthly penalty policy"
        description="Penalty is calculated as fixed monthly amount multiplied by completed missed months. It is not stored on the invoice."
      >
        <Feedback error={error} success={success} />
        <Stack component="form" spacing={2.5} onSubmit={savePenaltyPolicy} className="setup-form">
          {penaltyPolicy && (
            <Alert severity="info">
              Current: ₹ {penaltyPolicy.monthlyAmount} per missed month, tax
              {' '}{penaltyPolicy.taxRate}%, effective {penaltyPolicy.effectiveFrom}
              {penaltyPolicy.effectiveUntil ? ` to ${penaltyPolicy.effectiveUntil}` : ' onward'}.
            </Alert>
          )}
          <Stack direction={{ xs: 'column', md: 'row' }} spacing={2}>
            <TextField label="Monthly penalty (₹)" type="number" required
              inputProps={{ min: 0, step: '0.01' }} value={penaltyForm.monthlyAmount}
              onChange={(event) => setPenaltyForm({ ...penaltyForm, monthlyAmount: event.target.value })} />
            <TextField label="Penalty tax (%)" type="number" required
              inputProps={{ min: 0, max: 100, step: '0.0001' }} value={penaltyForm.taxRate}
              onChange={(event) => setPenaltyForm({ ...penaltyForm, taxRate: event.target.value })} />
            <TextField label="Effective from" type="date" required
              InputLabelProps={{ shrink: true }} value={penaltyForm.effectiveFrom}
              onChange={(event) => setPenaltyForm({ ...penaltyForm, effectiveFrom: event.target.value })} />
          </Stack>
          <FormActions>
            <Button type="submit" variant="contained" disabled={savingPolicy}>
              {savingPolicy ? 'Saving...' : 'Save penalty policy'}
            </Button>
          </FormActions>
        </Stack>
      </SectionCard>
      <SectionCard
        title="Approved charge rules"
        description={
          <>
            Fixed and per-square-foot rates are rounded half up to two decimals. Society tax is
            applied separately to each charge.
          </>
        }
      >
        <Feedback error={error} success={success} />
        <Stack component="form" spacing={2.5} onSubmit={submit} className="setup-form">
          <Box className="setup-form-grid">
            <TextField label="Rule name" required value={form.name}
              onChange={(event) => setForm({ ...form, name: event.target.value })} />
            <TextField label="Category" required value={form.category}
              onChange={(event) => setForm({ ...form, category: event.target.value })} />
            <TextField label="Invoice group" required value={form.invoiceGroup}
              helperText="Examples: Maintenance or Festival"
              onChange={(event) => setForm({ ...form, invoiceGroup: event.target.value })} />
            <TextField select label="Applicability" required value={form.applicability}
              onChange={(event) => setForm({ ...form, applicability: event.target.value })}>
              <MenuItem value="All">All flats</MenuItem>
              <MenuItem value="OwnerOccupied">Owner occupied</MenuItem>
              <MenuItem value="TenantOccupied">Tenant occupied</MenuItem>
              <MenuItem value="Vacant">Vacant</MenuItem>
              <MenuItem value="SharedParking">Flats using shared parking</MenuItem>
            </TextField>
            <TextField select label="Quantity source" required value={form.quantitySource}
              onChange={(event) => setForm({ ...form, quantitySource: event.target.value })}>
              <MenuItem value="Fixed">Fixed quantity</MenuItem>
              <MenuItem value="FlatArea">Flat area</MenuItem>
              <MenuItem value="ParkingAllocation">Parking allocation</MenuItem>
              <MenuItem value="ResidentCount">Resident count</MenuItem>
            </TextField>
            <TextField select label="Calculation basis" required value={form.basis}
              onChange={(event) => setForm({ ...form, basis: event.target.value })}>
              <MenuItem value="Fixed">Fixed amount</MenuItem>
              <MenuItem value="Area">Rate per square foot</MenuItem>
            </TextField>
            <TextField label="Rate (₹)" type="number" inputProps={{ min: 0.01, step: '0.01' }}
              required value={form.rate}
              onChange={(event) => setForm({ ...form, rate: event.target.value })} />
            <TextField label="Tax rate (%)" type="number" inputProps={{ min: 0, step: '0.01' }}
              required value={form.taxRate}
              onChange={(event) => setForm({ ...form, taxRate: event.target.value })} />
            <TextField select label="Specific flat (optional)" value={form.flatId}
              onChange={(event) => setForm({ ...form, flatId: event.target.value })}>
              <MenuItem value="">All flats</MenuItem>
              {flats.map((flat) => <MenuItem key={flat.id} value={flat.id}>{flat.identifier}</MenuItem>)}
            </TextField>
            <TextField label="Effective from" type="date" required value={form.effectiveFrom}
              InputLabelProps={{ shrink: true }}
              onChange={(event) => setForm({ ...form, effectiveFrom: event.target.value })} />
            <TextField label="Effective until (optional)" type="date" value={form.effectiveUntil}
              InputLabelProps={{ shrink: true }}
              onChange={(event) => setForm({ ...form, effectiveUntil: event.target.value })} />
          </Box>
          <FormActions>
            <Button type="submit" variant="contained" disabled={busy}>
              {busy ? 'Saving...' : 'Create charge rule'}
            </Button>
          </FormActions>
        </Stack>
      </SectionCard>
      <SectionCard title="Configured rules">
        {loading ? <PageState kind="loading" message="Loading charge rules..." />
          : !items.length ? <PageState kind="empty" message="No charge rules configured." />
            : <ResponsiveTable label="Charge rules"><TableHead><TableRow>
              <TableCell>Name</TableCell><TableCell>Basis</TableCell><TableCell>Rate</TableCell>
              <TableCell>Tax</TableCell><TableCell>Invoice group</TableCell>
              <TableCell>Applicability</TableCell><TableCell>Quantity</TableCell>
              <TableCell>Effective period</TableCell>
            </TableRow></TableHead><TableBody>
              {items.map((item) => <TableRow key={item.id}>
                <TableCell>{item.name} · {item.category}</TableCell>
                <TableCell>{item.basis}</TableCell><TableCell>₹ {item.rate}</TableCell>
                <TableCell>{item.taxRate}%</TableCell>
                <TableCell>{item.invoiceGroup}</TableCell>
                <TableCell>{item.applicability}</TableCell>
                <TableCell>{item.quantitySource}</TableCell>
                <TableCell>{item.effectiveFrom} to {item.effectiveUntil ?? 'open-ended'}</TableCell>
              </TableRow>)}
            </TableBody></ResponsiveTable>}
      </SectionCard>
    </Stack>
  )
}

function CyclesPanel({ societyId }: { societyId: string }) {
  const { session } = useSession()
  const [items, setItems] = useState<BillingCycle[]>([])
  const [form, setForm] = useState({ name: '', startDate: '', endDate: '', dueDate: '' })
  const [loading, setLoading] = useState(true)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [success, setSuccess] = useState<string | null>(null)
  const [attempt, setAttempt] = useState(0)

  const load = useCallback(() => {
    if (!session) return
    setLoading(true)
    requestJson(session.accessToken, `/societies/${societyId}/billing-cycles?page=1&pageSize=100`)
      .then((value) => collection(value, (item) => ({
        id: stringValue(item, 'id'), name: stringValue(item, 'name'),
        startDate: stringValue(item, 'startDate'), endDate: stringValue(item, 'endDate'),
        dueDate: stringValue(item, 'dueDate'),
      })))
      .then((value) => setItems(value.items))
      .catch((reason: unknown) => setError(describeRequestError(reason)))
      .finally(() => setLoading(false))
  }, [session, societyId])

  useEffect(load, [load, attempt])

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!session) return
    setBusy(true)
    setError(null)
    setSuccess(null)
    try {
      await requestJson(session.accessToken, `/societies/${societyId}/billing-cycles`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(form),
      })
      setForm({ name: '', startDate: '', endDate: '', dueDate: '' })
      setSuccess('Billing cycle created.')
      setAttempt((value) => value + 1)
    } catch (reason) {
      setError(describeRequestError(reason))
    } finally {
      setBusy(false)
    }
  }

  return (
    <Stack spacing={3}>
      <SectionCard
        title="Billing cycles"
        description="Each cycle is unique by society and date period."
      >
        <Feedback error={error} success={success} />
        <Stack component="form" spacing={2.5} onSubmit={submit} className="setup-form">
          <Box className="setup-form-grid">
            <TextField label="Cycle name" required value={form.name}
              onChange={(event) => setForm({ ...form, name: event.target.value })} />
            <TextField label="Start date" type="date" required value={form.startDate}
              InputLabelProps={{ shrink: true }}
              onChange={(event) => setForm({ ...form, startDate: event.target.value })} />
            <TextField label="End date" type="date" required value={form.endDate}
              InputLabelProps={{ shrink: true }}
              onChange={(event) => setForm({ ...form, endDate: event.target.value })} />
            <TextField label="Due date" type="date" required value={form.dueDate}
              InputLabelProps={{ shrink: true }}
              onChange={(event) => setForm({ ...form, dueDate: event.target.value })} />
          </Box>
          <FormActions>
            <Button type="submit" variant="contained" disabled={busy}>
              {busy ? 'Saving...' : 'Create billing cycle'}
            </Button>
          </FormActions>
        </Stack>
      </SectionCard>
      <SectionCard title="Available cycles">
        {loading ? <PageState kind="loading" message="Loading billing cycles..." />
          : !items.length ? <PageState kind="empty" message="No billing cycles." />
            : <ResponsiveTable label="Available billing cycles" minWidth={640}>
              <TableHead><TableRow>
                <TableCell>Name</TableCell><TableCell>Period</TableCell>
                <TableCell>Due</TableCell><TableCell>Cycle ID</TableCell>
              </TableRow></TableHead>
              <TableBody>{items.map((item) => (
                <TableRow key={item.id}>
                  <TableCell>{item.name}</TableCell>
                  <TableCell>{item.startDate} to {item.endDate}</TableCell>
                  <TableCell>{item.dueDate}</TableCell>
                  <TableCell>{item.id}</TableCell>
                </TableRow>
              ))}</TableBody>
            </ResponsiveTable>}
      </SectionCard>
    </Stack>
  )
}

function InvoicePanel({ societyId, canGenerate }: { societyId: string; canGenerate: boolean }) {
  const { session } = useSession()
  const [cycles, setCycles] = useState<BillingCycle[]>([])
  const [flats, setFlats] = useState<Flat[]>([])
  const [invoices, setInvoices] = useState<Invoice[]>([])
  const [invoiceGroups, setInvoiceGroups] = useState<string[]>([])
  const [invoiceFilterGroups, setInvoiceFilterGroups] = useState<string[]>([])
  const [cycleId, setCycleId] = useState('')
  const [invoiceGroup, setInvoiceGroup] = useState('Maintenance')
  const [flatIds, setFlatIds] = useState('')
  const [loading, setLoading] = useState(true)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [success, setSuccess] = useState<string | null>(null)
  const [results, setResults] = useState<InvoiceResult[]>([])
  const [paymentRequests, setPaymentRequests] =
    useState<Record<string, UpiPaymentAvailability>>({})
  const [paymentBusyId, setPaymentBusyId] = useState<string | null>(null)
  const [attempt, setAttempt] = useState(0)
  const [filterGroup, setFilterGroup] = useState('')
  const [filterMonth, setFilterMonth] = useState('')
  const [filterFlatId, setFilterFlatId] = useState('')
  const [inlineFilters, setInlineFilters] = useState({
    flat: '', cycle: '', issued: '', group: '', due: '', status: '', total: '',
  })
  const [clientPage, setClientPage] = useState(1)
  const clientPageSize = 25

  const load = useCallback(async () => {
    if (!session) return
    setLoading(true)
    setError(null)
    try {
      const invoiceQuery = new URLSearchParams({ page: '1', pageSize: '100' })
      if (filterGroup) invoiceQuery.set('invoiceGroup', filterGroup)
      if (filterFlatId) invoiceQuery.set('flatId', filterFlatId)
      if (filterMonth) {
        const [year, month] = filterMonth.split('-')
        if (year && month) {
          invoiceQuery.set('issueYear', year)
          invoiceQuery.set('issueMonth', month)
        }
      }
      const loadedInvoices: Invoice[] = []
      let invoicePage = 1
      while (true) {
        invoiceQuery.set('page', String(invoicePage))
        const invoicesValue = await requestJson(
          session.accessToken, `/societies/${societyId}/invoices?${invoiceQuery.toString()}`,
        )
        const invoicePageResult = collection(invoicesValue, (item) => ({
          id: stringValue(item, 'id'), flatId: stringValue(item, 'flatId'),
          flatIdentifier: stringValue(item, 'flatIdentifier'), cycleId: stringValue(item, 'cycleId'),
          cycleName: stringValue(item, 'cycleName'), issueDate: stringValue(item, 'issueDate'),
          dueDate: stringValue(item, 'dueDate'), status: stringValue(item, 'status'),
          total: stringValue(item, 'total'), originalOutstanding:
            stringValue(item, 'originalOutstanding', stringValue(item, 'total')),
          penaltyDue: stringValue(item, 'penaltyDue', '0.00'),
          totalPayable: stringValue(item, 'totalPayable', stringValue(item, 'total')),
          currency: stringValue(item, 'currency', 'INR'),
          invoiceGroup: stringValue(item, 'invoiceGroup', 'Maintenance'),
          penalty: isRecord(item.penalty) ? {
            monthlyAmount: stringValue(item.penalty, 'monthlyAmount', '0.00'),
            missedMonths: typeof item.penalty.missedMonths === 'number' ? item.penalty.missedMonths : 0,
            accrued: stringValue(item.penalty, 'accrued', '0.00'),
            settled: stringValue(item.penalty, 'settled', '0.00'),
            due: stringValue(item.penalty, 'due', '0.00'),
            tax: stringValue(item.penalty, 'tax', '0.00'),
            asOfDate: stringValue(item.penalty, 'asOfDate'),
          } : {
            monthlyAmount: '0.00', missedMonths: 0, accrued: '0.00', settled: '0.00',
            due: '0.00', tax: '0.00', asOfDate: '',
          },
        }))
        loadedInvoices.push(...invoicePageResult.items)
        if (invoicePage * invoicePageResult.pageSize >= invoicePageResult.total) break
        invoicePage += 1
      }
      setInvoices(loadedInvoices)
      setPaymentRequests({})
      setInvoiceFilterGroups((current) =>
        [...new Set([...current, ...loadedInvoices.map((item) => item.invoiceGroup)])]
          .sort((left, right) => left.localeCompare(right, undefined, { sensitivity: 'base' })))
      if (canGenerate) {
        const [cyclesValue, flatsValue, rulesValue] = await Promise.all([
          requestJson(session.accessToken, `/societies/${societyId}/billing-cycles?page=1&pageSize=100`),
          requestJson(session.accessToken, `/societies/${societyId}/flats?page=1&pageSize=100`),
          requestJson(session.accessToken, `/societies/${societyId}/charge-rules?page=1&pageSize=100`),
        ])
        setCycles(collection(cyclesValue, (item) => ({
          id: stringValue(item, 'id'), name: stringValue(item, 'name'),
          startDate: stringValue(item, 'startDate'), endDate: stringValue(item, 'endDate'),
          dueDate: stringValue(item, 'dueDate'),
        })).items)
        setFlats(collection(flatsValue, (item) => ({
          id: stringValue(item, 'id'), identifier: stringValue(item, 'identifier'),
          area: stringValue(item, 'area'),
        })).items)
        const groups = collection(rulesValue, (item) => ({
          invoiceGroup: stringValue(item, 'invoiceGroup', 'Maintenance'),
        })).items.map((item) => item.invoiceGroup)
        const uniqueGroups = [...new Set(groups)].sort((left, right) =>
          left.localeCompare(right, undefined, { sensitivity: 'base' }))
        setInvoiceGroups(uniqueGroups)
        setInvoiceFilterGroups(uniqueGroups)
        setInvoiceGroup((current) =>
          uniqueGroups.includes(current) ? current : uniqueGroups[0] ?? '')
      } else {
        setCycles([])
        setFlats([])
        setInvoiceGroups([])
        setInvoiceGroup('')
      }
    } catch (reason) {
      setError(describeRequestError(reason))
    } finally {
      setLoading(false)
    }
  }, [session, societyId, canGenerate, filterGroup, filterMonth, filterFlatId])

  useEffect(() => { void load() }, [load, attempt])

  const visibleInvoices = useMemo(() => {
    const contains = (value: string, filter: string) =>
      value.toLowerCase().includes(filter.trim().toLowerCase())
    return invoices.filter((invoice) =>
      contains(invoice.flatIdentifier, inlineFilters.flat) &&
      contains(invoice.cycleName, inlineFilters.cycle) &&
      contains(invoice.issueDate, inlineFilters.issued) &&
      contains(invoice.invoiceGroup, inlineFilters.group) &&
      contains(invoice.dueDate, inlineFilters.due) &&
      contains(invoice.status, inlineFilters.status) &&
      contains(`${currencySymbol(invoice.currency)} ${invoice.totalPayable}`, inlineFilters.total))
  }, [invoices, inlineFilters])
  const clientPageCount = Math.max(1, Math.ceil(visibleInvoices.length / clientPageSize))
  const pagedInvoices = useMemo(
    () => visibleInvoices.slice((clientPage - 1) * clientPageSize, clientPage * clientPageSize),
    [clientPage, visibleInvoices],
  )

  useEffect(() => {
    setClientPage(1)
  }, [inlineFilters])

  useEffect(() => {
    setClientPage((current) => Math.min(current, clientPageCount))
  }, [clientPageCount])

  async function generate(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!session) return
    const ids = flatIds
      ? flatIds.split(',').map((id) => id.trim()).filter(Boolean)
      : flats.map((flat) => flat.id)
    if (!ids.length) {
      setError('Create at least one flat before generating invoices.')
      return
    }
    if (!window.confirm(
      `Generate ${invoiceGroup} invoices for ${ids.length} flat${ids.length === 1 ? '' : 's'} in the selected billing cycle? Existing invoices for this invoice group will be skipped.`,
    )) return
    setBusy(true)
    setError(null)
    setSuccess(null)
    setResults([])
    try {
      const value = await requestJson(
        session.accessToken, `/societies/${societyId}/invoices/generate`,
        {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({
            cycleId,
            invoiceGroup,
            flatIds: ids,
            submissionIdentifier: crypto.randomUUID(),
          }),
        },
      )
      if (!isRecord(value) || !Array.isArray(value.items)) throw new Error('Invalid response.')
      const outcomes = value.items.map((item) => {
        if (!isRecord(item)) throw new Error('Invalid response.')
        return {
          flatId: stringValue(item, 'flatId'),
          flatIdentifier: stringValue(item, 'flatIdentifier'),
          status: stringValue(item, 'status'),
          reason: typeof item.reason === 'string' ? item.reason : null,
          invoiceId: typeof item.invoiceId === 'string' ? item.invoiceId : null,
        }
      })
      setResults(outcomes)
      setSuccess('Billing run completed. Review each flat outcome below.')
      setAttempt((value) => value + 1)
    } catch (reason) {
      setError(describeRequestError(reason))
    } finally {
      setBusy(false)
    }
  }

  async function download(invoice: Invoice) {
    if (!session) return
    setError(null)
    try {
      const response = await apiRequest(
        `/societies/${societyId}/invoices/${invoice.id}/pdf`,
        { headers: { Authorization: `Bearer ${session.accessToken}` } },
      )
      const blob = await response.blob()
      const url = URL.createObjectURL(blob)
      const link = document.createElement('a')
      link.href = url
      link.download = `invoice-${invoice.flatIdentifier}-${invoice.cycleName}.pdf`
      link.click()
      URL.revokeObjectURL(url)
    } catch (reason) {
      setError(describeRequestError(reason))
    }
  }

  async function getUpiPaymentRequest(invoice: Invoice) {
    if (!session) return
    setPaymentBusyId(invoice.id)
    setError(null)
    try {
      const value = await requestJson(
        session.accessToken,
        `/societies/${societyId}/invoices/${invoice.id}/upi-payment-request`,
        { method: 'PUT' },
      )
      setPaymentRequests((current) => ({
        ...current,
        [invoice.id]: parseUpiPaymentAvailability(value),
      }))
    } catch (reason) {
      setError(describeRequestError(reason))
    } finally {
      setPaymentBusyId(null)
    }
  }

  return (
    <Stack spacing={3}>
      <Feedback error={error} success={success} />
      {canGenerate && <SectionCard
        title="Generate invoices"
        description={
          <>
            Leave flat identifiers empty to bill every flat in the society. Existing invoices are
            skipped, so retries cannot create duplicates.
          </>
        }
      >
        <Stack component="form" spacing={2.5} onSubmit={generate} className="setup-form">
          <TextField select label="Billing cycle" required value={cycleId}
            onChange={(event) => setCycleId(event.target.value)}>
            {cycles.map((cycle) => <MenuItem key={cycle.id} value={cycle.id}>{cycle.name}</MenuItem>)}
          </TextField>
          <TextField select label="Invoice group" required value={invoiceGroup}
            helperText="Run generation separately for each group using the same billing cycle."
            disabled={!invoiceGroups.length}
            onChange={(event) => setInvoiceGroup(event.target.value)}>
            {invoiceGroups.map((group) =>
              <MenuItem key={group} value={group}>{group}</MenuItem>)}
          </TextField>
          <TextField select label="Target flats" value={flatIds}
            helperText="Choose one flat, or leave empty for all flats."
            onChange={(event) => setFlatIds(event.target.value)}>
            <MenuItem value="">All flats</MenuItem>
            {flats.map((flat) => <MenuItem key={flat.id} value={flat.id}>{flat.identifier}</MenuItem>)}
          </TextField>
          <FormActions>
            <Button type="submit" variant="contained"
              disabled={busy || !cycleId || !invoiceGroup || !invoiceGroups.length}>
              {busy ? 'Generating...' : 'Generate invoices'}
            </Button>
          </FormActions>
        </Stack>
      </SectionCard>}
      {results.length > 0 && <SectionCard title="Billing run outcomes">
        <Stack spacing={1} className="setup-records">
          {results.map((result) => (
            <Alert key={`${result.flatId}-${result.status}`} severity={
              result.status === 'Failed' ? 'error' : result.status === 'Created' ? 'success' : 'info'
            }>
              <strong>{result.flatIdentifier || result.flatId}</strong>: {result.status}
              {result.reason ? ` — ${result.reason}` : ''}
            </Alert>
          ))}
        </Stack>
      </SectionCard>}
      <SectionCard title="Issued invoices">
        <Stack direction={{ xs: 'column', md: 'row' }} spacing={2} className="invoice-filter-row">
          <TextField select label="Invoice group" value={filterGroup}
            onChange={(event) => setFilterGroup(event.target.value)}>
            <MenuItem value="">All groups</MenuItem>
            {invoiceFilterGroups.map((group) =>
              <MenuItem key={group} value={group}>{group}</MenuItem>)}
          </TextField>
          <TextField label="Issued month" type="month" value={filterMonth}
            InputLabelProps={{ shrink: true }}
            onChange={(event) => setFilterMonth(event.target.value)} />
          <TextField select label="Flat" value={filterFlatId}
            onChange={(event) => setFilterFlatId(event.target.value)}>
            <MenuItem value="">All flats</MenuItem>
            {flats.map((flat) => <MenuItem key={flat.id} value={flat.id}>{flat.identifier}</MenuItem>)}
          </TextField>
        </Stack>
        {loading ? <PageState kind="loading" message="Loading issued invoices..." />
          : !invoices.length ? <PageState kind="empty" message="No invoices issued in the selected period." />
            : <ResponsiveTable label="Issued invoices"><TableHead><TableRow>
              <TableCell>
                <TextField size="small" label="Flat" value={inlineFilters.flat}
                  onChange={(event) => setInlineFilters({ ...inlineFilters, flat: event.target.value })} />
              </TableCell>
              <TableCell>
                <TextField size="small" label="Cycle" value={inlineFilters.cycle}
                  onChange={(event) => setInlineFilters({ ...inlineFilters, cycle: event.target.value })} />
              </TableCell>
              <TableCell>
                <TextField size="small" label="Issued" value={inlineFilters.issued}
                  onChange={(event) => setInlineFilters({ ...inlineFilters, issued: event.target.value })} />
              </TableCell>
              <TableCell>
                <TextField size="small" label="Invoice group" value={inlineFilters.group}
                  onChange={(event) => setInlineFilters({ ...inlineFilters, group: event.target.value })} />
              </TableCell>
              <TableCell>
                <TextField size="small" label="Due" value={inlineFilters.due}
                  onChange={(event) => setInlineFilters({ ...inlineFilters, due: event.target.value })} />
              </TableCell>
              <TableCell>
                <TextField size="small" label="Status" value={inlineFilters.status}
                  onChange={(event) => setInlineFilters({ ...inlineFilters, status: event.target.value })} />
              </TableCell>
              <TableCell align="right">
                <TextField size="small" label="Total" value={inlineFilters.total}
                  onChange={(event) => setInlineFilters({ ...inlineFilters, total: event.target.value })} />
              </TableCell>
              <TableCell align="right">Penalty</TableCell>
              <TableCell align="right">Total payable</TableCell>
              <TableCell aria-label="Actions" />
            </TableRow></TableHead><TableBody>
              {!visibleInvoices.length && (
                <TableRow>
                  <TableCell colSpan={10} align="center">
                    <Stack spacing={1} alignItems="center" paddingY={2}>
                      <span>No invoices match the table filters.</span>
                      <Button size="small" onClick={() => setInlineFilters({
                        flat: '', cycle: '', issued: '', group: '', due: '', status: '', total: '',
                      })}>Clear table filters</Button>
                    </Stack>
                  </TableCell>
                </TableRow>
              )}
              {pagedInvoices.map((invoice) => {
                const payment = paymentRequests[invoice.id]
                const request = payment?.request
                return <TableRow key={invoice.id}>
                <TableCell>{invoice.flatIdentifier}</TableCell><TableCell>{invoice.cycleName}</TableCell>
                <TableCell>{invoice.issueDate}</TableCell><TableCell>{invoice.invoiceGroup}</TableCell>
                <TableCell>{invoice.dueDate}</TableCell>
                <TableCell>{invoice.status}</TableCell>
                <TableCell align="right">
                  {currencySymbol(invoice.currency)} {invoice.originalOutstanding}
                </TableCell>
                <TableCell align="right">
                  {currencySymbol(invoice.currency)} {invoice.penaltyDue}
                </TableCell>
                <TableCell align="right">
                  {currencySymbol(invoice.currency)} {invoice.totalPayable}
                </TableCell>
                <TableCell align="right">
                  <Stack direction="row" spacing={1} justifyContent="flex-end">
                    {isInvoicePayable(invoice) && (
                      <Stack spacing={1} alignItems="center">
                        <Button size="small" variant="outlined"
                          disabled={paymentBusyId === invoice.id}
                          onClick={() => void getUpiPaymentRequest(invoice)}>
                          {paymentBusyId === invoice.id ? 'Preparing...' : 'Pay now'}
                        </Button>
                        {request && (
                          <>
                            <Box component="img"
                              src={`data:image/svg+xml;charset=utf-8,${encodeURIComponent(request.qrCodeSvg)}`}
                              alt={`UPI payment QR for ${invoice.flatIdentifier}`}
                              sx={{ width: 120, height: 120 }}
                            />
                            <span>
                              {currencySymbol(request.currency)} {request.amount}
                            </span>
                            <span>Reference: {request.reference}</span>
                            <Button size="small" component="a"
                              href={request.upiUri}
                              target="_blank" rel="noopener noreferrer">
                              Open UPI app
                            </Button>
                          </>
                        )}
                        {payment?.reason && (
                          <Alert severity="info" sx={{ maxWidth: 240 }}>
                            UPI payment unavailable: {payment.reason}
                          </Alert>
                        )}
                      </Stack>
                    )}
                    <Button size="small" onClick={() => void download(invoice)}>Download PDF</Button>
                  </Stack>
                </TableCell>
              </TableRow>
              })}
            </TableBody></ResponsiveTable>}
        {!loading && visibleInvoices.length > clientPageSize && (
          <Stack direction="row" spacing={2} alignItems="center" justifyContent="flex-end"
            className="invoice-pagination">
            <Button disabled={clientPage === 1}
              onClick={() => setClientPage((current) => current - 1)}>Previous</Button>
            <span>Page {clientPage} of {clientPageCount}</span>
            <Button disabled={clientPage >= clientPageCount}
              onClick={() => setClientPage((current) => current + 1)}>Next</Button>
          </Stack>
        )}
      </SectionCard>
    </Stack>
  )
}

export default function InvoicesPage({
  societyId,
  canConfigure = true,
  canGenerate = true,
  section,
}: {
  societyId: string
  canConfigure?: boolean
  canGenerate?: boolean
  section?: 'rules' | 'cycles' | 'invoices'
}) {
  const activeSection = section ?? (canConfigure ? 'rules' : 'invoices')
  return (
    <Stack spacing={3}>
      {activeSection === 'rules' && canConfigure && <ChargeRulesPanel societyId={societyId} />}
      {activeSection === 'cycles' && canConfigure && <CyclesPanel societyId={societyId} />}
      {activeSection === 'invoices' &&
        <InvoicePanel societyId={societyId} canGenerate={canGenerate} />}
    </Stack>
  )
}
