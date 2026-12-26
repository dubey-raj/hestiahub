import { Component, useCallback, useEffect, useMemo, useRef, useState } from 'react'
import type { FormEvent, ReactNode } from 'react'
import {
  Alert,
  Box,
  Button,
  Checkbox,
  FormControlLabel,
  MenuItem,
  Stack,
  TableBody,
  TableCell,
  TableHead,
  TableRow,
  TextField,
  Typography,
} from '@mui/material'
import type { PaletteMode } from '@mui/material'
import { apiRequest, describeRequestError, rolesForSociety, useSession } from '../../auth/SessionProvider'
import ResidentsPage from '../residents/ResidentsPage'
import ResidentHistoryPage from '../residents/ResidentHistoryPage'
import HouseholdPage from '../residents/HouseholdPage'
import TenantOnboardingPage from '../residents/TenantOnboardingPage'
import TenantApprovalsPage from '../residents/TenantApprovalsPage'
import ResidentDirectoryPage from '../residents/ResidentDirectoryPage'
import MyFlatsPage from '../residents/MyFlatsPage'
import InvoicesPage from '../billing/InvoicesPage'
import PaymentsPage from '../payments/PaymentsPage'
import DashboardPage from '../reports/DashboardPage'
import FormActions from '../../components/ui/FormActions'
import PageState from '../../components/ui/PageState'
import ResponsiveTable from '../../components/ui/ResponsiveTable'
import SectionCard from '../../components/ui/SectionCard'
import AppShell from '../../components/app-shell/AppShell'
import PasswordChangePage from '../../auth/PasswordChangePage'
import AccountProfilePage from '../../auth/AccountProfilePage'
import {
  getWorkspaceNavigation,
  type WorkspaceDestination,
} from '../../components/app-shell/navigation'

export type SocietySelectionItem = { id: string; name: string }

type SocietySetupPageProps = {
  society: SocietySelectionItem | null
  onBack: () => void
  mode: PaletteMode
  onToggleTheme: () => void
  onSignOut: () => void
  signingOut: boolean
}

type SocietyProfile = {
  id: string
  name: string
  address: string
  financialYearDefinition: string
  status: string
}

type FieldDefinition = {
  name: string
  label: string
  required?: boolean
  type?: 'text' | 'number' | 'date' | 'select'
  options?: Array<string | { value: string; label: string }>
}

type UserOption = { id: string; username: string; email: string | undefined }

function roleLabel(role: string) {
  if (role === 'SocietyAdministrator') return 'SocietyAdministrator (Secretary)'
  if (role === 'FlatOwner') return 'FlatOwner (Member)'
  return role
}

type Collection<T> = { items: T[]; page: number; pageSize: number; total: number }
type BuildingLookup = { id: string; name: string }
type WingLookup = { id: string; buildingId: string; name: string }
type FloorLookup = { id: string; wingId: string; name: string }
type FlatLookup = {
  id: string
  floorId: string
  identifier: string
  type: string
  area: number
  parkingCount: number
  usesSharedParking: boolean
  occupancyStatus: string
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null
}

function readString(value: unknown, key: string): string {
  if (!isRecord(value) || typeof value[key] !== 'string' || !value[key].trim()) {
    throw new Error('Invalid response.')
  }
  return value[key]
}

function parseCollection(value: unknown, parseItem: (item: unknown) => Record<string, unknown>) {
  if (!isRecord(value) || !Array.isArray(value.items)) throw new Error('Invalid response.')
  return {
    items: value.items.map(parseItem),
    page: typeof value.page === 'number' ? value.page : 1,
    pageSize: typeof value.pageSize === 'number' ? value.pageSize : value.items.length || 20,
    total: typeof value.total === 'number' ? value.total : value.items.length,
  }
}

function parseProfile(value: unknown): SocietyProfile {
  return {
    id: readString(value, 'id'),
    name: readString(value, 'name'),
    address: readString(value, 'address'),
    financialYearDefinition: readString(value, 'financialYearDefinition'),
    status: readString(value, 'status'),
  }
}

async function authenticatedJson(
  token: string,
  path: string,
  options: RequestInit = {},
): Promise<unknown> {
  const response = await apiRequest(path, {
    ...options,
    headers: { Authorization: `Bearer ${token}`, ...options.headers },
  })
  if (response.status === 204) return null
  return response.json()
}

function PageHeader({ title, onBack }: { title: string; onBack: () => void }) {
  const ref = useRef<HTMLHeadingElement>(null)
  useEffect(() => { ref.current?.focus() }, [])
  return (
    <Stack direction={{ xs: 'column', sm: 'row' }} justifyContent="space-between" gap={2}>
      <Box>
        <Typography component="p" className="eyebrow">SOCIETY ADMINISTRATION</Typography>
        <Typography component="h3" ref={ref} tabIndex={-1} className="setup-title text-gray-800">
          {title}
        </Typography>
      </Box>
      <Button onClick={onBack}>Back to societies</Button>
    </Stack>
  )
}

