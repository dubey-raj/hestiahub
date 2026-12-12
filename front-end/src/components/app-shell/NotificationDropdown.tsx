import { useCallback, useEffect, useState } from 'react'
import {
  Alert,
  Badge,
  Box,
  Button,
  CircularProgress,
  Divider,
  IconButton,
  List,
  ListItem,
  Popover,
  Stack,
  Typography,
} from '@mui/material'
import { apiRequest, describeRequestError, useSession } from '../../auth/SessionProvider'
import { BellIcon } from '../ui/TailAdminIcons'

type Notification = {
  id: string
  eventType: string
  title: string
  message: string
  createdAt: string
  readAt: string | null
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value)
}

function readString(value: Record<string, unknown>, key: string): string {
  const field = value[key]
  if (typeof field !== 'string') throw new Error('Invalid notification response.')
  return field
}

export default function NotificationDropdown({
  onViewAll,
}: {
  onViewAll: () => void
}) {
  const { session } = useSession()
  const [anchor, setAnchor] = useState<HTMLElement | null>(null)
  const [items, setItems] = useState<Notification[]>([])
  const [unreadCount, setUnreadCount] = useState(0)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [markingId, setMarkingId] = useState<string | null>(null)
  const [markingAll, setMarkingAll] = useState(false)

  const load = useCallback(async () => {
    if (!session) {
      setItems([])
      setUnreadCount(0)
      setLoading(false)
      return
    }

    setLoading(true)
    setError(null)
    try {
      const response = await apiRequest(
        '/me/notifications?page=1&pageSize=10',
        { headers: { Authorization: `Bearer ${session.accessToken}` } },
      )
      const value: unknown = await response.json()
      if (!isRecord(value) || !Array.isArray(value.items) ||
          typeof value.unreadCount !== 'number' ||
          !Number.isInteger(value.unreadCount) || value.unreadCount < 0) {
        throw new Error('Invalid notification response.')
      }
      setItems(value.items.map((item) => {
        if (!isRecord(item)) throw new Error('Invalid notification response.')
        const readAt = item.readAt
        if (readAt !== null && typeof readAt !== 'string') {
          throw new Error('Invalid notification response.')
        }
        return {
          id: readString(item, 'id'),
          eventType: readString(item, 'eventType'),
          title: readString(item, 'title'),
          message: readString(item, 'message'),
          createdAt: readString(item, 'createdAt'),
          readAt,
        }
      }))
      setUnreadCount(value.unreadCount)
    } catch (reason: unknown) {
      setError(describeRequestError(reason))
    } finally {
      setLoading(false)
    }
  }, [session])

  const markAsRead = async (id: string) => {
    if (!session) return
    setMarkingId(id)
    setError(null)
    try {
      await apiRequest(`/me/notifications/${id}/read`, {
        method: 'PATCH',
        headers: { Authorization: `Bearer ${session.accessToken}` },
      })
      setItems((current) => current.map((item) =>
        item.id === id && item.readAt === null
          ? { ...item, readAt: new Date().toISOString() }
          : item))
      setUnreadCount((current) => Math.max(0, current - 1))
    } catch (reason: unknown) {
      setError(describeRequestError(reason))
    } finally {
      setMarkingId(null)
    }
  }

  const markAllAsRead = async () => {
    if (!session) return
    setMarkingAll(true)
    setError(null)
    try {
      await apiRequest('/me/notifications/read', {
        method: 'PATCH',
        headers: { Authorization: `Bearer ${session.accessToken}` },
      })
      const readAt = new Date().toISOString()
      setItems((current) => current.map((item) => item.readAt === null
        ? { ...item, readAt }
        : item))
      setUnreadCount(0)
    } catch (reason: unknown) {
      setError(describeRequestError(reason))
    } finally {
      setMarkingAll(false)
    }
  }

  useEffect(() => {
    void load()
  }, [load])

  const open = Boolean(anchor)

  return (
    <>
      <IconButton
        aria-label={`Notifications${unreadCount > 0 ? `, ${unreadCount} unread` : ''}`}
        aria-controls={open ? 'notification-popover' : undefined}
        aria-haspopup="dialog"
        aria-expanded={open}
        onClick={(event) => {
          if (open) setAnchor(null)
          else {
            setAnchor(event.currentTarget)
            void load()
          }
        }}
        className="workspace-header-icon-button"
      >
        <Badge badgeContent={unreadCount} color="error" max={99}>
          <BellIcon aria-hidden="true" />
        </Badge>
      </IconButton>
      <Popover
        id="notification-popover"
        open={open}
        anchorEl={anchor}
        onClose={() => setAnchor(null)}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'right' }}
        transformOrigin={{ vertical: 'top', horizontal: 'right' }}
        slotProps={{
          paper: {
            sx: {
              width: { xs: 'calc(100vw - 32px)', sm: 380 },
              maxHeight: 'min(520px, calc(100vh - 100px))',
              overflow: 'hidden',
              borderRadius: 2,
            },
          },
        }}
      >
        <Box sx={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 1, p: 2 }}>
          <Typography variant="subtitle1" fontWeight={700}>Notifications</Typography>
          <Stack direction="row" spacing={0.5}>
            {unreadCount > 0 && (
              <Button
                size="small"
                disabled={markingAll || markingId !== null}
                onClick={() => void markAllAsRead()}
              >
                {markingAll ? 'Marking...' : 'Mark all as read'}
              </Button>
            )}
            <Button size="small" onClick={() => setAnchor(null)}>Close</Button>
          </Stack>
        </Box>
        <Divider />
        {loading ? (
          <Stack alignItems="center" spacing={1.5} sx={{ py: 5 }}>
            <CircularProgress size={24} aria-label="Loading notifications" />
            <Typography variant="body2" color="text.secondary">Loading notifications...</Typography>
          </Stack>
        ) : error ? (
          <Alert
            severity="error"
            action={<Button color="inherit" size="small" onClick={() => void load()}>Retry</Button>}
            sx={{ m: 2 }}
          >
            {error}
          </Alert>
        ) : items.length === 0 ? (
          <Typography color="text.secondary" textAlign="center" sx={{ py: 5 }}>
            No notifications yet.
          </Typography>
        ) : (
          <List disablePadding sx={{ maxHeight: 370, overflowY: 'auto' }}>
            {items.map((item, index) => (
              <Box key={item.id}>
                {index > 0 && <Divider />}
                <ListItem alignItems="flex-start" sx={{ px: 2, py: 1.5, gap: 1 }}>
                  <Box minWidth={0} flex={1}>
                    <Typography variant="body2" fontWeight={item.readAt ? 500 : 700}>
                      {item.title}
                    </Typography>
                    <Typography variant="body2" color="text.secondary" sx={{ mt: 0.5 }}>
                      {item.message}
                    </Typography>
                    <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mt: 0.75 }}>
                      {item.eventType} · {new Date(item.createdAt).toLocaleString()}
                    </Typography>
                  </Box>
                  {item.readAt === null && (
                    <Button
                      size="small"
                      disabled={markingAll || markingId !== null}
                      onClick={() => void markAsRead(item.id)}
                      sx={{ whiteSpace: 'nowrap', mt: -0.5 }}
                    >
                      {markingId === item.id ? 'Marking...' : 'Mark read'}
                    </Button>
                  )}
                </ListItem>
              </Box>
            ))}
          </List>
        )}
        <Divider />
        <Box sx={{ p: 1.5 }}>
          <Button
            variant="outlined"
            fullWidth
            onClick={() => {
              setAnchor(null)
              onViewAll()
            }}
          >
            View all notifications
          </Button>
        </Box>
      </Popover>
    </>
  )
}
