import { useCallback, useEffect, useMemo, useState } from 'react'
import type { FormEvent } from 'react'
import {
  Box, Button, MenuItem, Paper, Stack, TableBody, TableCell, TableHead, TableRow,
  TextField, Typography,
} from '@mui/material'
import { apiRequest, describeRequestError, useSession } from '../../auth/SessionProvider'
import FormActions from '../../components/ui/FormActions'
import PageState from '../../components/ui/PageState'
import ResponsiveTable from '../../components/ui/ResponsiveTable'
import SectionCard from '../../components/ui/SectionCard'

type Resident = {
  id: string
  fullName: string
  email: string | null
  phone: string | null
  emergencyContact: string | null
  userId: string | null
  status: string
}

type Collection = { items: Resident[]; page: number; pageSize: number; total: number }

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null
}

function parseCollection(value: unknown): Collection {
  if (!isRecord(value) || !Array.isArray(value.items)) throw new Error('Invalid resident response.')
  return {
    items: value.items.map((item) => {
      if (!isRecord(item) || typeof item.id !== 'string' || typeof item.fullName !== 'string') {
        throw new Error('Invalid resident response.')
      }
      return {
        id: item.id,
        fullName: item.fullName,
        email: typeof item.email === 'string' ? item.email : null,
        phone: typeof item.phone === 'string' ? item.phone : null,
        emergencyContact: typeof item.emergencyContact === 'string' ? item.emergencyContact : null,
        userId: typeof item.userId === 'string' ? item.userId : null,
        status: typeof item.status === 'string' ? item.status : 'Active',
      }
    }),
    page: typeof value.page === 'number' ? value.page : 1,
    pageSize: typeof value.pageSize === 'number' ? value.pageSize : 20,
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
  if (!error && !success) return null
  return (
    <Stack spacing={1.25}>
      {error && <PageState kind="error" message={error} />}
      {success && <PageState kind="success" message={success} />}
    </Stack>
  )
}

function ResidentPanel({ societyId }: { societyId: string }) {
  const { session } = useSession()
  const [data, setData] = useState<Collection | null>(null)
  const [form, setForm] = useState({
    fullName: '', email: '', phone: '', emergencyContact: '', userId: '', status: 'Active',
  })
  const [editingResidentId, setEditingResidentId] = useState<string | null>(null)
  const [userOptions, setUserOptions] = useState<Array<{ id: string; email: string }>>([])
  const [loading, setLoading] = useState(true)
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [loadError, setLoadError] = useState<string | null>(null)
  const [success, setSuccess] = useState<string | null>(null)
  const [attempt, setAttempt] = useState(0)

  const load = useCallback(() => {
    if (!session) return
    setLoading(true)
    setError(null)
    setLoadError(null)
    requestJson(session.accessToken, `/societies/${societyId}/residents?page=1&pageSize=100`)
      .then(parseCollection).then(setData)
      .catch((reason: unknown) => {
        setData(null)
        setLoadError(describeRequestError(reason))
      })
      .finally(() => setLoading(false))
  }, [session, societyId])

  useEffect(load, [load, attempt])

  useEffect(() => {
    if (!session) return
    let active = true
    requestJson(session.accessToken, `/societies/${societyId}/users/options?role=FlatOwner&page=1&pageSize=100`)
      .then((value: unknown) => {
        if (!isRecord(value) || !Array.isArray(value.items)) throw new Error('Invalid response.')
        const parsed = value.items.map((item) => {
          if (!isRecord(item) || typeof item.id !== 'string' || typeof item.email !== 'string') {
            throw new Error('Invalid response.')
          }
          return { id: item.id, email: item.email }
        })
        if (active) setUserOptions(parsed)
      })
      .catch((reason: unknown) => {
        if (active) setError(describeRequestError(reason))
      })
    return () => { active = false }
  }, [session, societyId])

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!session) return
    setSaving(true)
    setError(null)
    setLoadError(null)
    setSuccess(null)
    try {
      await requestJson(
        session.accessToken,
        editingResidentId
          ? `/societies/${societyId}/residents/${editingResidentId}`
          : `/societies/${societyId}/residents`,
        {
        method: editingResidentId ? 'PATCH' : 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          ...form,
          email: form.email || null,
          phone: form.phone || null,
          emergencyContact: form.emergencyContact || null,
          userId: form.userId || null,
          status: form.status,
        }),
      })
      setEditingResidentId(null)
      setForm({ fullName: '', email: '', phone: '', emergencyContact: '', userId: '', status: 'Active' })
      setSuccess(editingResidentId ? 'Resident updated.' : 'Resident created.')
      setAttempt((value) => value + 1)
    } catch (reason) {
      setError(describeRequestError(reason))
    } finally {
      setSaving(false)
    }

  }

  function editResident(resident: Resident) {
    setEditingResidentId(resident.id)
    setForm({
      fullName: resident.fullName,
      email: resident.email ?? '',
      phone: resident.phone ?? '',
      emergencyContact: resident.emergencyContact ?? '',
      userId: resident.userId ?? '',
      status: resident.status,
    })
    setSuccess(null)
    setError(null)
  }

  function cancelEdit() {
    setEditingResidentId(null)
    setForm({ fullName: '', email: '', phone: '', emergencyContact: '', userId: '', status: 'Active' })
    setError(null)
  }

  return (
    <Stack spacing={3}>
      <SectionCard
        title="Resident register"
        description="Other residents see only fields enabled by the society's directory rules. Emergency contacts are never directory fields."
      >
        <Feedback error={error} success={success} />
        <Stack component="form" spacing={2.5} onSubmit={submit} className="setup-form">
          <Box className="setup-form-grid">
            <TextField label="Full name" required value={form.fullName}
              onChange={(event) => setForm({ ...form, fullName: event.target.value })} />
            <TextField label="Email" type="email" value={form.email}
              onChange={(event) => setForm({ ...form, email: event.target.value })} />
            <TextField label="Phone" value={form.phone}
              onChange={(event) => setForm({ ...form, phone: event.target.value })} />
            <TextField label="Emergency contact" value={form.emergencyContact}
              onChange={(event) => setForm({ ...form, emergencyContact: event.target.value })} />
            <TextField select label="Linked user (optional)" value={form.userId}
              onChange={(event) => setForm({ ...form, userId: event.target.value })}>
              <MenuItem value="">No linked account</MenuItem>
              {userOptions.map((user) => (
                <MenuItem key={user.id} value={user.id}>{user.email}</MenuItem>
              ))}
            </TextField>
            <TextField select label="Status" value={form.status} required
              onChange={(event) => setForm({ ...form, status: event.target.value })}>
              <MenuItem value="Active">Active</MenuItem>
              <MenuItem value="Inactive">Inactive</MenuItem>
            </TextField>
          </Box>
          <FormActions align="flex-start">
            <Button type="submit" variant="contained" disabled={saving}>
              {saving ? 'Saving...' : editingResidentId ? 'Update resident' : 'Add resident'}
            </Button>
            {editingResidentId &&
              <Button onClick={cancelEdit} disabled={saving}>Cancel edit</Button>}
          </FormActions>
        </Stack>
      </SectionCard>
      <SectionCard
        title="Visible directory"
        description="Authorized resident fields are shown exactly as returned by the current society scope."
      >
        {loading ? <PageState kind="loading" title="Loading directory" message="Fetching visible residents..." />
          : loadError && !data ? (
            <PageState
              kind="error"
              message={loadError}
              action={<Button color="inherit" onClick={() => setAttempt((value) => value + 1)}>Retry</Button>}
            />
          )
          : !data?.items.length ? <PageState kind="empty" message="No visible residents." />
            : <Stack component="ul" spacing={1.5} className="setup-records" sx={{ m: 0, p: 0, listStyle: 'none' }}>
              {data.items.map((resident) => (
              <Paper component="li" key={resident.id} variant="outlined" className="setup-record">
                <Stack direction="row" justifyContent="space-between" alignItems="flex-start" gap={1}>
                  <Typography fontWeight={600}>{resident.fullName}</Typography>
                  <Button size="small" onClick={() => editResident(resident)}>Edit</Button>
                </Stack>
                <Typography variant="caption" color={resident.status === 'Active' ? 'success.main' : 'text.secondary'}>
                  {resident.status}
                </Typography>
                <Typography color="text.secondary">
                  {[resident.email, resident.phone].filter(Boolean).join(' · ')}
                </Typography>
                {resident.emergencyContact && (
                  <Typography color="text.secondary">Emergency: {resident.emergencyContact}</Typography>
                )}
                {resident.userId && (
                  <Typography variant="caption" color="text.secondary">
                    Linked user: {userOptions.find((user) => user.id === resident.userId)?.email ?? 'Existing account'}
                  </Typography>
                )}
              </Paper>
              ))}
            </Stack>}
      </SectionCard>
    </Stack>
  )
}

