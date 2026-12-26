import { useCallback, useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import {
  Alert,
  Box,
  Button,
  MenuItem,
  Stack,
  Tab,
  Tabs,
  TextField,
  Typography,
} from '@mui/material'
import { describeRequestError, useSession } from '../../auth/SessionProvider'
import FormActions from '../../components/ui/FormActions'
import PageState from '../../components/ui/PageState'
import SectionCard from '../../components/ui/SectionCard'
import {
  isRecord,
  parseFlats,
  requestJson,
  stringValue,
  type FlatOption,
} from './residentApi'

type TenantForm = {
  flatId: string
  username: string
  fullName: string
  email: string
  phone: string
  effectiveFrom: string
  effectiveUntil: string
  reason: string
}

const emptyTenant = {
  flatId: '',
  username: '',
  fullName: '',
  email: '',
  phone: '',
  effectiveFrom: '',
  effectiveUntil: '',
  reason: '',
}

function payload(form: TenantForm) {
  return {
    flatId: form.flatId,
    username: form.username.trim(),
    fullName: form.fullName.trim(),
    email: form.email.trim() || null,
    phone: form.phone.trim() || null,
    effectiveFrom: form.effectiveFrom,
    effectiveUntil: form.effectiveUntil || null,
    reason: form.reason.trim(),
  }
}

export default function TenantOnboardingPage({
  societyId,
  canListAllUnits = false,
  canBulk = false,
}: {
  societyId: string
  canListAllUnits?: boolean
  canBulk?: boolean
}) {
  const { session } = useSession()
  const [tab, setTab] = useState(0)
  const [flats, setFlats] = useState<FlatOption[]>([])
  const [form, setForm] = useState<TenantForm>(emptyTenant)
  const [bulkJson, setBulkJson] = useState(
    '{\n  "items": []\n}',
  )
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [success, setSuccess] = useState<string | null>(null)

  const loadFlats = useCallback(async () => {
    if (!session) return
    try {
      const loaded = parseFlats(await requestJson(
        session.accessToken,
        canListAllUnits
          ? `/societies/${societyId}/flats?page=1&pageSize=100`
          : `/societies/${societyId}/my-flats`,
      ))
      setFlats(loaded)
      setForm((current) => ({ ...current, flatId: current.flatId || loaded[0]?.id || '' }))
    } catch (reason) {
      setError(describeRequestError(reason))
    }
  }, [canListAllUnits, session, societyId])

  useEffect(() => { void loadFlats() }, [loadFlats])

  async function submitSingle(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!session) return
    setSaving(true)
    setError(null)
    setSuccess(null)
    try {
      const created = await requestJson(
        session.accessToken,
        `/societies/${societyId}/tenant-requests`,
        {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify(payload(form)),
        },
      )
      const requestId = stringValue(created, 'id') ?? stringValue(created, 'requestId')
      setSuccess(
        `Tenant request submitted for committee review.${requestId ? ` Request ID: ${requestId}.` : ''}`,
      )
      setForm((current) => ({ ...emptyTenant, flatId: current.flatId }))
    } catch (reason) {
      setError(describeRequestError(reason))
    } finally {
      setSaving(false)
    }
  }

  async function submitBulk(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!session) return
    setSaving(true)
    setError(null)
    setSuccess(null)
    try {
      const parsed: unknown = JSON.parse(bulkJson)
      if (!isRecord(parsed) || !Array.isArray(parsed.items) ||
          !parsed.items.every((item) => isRecord(item))) {
        throw new Error('Bulk input must be an object containing an items array.')
      }
      const result = await requestJson(
        session.accessToken,
        `/societies/${societyId}/tenant-requests/bulk`,
        {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify(parsed),
        },
      )
      const failed = isRecord(result) && Array.isArray(result.items)
        ? result.items.filter((item) =>
          isRecord(item) && (
            item.success === false ||
            item.status === 'Failed' ||
            typeof item.error === 'string'
          )).length
        : 0
      setSuccess(
        `${parsed.items.length} tenant request item${parsed.items.length === 1 ? '' : 's'} submitted` +
        (failed ? `; ${failed} require correction.` : ' for committee review.'),
      )
    } catch (reason) {
      setError(reason instanceof SyntaxError ? 'Bulk request JSON is not valid.' :
        reason instanceof Error && reason.message.startsWith('Bulk input')
          ? reason.message
          : describeRequestError(reason))
    } finally {
      setSaving(false)
    }
  }

  return (
    <SectionCard
      title="Tenant onboarding"
      description="Submit proposed tenants for committee approval. No Account or household access is active before approval."
    >
      <Stack spacing={2.5}>
        {error && <PageState kind="error" message={error} />}
        {success && <PageState kind="success" message={success} />}
        {canBulk ? (
          <Tabs
            value={tab}
            onChange={(_, value: number) => setTab(value)}
            aria-label="Tenant submission mode"
          >
            <Tab label="Single tenant" />
            <Tab label="Bulk requests" />
          </Tabs>
        ) : null}
        {tab === 0 ? (
          <Stack component="form" spacing={2.5} onSubmit={submitSingle} className="setup-form">
            <Box className="setup-form-grid">
              <TextField select label="Unit" required value={form.flatId}
                disabled={!flats.length}
                onChange={(event) => setForm({ ...form, flatId: event.target.value })}>
                {flats.map((flat) => <MenuItem key={flat.id} value={flat.id}>{flat.label}</MenuItem>)}
              </TextField>
              <TextField label="Username" required value={form.username}
                onChange={(event) => setForm({ ...form, username: event.target.value })} />
              <TextField label="Tenant full name" required value={form.fullName}
                onChange={(event) => setForm({ ...form, fullName: event.target.value })} />
              <TextField label="Contact email (optional)" type="email" value={form.email}
                onChange={(event) => setForm({ ...form, email: event.target.value })} />
              <TextField label="Contact phone (optional)" value={form.phone}
                onChange={(event) => setForm({ ...form, phone: event.target.value })} />
              <TextField label="Effective from" type="date" required InputLabelProps={{ shrink: true }}
                value={form.effectiveFrom}
                onChange={(event) => setForm({ ...form, effectiveFrom: event.target.value })} />
              <TextField label="Effective until (optional)" type="date" InputLabelProps={{ shrink: true }}
                value={form.effectiveUntil}
                onChange={(event) => setForm({ ...form, effectiveUntil: event.target.value })} />
              <TextField label="Reason" required value={form.reason}
                onChange={(event) => setForm({ ...form, reason: event.target.value })} />
            </Box>
            <FormActions align="flex-start">
              <Button type="submit" variant="contained" disabled={saving || !form.flatId}>
                {saving ? 'Submitting...' : 'Submit for approval'}
              </Button>
            </FormActions>
          </Stack>
        ) : canBulk ? (
          <Stack component="form" spacing={2.5} onSubmit={submitBulk} className="setup-form">
            <Alert severity="info">
              Each item uses the same fields as a single request. Each item is validated independently.
            </Alert>
            <TextField
              label="Bulk request JSON"
              multiline
              minRows={14}
              required
              value={bulkJson}
              onChange={(event) => setBulkJson(event.target.value)}
              helperText="Use { items: [{ flatId, username, fullName, email, phone, effectiveFrom, effectiveUntil, reason }] }"
            />
            <Typography variant="caption" color="text.secondary">
              Example unit IDs are available from the Units page. Dates use YYYY-MM-DD.
            </Typography>
            <FormActions align="flex-start">
              <Button type="submit" variant="contained" disabled={saving}>
                {saving ? 'Submitting...' : 'Submit bulk for approval'}
              </Button>
            </FormActions>
          </Stack>
        ) : null}
      </Stack>
    </SectionCard>
  )
}