export function RegistrationForm({ onCreated }: {
  onCreated: (society: SocietySelectionItem) => void
}) {
  const { session } = useSession()
  const [values, setValues] = useState({
    prefix: '',
    name: '',
    address: '',
    financialYearDefinition: '',
  })
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [created, setCreated] = useState<{
    society: SocietySelectionItem
    username: string
    temporaryPassword: string
  } | null>(null)

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!session) return
    setBusy(true)
    setError(null)
    try {
      const created = await authenticatedJson(session.accessToken, '/societies', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(values),
      })
      if (!isRecord(created) || !isRecord(created.administrator)) {
        throw new Error('Invalid response.')
      }
      setCreated({
        society: { id: readString(created, 'id'), name: readString(created, 'name') },
        username: readString(created.administrator, 'username'),
        temporaryPassword: readString(created.administrator, 'temporaryPassword'),
      })
    } catch (reason) {
      setError(describeRequestError(reason))
    } finally {
      setBusy(false)
    }
  }

  return (
    <SectionCard
      title="Register a society"
      description="Create the society and its society-prefixed administrator Account in one step."
    >
      {error && <PageState kind="error" message={error} />}
      {created && (
        <Alert severity="warning">
          <Stack spacing={1}>
            <Typography>
              Administrator username: <strong>{created.username}</strong>
            </Typography>
            <Typography>
              Temporary password: <strong>{created.temporaryPassword}</strong>
            </Typography>
            <Typography variant="body2">
              Give these credentials to the intended administrator once. The password
              must be changed at first sign-in and is not shown again.
            </Typography>
            <Button
              variant="outlined"
              onClick={() => onCreated(created.society)}
              sx={{ alignSelf: 'flex-start' }}
            >
              Continue to society
            </Button>
          </Stack>
        </Alert>
      )}
      <Stack component="form" spacing={2.5} onSubmit={submit} className="setup-form">
        <TextField label="Society prefix" required value={values.prefix}
          helperText="Used in usernames, for example greenfields_admin"
          onChange={(event) => setValues({ ...values, prefix: event.target.value })}
          disabled={busy} />
        <TextField label="Society name" required value={values.name}
          onChange={(event) => setValues({ ...values, name: event.target.value })} disabled={busy} />
        <TextField label="Address" required multiline minRows={2} value={values.address}
          onChange={(event) => setValues({ ...values, address: event.target.value })} disabled={busy} />
        <TextField label="Financial year" required value={values.financialYearDefinition}
          helperText="For example: April-March"
          onChange={(event) => setValues({ ...values, financialYearDefinition: event.target.value })}
          disabled={busy} />
        <FormActions align="flex-start">
          <Button type="submit" variant="contained" disabled={busy || created !== null}>
            {busy ? 'Registering...' : 'Register society'}
          </Button>
        </FormActions>
      </Stack>
    </SectionCard>
  )
}

function ProfilePanel({ society }: { society: SocietySelectionItem }) {
  const { session } = useSession()
  const [profile, setProfile] = useState<SocietyProfile | null>(null)
  const [values, setValues] = useState({ name: '', address: '', financialYearDefinition: '' })
  const [loading, setLoading] = useState(true)
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [attempt, setAttempt] = useState(0)

  const load = useCallback(() => {
    if (!session) return
    setLoading(true)
    setError(null)
    authenticatedJson(session.accessToken, `/societies/${society.id}`)
      .then(parseProfile)
      .then((loaded) => {
        setProfile(loaded)
        setValues({
          name: loaded.name,
          address: loaded.address,
          financialYearDefinition: loaded.financialYearDefinition,
        })
      })
      .catch((reason: unknown) => setError(describeRequestError(reason)))
      .finally(() => setLoading(false))
  }, [session, society.id])

  useEffect(load, [load, attempt])

  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!session) return
    setSaving(true)
    setError(null)
    try {
      await authenticatedJson(session.accessToken, `/societies/${society.id}`, {
        method: 'PATCH',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(values),
      })
      setAttempt((value) => value + 1)
    } catch (reason) {
      setError(describeRequestError(reason))
    } finally {
      setSaving(false)
    }
  }

  return (
    <SectionCard title="Society profile">
      <Stack spacing={2.5}>
        {loading ? (
          <PageState kind="loading" message="Loading profile..." />
        ) : error && !profile ? (
          <PageState
            kind="error"
            message={error}
            action={<Button color="inherit" onClick={() => setAttempt((value) => value + 1)}>Retry</Button>}
          />
        ) : (
          <>
            {profile && <PageState kind="ready" message={`Status: ${profile.status}`} />}
            {error && <PageState kind="error" message={error} />}
            <Stack component="form" spacing={2.5} onSubmit={save} className="setup-form">
              <TextField label="Society name" required value={values.name}
                onChange={(event) => setValues({ ...values, name: event.target.value })} disabled={saving} />
              <TextField label="Address" required multiline minRows={2} value={values.address}
                onChange={(event) => setValues({ ...values, address: event.target.value })} disabled={saving} />
              <TextField label="Financial year" required value={values.financialYearDefinition}
                onChange={(event) => setValues({ ...values, financialYearDefinition: event.target.value })}
                disabled={saving} />
              <FormActions align="flex-start">
                <Button type="submit" variant="contained" disabled={saving}>
                  {saving ? 'Saving...' : 'Save profile'}
                </Button>
              </FormActions>
            </Stack>
          </>
        )}
      </Stack>
    </SectionCard>
  )
}

