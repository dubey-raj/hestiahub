import { useCallback, useEffect, useState } from 'react'
import { Button } from '@mui/material'
import { apiRequest, describeRequestError, useSession } from '../../auth/SessionProvider'
import PageState from '../../components/ui/PageState'
import ResponsiveTable from '../../components/ui/ResponsiveTable'
import SectionCard from '../../components/ui/SectionCard'
import { TableBody, TableCell, TableHead, TableRow } from '@mui/material'

type Flat = {
  id: string
  identifier: string
  type: string
  area: number
  occupancyStatus: string
  ownershipFrom: string
  ownershipUntil: string | null
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null
}

export default function MyFlatsPage({ societyId }: { societyId: string }) {
  const { session } = useSession()
  const [items, setItems] = useState<Flat[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [attempt, setAttempt] = useState(0)

  const load = useCallback(() => {
    if (!session) return
    setLoading(true)
    setError(null)
    apiRequest(`/societies/${societyId}/my-flats`, {
      headers: { Authorization: `Bearer ${session.accessToken}` },
    })
      .then((response) => response.json())
      .then((value: unknown) => {
        if (!isRecord(value) || !Array.isArray(value.items)) throw new Error('Invalid response.')
        setItems(value.items.map((item) => {
          if (!isRecord(item) ||
              typeof item.id !== 'string' ||
              typeof item.identifier !== 'string' ||
              typeof item.type !== 'string' ||
              typeof item.area !== 'number' ||
              typeof item.occupancyStatus !== 'string' ||
              typeof item.ownershipFrom !== 'string') {
            throw new Error('Invalid response.')
          }
          return {
            id: item.id,
            identifier: item.identifier,
            type: item.type,
            area: item.area,
            occupancyStatus: item.occupancyStatus,
            ownershipFrom: item.ownershipFrom,
            ownershipUntil: typeof item.ownershipUntil === 'string' ? item.ownershipUntil : null,
          }
        }))
      })
      .catch((reason: unknown) => setError(describeRequestError(reason)))
      .finally(() => setLoading(false))
  }, [session, societyId])

  useEffect(load, [load, attempt])

  return (
    <SectionCard title="My units" description="Your active household assignments and current unit details.">
      {loading ? (
        <PageState kind="loading" title="Loading flats" message="Fetching your owned flats..." />
      ) : error ? (
        <PageState
          kind="error"
          message={error}
          action={<Button color="inherit" onClick={() => setAttempt((value) => value + 1)}>Retry</Button>}
        />
      ) : !items.length ? (
        <PageState kind="empty" message="No active owned flats are linked to your account." />
      ) : (
        <ResponsiveTable label="Owned flats">
          <TableHead>
            <TableRow>
              <TableCell>Flat</TableCell>
              <TableCell>Type</TableCell>
              <TableCell align="right">Area</TableCell>
              <TableCell>Occupancy</TableCell>
              <TableCell>Ownership</TableCell>
            </TableRow>
          </TableHead>
          <TableBody>
            {items.map((flat) => (
              <TableRow key={flat.id}>
                <TableCell>{flat.identifier}</TableCell>
                <TableCell>{flat.type}</TableCell>
                <TableCell align="right">{flat.area.toFixed(2)} sq. ft.</TableCell>
                <TableCell>{flat.occupancyStatus}</TableCell>
                <TableCell>{flat.ownershipFrom} to {flat.ownershipUntil ?? 'current'}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </ResponsiveTable>
      )}
    </SectionCard>
  )
}
