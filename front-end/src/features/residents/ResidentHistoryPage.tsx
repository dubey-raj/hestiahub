import { useCallback, useEffect, useState } from 'react'
import {
  Button,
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
import PageState from '../../components/ui/PageState'
import ResponsiveTable from '../../components/ui/ResponsiveTable'
import SectionCard from '../../components/ui/SectionCard'
import {
  parseFlats,
  parseHousehold,
  requestJson,
  type FlatOption,
  type Household,
} from './residentApi'

export default function ResidentHistoryPage({ societyId }: { societyId: string }) {
  const { session } = useSession()
  const [flats, setFlats] = useState<FlatOption[]>([])
  const [flatId, setFlatId] = useState('')
  const [building, setBuilding] = useState('')
  const [wing, setWing] = useState('')
  const [household, setHousehold] = useState<Household | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)

  const loadFlats = useCallback(async () => {
    if (!session) return
    setLoading(true)
    setError(null)
    try {
      const relationships: unknown = await requestJson(
        session.accessToken,
        `/societies/${societyId}/flat-relationships`,
      )
      const relationshipItems = relationships && typeof relationships === 'object' &&
        'items' in relationships && Array.isArray(relationships.items)
        ? relationships.items
        : null
      const values = relationshipItems
        ? {
            items: [...new Map(relationshipItems
              .filter((item): item is Record<string, unknown> =>
                Boolean(item) && typeof item === 'object')
              .map((item) => [
                String(item.flatId ?? ''),
                {
                  id: item.flatId,
                  identifier: item.flat,
                  buildingName: item.buildingName,
                  wingName: item.wingName,
                },
              ])).values()],
          }
        : await requestJson(
              session.accessToken,
              `/societies/${societyId}/flats?page=1&pageSize=100`,
            )
      const loaded = parseFlats(values)
      setFlats(loaded)
      setFlatId((current) => current || loaded[0]?.id || '')
    } catch (reason) {
      setError(describeRequestError(reason))
    } finally {
      setLoading(false)
    }
  }, [session, societyId])

  const loadHistory = useCallback(async () => {
    if (!session || !flatId) return
    setLoading(true)
    setError(null)
    try {
      setHousehold(parseHousehold(await requestJson(
        session.accessToken,
        `/societies/${societyId}/flats/${flatId}/household`,
      )))
    } catch (reason) {
      setHousehold(null)
      setError(describeRequestError(reason))
    } finally {
      setLoading(false)
    }
  }, [flatId, session, societyId])

  useEffect(() => { void loadFlats() }, [loadFlats])
  useEffect(() => { if (flatId) void loadHistory() }, [flatId, loadHistory])

  const assignments = [
    ...(household?.primary ? [household.primary] : []),
    ...(household?.history ?? []).filter((item) => item.id !== household?.primary?.id),
  ]
  const buildingOptions = [...new Set(flats.map((flat) => flat.building).filter(Boolean))]
  const wingOptions = [...new Set(
    flats
      .filter((flat) => !building || flat.building === building)
      .map((flat) => flat.wing)
      .filter(Boolean),
  )]
  const filteredFlats = flats.filter((flat) =>
    (!building || flat.building === building) &&
    (!wing || flat.wing === wing))

  useEffect(() => {
    if (filteredFlats.length && !filteredFlats.some((flat) => flat.id === flatId)) {
      setFlatId(filteredFlats[0]!.id)
    }
  }, [filteredFlats, flatId])

  return (
    <SectionCard
      title="Household assignment history"
      description="Every primary assignment keeps its person, effective period, kind, and reason. Replacing a resident does not delete prior records."
      action={<Button onClick={() => void loadHistory()} disabled={!flatId || loading}>Refresh</Button>}
    >
      <Stack spacing={2.5}>
        {error && <PageState kind="error" message={error} />}
        {loading && <PageState kind="loading" title="Loading household history" message="Reading effective assignments..." />}
        {!loading && (
          <Stack direction={{ xs: 'column', md: 'row' }} spacing={2}>
            <TextField
              select
              fullWidth
              label="Building"
              value={building}
              onChange={(event) => {
                setBuilding(event.target.value)
                setWing('')
              }}
            >
              <MenuItem value="">All buildings</MenuItem>
              {buildingOptions.map((item) => (
                <MenuItem key={item} value={item!}>{item}</MenuItem>
              ))}
            </TextField>
            <TextField
              select
              fullWidth
              label="Wing"
              value={wing}
              onChange={(event) => setWing(event.target.value)}
            >
              <MenuItem value="">All wings</MenuItem>
              {wingOptions.map((item) => (
                <MenuItem key={item} value={item!}>{item}</MenuItem>
              ))}
            </TextField>
            <TextField
              select
              fullWidth
              label="Unit"
              required
              value={flatId}
              onChange={(event) => setFlatId(event.target.value)}
              disabled={!filteredFlats.length}
            >
              {filteredFlats.map((flat) => (
                <MenuItem key={flat.id} value={flat.id}>{flat.label}</MenuItem>
              ))}
            </TextField>
          </Stack>
        )}
        {!loading && !assignments.length && (
          <PageState kind="empty" message="No household assignments have been recorded for this unit." />
        )}
        {!loading && assignments.length > 0 && (
          <ResponsiveTable label="Household assignment history" minWidth={860}>
            <TableHead>
              <TableRow>
                <TableCell>Person profile</TableCell>
                <TableCell>Account</TableCell>
                <TableCell>Kind</TableCell>
                <TableCell>Effective from</TableCell>
                <TableCell>Effective until</TableCell>
                <TableCell>Reason</TableCell>
                <TableCell>Status</TableCell>
              </TableRow>
            </TableHead>
            <TableBody>
              {assignments.map((assignment) => (
                <TableRow key={assignment.id}>
                  <TableCell>{assignment.personName}</TableCell>
                  <TableCell>{assignment.username ?? 'Account pending'}</TableCell>
                  <TableCell>{assignment.kind}</TableCell>
                  <TableCell>{assignment.effectiveFrom || '—'}</TableCell>
                  <TableCell>{assignment.effectiveUntil ?? 'Current'}</TableCell>
                  <TableCell>{assignment.reason ?? '—'}</TableCell>
                  <TableCell>{assignment.status}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </ResponsiveTable>
        )}
        <Typography variant="caption" color="text.secondary">
          A unit and an account can each have only one overlapping effective primary assignment.
        </Typography>
      </Stack>
    </SectionCard>
  )
}
