import { useCallback, useEffect, useMemo, useState } from 'react'
import type { FormEvent } from 'react'
import {
  Alert,
  Box,
  Button,
  Chip,
  MenuItem,
  Stack,
  TableBody,
  TableCell,
  TableHead,
  TableRow,
  TextField,
  Typography,
} from '@mui/material'
import { describeRequestError, useSession } from '../../auth/SessionProvider'
import FormActions from '../../components/ui/FormActions'
import PageState from '../../components/ui/PageState'
import SectionCard from '../../components/ui/SectionCard'
import ResponsiveTable from '../../components/ui/ResponsiveTable'
import {
  parseFlats,
  parseHousehold,
  requestJson,
  type FlatOption,
  type Household,
} from './residentApi'

export default function ResidentsPage({ societyId }: { societyId: string }) {
  const { session } = useSession()
  const [flats, setFlats] = useState<FlatOption[]>([])
  const [household, setHousehold] = useState<Household | null>(null)
  const [flatId, setFlatId] = useState('')
  const [form, setForm] = useState({
    username: '',
    fullName: '',
    email: '',
    phone: '',
    kind: 'Owner',
    effectiveFrom: '',
    effectiveUntil: '',
    reason: '',
    approvalRequestId: '',
  })
  const [loading, setLoading] = useState(true)
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [success, setSuccess] = useState<string | null>(null)

  const loadFlats = useCallback(async () => {
    if (!session) return
    setLoading(true)
    setError(null)
    try {
      const loaded = parseFlats(await requestJson(
        session.accessToken,
        `/societies/${societyId}/flats?page=1&pageSize=100`,
      ))
      setFlats(loaded)
      setFlatId((current) => current || loaded[0]?.id || '')
    } catch (reason) {
      setError(describeRequestError(reason))
    } finally {
      setLoading(false)
    }
  }, [session, societyId])

  const loadHousehold = useCallback(async () => {
    if (!session || !flatId) {
      setHousehold(null)
      return
    }
    try {
      setHousehold(parseHousehold(await requestJson(
        session.accessToken,
        `/societies/${societyId}/flats/${flatId}/household`,
      )))
    } catch (reason) {
      setHousehold(null)
      setError(describeRequestError(reason))
    }
  }, [flatId, session, societyId])

  useEffect(() => { void loadFlats() }, [loadFlats])
  useEffect(() => { void loadHousehold() }, [loadHousehold])

  const currentPrimary = useMemo(() => household?.primary ?? null, [household])

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!session || !flatId) return
    setSaving(true)
    setError(null)
    setSuccess(null)
    try {
      const created = await requestJson(
        session.accessToken,
        `/societies/${societyId}/flats/${flatId}/primary-resident`,
        {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({
            username: form.username.trim(),
            fullName: form.fullName.trim(),
            email: form.email.trim() || null,
            phone: form.phone.trim() || null,
            kind: form.kind,
            effectiveFrom: form.effectiveFrom,
            effectiveUntil: form.effectiveUntil || null,
            reason: form.reason.trim(),
            approvalRequestId: form.approvalRequestId.trim() || null,
          }),
        },
      )
      const temporaryPassword = typeof created === 'object' && created !== null &&
        'temporaryPassword' in created && typeof created.temporaryPassword === 'string'
        ? ` Temporary password: ${created.temporaryPassword}.`
        : ''
      setSuccess(
        `${form.fullName.trim()} now has a Person Profile, Account, and Household Assignment.${temporaryPassword}`,
      )
      setForm((current) => ({
        ...current,
        username: '',
        fullName: '',
        email: '',
        phone: '',
        effectiveUntil: '',
        reason: '',
        approvalRequestId: '',
      }))
      await loadHousehold()
    } catch (reason) {
      setError(describeRequestError(reason))
    } finally {
      setSaving(false)
    }
  }

  return (
    <Stack spacing={3}>
      <SectionCard
        title="Account, person, and household"
        description="Create one primary resident identity and assign it to a unit. Starting a new assignment preserves prior history."
      >
        {error && <PageState kind="error" message={error} />}
        {success && <PageState kind="success" message={success} />}
        {loading ? (
          <PageState kind="loading" title="Loading units" message="Preparing primary resident onboarding..." />
        ) : !flats.length ? (
          <PageState kind="empty" message="Create a unit before assigning a primary resident." />
        ) : (
          <Stack component="form" spacing={2.5} onSubmit={submit} className="setup-form">
            <TextField
              select
              label="Unit"
              required
              value={flatId}
              onChange={(event) => setFlatId(event.target.value)}
            >
              {flats.map((flat) => <MenuItem key={flat.id} value={flat.id}>{flat.label}</MenuItem>)}
            </TextField>
            {currentPrimary && (
              <Alert severity="info">
                Current primary: <strong>{currentPrimary.personName}</strong>
                {currentPrimary.username ? ` (${currentPrimary.username})` : ''}. Saving a replacement
                closes this assignment; the previous person history and account record are retained.
              </Alert>
            )}
            <Typography component="h4" fontWeight={700}>Account</Typography>
            <Box className="setup-form-grid">
              <TextField
                label="Username"
                required
                value={form.username}
                autoComplete="off"
                helperText="Use the society and unit prefix convention."
                onChange={(event) => setForm({ ...form, username: event.target.value })}
              />
              <TextField
                select
                label="Assignment kind"
                required
                value={form.kind}
                onChange={(event) => setForm({ ...form, kind: event.target.value })}
              >
                <MenuItem value="Owner">Owner</MenuItem>
                <MenuItem value="Tenant">Tenant</MenuItem>
              </TextField>
            </Box>
            <Typography component="h4" fontWeight={700}>Person profile</Typography>
            <Box className="setup-form-grid">
              <TextField label="Full name" required value={form.fullName}
                onChange={(event) => setForm({ ...form, fullName: event.target.value })} />
              <TextField label="Contact email (optional)" type="email" value={form.email}
                onChange={(event) => setForm({ ...form, email: event.target.value })} />
              <TextField label="Contact phone (optional)" value={form.phone}
                onChange={(event) => setForm({ ...form, phone: event.target.value })} />
            </Box>
            <Typography component="h4" fontWeight={700}>Household assignment</Typography>
            <Box className="setup-form-grid">
              <TextField label="Effective from" type="date" required InputLabelProps={{ shrink: true }}
                value={form.effectiveFrom}
                onChange={(event) => setForm({ ...form, effectiveFrom: event.target.value })} />
              <TextField label="Effective until (optional)" type="date" InputLabelProps={{ shrink: true }}
                value={form.effectiveUntil}
                onChange={(event) => setForm({ ...form, effectiveUntil: event.target.value })} />
              <TextField label="Reason" required value={form.reason}
                onChange={(event) => setForm({ ...form, reason: event.target.value })} />
              {form.kind === 'Tenant' && (
                <TextField label="Approved request ID" required value={form.approvalRequestId}
                  onChange={(event) => setForm({ ...form, approvalRequestId: event.target.value })} />
              )}
            </Box>
            <FormActions align="flex-start">
              <Button type="submit" variant="contained" disabled={saving}>
                {saving ? 'Creating assignment...' : 'Create household assignment'}
              </Button>
              <Button onClick={() => void loadHousehold()} disabled={saving}>Refresh household</Button>
            </FormActions>
          </Stack>
        )}
      </SectionCard>

      <SectionCard title="Current household" description="Only one effective primary assignment is active for a unit.">
        {!household || !household.primary ? (
          <PageState kind="empty" message="No primary resident is assigned to this unit." />
        ) : (
          <ResponsiveTable label="Current household" minWidth={720}>
            <TableHead>
              <TableRow>
                <TableCell>Person</TableCell>
                <TableCell>Username</TableCell>
                <TableCell>Kind</TableCell>
                <TableCell>Effective from</TableCell>
                <TableCell>Effective until</TableCell>
                <TableCell>Status</TableCell>
              </TableRow>
            </TableHead>
            <TableBody>
              <TableRow>
                <TableCell>{household.primary.personName}</TableCell>
                <TableCell>{household.primary.username ?? '—'}</TableCell>
                <TableCell><Chip size="small" label={household.primary.kind} /></TableCell>
                <TableCell>{household.primary.effectiveFrom || '—'}</TableCell>
                <TableCell>{household.primary.effectiveUntil ?? 'Current'}</TableCell>
                <TableCell>{household.primary.status}</TableCell>
              </TableRow>
            </TableBody>
          </ResponsiveTable>
        )}
      </SectionCard>
    </Stack>
  )
}
