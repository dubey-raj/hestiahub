import { useCallback, useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import {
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
import SectionCard from '../../components/ui/SectionCard'
import ResponsiveTable from '../../components/ui/ResponsiveTable'
import { isRecord, requestJson } from './residentApi'

type VisibilityRule = {
  subject: string
  permittedField: string
  audienceRole: string
}

function PrivacyPanel({ societyId }: { societyId: string }) {
  const { session } = useSession()
  const [role, setRole] = useState('FlatOwner')
  const [field, setField] = useState('FullName')
  const [rules, setRules] = useState<VisibilityRule[]>([])
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [success, setSuccess] = useState<string | null>(null)

  const load = useCallback(async () => {
    if (!session) return
    setBusy(true)
    setError(null)
    try {
      const value = await requestJson(
        session.accessToken,
        `/societies/${societyId}/directory-visibility`,
      )
      if (!Array.isArray(value) ||
          !value.every((item) => isRecord(item) &&
            typeof item.subject === 'string' &&
            typeof item.permittedField === 'string' &&
            typeof item.audienceRole === 'string')) {
        throw new Error('Invalid directory response.')
      }
      setRules(value as VisibilityRule[])
    } catch (reason) {
      setError(describeRequestError(reason))
    } finally {
      setBusy(false)
    }
  }, [session, societyId])

  useEffect(() => { void load() }, [load])

  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!session) return
    const items = [...rules, { subject: 'Resident', permittedField: field, audienceRole: role }]
      .filter((item, index, all) => all.findIndex((other) =>
        other.subject === item.subject &&
        other.permittedField === item.permittedField &&
        other.audienceRole === item.audienceRole) === index)
    setBusy(true)
    setError(null)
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
      description="Fields remain hidden by default. Emergency contacts, documents, and financial data cannot be directory fields."
    >
      {error && <PageState kind="error" message={error} />}
      {success && <PageState kind="success" message={success} />}
      <Stack component="form" spacing={2.5} onSubmit={save} className="setup-form">
        <Stack direction={{ xs: 'column', sm: 'row' }} gap={2}>
          <TextField select fullWidth label="Audience role" value={role}
            onChange={(event) => setRole(event.target.value)}>
            {['FlatOwner', 'Tenant', 'CommitteeMember', 'MaintenanceStaff', 'Treasurer']
              .map((item) => <MenuItem key={item} value={item}>{item}</MenuItem>)}
          </TextField>
          <TextField select fullWidth label="Permitted field" value={field}
            onChange={(event) => setField(event.target.value)}>
            <MenuItem value="FullName">Full name</MenuItem>
            <MenuItem value="Email">Email</MenuItem>
            <MenuItem value="Phone">Phone</MenuItem>
          </TextField>
        </Stack>
        <FormActions align="flex-start">
          <Button type="submit" variant="contained" disabled={busy}>
            {busy ? 'Updating...' : 'Add visibility rule'}
          </Button>
        </FormActions>
        <>
          {!rules.length && !busy
            ? <PageState kind="empty" message="No directory visibility rules are currently available." />
            : (
              <ResponsiveTable label="Directory visibility rules" minWidth={560}>
                <TableHead>
                  <TableRow>
                    <TableCell>Subject</TableCell>
                    <TableCell>Permitted field</TableCell>
                    <TableCell>Audience role</TableCell>
                  </TableRow>
                </TableHead>
                <TableBody>
                  {rules.map((item) => (
                    <TableRow key={`${item.audienceRole}-${item.permittedField}`}>
                      <TableCell>{item.subject}</TableCell>
                      <TableCell>{item.permittedField}</TableCell>
                      <TableCell>{item.audienceRole}</TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </ResponsiveTable>
            )}
        </>
      </Stack>
    </SectionCard>
  )
}

function DocumentPanel({ societyId }: { societyId: string }) {
  const { session } = useSession()
  const [personId, setPersonId] = useState('')
  const [file, setFile] = useState<File | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [success, setSuccess] = useState<string | null>(null)

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!session || !file) return
    setBusy(true)
    setError(null)
    setSuccess(null)
    try {
      const data = new FormData()
      data.append('ownerType', 'Resident')
      data.append('ownerId', personId)
      data.append('file', file)
      await apiRequest(`/societies/${societyId}/documents`, {
        method: 'POST',
        headers: { Authorization: `Bearer ${session.accessToken}` },
        body: data,
      })
      setFile(null)
      setSuccess('Document uploaded. It remains private and has not been malware-scanned.')
    } catch (reason) {
      setError(describeRequestError(reason))
    } finally {
      setBusy(false)
    }
  }

  return (
    <SectionCard title="Private person documents">
      <PageState
        kind="warning"
        title="Upload requirements"
        message="Allowed formats: PDF, JPEG, PNG, DOCX, XLSX, maximum 5 MB. Files are validated but not malware-scanned in the MVP."
      />
      {error && <PageState kind="error" message={error} />}
      {success && <PageState kind="success" message={success} />}
      <Stack component="form" spacing={2.5} onSubmit={submit} className="setup-form">
        <TextField label="Person profile ID" required value={personId}
          onChange={(event) => setPersonId(event.target.value)} />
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

export default function ResidentDirectoryPage({
  societyId,
  section,
}: {
  societyId: string
  section: 'privacy' | 'documents'
}) {
  return section === 'privacy'
    ? <PrivacyPanel societyId={societyId} />
    : <DocumentPanel societyId={societyId} />
}