function SocietyUserForm({ societyId, onCreated }: {
  societyId: string
  onCreated: (userId: string) => void
}) {
  const { session } = useSession()
  const [form, setForm] = useState({
    username: '', email: '', role: 'Treasurer', effectiveFrom: '', effectiveUntil: '',
  })
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [success, setSuccess] = useState<string | null>(null)

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!session) return
    setBusy(true)
    setError(null)
    setSuccess(null)
    try {
      const created = await authenticatedJson(
        session.accessToken,
        `/societies/${societyId}/users`,
        {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({
            ...form,
            email: form.email.trim(),
            effectiveUntil: form.effectiveUntil || null,
          }),
        },
      )
      const userId = readString(created, 'userId')
      const temporaryPassword = readString(created, 'temporaryPassword')
      setSuccess(
        `Account ${form.username.trim()} created. Temporary password: ${temporaryPassword}. ` +
        'It will be required to change at first sign-in.',
      )
      setForm({ ...form, username: '', email: '' })
      onCreated(userId)
    } catch (reason) {
      setError(describeRequestError(reason))
    } finally {
      setBusy(false)
    }
  }

  return (
    <SectionCard
      title="Create society user"
      description="Create a new login account and assign its society role in one step. The temporary password is not retained by this screen."
    >
      {error && <PageState kind="error" message={error} />}
      {success && <PageState kind="success" message={success} />}
      <Stack component="form" spacing={2.5} onSubmit={submit} className="setup-form">
        <Box className="setup-form-grid">
          <TextField label="Username" autoComplete="username" required
            value={form.username} disabled={busy}
            onChange={(event) => setForm({ ...form, username: event.target.value })} />
          <TextField label="Contact email (optional)" type="email" autoComplete="email"
            value={form.email} disabled={busy}
            onChange={(event) => setForm({ ...form, email: event.target.value })} />
          <TextField select label="Society role" required value={form.role} disabled={busy}
            onChange={(event) => setForm({ ...form, role: event.target.value })}>
            {['SocietyAdministrator', 'Treasurer', 'CommitteeMember', 'FlatOwner', 'Tenant', 'MaintenanceStaff']
              .map((role) => <MenuItem key={role} value={role}>{roleLabel(role)}</MenuItem>)}
          </TextField>
          <TextField label="Effective from" type="date" required value={form.effectiveFrom}
            InputLabelProps={{ shrink: true }} disabled={busy}
            onChange={(event) => setForm({ ...form, effectiveFrom: event.target.value })} />
          <TextField label="Effective until (optional)" type="date" value={form.effectiveUntil}
            InputLabelProps={{ shrink: true }} disabled={busy}
            onChange={(event) => setForm({ ...form, effectiveUntil: event.target.value })} />
        </Box>
        <FormActions align="flex-start">
          <Button type="submit" variant="contained" disabled={busy}>
            {busy ? 'Creating...' : 'Create user and assign role'}
          </Button>
        </FormActions>
      </Stack>
    </SectionCard>
  )
}

function MembershipPanel({ societyId }: { societyId: string }) {
  const { session } = useSession()
  const [options, setOptions] = useState<UserOption[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [attempt, setAttempt] = useState(0)
  const [resetUserId, setResetUserId] = useState('')
  const [resetting, setResetting] = useState(false)
  const [resetPassword, setResetPassword] = useState<string | null>(null)
  const base = `/societies/${societyId}`

  useEffect(() => {
    if (!session) return
    let active = true
    setLoading(true)
    setError(null)
    loadAllRecords(session.accessToken, `${base}/users/options`, (item) => ({
      id: readString(item, 'id'),
      username: readString(item, 'username'),
      email: typeof item === 'object' && item !== null && 'email' in item &&
        typeof item.email === 'string' ? item.email : undefined,
    }))
      .then((loaded) => { if (active) setOptions(loaded) })
      .catch((reason: unknown) => { if (active) setError(describeRequestError(reason)) })
      .finally(() => { if (active) setLoading(false) })
    return () => { active = false }
  }, [attempt, base, session])

  const userNames = useMemo(
    () => new Map(options.map((item) => [item.id, item.username])),
    [options],
  )

  async function resetSelectedPassword() {
    if (!session || !resetUserId) return
    setResetting(true)
    setError(null)
    setResetPassword(null)
    try {
      const result = await authenticatedJson(
        session.accessToken,
        `/platform/accounts/${resetUserId}/password/reset`,
        { method: 'POST' },
      )
      setResetPassword(readString(result, 'temporaryPassword'))
    } catch (reason) {
      setError(describeRequestError(reason))
    } finally {
      setResetting(false)
    }
  }

  return (
    <Stack spacing={3}>
      <SocietyUserForm
        societyId={societyId}
        onCreated={() => setAttempt((value) => value + 1)}
      />
      {loading ? (
        <PageState kind="loading" title="Loading existing users" message="Preparing the user list..." />
      ) : error ? (
        <PageState
          kind="error"
          message={error}
          action={<Button color="inherit" onClick={() => setAttempt((value) => value + 1)}>Retry</Button>}
        />
      ) : (
        <ResourcePanel
          key={attempt}
          title="Accounts"
          path={`${base}/memberships`}
          description="Edit the current society account role and effective period."
          fields={[
            { name: 'userId', label: 'Username', required: true },
            { name: 'role', label: 'Role', type: 'select', required: true, options: ['SocietyAdministrator', 'Treasurer', 'CommitteeMember', 'FlatOwner', 'Tenant', 'MaintenanceStaff'] },
            { name: 'effectiveFrom', label: 'Effective from', type: 'date', required: true },
            { name: 'effectiveUntil', label: 'Effective until', type: 'date' },
          ]}
          display={(item) => `${userNames.get(readString(item, 'userId')) ?? readString(item, 'userId')} · ${readString(item, 'role')}`}
          editable
          hideCreate
          idField="membershipId"
          updatePath={(item) => `${base}/memberships/${readString(item, 'membershipId')}`}
          formatValue={(field, item) =>
            field.name === 'userId'
              ? userNames.get(String(item.userId)) ?? String(item.userId ?? '—')
              : item[field.name] === null || item[field.name] === undefined
                ? '—'
                : String(item[field.name])}
        />
      )}
      {session?.isPlatformAdmin && (
        <SectionCard
          title="Reset user password"
          description="Generate a one-time temporary password. The user must replace it before normal sign-in."
        >
          {resetPassword && (
            <Alert severity="warning">
              Temporary password: <strong>{resetPassword}</strong>. Copy it now; it is not
              shown again.
            </Alert>
          )}
          <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2} alignItems="center">
            <TextField
              select
              fullWidth
              label="User"
              value={resetUserId}
              onChange={(event) => {
                setResetUserId(event.target.value)
                setResetPassword(null)
              }}
              disabled={resetting}
            >
              {options.map((option) => (
                <MenuItem key={option.id} value={option.id}>
                  {option.username}
                </MenuItem>
              ))}
            </TextField>
            <Button
              variant="contained"
              disabled={!resetUserId || resetting}
              onClick={resetSelectedPassword}
            >
              {resetting ? 'Resetting...' : 'Reset password'}
            </Button>
          </Stack>
        </SectionCard>
      )}
    </Stack>
  )
}

