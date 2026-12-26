import { useCallback, useEffect, useState } from 'react'
import {
  Button,
  Chip,
  Stack,
  TableBody,
  TableCell,
  TableHead,
  TableRow,
  TextField,
} from '@mui/material'
import { describeRequestError, useSession } from '../../auth/SessionProvider'
import PageState from '../../components/ui/PageState'
import SectionCard from '../../components/ui/SectionCard'
import ResponsiveTable from '../../components/ui/ResponsiveTable'
import { isRecord, requestJson, requiredString, stringValue } from './residentApi'

type TenantRequest = {
  id: string
  flat: string
  username: string
  fullName: string
  effectiveFrom: string
  effectiveUntil: string | null
  reason: string | null
  status: string
}

function parseRequests(value: unknown): TenantRequest[] {
  const items = Array.isArray(value)
    ? value
    : isRecord(value) && Array.isArray(value.items)
      ? value.items
      : null
  if (!items) throw new Error('Invalid tenant request response.')
  return items.map((item) => {
    const flat = isRecord(item) && isRecord(item.flat) ? item.flat : null
    return {
      id: requiredString(item, 'id'),
      flat: flat
        ? stringValue(flat, 'identifier') ?? stringValue(flat, 'name') ?? 'Unit'
        : stringValue(item, 'flat') ?? stringValue(item, 'flatId') ?? 'Unit',
      username: stringValue(item, 'username') ?? '—',
      fullName: stringValue(item, 'fullName') ??
        (isRecord(item) && isRecord(item.person) ? stringValue(item.person, 'fullName') : null) ??
        'Unnamed tenant',
      effectiveFrom: stringValue(item, 'effectiveFrom') ??
        stringValue(item, 'proposedEffectiveFrom') ?? '—',
      effectiveUntil: stringValue(item, 'effectiveUntil') ??
        stringValue(item, 'proposedEffectiveUntil'),
      reason: stringValue(item, 'reason'),
      status: stringValue(item, 'status') ?? 'Pending',
    }
  })
}

export default function TenantApprovalsPage({ societyId }: { societyId: string }) {
  const { session } = useSession()
  const [requests, setRequests] = useState<TenantRequest[]>([])
  const [reasons, setReasons] = useState<Record<string, string>>({})
  const [loading, setLoading] = useState(true)
  const [busyId, setBusyId] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [success, setSuccess] = useState<string | null>(null)

  const load = useCallback(async () => {
    if (!session) return
    setLoading(true)
    setError(null)
    try {
      setRequests(parseRequests(await requestJson(
        session.accessToken,
        `/societies/${societyId}/tenant-requests/pending`,
      )))
    } catch (reason) {
      setRequests([])
      setError(describeRequestError(reason))
    } finally {
      setLoading(false)
    }
  }, [session, societyId])

  useEffect(() => { void load() }, [load])

  async function decide(request: TenantRequest, decision: 'Approved' | 'Rejected') {
    if (!session) return
    const reason = reasons[request.id]?.trim() ?? ''
    if (decision === 'Rejected' && !reason) {
      setError('A rejection reason is required.')
      return
    }
    setBusyId(request.id)
    setError(null)
    setSuccess(null)
    try {
      await requestJson(
        session.accessToken,
        `/societies/${societyId}/tenant-requests/${request.id}/decision`,
        {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ decision, reason: reason || null }),
        },
      )
      setSuccess(decision === 'Approved'
        ? 'Tenant approved. Household access follows the effective date.'
        : 'Tenant request rejected.')
      await load()
    } catch (reason) {
      setError(describeRequestError(reason))
    } finally {
      setBusyId(null)
    }
  }

  return (
    <SectionCard
      title="Tenant approval queue"
      description="Managing committee members approve or reject pending onboarding requests. Approval cannot create overlapping assignments."
      action={<Button onClick={() => void load()} disabled={loading}>Refresh queue</Button>}
    >
      {error && <PageState kind="error" message={error} />}
      {success && <PageState kind="success" message={success} />}
      {loading ? <PageState kind="loading" title="Loading requests" message="Reading pending tenant requests..." />
        : !requests.length ? <PageState kind="empty" message="No pending tenant requests." />
          : (
            <ResponsiveTable label="Pending tenant requests" minWidth={1100}>
              <TableHead>
                <TableRow>
                  <TableCell>Name</TableCell>
                  <TableCell>Username</TableCell>
                  <TableCell>Unit</TableCell>
                  <TableCell>Effective from</TableCell>
                  <TableCell>Effective until</TableCell>
                  <TableCell>Submission reason</TableCell>
                  <TableCell>Status</TableCell>
                  <TableCell>Decision</TableCell>
                </TableRow>
              </TableHead>
              <TableBody>
                {requests.map((request) => (
                  <TableRow key={request.id}>
                    <TableCell>{request.fullName}</TableCell>
                    <TableCell>{request.username}</TableCell>
                    <TableCell>{request.flat}</TableCell>
                    <TableCell>{request.effectiveFrom}</TableCell>
                    <TableCell>{request.effectiveUntil ?? '—'}</TableCell>
                    <TableCell>{request.reason ?? '—'}</TableCell>
                    <TableCell><Chip label={request.status} size="small" /></TableCell>
                    <TableCell>
                      <Stack spacing={1} minWidth={240}>
                        <TextField
                          label="Decision reason"
                          size="small"
                          value={reasons[request.id] ?? ''}
                          onChange={(event) => setReasons({
                            ...reasons,
                            [request.id]: event.target.value,
                          })}
                        />
                        <Stack direction="row" gap={1}>
                          <Button
                            variant="contained"
                            size="small"
                            onClick={() => void decide(request, 'Approved')}
                            disabled={busyId !== null}
                          >
                            Approve
                          </Button>
                          <Button
                            color="error"
                            size="small"
                            onClick={() => void decide(request, 'Rejected')}
                            disabled={busyId !== null}
                          >
                            Reject
                          </Button>
                        </Stack>
                      </Stack>
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </ResponsiveTable>
          )}
    </SectionCard>
  )
}
