import { Box, Paper, Stack, Typography } from '@mui/material'
import type { ReactNode } from 'react'

type SectionCardProps = {
  title?: string
  headingId?: string
  description?: ReactNode
  action?: ReactNode
  children: ReactNode
  className?: string
}

export default function SectionCard({
  title,
  headingId,
  description,
  action,
  children,
  className = '',
}: SectionCardProps) {
  return (
    <Paper
      variant="outlined"
      className={`reskin-section-card ${className}`.trim()}
      aria-labelledby={headingId}
    >
      {(title || description || action) && (
        <Stack
          direction={{ xs: 'column', sm: 'row' }}
          alignItems={{ xs: 'stretch', sm: 'flex-start' }}
          justifyContent="space-between"
          gap={2}
          className="reskin-section-heading"
        >
          <Box>
            {title && (
              <Typography
                component="h3"
                id={headingId}
                className="reskin-section-title text-gray-800"
              >
                {title}
              </Typography>
            )}
            {description && (
              <Typography component="div" color="text.secondary" className="reskin-section-description">
                {description}
              </Typography>
            )}
          </Box>
          {action}
        </Stack>
      )}
      <Box className="reskin-section-body">{children}</Box>
    </Paper>
  )
}
