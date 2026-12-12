import { Box, Stack, Typography } from '@mui/material'
import type { ReactNode } from 'react'

type PageHeaderProps = {
  title: string
  eyebrow?: string
  description?: ReactNode
  actions?: ReactNode
}

export default function PageHeader({ title, eyebrow, description, actions }: PageHeaderProps) {
  return (
    <Stack
      className="reskin-page-header"
      direction={{ xs: 'column', md: 'row' }}
      alignItems={{ xs: 'stretch', md: 'flex-start' }}
      justifyContent="space-between"
      gap={2}
    >
      <Box>
        {eyebrow && <Typography component="p" className="reskin-eyebrow">{eyebrow}</Typography>}
        <Typography component="h3" className="reskin-page-title text-gray-800">{title}</Typography>
        {description && (
          <Typography component="div" color="text.secondary" className="reskin-page-description">
            {description}
          </Typography>
        )}
      </Box>
      {actions && <Stack direction="row" spacing={1} className="reskin-page-actions">{actions}</Stack>}
    </Stack>
  )
}