async function loadAllRecords<T>(
  token: string,
  path: string,
  parse: (item: Record<string, unknown>) => T,
): Promise<T[]> {
  const records: T[] = []
  let page = 1
  while (true) {
    const value = await authenticatedJson(token, `${path}?page=${page}&pageSize=100`)
    const result = parseCollection(value, (item) => {
      if (!isRecord(item)) throw new Error('Invalid response.')
      return item
    })
    records.push(...result.items.map(parse))
    if (page * result.pageSize >= result.total) return records
    page += 1
  }
}

function usePremisesLookups(societyId: string) {
  const { session } = useSession()
  const [buildings, setBuildings] = useState<BuildingLookup[]>([])
  const [wings, setWings] = useState<WingLookup[]>([])
  const [floors, setFloors] = useState<FloorLookup[]>([])
  const [flats, setFlats] = useState<FlatLookup[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [attempt, setAttempt] = useState(0)
  const base = `/societies/${societyId}`

  useEffect(() => {
    if (!session) return
    let active = true
    setLoading(true)
    setError(null)
    Promise.all([
      loadAllRecords(session.accessToken, `${base}/buildings`, (item) => ({
        id: readString(item, 'id'), name: readString(item, 'name'),
      })),
      loadAllRecords(session.accessToken, `${base}/wings`, (item) => ({
        id: readString(item, 'id'), buildingId: readString(item, 'buildingId'),
        name: readString(item, 'name'),
      })),
      loadAllRecords(session.accessToken, `${base}/floors`, (item) => ({
        id: readString(item, 'id'), wingId: readString(item, 'wingId'),
        name: readString(item, 'name'),
      })),
      loadAllRecords(session.accessToken, `${base}/flats`, (item) => ({
        id: readString(item, 'id'), floorId: readString(item, 'floorId'),
        identifier: readString(item, 'identifier'),
        type: readString(item, 'type'),
        area: Number(item.area),
        parkingCount: typeof item.parkingCount === 'number' ? item.parkingCount : 0,
        usesSharedParking: item.usesSharedParking === true,
        occupancyStatus: readString(item, 'occupancyStatus'),
      })),
    ])
      .then(([loadedBuildings, loadedWings, loadedFloors, loadedFlats]) => {
        if (!active) return
        setBuildings(loadedBuildings)
        setWings(loadedWings)
        setFloors(loadedFloors)
        setFlats(loadedFlats)
      })
      .catch((reason: unknown) => {
        if (active) setError(describeRequestError(reason))
      })
      .finally(() => {
        if (active) setLoading(false)
      })
    return () => { active = false }
  }, [attempt, base, session])

  return {
    buildings, wings, floors, flats, loading, error,
    refresh: () => setAttempt((value) => value + 1),
  }
}

function PremisesPanel({ societyId, kind }: {
  societyId: string
  kind: 'wings' | 'floors' | 'flats'
}) {
  const { session } = useSession()
  const lookups = usePremisesLookups(societyId)
  const [buildingId, setBuildingId] = useState('')
  const [wingId, setWingId] = useState('')
  const [floorId, setFloorId] = useState('')
  const [name, setName] = useState('')
  const [identifier, setIdentifier] = useState('')
  const [type, setType] = useState('')
  const [area, setArea] = useState('')
  const [parkingCount, setParkingCount] = useState('0')
  const [usesSharedParking, setUsesSharedParking] = useState(false)
  const [occupancyStatus, setOccupancyStatus] = useState('Vacant')
  const [saving, setSaving] = useState(false)
  const [updatingFlatId, setUpdatingFlatId] = useState<string | null>(null)
  const [saveError, setSaveError] = useState<string | null>(null)
  const base = `/societies/${societyId}`

  const availableWings = useMemo(
    () => lookups.wings.filter((item) => item.buildingId === buildingId),
    [buildingId, lookups.wings],
  )
  const availableFloors = useMemo(
    () => lookups.floors.filter((item) => item.wingId === wingId),
    [wingId, lookups.floors],
  )
  const buildingNames = useMemo(
    () => new Map(lookups.buildings.map((item) => [item.id, item.name])),
    [lookups.buildings],
  )
  const wingLookup = useMemo(
    () => new Map(lookups.wings.map((item) => [item.id, item])),
    [lookups.wings],
  )
  const floorLookup = useMemo(
    () => new Map(lookups.floors.map((item) => [item.id, item])),
    [lookups.floors],
  )
  const title = kind === 'wings' ? 'Wings' : kind === 'floors' ? 'Floors' : 'Flats'
  const records = kind === 'wings' ? lookups.wings : kind === 'floors' ? lookups.floors : lookups.flats
  const parentReady = kind === 'wings' ? Boolean(buildingId) : kind === 'floors' ? Boolean(wingId) : Boolean(floorId)

  function recordLabel(item: WingLookup | FloorLookup | FlatLookup) {
    if ('buildingId' in item) {
      return `${buildingNames.get(item.buildingId) ?? 'Unknown building'} · ${item.name}`
    }
    if ('wingId' in item) {
      const wing = wingLookup.get(item.wingId)
      const building = wing ? buildingNames.get(wing.buildingId) : undefined
      return `${building ?? 'Unknown building'} · ${wing?.name ?? 'Unknown wing'} · ${item.name}`
    }
    const floor = floorLookup.get(item.floorId)
    const wing = floor ? wingLookup.get(floor.wingId) : undefined
    const building = wing ? buildingNames.get(wing.buildingId) : undefined
    return `${building ?? 'Unknown building'} · ${wing?.name ?? 'Unknown wing'} · ${floor?.name ?? 'Unknown floor'} · ${item.identifier} · ${item.usesSharedParking ? 'Shared parking' : 'No shared parking'}`
  }

  async function updateSharedParking(flat: FlatLookup, usesSharedParking: boolean) {
    if (!session) return
    setUpdatingFlatId(flat.id)
    setSaveError(null)
    try {
      await authenticatedJson(session.accessToken, `${base}/flats/${flat.id}`, {
        method: 'PATCH',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          floorId: flat.floorId,
          identifier: flat.identifier,
          type: flat.type,
          area: flat.area,
          parkingCount: usesSharedParking ? Math.max(1, flat.parkingCount) : 0,
          usesSharedParking,
          occupancyStatus: flat.occupancyStatus,
        }),
      })
      lookups.refresh()
    } catch (reason) {
      setSaveError(describeRequestError(reason))
    } finally {
      setUpdatingFlatId(null)
    }
  }

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!session || !parentReady) return
    setSaving(true)
    setSaveError(null)
    const payload = kind === 'wings'
      ? { buildingId, name }
      : kind === 'floors'
        ? { wingId, name }
        : { floorId, identifier, type, area: Number(area),
          parkingCount: usesSharedParking ? Number(parkingCount) || 1 : 0,
          usesSharedParking,
          occupancyStatus }
    try {
      await authenticatedJson(session.accessToken, `${base}/${kind}`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(payload),
      })
      setName('')
      setIdentifier('')
      setType('')
      setArea('')
      setParkingCount('0')
      setUsesSharedParking(false)
      setOccupancyStatus('Vacant')
      lookups.refresh()
    } catch (reason) {
      setSaveError(describeRequestError(reason))
    } finally {
      setSaving(false)
    }

  }

  return (
    <Stack spacing={3}>
      <SectionCard
        title={title}
        description={kind === 'wings'
          ? 'Select a building by name, then create the wing.'
          : kind === 'floors'
            ? 'Select a building and wing by name, then create the floor.'
            : 'Select a building, wing, and floor by name, then create the flat.'}
      >
        {(lookups.error || saveError) && (
          <PageState
            kind="error"
            message={saveError ?? lookups.error ?? ''}
            action={!saving ? <Button color="inherit" onClick={lookups.refresh}>Retry</Button> : undefined}
          />
        )}
        {lookups.loading ? (
          <PageState kind="loading" title="Loading premises" message="Preparing parent selections..." />
        ) : (
          <Stack component="form" spacing={2.5} onSubmit={submit} className="setup-form">
            <Box className="setup-form-grid">
              <TextField
                select
                label="Building"
                required
                value={buildingId}
                disabled={saving || !lookups.buildings.length}
                helperText={!lookups.buildings.length ? 'Create a building first.' : undefined}
                onChange={(event) => {
                  setBuildingId(event.target.value)
                  setWingId('')
                  setFloorId('')
                }}
              >
                {lookups.buildings.map((item) => <MenuItem key={item.id} value={item.id}>{item.name}</MenuItem>)}
              </TextField>
              {kind !== 'wings' && (
                <TextField
                  select
                  label="Wing"
                  required
                  value={wingId}
                  disabled={saving || !buildingId || !availableWings.length}
                  helperText={buildingId && !availableWings.length ? 'No wings are available for this building.' : undefined}
                  onChange={(event) => {
                    setWingId(event.target.value)
                    setFloorId('')
                  }}
                >
                  {availableWings.map((item) => <MenuItem key={item.id} value={item.id}>{item.name}</MenuItem>)}
                </TextField>
              )}
              {kind === 'flats' && (
                <TextField
                  select
                  label="Floor"
                  required
                  value={floorId}
                  disabled={saving || !wingId || !availableFloors.length}
                  helperText={wingId && !availableFloors.length ? 'No floors are available for this wing.' : undefined}
                  onChange={(event) => setFloorId(event.target.value)}
                >
                  {availableFloors.map((item) => <MenuItem key={item.id} value={item.id}>{item.name}</MenuItem>)}
                </TextField>
              )}
              {kind !== 'flats' ? (
                <TextField
                  label={kind === 'wings' ? 'Wing name' : 'Floor name'}
                  required
                  value={name}
                  disabled={saving}
                  onChange={(event) => setName(event.target.value)}
                />
              ) : (
                <>
                  <TextField label="Flat identifier" required value={identifier} disabled={saving}
                    onChange={(event) => setIdentifier(event.target.value)} />
                  <TextField label="Flat type" required value={type} disabled={saving}
                    onChange={(event) => setType(event.target.value)} />
                  <TextField label="Area (sq. ft.)" type="number" required value={area} disabled={saving}
                    onChange={(event) => setArea(event.target.value)} />
                  <FormControlLabel
                    control={<Checkbox checked={usesSharedParking}
                      onChange={(event) => {
                        setUsesSharedParking(event.target.checked)
                        if (event.target.checked && Number(parkingCount) < 1) setParkingCount('1')
                        if (!event.target.checked) setParkingCount('0')
                      }} />}
                    label="Uses shared parking"
                  />
                  <TextField label="Parking allocation count" type="number" required
                    value={parkingCount} inputProps={{ min: usesSharedParking ? 1 : 0, step: 1 }}
                    disabled={saving || !usesSharedParking}
                    onChange={(event) => setParkingCount(event.target.value)} />
                  <TextField select label="Unit status" required value={occupancyStatus} disabled={saving}
                    onChange={(event) => setOccupancyStatus(event.target.value)}>
                    {['Vacant', 'OccupiedOwner', 'OccupiedTenant', 'Unsold', 'SocietyOwned'].map((item) =>
                      <MenuItem key={item} value={item}>{item}</MenuItem>)}
                  </TextField>
                </>
              )}
            </Box>
            <FormActions align="flex-start">
              <Button type="submit" variant="contained" disabled={saving || !parentReady}>
                {saving ? 'Saving...' : `Save ${title.toLowerCase()}`}
              </Button>
            </FormActions>
          </Stack>
        )}
      </SectionCard>
      <SectionCard title="Current records">
        {lookups.loading ? (
          <PageState kind="loading" message={`Loading ${title.toLowerCase()}...`} />
        ) : records.length ? (
          <ResponsiveTable label={`${title} records`} minWidth={480}>
            <TableHead><TableRow><TableCell>Location and record</TableCell>{kind === 'flats' &&
              <TableCell>Shared parking</TableCell>}</TableRow></TableHead>
            <TableBody>
              {records.map((item) => (
                <TableRow key={item.id}>
                  <TableCell>{recordLabel(item)}</TableCell>
                  {kind === 'flats' && 'usesSharedParking' in item && (
                    <TableCell>
                      <FormControlLabel
                        control={<Checkbox checked={item.usesSharedParking}
                          disabled={updatingFlatId === item.id}
                          onChange={(event) => void updateSharedParking(item, event.target.checked)} />}
                        label={item.usesSharedParking ? 'Applicable' : 'Not applicable'}
                      />
                    </TableCell>
                  )}
                </TableRow>
              ))}
            </TableBody>
          </ResponsiveTable>
        ) : (
          <PageState kind="empty" message={`No ${title.toLowerCase()} are available yet.`} />
        )}
      </SectionCard>
    </Stack>
  )
}

