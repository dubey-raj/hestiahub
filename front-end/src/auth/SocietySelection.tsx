import { useEffect, useState } from 'react'
import { Alert, Box, Button, Paper, Stack, Typography } from '@mui/material'
import { apiRequest, describeRequestError, useSession } from './SessionProvider'
import PageHeader from '../components/ui/PageHeader'
import PageState from '../components/ui/PageState'

type Society = { id: string; name: string }
type SocietyPage = { items: Society[]; page: number; pageSize: number; total: number }

function isSociety(value: unknown): value is Society {
  return typeof value === 'object' && value !== null &&
    'id' in value && typeof value.id === 'string' && value.id.length > 0 &&
    'name' in value && typeof value.name === 'string' && value.name.length > 0
}

function parsePage(value: unknown): SocietyPage {
  if (typeof value !== 'object' || value === null ||
      !('items' in value) || !Array.isArray(value.items) ||
      !('page' in value) || !Number.isInteger(value.page) || typeof value.page !== 'number' || value.page < 1 ||
      !('pageSize' in value) || !Number.isInteger(value.pageSize) ||
      typeof value.pageSize !== 'number' || value.pageSize < 1 || value.pageSize > 100 ||
      !('total' in value) || !Number.isInteger(value.total) || typeof value.total !== 'number' || value.total < 0 ||
      value.items.length > value.pageSize || value.items.length > value.total || !value.items.every(isSociety)) {
    throw new Error('Invalid society response.')
  }
  return { items: value.items, page: value.page, pageSize: value.pageSize, total: value.total }
}

export default function SocietySelection({ onManage, onRegister, embedded = false }: {
  onManage: (society: Society) => void
  onRegister?: () => void
  embedded?: boolean
}) {
  const { session } = useSession()
  const [page, setPage] = useState(1)
  const [data, setData] = useState<SocietyPage | null>(null)
  const [selected, setSelected] = useState<Society | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)
  const [attempt, setAttempt] = useState(0)

  useEffect(() => {
    if (!session) return
    const controller = new AbortController()
    setLoading(true)
    setError(null)
    const membershipsRequest = apiRequest(`/me/societies?page=${page}&pageSize=20`, {
        headers: { Authorization: `Bearer ${session.accessToken}` },
        signal: controller.signal,
      }).then((response) => response.json()).then(parsePage)
    const registeredRequest = session.isPlatformAdmin
      ? apiRequest(`/societies?page=${page}&pageSize=20`, {
        headers: { Authorization: `Bearer ${session.accessToken}` },
        signal: controller.signal,
      }).then((response) => response.json()).then(parsePage)
      : Promise.resolve(null)
    Promise.all([membershipsRequest, registeredRequest])
      .then(([memberships, registered]) => {
        if (controller.signal.aborted) return
        if (!session.isPlatformAdmin) {
          const society = memberships.items[0]
          if (society) {
            onManage(society)
            return
          }
          setData(memberships)
          return
        }
        if (!registered) {
          setData(memberships)
          return
        }
        const societies = new Map(memberships.items.map((society) => [society.id, society]))
        registered.items.forEach((society) => societies.set(society.id, society))
        setData({
          items: [...societies.values()],
          page,
          pageSize: 20,
          total: societies.size,
        })
      })
      .catch((reason: unknown) => {
        if (!controller.signal.aborted) {
          setData(null)
          setError(describeRequestError(reason))
        }
      })
      .finally(() => { if (!controller.signal.aborted) setLoading(false) })
    return () => controller.abort()
  }, [session, page, attempt])

  return (
    <Box className="society-layout">
      {!embedded && (
        <PageHeader
          title="Your societies"
          eyebrow="SOCIETY ACCESS"
          description={session?.isPlatformAdmin
            ? 'Select an active membership or registered society.'
            : 'Select one of your active society memberships.'}
          actions={session?.isPlatformAdmin && onRegister
            ? <Button variant="contained" onClick={onRegister}>Register society</Button>
            : undefined}
        />
      )}
      {selected && (
        <Alert severity="info" className="signin-alert">
          Selected: {selected.name}. Access to records requires server-side permissions.
        </Alert>
      )}
      {loading && <PageState kind="loading" title="Loading societies" message="Checking authorized memberships..." />}
      {error && (
        <PageState kind="error" message={error} action={
          <Button color="inherit" size="small" onClick={() => setAttempt((value) => value + 1)}>Retry</Button>
        } />
      )}
      {!loading && data && data.total === 0 && (
        <PageState kind="empty" title="No societies yet" message="You have no active society memberships." />
      )}
      {!loading && data && data.items.length > 0 && (
        <Stack spacing={2} className="society-list">
          {data.items.map((society) => (
            <Paper key={society.id} className="society-item" variant="outlined">
              <Typography>{society.name}</Typography>
              <Stack direction="row" spacing={1}>
                <Button variant={selected?.id === society.id ? 'contained' : 'outlined'}
                  onClick={() => setSelected(society)} aria-pressed={selected?.id === society.id}>
                  {selected?.id === society.id ? 'Selected' : 'Select'}
                </Button>
                <Button onClick={() => onManage(society)}>Open workspace</Button>
              </Stack>
            </Paper>
          ))}
          <Stack className="reskin-pagination" direction="row" spacing={2} alignItems="center">
            <Button disabled={page === 1} onClick={() => setPage((value) => value - 1)}>Previous</Button>
            <Typography>Page {data.page}</Typography>
            <Button disabled={data.page * data.pageSize >= data.total}
              onClick={() => setPage((value) => value + 1)}>Next</Button>
          </Stack>
        </Stack>
      )}
    </Box>
  )
}