function HistoryPanel({ societyId }: { societyId: string }) {
  const { session } = useSession()
  const [kind, setKind] = useState<'ownerships' | 'occupancies'>('ownerships')
  const [flatId, setFlatId] = useState('')
  const [residentId, setResidentId] = useState('')
  const [start, setStart] = useState('')
  const [end, setEnd] = useState('')
  const [occupantType, setOccupantType] = useState('Owner')
  const [error, setError] = useState<string | null>(null)
  const [listError, setListError] = useState<string | null>(null)
  const [success, setSuccess] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const [flats, setFlats] = useState<Array<{ id: string; label: string }>>([])
  const [residents, setResidents] = useState<Array<{ id: string; label: string }>>([])
  const [rows, setRows] = useState<Array<{
    id: string
    buildingName: string
    wingName: string
    flat: string
    owner: string | null
    occupiedDate: string | null
    occupationEndDate: string | null
  }>>([])
  const [optionsLoading, setOptionsLoading] = useState(true)
  const [filters, setFilters] = useState({
    buildingName: '', wingName: '', flat: '', owner: '', occupiedFrom: '', occupiedUntil: '',
  })

  const loadRelationships = useCallback(async () => {
    if (!session) return
    setOptionsLoading(true)
    setError(null)
    setListError(null)
    try {
      const value: unknown = await requestJson(
        session.accessToken, `/societies/${societyId}/flat-relationships`)
      if (!isRecord(value) || !Array.isArray(value.items) || !Array.isArray(value.flats) ||
          !Array.isArray(value.residents)) {
        throw new Error('Invalid relationship response.')
      }
      const parseOption = (item: unknown) => {
        if (!isRecord(item) || typeof item.id !== 'string' || typeof item.label !== 'string') {
          throw new Error('Invalid relationship option.')
        }
        return { id: item.id, label: item.label }
      }
      const parsedRows = value.items.map((item) => {
        if (!isRecord(item) || typeof item.id !== 'string' ||
            typeof item.buildingName !== 'string' || typeof item.wingName !== 'string' ||
            typeof item.flat !== 'string') {
          throw new Error('Invalid relationship row.')
        }
        return {
          id: item.id,
          buildingName: item.buildingName,
          wingName: item.wingName,
          flat: item.flat,
          owner: typeof item.owner === 'string' ? item.owner : null,
          occupiedDate: typeof item.occupiedDate === 'string' ? item.occupiedDate : null,
          occupationEndDate:
            typeof item.occupationEndDate === 'string' ? item.occupationEndDate : null,
        }
      })
      setFlats(value.flats.map(parseOption))
      setResidents(value.residents.map(parseOption))
      setRows(parsedRows)
    } catch (reason) {
      setFlats([])
      setResidents([])
      setRows([])
      const message = describeRequestError(reason)
      setListError(message)
    } finally {
      setOptionsLoading(false)
    }
  }, [session, societyId])

  useEffect(() => { void loadRelationships() }, [loadRelationships])

  const filteredRows = useMemo(() => rows.filter((row) => {
    const includes = (actual: string, expected: string) =>
      !expected || actual.toLocaleLowerCase().includes(expected.trim().toLocaleLowerCase())
    return includes(row.buildingName, filters.buildingName) &&
      includes(row.wingName, filters.wingName) &&
      includes(row.flat, filters.flat) &&
      includes(row.owner ?? 'Unassigned', filters.owner) &&
      (!filters.occupiedFrom || Boolean(row.occupiedDate && row.occupiedDate >= filters.occupiedFrom)) &&
      (!filters.occupiedUntil || Boolean(row.occupiedDate && row.occupiedDate <= filters.occupiedUntil))
  }), [filters, rows])

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!session) return
    setBusy(true)
    setError(null)
    setListError(null)
    setSuccess(null)
    try {
      const body = kind === 'ownerships'
        ? { residentId, effectiveFrom: start, effectiveUntil: end || null }
        : { residentId, occupantType, moveInDate: start, moveOutDate: end || null }
      await requestJson(session.accessToken, `/societies/${societyId}/flats/${flatId}/${kind}`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(body),
      })
      setSuccess('Historical relationship added. Existing history was preserved.')
      await loadRelationships()
    } catch (reason) {
      setError(describeRequestError(reason))
    } finally {
      setBusy(false)
    }
  }

  return (
    <SectionCard
      title="Flat relationships"
      description="Add ownership or occupancy periods without replacing prior history."
    >
      <Feedback error={listError ? null : error} success={success} />
      <Stack component="form" spacing={2.5} onSubmit={submit} className="setup-form">
        <TextField select label="History type" value={kind}
          onChange={(event) => setKind(event.target.value as 'ownerships' | 'occupancies')}>
          <MenuItem value="ownerships">Ownership</MenuItem>
          <MenuItem value="occupancies">Occupancy</MenuItem>
        </TextField>
        <Box className="setup-form-grid">
          <TextField
            select
            label="Flat"
            required
            value={flatId}
            disabled={optionsLoading || !flats.length}
            helperText={!optionsLoading && !flats.length ? 'No flats are available.' : undefined}
            onChange={(event) => setFlatId(event.target.value)}
          >
            {flats.map((flat) => (
              <MenuItem key={flat.id} value={flat.id}>{flat.label}</MenuItem>
            ))}
          </TextField>
          <TextField
            select
            label="Resident"
            required
            value={residentId}
            disabled={optionsLoading || !residents.length}
            helperText={!optionsLoading && !residents.length ? 'No residents are available.' : undefined}
            onChange={(event) => setResidentId(event.target.value)}
          >
            {residents.map((resident) => (
              <MenuItem key={resident.id} value={resident.id}>{resident.label}</MenuItem>
            ))}
          </TextField>
          <TextField label={kind === 'ownerships' ? 'Effective from' : 'Move-in date'}
            type="date" required InputLabelProps={{ shrink: true }} value={start}
            onChange={(event) => setStart(event.target.value)} />
          <TextField label={kind === 'ownerships' ? 'Effective until' : 'Move-out date'}
            type="date" InputLabelProps={{ shrink: true }} value={end}
            onChange={(event) => setEnd(event.target.value)} />
          {kind === 'occupancies' && (
            <TextField select label="Occupant type" value={occupantType}
              onChange={(event) => setOccupantType(event.target.value)}>
              <MenuItem value="Owner">Owner</MenuItem>
              <MenuItem value="Tenant">Tenant</MenuItem>
              <MenuItem value="FamilyMember">Family member</MenuItem>
            </TextField>
          )}
        </Box>
        <FormActions align="flex-start">
          <Button variant="contained" type="submit"
            disabled={busy || optionsLoading || !flatId || !residentId}>
            {busy ? 'Working...' : 'Save history'}
          </Button>
          <Button onClick={() => void loadRelationships()} disabled={busy || optionsLoading}>
            Refresh table
          </Button>
        </FormActions>
        <Box>
          <Typography component="h3" variant="h6" className="reskin-section-description">
            Flat relationship records
          </Typography>
          <Box className="setup-form-grid">
            <TextField label="Filter building" value={filters.buildingName}
              onChange={(event) => setFilters({ ...filters, buildingName: event.target.value })} />
            <TextField label="Filter wing" value={filters.wingName}
              onChange={(event) => setFilters({ ...filters, wingName: event.target.value })} />
            <TextField label="Filter flat" value={filters.flat}
              onChange={(event) => setFilters({ ...filters, flat: event.target.value })} />
            <TextField label="Filter owner" value={filters.owner}
              onChange={(event) => setFilters({ ...filters, owner: event.target.value })} />
            <TextField label="Occupied from" type="date" InputLabelProps={{ shrink: true }}
              value={filters.occupiedFrom}
              onChange={(event) => setFilters({ ...filters, occupiedFrom: event.target.value })} />
            <TextField label="Occupied until" type="date" InputLabelProps={{ shrink: true }}
              value={filters.occupiedUntil}
              onChange={(event) => setFilters({ ...filters, occupiedUntil: event.target.value })} />
          </Box>
          <FormActions align="flex-start">
            <Button onClick={() => setFilters({
              buildingName: '', wingName: '', flat: '', owner: '', occupiedFrom: '', occupiedUntil: '',
            })} disabled={!Object.values(filters).some(Boolean)}>
              Clear filters
            </Button>
          </FormActions>
          <Stack spacing={1.5}>
            {optionsLoading && <PageState kind="loading" title="Loading relationships" message="Preparing the flat relationship table..." />}
            {listError ? (
              <PageState
                kind="error"
                message={listError}
                action={<Button color="inherit" onClick={() => void loadRelationships()}>Retry</Button>}
              />
            )
            : !optionsLoading && !filteredRows.length ? (
              <PageState kind="empty" message={rows.length
                ? 'No relationship records match the selected filters.'
                : 'No flat records are available yet.'} />
            )
            : !optionsLoading && (
              <ResponsiveTable label="Flat relationships" minWidth={720}>
                <TableHead>
                  <TableRow>
                    <TableCell>Building name</TableCell>
                    <TableCell>Wing</TableCell>
                    <TableCell>Flat</TableCell>
                    <TableCell>Owner</TableCell>
                    <TableCell>Occupied date</TableCell>
                    <TableCell>Occupation end date</TableCell>
                  </TableRow>
                </TableHead>
                <TableBody>
                  {filteredRows.map((row) => (
                    <TableRow key={row.id}>
                      <TableCell>{row.buildingName}</TableCell>
                      <TableCell>{row.wingName}</TableCell>
                      <TableCell>{row.flat}</TableCell>
                      <TableCell>{row.owner ?? 'Unassigned'}</TableCell>
                      <TableCell>{row.occupiedDate ?? '—'}</TableCell>
                      <TableCell>
                        {row.occupiedDate ? row.occupationEndDate ?? 'Current' : '—'}
                      </TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </ResponsiveTable>
            )}
          </Stack>
        </Box>
      </Stack>
    </SectionCard>
  )
}

function PrivacyPanel({ societyId }: { societyId: string }) {
  const { session } = useSession()
  const [role, setRole] = useState('FlatOwner')
  const [field, setField] = useState('FullName')
  const [rules, setRules] = useState<Array<{ subject: string; permittedField: string; audienceRole: string }>>([])
  const [error, setError] = useState<string | null>(null)
  const [loadError, setLoadError] = useState<string | null>(null)
  const [success, setSuccess] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  async function load() {
    if (!session) return
    setBusy(true)
    try {
      const value: unknown = await requestJson(
        session.accessToken, `/societies/${societyId}/directory-visibility`)
      setRules(Array.isArray(value) ? value as typeof rules : [])
      setLoadError(null)
      setError(null)
    } catch (reason) {
      const message = describeRequestError(reason)
      setLoadError(message)
    } finally {
      setBusy(false)
    }
  }

  useEffect(() => { void load() }, [societyId])

  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!session) return
    const items = [...rules, { subject: 'Resident', permittedField: field, audienceRole: role }]
      .filter((item, index, all) => all.findIndex(other =>
        other.subject === item.subject && other.permittedField === item.permittedField &&
        other.audienceRole === item.audienceRole) === index)
    setBusy(true)
    setError(null)
    setLoadError(null)
    setSuccess(null)
    try {
      await requestJson(session.accessToken, `/societies/${societyId}/directory-visibility`, {
        method: 'PUT',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ items }),
      })
      setRules(items)
      setSuccess('Directory visibility updated.')
    } catch (reason) {
      setError(describeRequestError(reason))
    } finally {
      setBusy(false)
    }
  }

  return (
    <SectionCard
      title="Directory privacy"
      description="Fields remain hidden by default. Emergency contacts, documents, and financial data cannot be enabled as directory fields."
    >
      <Feedback error={loadError ? null : error} success={success} />
      <Stack component="form" spacing={2.5} onSubmit={save} className="setup-form">
        <Box className="setup-form-grid">
          <TextField select label="Audience role" value={role} onChange={(event) => setRole(event.target.value)}>
            <MenuItem value="FlatOwner">Flat owner</MenuItem>
            <MenuItem value="Tenant">Tenant</MenuItem>
            <MenuItem value="CommitteeMember">Committee member</MenuItem>
            <MenuItem value="MaintenanceStaff">Maintenance staff</MenuItem>
            <MenuItem value="Treasurer">Treasurer</MenuItem>
          </TextField>
          <TextField select label="Permitted field" value={field} onChange={(event) => setField(event.target.value)}>
            <MenuItem value="FullName">Full name</MenuItem>
            <MenuItem value="Email">Email</MenuItem>
            <MenuItem value="Phone">Phone</MenuItem>
          </TextField>
        </Box>
        <FormActions align="flex-start">
          <Button type="submit" variant="contained" disabled={busy}>
            {busy ? 'Updating...' : 'Add visibility rule'}
          </Button>
        </FormActions>
        <Box>
          <Typography component="h3" variant="h6" className="reskin-section-description">
            Current visibility rules
          </Typography>
          <Stack spacing={1.5}>
            {busy && <PageState kind="loading" title="Processing rules" message="Please wait while directory visibility is processed." />}
            {loadError ? (
              <PageState
                kind="error"
                message={loadError}
                action={<Button color="inherit" onClick={() => void load()}>Retry</Button>}
              />
            )
            : !busy && !rules.length ? <PageState kind="empty" message="No directory visibility rules are currently available." />
            : <Stack component="ul" spacing={1.5} sx={{ m: 0, p: 0, listStyle: 'none' }}>
              {rules.map((item) => (
                <Paper
                  component="li"
                  key={`${item.audienceRole}-${item.permittedField}`}
                  variant="outlined"
                  className="setup-record"
                >
                  <Typography>{item.audienceRole} · {item.permittedField}</Typography>
                </Paper>
              ))}
            </Stack>}
          </Stack>
        </Box>
      </Stack>
    </SectionCard>
  )
}

