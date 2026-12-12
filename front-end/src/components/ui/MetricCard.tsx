import { Box, Paper, Stack, Typography } from '@mui/material'
import type { ReactNode } from 'react'

type MetricCardProps = {
  label: string
  value: ReactNode
  icon?: ReactNode
  helper?: ReactNode
  className?: string
}

export default function MetricCard({ label, value, icon, helper, className = '' }: MetricCardProps) {
  return (
    <Paper variant="outlined" className={`reskin-metric-card ${className}`.trim()}>
      <Stack direction="row" justifyContent="space-between" alignItems="flex-start" gap={2}>
        <Box>
          <Typography color="text.secondary" variant="body2">{label}</Typography>
          <Typography variant="h5" className="reskin-metric-value">{value}</Typography>
          {helper && <Typography color="text.secondary" variant="caption">{helper}</Typography>}
        </Box>
        {icon && <Box className="reskin-metric-icon" aria-hidden="true">{icon}</Box>}
      </Stack>
    </Paper>
  )
}