function ResourcePanel({
  title,
  path,
  description,
  fields,
  display,
  submitMethod = 'POST',
  getPayload,
  editable = false,
  idField = 'id',
  updatePath,
  hideCreate = false,
  formatValue,
}: {
  title: string
  path: string
  description: string
  fields: FieldDefinition[]
  display: (item: Record<string, unknown>) => string
  submitMethod?: 'POST' | 'PUT'
  getPayload?: (values: Record<string, string>, items: Record<string, unknown>[]) => unknown
  editable?: boolean
  idField?: string
  updatePath?: (item: Record<string, unknown>) => string
  hideCreate?: boolean
  formatValue?: (field: FieldDefinition, item: Record<string, unknown>) => string
}) {
  const { session } = useSession()
  const [data, setData] = useState<Collection<Record<string, unknown>> | null>(null)
  const [values, setValues] = useState<Record<string, string>>({})
  const [loading, setLoading] = useState(true)
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [attempt, setAttempt] = useState(0)
  const [editing, setEditing] = useState<Record<string, unknown> | null>(null)

  const load = useCallback(() => {
    if (!session) return
    setLoading(true)
    setError(null)
    authenticatedJson(session.accessToken, path)
      .then((value) => parseCollection(value, (item) => {
        if (!isRecord(item)) throw new Error('Invalid response.')
        return item
      }))
      .then(setData)
      .catch((reason: unknown) => {
        setData(null)
        setError(describeRequestError(reason))
      })
      .finally(() => setLoading(false))
  }, [path, session])

  useEffect(load, [load, attempt])

  function displayRecord(item: Record<string, unknown>) {
    try {
      return display(item)
    } catch {
      const id = typeof item.id === 'string' ? item.id : null
      return `${title} record${id ? ` ${id}` : ''} has incomplete display data.`
    }
  }

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!session) return
    const invalid = fields.some((field) => field.required && !values[field.name]?.trim())
    if (invalid) {
      setError('Complete all required fields.')
      return
    }
    const numeric = (value: string) => value !== '' && Number.isFinite(Number(value)) ? Number(value) : value
    const payload = Object.fromEntries(
      fields.map((field) => [field.name, field.type === 'number' ? numeric(values[field.name] ?? '') : values[field.name] || null]),
    )
    setSaving(true)
    setError(null)
    try {
      await authenticatedJson(
        session.accessToken,
        editing && updatePath ? updatePath(editing) : path,
        {
        method: editing ? 'PATCH' : submitMethod,
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(getPayload ? getPayload(values, data?.items ?? []) : payload),
      })
      setValues({})
      setEditing(null)
      setAttempt((value) => value + 1)
    } catch (reason) {
      setError(describeRequestError(reason))
    } finally {
      setSaving(false)
    }
  }

  function editRecord(item: Record<string, unknown>) {
    setEditing(item)
    setValues(Object.fromEntries(fields.map((field) => [
      field.name,
      item[field.name] === null || item[field.name] === undefined
        ? ''
        : String(item[field.name]),
    ])))
  }

  return (
    <Stack spacing={3}>
      {(!hideCreate || editing) && <SectionCard title={title} description={description}>
        {error && (
          <PageState
            kind="error"
            message={error}
            action={!saving ? <Button color="inherit" onClick={() => setAttempt((value) => value + 1)}>Retry</Button> : undefined}
          />
        )}
        <Stack component="form" spacing={2.5} onSubmit={submit} className="setup-form">
          <Box className="setup-form-grid">
            {fields.map((field) => (
              <TextField key={field.name} label={field.label} required={field.required}
                type={field.type === 'number' || field.type === 'date' ? field.type : 'text'}
                select={field.type === 'select'} value={values[field.name] ?? ''}
                onChange={(event) => setValues({ ...values, [field.name]: event.target.value })}
                InputLabelProps={field.type === 'date' ? { shrink: true } : undefined}
                disabled={saving}>
                {field.options?.map((option) => {
                  const value = typeof option === 'string' ? option : option.value
                  const label = typeof option === 'string'
                    ? field.name === 'role' ? roleLabel(option) : option
                    : option.label
                  return <MenuItem key={value} value={value}>
                    {label}
                  </MenuItem>
                })}
              </TextField>
            ))}
          </Box>
          <FormActions align="flex-start">
            <Button type="submit" variant="contained" disabled={saving}>
              {saving ? 'Saving...' : editing ? 'Update record' : `Save ${title.toLowerCase()}`}
            </Button>
            {editing && (
              <Button
                onClick={() => {
                  setEditing(null)
                  setValues({})
                }}
                disabled={saving}
              >
                Cancel edit
              </Button>
            )}
          </FormActions>
        </Stack>
      </SectionCard>}
      <SectionCard title="Current records">
        {loading ? (
          <PageState kind="loading" message={`Loading ${title.toLowerCase()}...`} />
        ) : data?.items.length ? (
          <ResponsiveTable label={`${title} records`} minWidth={480}>
            <TableHead>
              <TableRow>
                {fields.map((field) => (
                  <TableCell key={field.name}>{field.label}</TableCell>
                ))}
                {editable && <TableCell>Actions</TableCell>}
              </TableRow>
            </TableHead>
            <TableBody>
              {data.items.map((item, index) => (
                <TableRow
                  aria-label={displayRecord(item)}
                  key={typeof item[idField] === 'string' ? String(item[idField])
                    : typeof item.membershipId === 'string' ? item.membershipId
                      : `${String(item.role ?? '')}-${String(item.resource ?? '')}-${String(item.action ?? '')}-${index}`}
                >
                  {fields.map((field) => (
                    <TableCell key={field.name}>
                      {formatValue
                        ? formatValue(field, item)
                        : item[field.name] === null || item[field.name] === undefined
                          ? '—'
                          : typeof item[field.name] === 'boolean'
                            ? item[field.name] ? 'Yes' : 'No'
                            : String(item[field.name])}
                    </TableCell>
                  ))}
                  {editable && (
                    <TableCell>
                      <Button
                        onClick={() => editRecord(item)}
                        disabled={saving || !updatePath}
                      >
                        Edit
                      </Button>
                    </TableCell>
                  )}
                </TableRow>
              ))}
            </TableBody>
          </ResponsiveTable>
        ) : (
          <PageState kind="empty" message="No records are available yet." />
        )}
      </SectionCard>
    </Stack>
  )
}