function DocumentPanel({ societyId }: { societyId: string }) {
  const { session } = useSession()
  const [residentId, setResidentId] = useState('')
  const [file, setFile] = useState<File | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [success, setSuccess] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!session || !file) return
    setBusy(true)
    setError(null)
    setSuccess(null)
    try {
      const data = new FormData()
      data.append('ownerType', 'Resident')
      data.append('ownerId', residentId)
      data.append('file', file)
      await apiRequest(`/societies/${societyId}/documents`, {
        method: 'POST',
        headers: { Authorization: `Bearer ${session.accessToken}` },
        body: data,
      })
      setFile(null)
      setSuccess('Document uploaded. It was not malware-scanned and remains private.')
    } catch (reason) {
      setError(describeRequestError(reason))
    } finally {
      setBusy(false)
    }
  }

  return (
    <SectionCard title="Private resident documents">
      <PageState
        kind="warning"
        title="Upload requirements"
        message="Allowed formats: PDF, JPEG, PNG, DOCX, XLSX, maximum 5 MB. Files are validated but are not malware-scanned in the MVP."
      />
      <Feedback error={error} success={success} />
      <Stack component="form" spacing={2.5} onSubmit={submit} className="setup-form">
        <TextField label="Resident ID" required value={residentId}
          onChange={(event) => setResidentId(event.target.value)} />
        <Button component="label" variant="outlined">
          {file?.name ?? 'Choose document'}
          <input type="file" hidden accept=".pdf,.jpg,.jpeg,.png,.docx,.xlsx"
            onChange={(event) => setFile(event.target.files?.[0] ?? null)} />
        </Button>
        <FormActions align="flex-start">
          <Button type="submit" variant="contained" disabled={busy || !file}>
            {busy ? 'Uploading...' : 'Upload private document'}
          </Button>
        </FormActions>
      </Stack>
    </SectionCard>
  )
}

export default function ResidentsPage({
  societyId,
  section = 'register',
}: {
  societyId: string
  section?: 'register' | 'history' | 'privacy' | 'documents'
}) {
  return (
    <Stack spacing={2}>
      {section === 'register' && <ResidentPanel societyId={societyId} />}
      {section === 'history' && <HistoryPanel societyId={societyId} />}
      {section === 'privacy' && <PrivacyPanel societyId={societyId} />}
      {section === 'documents' && <DocumentPanel societyId={societyId} />}
    </Stack>
  )
}
