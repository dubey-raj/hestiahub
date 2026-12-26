import { useCallback, useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import {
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
  type HouseholdMember,
} from './residentApi'

const emptyForm = {
  name: '',
  relationship: 'Spouse',
  contactEmail: '',
  contactPhone: '',
  effectiveFrom: '',
  effectiveUntil: '',
}

export default function HouseholdPage({
  societyId,
  canListAllUnits = false,
}: {
  societyId: string
  canListAllUnits?: boolean
}) {
  const { session } = useSession()
  const [flats, setFlats] = useState<FlatOption[]>([])
  const [flatId, setFlatId] = useState('')
  const [members, setMembers] = useState<HouseholdMember[]>([])
  const [form, setForm] = useState(emptyForm)
  const [editingId, setEditingId] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)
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
      setFlatId((current) => current || loaded[0]?.id || '')
    } catch (reason) {
      setError(describeRequestError(reason))
    }
  }, [canListAllUnits, session, societyId])

  const loadMembers = useCallback(async () => {
    if (!session || !flatId) {
      setLoading(false)
      return
    }
    setLoading(true)
    setError(null)
    try {
      const household = parseHousehold(await requestJson(
        session.accessToken,
        `/societies/${societyId}/flats/${flatId}/household`,
      ))
      setMembers(household.members)
    } catch (reason) {
      setMembers([])
      setError(describeRequestError(reason))
    } finally {
      setLoading(false)
    }
  }, [flatId, session, societyId])

  useEffect(() => { void loadFlats() }, [loadFlats])
  useEffect(() => { void loadMembers() }, [loadMembers])

  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!session || !flatId) return
    setSaving(true)
    setError(null)
    setSuccess(null)
    try {
      const suffix = editingId ? `/${editingId}` : ''
      await requestJson(
        session.accessToken,
        `/societies/${societyId}/flats/${flatId}/household/members${suffix}`,
        {
          method: editingId ? 'PATCH' : 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({
            ...form,
            name: form.name.trim(),
            contactEmail: form.contactEmail.trim() || null,
            contactPhone: form.contactPhone.trim() || null,
            effectiveUntil: form.effectiveUntil || null,
          }),
        },
      )
      setSuccess(editingId ? 'Household member updated.' : 'Household member added.')
      setEditingId(null)
      setForm(emptyForm)
      await loadMembers()
    } catch (reason) {
      setError(describeRequestError(reason))
    } finally {
      setSaving(false)
    }
  }

  async function remove(member: HouseholdMember) {
    if (!session || !window.confirm(`Remove ${member.name} from this household?`)) return
    setSaving(true)
    setError(null)
    try {
      await requestJson(
        session.accessToken,
        `/societies/${societyId}/flats/${flatId}/household/members/${member.id}`,
        { method: 'DELETE' },
      )
      setSuccess('Household member removed.')
      await loadMembers()
    } catch (reason) {
      setError(describeRequestError(reason))
    } finally {
      setSaving(false)
    }
  }

  function edit(member: HouseholdMember) {
    setEditingId(member.id)
    setForm({
      name: member.name,
      relationship: member.relationship,
      contactEmail: member.contactEmail ?? '',
      contactPhone: member.contactPhone ?? '',
      effectiveFrom: member.effectiveFrom,
      effectiveUntil: member.effectiveUntil ?? '',
    })
  }

  return (
    <Stack spacing={3}>
      <SectionCard
        title="Household members"
        description="Household members belong to a Person Profile and never receive a login account from this screen."
      >
        {error && <PageState kind="error" message={error} />}
        {success && <PageState kind="success" message={success} />}
        <Stack component="form" spacing={2.5} onSubmit={save} className="setup-form">
          <TextField select label="Unit" required value={flatId} disabled={!flats.length}
            onChange={(event) => setFlatId(event.target.value)}>
            {flats.map((flat) => <MenuItem key={flat.id} value={flat.id}>{flat.label}</MenuItem>)}
          </TextField>
          <Box className="setup-form-grid">
            <TextField label="Name" required value={form.name}
              onChange={(event) => setForm({ ...form, name: event.target.value })} />
            <TextField label="Relationship" required value={form.relationship}
              onChange={(event) => setForm({ ...form, relationship: event.target.value })} />
            <TextField label="Contact email (optional)" type="email" value={form.contactEmail}
              onChange={(event) => setForm({ ...form, contactEmail: event.target.value })} />
            <TextField label="Contact phone (optional)" value={form.contactPhone}
              onChange={(event) => setForm({ ...form, contactPhone: event.target.value })} />
            <TextField label="Effective from" type="date" required InputLabelProps={{ shrink: true }}
              value={form.effectiveFrom}
              onChange={(event) => setForm({ ...form, effectiveFrom: event.target.value })} />
            <TextField label="Effective until (optional)" type="date" InputLabelProps={{ shrink: true }}
              value={form.effectiveUntil}
              onChange={(event) => setForm({ ...form, effectiveUntil: event.target.value })} />
          </Box>
          <FormActions align="flex-start">
            <Button variant="contained" type="submit" disabled={saving || !flatId}>
              {saving ? 'Saving...' : editingId ? 'Update member' : 'Add member'}
            </Button>
            {editingId && (
              <Button onClick={() => { setEditingId(null); setForm(emptyForm) }} disabled={saving}>
                Cancel edit
              </Button>
            )}
          </FormActions>
        </Stack>
      </SectionCard>
      <SectionCard title="Current members">
        {loading ? <PageState kind="loading" title="Loading household" message="Reading current members..." />
          : !members.length ? <PageState kind="empty" message="No household members are currently listed." />
            : (
              <ResponsiveTable label="Current household members" minWidth={860}>
                <TableHead>
                  <TableRow>
                    <TableCell>Name</TableCell>
                    <TableCell>Relationship</TableCell>
                    <TableCell>Email</TableCell>
                    <TableCell>Phone</TableCell>
                    <TableCell>Effective from</TableCell>
                    <TableCell>Effective until</TableCell>
                    <TableCell>Actions</TableCell>
                  </TableRow>
                </TableHead>
                <TableBody>
                  {members.map((member) => (
                    <TableRow key={member.id}>
                      <TableCell>{member.name}</TableCell>
                      <TableCell>{member.relationship}</TableCell>
                      <TableCell>{member.contactEmail ?? '—'}</TableCell>
                      <TableCell>{member.contactPhone ?? '—'}</TableCell>
                      <TableCell>{member.effectiveFrom || '—'}</TableCell>
                      <TableCell>{member.effectiveUntil ?? 'Current'}</TableCell>
                      <TableCell>
                        <Stack direction="row">
                        <Button onClick={() => edit(member)} disabled={saving}>Edit</Button>
                        <Button color="error" onClick={() => void remove(member)} disabled={saving}>Remove</Button>
                        </Stack>
                      </TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </ResponsiveTable>
            )}
      </SectionCard>
    </Stack>
  )
}