class DestinationContentBoundary extends Component<
  { children: ReactNode; resetKey: string },
  { failed: boolean }
> {
  state = { failed: false }

  static getDerivedStateFromError() {
    return { failed: true }
  }

  componentDidUpdate(previous: Readonly<{ children: ReactNode; resetKey: string }>) {
    if (previous.resetKey !== this.props.resetKey && this.state.failed) {
      this.setState({ failed: false })
    }
  }

  render() {
    if (this.state.failed) {
      return (
        <SectionCard title="This page could not be displayed">
          <PageState
            kind="error"
            message="A record on this page has invalid display data. Select another page, correct the record, and try again."
          />
        </SectionCard>
      )
    }
    return this.props.children
  }
}

export default function SocietySetupPage({
  society,
  onBack,
  mode,
  onToggleTheme,
  onSignOut,
  signingOut,
}: SocietySetupPageProps) {
  const { session } = useSession()
  const [selected, setSelected] = useState(society)
  const [activeDestination, setActiveDestination] = useState<WorkspaceDestination | null>(null)
  if (!selected) {
    if (!session?.isPlatformAdmin) {
      return (
        <Box className="setup-layout">
          <Alert severity="error">Only platform administrators can register societies.</Alert>
          <Button className="back-button" onClick={onBack}>Back to societies</Button>
        </Box>
      )
    }
    return (
      <Box className="setup-layout">
        <PageHeader title="Register society" onBack={onBack} />
        <RegistrationForm onCreated={(created) => setSelected(created)} />
      </Box>
    )
  }

  const base = `/societies/${selected.id}`
  const roles = new Set(rolesForSociety(session, selected.id))
  const isPlatformAdmin = session?.isPlatformAdmin === true
  const isSocietyAdmin = roles.has('SocietyAdministrator')
  const isTreasurer = roles.has('Treasurer')
  const isFlatOwner = roles.has('FlatOwner')
  const isCommitteeMember = roles.has('CommitteeMember')
  const canReadNotifications = [
    'SocietyAdministrator', 'Treasurer', 'CommitteeMember',
    'FlatOwner', 'Tenant', 'MaintenanceStaff',
  ].some((role) => roles.has(role))
  const contentByDestination: Partial<Record<WorkspaceDestination, ReactNode>> = {}
  contentByDestination.security = <PasswordChangePage />
  contentByDestination['account-profile'] = <AccountProfilePage />

  if (isSocietyAdmin) {
    contentByDestination.profile = <ProfilePanel society={selected} />
    contentByDestination.buildings =
      <ResourcePanel title="Buildings" path={`${base}/buildings`}
        description="Create and review buildings belonging to this society."
        fields={[{ name: 'name', label: 'Building name', required: true }]}
        display={(item) => readString(item, 'name')} />
    contentByDestination.wings = <PremisesPanel societyId={selected.id} kind="wings" />
    contentByDestination.floors = <PremisesPanel societyId={selected.id} kind="floors" />
    contentByDestination.flats = <PremisesPanel societyId={selected.id} kind="flats" />
    contentByDestination.memberships = <MembershipPanel societyId={selected.id} />
    contentByDestination.residents = <ResidentsPage societyId={selected.id} />
    contentByDestination['resident-history'] =
      <ResidentHistoryPage societyId={selected.id} />
    contentByDestination['directory-privacy'] =
      <ResidentDirectoryPage societyId={selected.id} section="privacy" />
    contentByDestination.documents =
      <ResidentDirectoryPage societyId={selected.id} section="documents" />
    contentByDestination['charge-rules'] =
      <InvoicesPage societyId={selected.id} section="rules" canConfigure canGenerate={false} />
    contentByDestination['billing-cycles'] =
      <InvoicesPage societyId={selected.id} section="cycles" canConfigure canGenerate={false} />
  }
  if (isPlatformAdmin) {
    contentByDestination.permissions =
      <ResourcePanel title="Permissions" path={`${base}/permissions`}
        description="Add an exact role, resource and action grant. Existing grants are preserved."
        submitMethod="PUT"
        fields={[
          { name: 'role', label: 'Role', type: 'select', required: true, options: ['SocietyAdministrator', 'Treasurer', 'CommitteeMember', 'FlatOwner', 'Tenant', 'MaintenanceStaff'] },
          { name: 'resource', label: 'Resource', type: 'select', required: true, options: [
            'SocietyProfile', 'Building', 'Wing', 'Floor', 'Flat',
            'SocietyMembership', 'RolePermission', 'Resident',
            'FamilyMember', 'HouseholdAssignment', 'TenantApprovalRequest',
            'Ownership', 'Occupancy', 'DirectoryVisibility', 'Document',
            'ChargeRule', 'BillingCycle', 'Invoice', 'Payment', 'FlatBalance',
            'FinancialAdjustment', 'Notification', 'NotificationDeliveryFailure',
            'Dashboard', 'Report',
          ] },
          { name: 'action', label: 'Action', type: 'select', required: true, options: ['Read', 'Create', 'Update', 'Delete'] },
        ]}
        getPayload={(form, items) => ({
          items: [
            ...items.map(({ role, resource, action }) => ({ role, resource, action })),
            { role: form.role, resource: form.resource, action: form.action },
          ],
        })}
        display={(item) => `${readString(item, 'role')} · ${readString(item, 'resource')} · ${readString(item, 'action')}`} />
  }
  if (isFlatOwner) {
    contentByDestination.household =
      <HouseholdPage societyId={selected.id} />
  }
  if (isSocietyAdmin || isFlatOwner) {
    contentByDestination['tenant-onboarding'] =
      <TenantOnboardingPage
        societyId={selected.id}
        canListAllUnits={isSocietyAdmin}
        canBulk={isSocietyAdmin}
      />
  }
  if (isCommitteeMember) {
    contentByDestination['tenant-approvals'] = <TenantApprovalsPage societyId={selected.id} />
  }
  if (isSocietyAdmin || isTreasurer || isFlatOwner) {
    contentByDestination.billing =
      <InvoicesPage societyId={selected.id}
        section="invoices"
        canConfigure={isSocietyAdmin}
        canGenerate={isTreasurer} />
  }
  if (isTreasurer || isFlatOwner) {
    contentByDestination.payments =
      <PaymentsPage societyId={selected.id} canRecord={isTreasurer} />
  }
  if (isFlatOwner) {
    contentByDestination['my-flats'] = <MyFlatsPage societyId={selected.id} />
  }
  if (isSocietyAdmin || isTreasurer || isFlatOwner) {
    contentByDestination.dashboard = <DashboardPage societyId={selected.id} section="overview" />
  }
  if (canReadNotifications) {
    contentByDestination.notifications =
      <DashboardPage societyId={selected.id} section="notifications" />
  }
  if (isSocietyAdmin || isTreasurer) {
    contentByDestination.reports = <DashboardPage societyId={selected.id} section="reports" />
  }
  const navigationItems = getWorkspaceNavigation([...roles], isPlatformAdmin)
    .filter((item) => contentByDestination[item.destination])
  const activeItem = navigationItems.find((item) => item.id === activeDestination) ??
    navigationItems.find((item) => item.id === 'dashboard' && !item.hidden) ??
    navigationItems.find((item) => !item.hidden) ?? null
  const activeId = activeItem?.id ?? null
  const activeContent = activeItem ? contentByDestination[activeItem.destination] : null
  const roleSummary = [
    ...(isPlatformAdmin ? ['PlatformAdministrator'] : []),
    ...[...roles].sort(),
  ].join(' · ') || 'Society workspace'

  if (!navigationItems.length) {
    return (
      <AppShell
        societyName={selected.name}
        roleSummary={roleSummary}
        items={[]}
        activeId={null}
        onSelect={() => undefined}
        onBack={onBack}
        mode={mode}
        onToggleTheme={onToggleTheme}
        onSignOut={onSignOut}
        signingOut={signingOut}
        showSocietySwitcher={Boolean(session?.isPlatformAdmin)}
      >
        <PageState
          kind="empty"
          title="No workspace screens available"
          message="No current-scope workspace screens are available for your society roles."
        />
      </AppShell>
    )
  }

  return (
    <AppShell
      societyName={selected.name}
      roleSummary={roleSummary}
      items={navigationItems}
      activeId={activeId}
      onSelect={setActiveDestination}
      onBack={onBack}
      mode={mode}
      onToggleTheme={onToggleTheme}
      onSignOut={onSignOut}
      signingOut={signingOut}
      showSocietySwitcher={Boolean(session?.isPlatformAdmin)}
    >
      <DestinationContentBoundary resetKey={activeItem?.id ?? ''}>
        {activeContent}
      </DestinationContentBoundary>
    </AppShell>
  )
}
