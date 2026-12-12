import { Alert, Box, CircularProgress, Stack, Typography } from '@mui/material'
import type { AlertColor } from '@mui/material'
import type { ReactNode } from 'react'

export type PageStateKind =
  | 'loading'
  | 'ready'
  | 'empty'
  | 'partial'
  | 'success'
  | 'warning'
  | 'error'
  | 'denied'
  | 'unavailable'

type PageStateProps = {
  kind: PageStateKind
  title?: ReactNode
  message: ReactNode
  action?: ReactNode
}

const severities: Partial<Record<PageStateKind, AlertColor>> = {
  empty: 'info',
  partial: 'warning',
  success: 'success',
  warning: 'warning',
  error: 'error',
  denied: 'error',
  unavailable: 'warning',
}

export default function PageState({ kind, title, message, action }: PageStateProps) {
  if (kind === 'loading') {
    return (
      <Stack alignItems="center" className="reskin-page-state">
        <CircularProgress size={30} />
        {title && <Typography fontWeight={600}>{title}</Typography>}
        <Typography color="text.secondary">{message}</Typography>
      </Stack>
    )
  }

  if (kind === 'ready') {
    return <Box>{message}</Box>
  }

  return (
    <Alert severity={severities[kind] ?? 'info'} action={action} className="reskin-page-state-alert">
      {title && <Typography fontWeight={700}>{title}</Typography>}
      {message}
    </Alert>
  )
}
