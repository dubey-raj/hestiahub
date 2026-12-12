import { useCallback, useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import {
  Box,
  Button,
  ButtonBase,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  Link,
  MenuItem,
  Stack,
  TableBody,
  TableCell,
  TableHead,
  TableRow,
  TextField,
  Typography,
} from '@mui/material'
import { useTheme } from '@mui/material/styles'
import { apiRequest, describeRequestError, useSession } from '../../auth/SessionProvider'
import FormActions from '../../components/ui/FormActions'
import MetricCard from '../../components/ui/MetricCard'
import PageState from '../../components/ui/PageState'
import ResponsiveTable from '../../components/ui/ResponsiveTable'
import SectionCard from '../../components/ui/SectionCard'

type DashboardCard = { key: string; label: string; value: string }
type FinancialAmounts = {
  invoicesGenerated: number
  paymentsReceived: number
  penaltyReceived: number
}
type MonthlyFinancial = FinancialAmounts & { month: string }
type YearlyFinancial = FinancialAmounts & { year: number }
type DashboardFinancials = {
  financialYearStartMonth: number
  currentFinancialYear: number
  availableFinancialYears: number[]
  monthly: MonthlyFinancial[]
  yearly: YearlyFinancial[]
}
type Defaulter = {
  buildingName: string
  wingName: string
  flatIdentifier: string
  outstanding: string
  lastPaidMonthYear: string
  daysOverdue: string
}
type ReportColumn = { key: string; label: string }
type ReportData = {
  columns: ReportColumn[]
  items: Record<string, unknown>[]
  page: number
  pageSize: number
  total: number
  financialYears: ReportFinancialYears | null
}
type ReportFinancialYears = {
  startMonth: number
  currentYear: number
  selectedYear: number
  availableYears: number[]
}
type ReportType =
  | 'collection'
  | 'dues'
  | 'payment-history'
  | 'occupancy'
  | 'annual-maintenance-collection'
type Notification = {
  id: string
  eventType: string
  title: string
  message: string
  deliveryState: string
  createdAt: string
  readAt: string | null
}

const reportSortOptions: Record<ReportType, { value: string; label: string }[]> = {
  collection: [
    { value: 'paymentDate', label: 'Payment date' },
    { value: 'flatIdentifier', label: 'Flat' },
    { value: 'amount', label: 'Amount' },
  ],
  dues: [
    { value: 'dueDate', label: 'Due date' },
    { value: 'flatIdentifier', label: 'Flat' },
    { value: 'outstanding', label: 'Total payable' },
  ],
  'payment-history': [
    { value: 'paymentDate', label: 'Payment date' },
    { value: 'flatIdentifier', label: 'Flat' },
    { value: 'amount', label: 'Amount' },
  ],
  occupancy: [
    { value: 'flatIdentifier', label: 'Flat' },
    { value: 'type', label: 'Type' },
    { value: 'area', label: 'Area' },
  ],
  'annual-maintenance-collection': [
    { value: 'flatIdentifier', label: 'Flat number' },
  ],
}

const defaultReportSort: Record<ReportType, string> = {
  collection: 'paymentDate',
  dues: 'dueDate',
  'payment-history': 'paymentDate',
  occupancy: 'flatIdentifier',
  'annual-maintenance-collection': 'flatIdentifier',
}

function isReportType(value: string): value is ReportType {
  return value === 'collection' || value === 'dues' ||
    value === 'payment-history' || value === 'occupancy' ||
    value === 'annual-maintenance-collection'
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null
}

function text(value: unknown): string {
  if (typeof value === 'string') return value
  if (typeof value === 'number' || typeof value === 'bigint') return String(value)
  if (typeof value === 'boolean') return value ? 'Yes' : 'No'
  if (value === null || value === undefined) return '—'
  return JSON.stringify(value)
}

function readString(value: Record<string, unknown>, key: string): string {
  const item = value[key]
  if (typeof item !== 'string') throw new Error('Invalid response.')
  return item
}

function readNumber(value: Record<string, unknown>, key: string): number {
  const item = value[key]
  if (typeof item !== 'number' || !Number.isFinite(item)) throw new Error('Invalid response.')
  return item
}

function readInteger(value: Record<string, unknown>, key: string): number {
  const item = readNumber(value, key)
  if (!Number.isInteger(item)) throw new Error('Invalid response.')
  return item
}

function parseMonthlyFinancials(value: unknown): MonthlyFinancial[] {
  if (!Array.isArray(value)) throw new Error('Invalid dashboard response.')
  return value.map((item) => {
    if (!isRecord(item)) throw new Error('Invalid dashboard response.')
    return {
      month: readString(item, 'month'),
      invoicesGenerated: readNumber(item, 'invoicesGenerated'),
      paymentsReceived: readNumber(item, 'paymentsReceived'),
      penaltyReceived: readNumber(item, 'penaltyReceived'),
    }
  })
}

function parseYearlyFinancials(value: unknown): YearlyFinancial[] {
  if (!Array.isArray(value)) throw new Error('Invalid dashboard response.')
  return value.map((item) => {
    if (!isRecord(item)) throw new Error('Invalid dashboard response.')
    return {
      year: readInteger(item, 'year'),
      invoicesGenerated: readNumber(item, 'invoicesGenerated'),
      paymentsReceived: readNumber(item, 'paymentsReceived'),
      penaltyReceived: readNumber(item, 'penaltyReceived'),
    }
  })
}

function parseDashboardFinancials(value: unknown): DashboardFinancials {
  if (!isRecord(value) || !Array.isArray(value.availableFinancialYears)) {
    throw new Error('Invalid dashboard response.')
  }
  const financialYearStartMonth = readInteger(value, 'financialYearStartMonth')
  const currentFinancialYear = readInteger(value, 'currentFinancialYear')
  const availableFinancialYears = value.availableFinancialYears.map((year) => {
    if (typeof year !== 'number' || !Number.isInteger(year)) {
      throw new Error('Invalid dashboard response.')
    }
    return year
  })
  if (
    financialYearStartMonth < 1 ||
    financialYearStartMonth > 12 ||
    !availableFinancialYears.includes(currentFinancialYear)
  ) {
    throw new Error('Invalid dashboard response.')
  }
  return {
    financialYearStartMonth,
    currentFinancialYear,
    availableFinancialYears,
    monthly: parseMonthlyFinancials(value.monthly),
    yearly: parseYearlyFinancials(value.yearly),
  }
}

function parseDefaulters(value: unknown): Defaulter[] {
  if (!Array.isArray(value)) throw new Error('Invalid dashboard response.')
  return value.map((item) => {
    if (!isRecord(item)) throw new Error('Invalid dashboard response.')
    return {
      buildingName: readString(item, 'buildingName'),
      wingName: readString(item, 'wingName'),
      flatIdentifier: readString(item, 'flatIdentifier'),
      outstanding: readString(item, 'outstanding'),
      lastPaidMonthYear: readString(item, 'lastPaidMonthYear'),
      daysOverdue: readString(item, 'daysOverdue'),
    }
  })
}

function parseReportFinancialYears(value: unknown): ReportFinancialYears {
  if (!isRecord(value) || !Array.isArray(value.availableYears)) {
    throw new Error('Invalid report response.')
  }
  const startMonth = readInteger(value, 'startMonth')
  const currentYear = readInteger(value, 'currentYear')
  const selectedYear = readInteger(value, 'selectedYear')
  const availableYears = value.availableYears.map((year) => {
    if (typeof year !== 'number' || !Number.isInteger(year)) {
      throw new Error('Invalid report response.')
    }
    return year
  })
  if (
    startMonth < 1 ||
    startMonth > 12 ||
    !availableYears.includes(currentYear) ||
    !availableYears.includes(selectedYear)
  ) {
    throw new Error('Invalid report response.')
  }
  return { startMonth, currentYear, selectedYear, availableYears }
}

async function requestJson(token: string, path: string) {
  const response = await apiRequest(path, {
    headers: { Authorization: `Bearer ${token}` },
  })
  return response.json()
}

const financialSeries: { key: keyof FinancialAmounts; label: string; id: string; from: string; to: string }[] = [
  {
    key: 'invoicesGenerated',
    label: 'Invoices generated',
    id: 'invoice-generated',
    from: '#7592FF',
    to: '#465FFF',
  },
  {
    key: 'paymentsReceived',
    label: 'Payments received',
    id: 'payments-received',
    from: '#62C8E8',
    to: '#1686A8',
  },
  {
    key: 'penaltyReceived',
    label: 'Penalty received',
    id: 'penalty-received',
    from: '#B69CFF',
    to: '#7651D8',
  },
] as const

const compactCurrency = new Intl.NumberFormat('en-IN', {
  style: 'currency',
  currency: 'INR',
  notation: 'compact',
  maximumFractionDigits: 1,
})
const exactCurrency = new Intl.NumberFormat('en-IN', {
  style: 'currency',
  currency: 'INR',
  maximumFractionDigits: 2,
})

function formatMonth(value: string, includeYear = false): string {
  const [year, month] = value.split('-').map(Number)
  if (!year || !month || month > 12) return value
  return new Intl.DateTimeFormat('en-IN', {
    month: includeYear ? 'long' : 'short',
    ...(includeYear ? { year: 'numeric' } : {}),
  }).format(new Date(year, month - 1, 1))
}

function financialYearLabel(year: number, startMonth: number, compact = false): string {
  if (startMonth === 1) return String(year)
  const endYear = year + 1
  return compact
    ? `${year}-${String(endYear).slice(-2)}`
    : `FY ${year}-${endYear}`
}

function financialYearForMonth(value: string, startMonth: number): number | null {
  const [year, month] = value.split('-').map(Number)
  if (!year || !month || month > 12) return null
  return month >= startMonth ? year : year - 1
}

type FinancialChartPoint = {
  key: string
  label: string
  tooltipLabel: string
  values: FinancialAmounts
}

function FinancialChart({
  title,
  description,
  points,
  chartId,
  emptyMessage,
}: {
  title: string
  description: string
  points: FinancialChartPoint[]
  chartId: string
  emptyMessage: string
}) {
  const theme = useTheme()
  const width = Math.max(500, points.length * 52)
  const height = 305
  const left = 34
  const right = 28
  const baseline = 254
  const maxBarHeight = 135
  const plotWidth = width - left - right
  const groupWidth = points.length ? plotWidth / points.length : plotWidth
  const barWidth = Math.min(18, groupWidth * 0.18)
  const barGap = 4
  const clusterWidth = financialSeries.length * barWidth + (financialSeries.length - 1) * barGap
  const maxValue = Math.max(0, ...points.flatMap((point) =>
    financialSeries.map((series) => point.values[series.key])))
  const hasActivity = maxValue > 0
  const gridColor = theme.palette.mode === 'dark' ? '#1E2640' : '#F3F4F6'

  return (
    <SectionCard title={title} description={description}>
      <Box sx={{ display: 'flex', flexWrap: 'wrap', gap: 2.5, mb: 1.5 }}>
        {financialSeries.map((series) => (
          <Box key={series.key} sx={{ display: 'flex', alignItems: 'center', gap: 0.75 }}>
            <Box
              aria-hidden="true"
              sx={{
                width: 10,
                height: 10,
                borderRadius: '50%',
                background: `linear-gradient(180deg, ${series.from}, ${series.to})`,
              }}
            />
            <Typography variant="caption" color="text.secondary">{series.label}</Typography>
          </Box>
        ))}
      </Box>
      {hasActivity ? (
        <Box sx={{ width: '100%', overflowX: 'auto' }}>
          <Box sx={{ minWidth: width }}>
            <svg
              role="img"
              aria-label={title}
              viewBox={`0 0 ${width} ${height}`}
              width="100%"
              height="auto"
              style={{ fontFamily: theme.typography.fontFamily }}
            >
              <defs>
                {financialSeries.map((series) => (
                  <linearGradient key={series.id} id={`${chartId}-${series.id}`} x1="0" y1="0" x2="0" y2="1">
                    <stop offset="0%" stopColor={series.from} />
                    <stop offset="100%" stopColor={series.to} />
                  </linearGradient>
                ))}
              </defs>
              {[0, 1, 2, 3, 4].map((line) => {
                const y = 74 + ((baseline - 74) / 4) * line
                return (
                  <line
                    key={line}
                    x1={left}
                    x2={width - right}
                    y1={y}
                    y2={y}
                    stroke={gridColor}
                  />
                )
              })}
              {points.map((point, pointIndex) => {
                const groupStart = left + pointIndex * groupWidth + (groupWidth - clusterWidth) / 2
                return (
                  <g key={point.key}>
                    {financialSeries.map((series, seriesIndex) => {
                      const value = point.values[series.key]
                      const barHeight = (value / maxValue) * maxBarHeight
                      const x = groupStart + seriesIndex * (barWidth + barGap)
                      const y = baseline - barHeight
                      return (
                        <g key={series.key}>
                          <title>
                            {point.tooltipLabel} · {series.label}: {exactCurrency.format(value)}
                          </title>
                          {value > 0 && (
                            <>
                              <rect
                                x={x}
                                y={y}
                                width={barWidth}
                                height={barHeight}
                                rx={Math.min(barWidth / 2, 8)}
                                fill={`url(#${chartId}-${series.id})`}
                              />
                              <text
                                x={x + barWidth / 2}
                                y={Math.max(14, y - 8 - seriesIndex * 12)}
                                textAnchor="middle"
                                fill={series.to}
                                fontSize="10"
                              >
                                {compactCurrency.format(value)}
                              </text>
                            </>
                          )}
                        </g>
                      )
                    })}
                    <text
                      x={left + pointIndex * groupWidth + groupWidth / 2}
                      y={baseline + 25}
                      textAnchor="middle"
                      fill={theme.palette.text.secondary}
                      fontSize="11"
                    >
                      {point.label}
                    </text>
                  </g>
                )
              })}
            </svg>
          </Box>
        </Box>
      ) : (
        <Typography color="text.secondary">{emptyMessage}</Typography>
      )}
    </SectionCard>
  )
}

function YearlyFinancialChart({
  financials,
}: {
  financials: DashboardFinancials
}) {
  const points = financials.yearly.map((year) => ({
    key: String(year.year),
    label: financialYearLabel(year.year, financials.financialYearStartMonth, true),
    tooltipLabel: financialYearLabel(year.year, financials.financialYearStartMonth),
    values: year,
  }))

  return (
    <FinancialChart
      title="Yearly financial activity"
      description=""
      points={points}
      chartId="yearly-financials"
      emptyMessage="No financial activity recorded for these years."
    />
  )
}

function MonthlyFinancialChart({
  financials,
  selectedYear,
}: {
  financials: DashboardFinancials
  selectedYear: number
}) {
  const months = financials.monthly.filter(
    (month) => financialYearForMonth(month.month, financials.financialYearStartMonth) === selectedYear,
  )
  const points = months.map((month) => ({
    key: month.month,
    label: formatMonth(month.month),
    tooltipLabel: formatMonth(month.month, true),
    values: month,
  }))
  return (
    <FinancialChart
      title={`Monthly financial activity ${financialYearLabel(selectedYear, financials.financialYearStartMonth)}`}
      description=""
      points={points}
      chartId="monthly-financials"
      emptyMessage="No financial activity recorded for this financial year."
    />
  )
}

function OverviewPanel({ societyId }: { societyId: string }) {
  const { session } = useSession()
  const [role, setRole] = useState('')
  const [cards, setCards] = useState<DashboardCard[]>([])
  const [financials, setFinancials] = useState<DashboardFinancials | null>(null)
  const [selectedFinancialYear, setSelectedFinancialYear] = useState<number | null>(null)
  const [defaulters, setDefaulters] = useState<Defaulter[]>([])
  const [defaultersOpen, setDefaultersOpen] = useState(false)
  const [defaultersExporting, setDefaultersExporting] = useState(false)
  const [defaultersExportError, setDefaultersExportError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [attempt, setAttempt] = useState(0)

  async function downloadDefaulters() {
    if (!session) return
    setDefaultersExporting(true)
    setDefaultersExportError(null)
    try {
      const response = await apiRequest(
        `/societies/${societyId}/reports/defaulters/export?format=xlsx`,
        { headers: { Authorization: `Bearer ${session.accessToken}` } },
      )
      const blob = await response.blob()
      const url = URL.createObjectURL(blob)
      const link = document.createElement('a')
      link.href = url
      link.download = `defaulters-${societyId}.xlsx`
      link.click()
      URL.revokeObjectURL(url)
    } catch (reason) {
      setDefaultersExportError(describeRequestError(reason))
    } finally {
      setDefaultersExporting(false)
    }
  }

  const load = useCallback(() => {
    if (!session) return
    setLoading(true)
    setError(null)
    requestJson(session.accessToken, `/societies/${societyId}/dashboard`)
      .then((value: unknown) => {
        if (!isRecord(value) || !Array.isArray(value.cards)) throw new Error('Invalid dashboard response.')
        const loadedRole = typeof value.role === 'string' ? value.role : ''
        const isFinancialRole = loadedRole === 'SocietyAdministrator' || loadedRole === 'Treasurer'
        const financialData = isFinancialRole ? parseDashboardFinancials(value.financials) : null
        const loadedDefaulters = loadedRole === 'Treasurer' ? parseDefaulters(value.rows) : []
        setRole(loadedRole)
        setFinancials(financialData)
        setDefaulters(loadedDefaulters)
        setSelectedFinancialYear((currentYear) =>
          financialData && currentYear !== null &&
          financialData.availableFinancialYears.includes(currentYear)
            ? currentYear
            : financialData?.currentFinancialYear ?? null)
        setCards(value.cards.map((card) => {
          if (!isRecord(card)) throw new Error('Invalid dashboard response.')
          return {
            key: readString(card, 'key'),
            label: readString(card, 'label'),
            value: text(card.value),
          }
        }))
      })
      .catch((reason: unknown) => setError(describeRequestError(reason)))
      .finally(() => setLoading(false))
  }, [session, societyId])

  useEffect(load, [load, attempt])

  return (
    <Stack spacing={3}>
      <Box
        sx={{
          display: 'flex',
          alignItems: { xs: 'stretch', sm: 'flex-start' },
          justifyContent: 'space-between',
          flexWrap: 'wrap',
          gap: 2,
        }}
      >
        <Box>
          <Typography component="h3" className="setup-panel-title text-gray-800">
            {role ? `${role} overview` : 'Society overview'}
          </Typography>
          <Typography color="text.secondary">
            Only records permitted for your active society roles are included.
          </Typography>
        </Box>
        {(role === 'SocietyAdministrator' || role === 'Treasurer') &&
          financials && selectedFinancialYear !== null && (
            <TextField
              select
              size="small"
              label="Financial year"
              value={selectedFinancialYear}
              onChange={(event) => setSelectedFinancialYear(Number(event.target.value))}
              sx={{ minWidth: 190, ml: 'auto' }}
            >
              {financials.availableFinancialYears.map((year) => (
                <MenuItem key={year} value={year}>
                  {financialYearLabel(year, financials.financialYearStartMonth)}
                </MenuItem>
              ))}
            </TextField>
          )}
      </Box>
      {error && <PageState kind="error" message={error} action={
        <Button color="inherit" onClick={() => setAttempt((value) => value + 1)}>Retry</Button>
      } />}
      {loading ? (
        <PageState kind="loading" title="Loading dashboard" message="Fetching authorized society metrics..." />
      ) : (
        <Box className="dashboard-card-grid">
          {cards.length ? cards.map((card) => (
            role === 'Treasurer' && card.key === 'defaulterFlats' ? (
              <ButtonBase
                key={card.key}
                onClick={() => setDefaultersOpen(true)}
                aria-label={`Open defaulters list (${card.value})`}
                aria-haspopup="dialog"
                sx={{
                  display: 'block',
                  width: '100%',
                  textAlign: 'left',
                  borderRadius: 2,
                  '&:focus-visible': {
                    outline: '2px solid',
                    outlineColor: 'primary.main',
                    outlineOffset: 2,
                  },
                }}
              >
                <MetricCard
                  label={card.label}
                  value={
                    <Link component="span" color="primary" underline="hover" sx={{ fontWeight: 600 }}>
                      {card.value}
                    </Link>
                  }
                  helper={
                    <Link component="span" color="primary" underline="hover">
                      View overdue flats
                    </Link>
                  }
                />
              </ButtonBase>
            ) : (
              <MetricCard key={card.key} label={card.label} value={card.value} />
            )
          )) : (
            <PageState
              kind="empty"
              title="No dashboard data"
              message="No dashboard data is currently available for your role."
            />
          )}
        </Box>
      )}
      <Dialog
        open={defaultersOpen}
        onClose={() => setDefaultersOpen(false)}
        fullWidth
        maxWidth="md"
        aria-labelledby="defaulters-dialog-title"
      >
        <DialogTitle id="defaulters-dialog-title">
          Defaulters ({defaulters.length})
        </DialogTitle>
        <DialogContent dividers>
          {defaultersExportError && (
            <Typography role="alert" color="error" sx={{ mb: 2 }}>
              {defaultersExportError}
            </Typography>
          )}
          {defaulters.length ? (
            <ResponsiveTable label="Defaulters list" minWidth={900}>
              <TableHead>
                <TableRow>
                  <TableCell>Building</TableCell>
                  <TableCell>Wing</TableCell>
                  <TableCell>Flat</TableCell>
                  <TableCell align="right">Total pending amount</TableCell>
                  <TableCell>Last paid</TableCell>
                  <TableCell align="right">Days overdue</TableCell>
                </TableRow>
              </TableHead>
              <TableBody>
                {defaulters.map((defaulter) => (
                  <TableRow key={defaulter.flatIdentifier}>
                    <TableCell>{defaulter.buildingName}</TableCell>
                    <TableCell>{defaulter.wingName}</TableCell>
                    <TableCell>{defaulter.flatIdentifier}</TableCell>
                    <TableCell align="right">
                      {exactCurrency.format(Number(defaulter.outstanding))}
                    </TableCell>
                    <TableCell>{defaulter.lastPaidMonthYear}</TableCell>
                    <TableCell align="right">{defaulter.daysOverdue}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </ResponsiveTable>
          ) : (
            <Typography color="text.secondary">There are no overdue flats.</Typography>
          )}
        </DialogContent>
        <DialogActions>
          <Button onClick={downloadDefaulters} disabled={defaultersExporting}>
            {defaultersExporting ? 'Preparing Excel...' : 'Download Excel'}
          </Button>
          <Button onClick={() => setDefaultersOpen(false)}>Close</Button>
        </DialogActions>
      </Dialog>
      {(role === 'SocietyAdministrator' || role === 'Treasurer') && financials && (
        <Box
          sx={{
            display: 'grid',
            gridTemplateColumns: { xs: '1fr', md: 'repeat(2, minmax(0, 1fr))' },
            gap: 3,
            alignItems: 'stretch',
          }}
        >
          <YearlyFinancialChart financials={financials} />
          {selectedFinancialYear !== null && (
            <MonthlyFinancialChart
              financials={financials}
              selectedYear={selectedFinancialYear}
            />
          )}
        </Box>
      )}
    </Stack>
  )
}

function ReportsPanel({ societyId }: { societyId: string }) {
  const { session } = useSession()
  const [reportType, setReportType] = useState<ReportType>('collection')
  const [from, setFrom] = useState('')
  const [to, setTo] = useState('')
  const [sort, setSort] = useState(defaultReportSort.collection)
  const [selectedReportYear, setSelectedReportYear] = useState<number | null>(null)
  const [direction, setDirection] = useState('desc')
  const [data, setData] = useState<ReportData | null>(null)
  const [loading, setLoading] = useState(false)
  const [exporting, setExporting] = useState<'pdf' | 'xlsx' | null>(null)
  const [error, setError] = useState<string | null>(null)

  function path(page = 1): string {
    const query = new URLSearchParams({
      page: String(page),
      pageSize: '50',
      sort,
      direction,
    })
    if (from) query.set('from', from)
    if (to) query.set('to', to)
    if (reportType === 'annual-maintenance-collection' && selectedReportYear !== null) {
      query.set('financialYear', String(selectedReportYear))
    }
    return `/societies/${societyId}/reports/${reportType}?${query}`
  }

  async function load(page = 1) {
    if (!session) return
    setLoading(true)
    setError(null)
    try {
      const value = await requestJson(session.accessToken, path(page))
      if (!isRecord(value) || !Array.isArray(value.columns) || !Array.isArray(value.items)) {
        throw new Error('Invalid report response.')
      }
      const financialYears = reportType === 'annual-maintenance-collection'
        ? parseReportFinancialYears(value.financialYears)
        : null
      setSelectedReportYear((currentYear) =>
        financialYears && currentYear !== null &&
        financialYears.availableYears.includes(currentYear)
          ? currentYear
          : financialYears?.selectedYear ?? null)
      setData({
        columns: value.columns.map((column) => {
          if (!isRecord(column)) throw new Error('Invalid report response.')
          return { key: readString(column, 'key'), label: readString(column, 'label') }
        }),
        items: value.items.map((item) => {
          if (!isRecord(item)) throw new Error('Invalid report response.')
          return item
        }),
        page: typeof value.page === 'number' ? value.page : 1,
        pageSize: typeof value.pageSize === 'number' ? value.pageSize : 50,
        total: typeof value.total === 'number' ? value.total : value.items.length,
        financialYears,
      })
    } catch (reason) {
      setData(null)
      setError(describeRequestError(reason))
    } finally {
      setLoading(false)
    }
  }

  async function apply(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    await load()
  }

  async function download(format: 'pdf' | 'xlsx') {
    if (!session) return
    setExporting(format)
    setError(null)
    try {
      const query = path().split('?')[1]
      const response = await apiRequest(
        `/societies/${societyId}/reports/${reportType}/export?${query}&format=${format}`,
        { headers: { Authorization: `Bearer ${session.accessToken}` } },
      )
      const blob = await response.blob()
      const url = URL.createObjectURL(blob)
      const link = document.createElement('a')
      link.href = url
      link.download = `${reportType}-${societyId}.${format}`
      link.click()
      URL.revokeObjectURL(url)
    } catch (reason) {
      setError(describeRequestError(reason))
    } finally {
      setExporting(null)
    }
  }

  useEffect(() => { void load() }, [session, societyId])
  const reportYears = data?.financialYears ?? null

  return (
    <Stack spacing={3}>
      <SectionCard
        title="Reports"
        description="Filter available society records. Exports use the same role permissions and filters as the displayed report."
      >
        {error && <PageState kind="error" message={error} />}
        <Stack component="form" spacing={2.5} onSubmit={apply} className="setup-form">
          <Box className="setup-form-grid">
            <TextField select label="Report" value={reportType}
              onChange={(event) => {
                const nextReportType = event.target.value
                if (!isReportType(nextReportType)) return
                setReportType(nextReportType)
                setSort(defaultReportSort[nextReportType])
                setSelectedReportYear(null)
                if (nextReportType === 'annual-maintenance-collection') {
                  setFrom('')
                  setTo('')
                }
              }}>
              <MenuItem value="collection">Maintenance collection</MenuItem>
              <MenuItem value="dues">Outstanding dues</MenuItem>
              <MenuItem value="payment-history">Payment history</MenuItem>
              <MenuItem value="occupancy">Occupancy</MenuItem>
              <MenuItem value="annual-maintenance-collection">
                Annual maintenance collection summary
              </MenuItem>
            </TextField>
            <TextField select label="Sort by" value={sort}
              onChange={(event) => setSort(event.target.value)}>
              {reportSortOptions[reportType].map((option) => (
                <MenuItem key={option.value} value={option.value}>
                  {option.label}
                </MenuItem>
              ))}
            </TextField>
            {reportType === 'annual-maintenance-collection' && reportYears && (
              <TextField
                select
                label="Financial year"
                value={selectedReportYear ?? reportYears.currentYear}
                onChange={(event) => setSelectedReportYear(Number(event.target.value))}
              >
                {reportYears.availableYears.map((year) => (
                  <MenuItem key={year} value={year}>
                    {financialYearLabel(year, reportYears.startMonth)}
                  </MenuItem>
                ))}
              </TextField>
            )}
            {reportType !== 'annual-maintenance-collection' && (
              <>
                <TextField label="From" type="date" value={from}
                  InputLabelProps={{ shrink: true }} onChange={(event) => setFrom(event.target.value)} />
                <TextField label="To" type="date" value={to}
                  InputLabelProps={{ shrink: true }} onChange={(event) => setTo(event.target.value)} />
              </>
            )}
            <TextField select label="Direction" value={direction}
              onChange={(event) => setDirection(event.target.value)}>
              <MenuItem value="asc">Ascending</MenuItem>
              <MenuItem value="desc">Descending</MenuItem>
            </TextField>
          </Box>
          {reportType === 'annual-maintenance-collection' && (
            <Typography variant="body2" color="text.secondary">
              Monthly totals use recorded payment dates within the selected society financial year. This report is available as Excel.
            </Typography>
          )}
          <FormActions align="flex-start">
            <Button type="submit" variant="contained" disabled={loading}>
              {loading ? 'Loading...' : 'Apply filters'}
            </Button>
            {reportType !== 'annual-maintenance-collection' && (
              <Button variant="outlined" disabled={!data || exporting !== null}
                onClick={() => void download('pdf')}>
                {exporting === 'pdf' ? 'Exporting...' : 'Export PDF'}
              </Button>
            )}
            <Button variant="outlined" disabled={!data || exporting !== null}
              onClick={() => void download('xlsx')}>
              {exporting === 'xlsx' ? 'Exporting...' : 'Export Excel'}
            </Button>
          </FormActions>
        </Stack>
      </SectionCard>
      <SectionCard
        title="Report results"
        description={data ? `${data.total} records` : 'Apply filters to review authorized records.'}
      >
        {loading ? <PageState kind="loading" title="Loading report" message="Applying the selected filters..." />
          : !data?.items.length ? <PageState kind="empty" message="No records match these filters." />
            : <>
              <ResponsiveTable label="Report results">
                <TableHead><TableRow>
                  {data.columns.map((column) => <TableCell key={column.key}>{column.label}</TableCell>)}
                </TableRow></TableHead>
                <TableBody>{data.items.map((item, index) => (
                  <TableRow key={text(item.id ?? `${index}`)}>
                    {data.columns.map((column) => <TableCell key={column.key}>{text(item[column.key])}</TableCell>)}
                  </TableRow>
                ))}</TableBody>
              </ResponsiveTable>
              <Stack direction="row" spacing={1} justifyContent="flex-end" className="setup-records">
                <Button disabled={data.page <= 1 || loading} onClick={() => void load(data.page - 1)}>Previous</Button>
                <Button disabled={data.page * data.pageSize >= data.total || loading}
                  onClick={() => void load(data.page + 1)}>Next</Button>
              </Stack>
            </>}
      </SectionCard>
    </Stack>
  )
}

function NotificationsPanel() {
  const { session } = useSession()
  const [items, setItems] = useState<Notification[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [attempt, setAttempt] = useState(0)
  const [deletingId, setDeletingId] = useState<string | null>(null)

  const load = useCallback(() => {
    if (!session) return
    setLoading(true)
    setError(null)
    requestJson(session.accessToken, '/me/notifications?page=1&pageSize=100')
      .then((value: unknown) => {
        if (!isRecord(value) || !Array.isArray(value.items)) throw new Error('Invalid notification response.')
        setItems(value.items.map((item) => {
          if (!isRecord(item)) throw new Error('Invalid notification response.')
          const readAt = item.readAt
          if (readAt !== null && typeof readAt !== 'string') {
            throw new Error('Invalid notification response.')
          }
          return {
            id: readString(item, 'id'),
            eventType: readString(item, 'eventType'),
            title: readString(item, 'title'),
            message: readString(item, 'message'),
            deliveryState: readString(item, 'deliveryState'),
            createdAt: readString(item, 'createdAt'),
            readAt,
          }
        }))
      })
      .catch((reason: unknown) => setError(describeRequestError(reason)))
      .finally(() => setLoading(false))
  }, [session])

  async function deleteNotification(id: string) {
    if (!session) return
    setDeletingId(id)
    setError(null)
    try {
      await apiRequest(`/me/notifications/${id}`, {
        method: 'DELETE',
        headers: { Authorization: `Bearer ${session.accessToken}` },
      })
      setItems((current) => current.filter((item) => item.id !== id))
    } catch (reason: unknown) {
      setError(describeRequestError(reason))
    } finally {
      setDeletingId(null)
    }
  }

  useEffect(load, [load, attempt])

  return (
    <Stack spacing={3}>
      <Box>
        <Typography component="h3" className="setup-panel-title text-gray-800">Notifications</Typography>
        <Typography color="text.secondary">
          In-app bill and payment events addressed to the current user.
        </Typography>
      </Box>
      {error && <PageState kind="error" message={error} action={
        <Button color="inherit" onClick={() => setAttempt((value) => value + 1)}>Retry</Button>
      } />}
      {loading ? <PageState kind="loading" title="Loading notifications" message="Checking authorized in-app events..." />
        : !items.length ? <PageState kind="empty" title="No notifications" message="No current notifications are available." />
          : items.map((item) => (
            <SectionCard key={item.id} className="notification-card">
              <Stack direction={{ xs: 'column', sm: 'row' }} justifyContent="space-between" gap={1}>
                <Box minWidth={0}>
                  <Typography fontWeight={700}>{item.title}</Typography>
                  <Typography color="text.secondary">{item.message}</Typography>
                  <Typography variant="caption" color="text.secondary">
                    {item.eventType} · {new Date(item.createdAt).toLocaleString()}
                  </Typography>
                </Box>
                <Stack direction="row" spacing={1} alignItems="center">
                  <Typography variant="caption" color="text.secondary">
                    {item.readAt ? 'Read' : item.deliveryState}
                  </Typography>
                  {item.readAt && (
                    <Button
                      size="small"
                      color="error"
                      disabled={deletingId !== null}
                      onClick={() => void deleteNotification(item.id)}
                    >
                      {deletingId === item.id ? 'Deleting...' : 'Delete'}
                    </Button>
                  )}
                </Stack>
              </Stack>
            </SectionCard>
          ))}
    </Stack>
  )
}

export default function DashboardPage({
  societyId,
  section = 'overview',
}: {
  societyId: string
  section?: 'overview' | 'reports' | 'notifications'
}) {
  return (
    <Stack spacing={3}>
      {section === 'overview' && <OverviewPanel societyId={societyId} />}
      {section === 'reports' && <ReportsPanel societyId={societyId} />}
      {section === 'notifications' && <NotificationsPanel />}
    </Stack>
  )
}
