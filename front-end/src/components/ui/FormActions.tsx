import { Stack } from '@mui/material'
import type { ReactNode } from 'react'

export default function FormActions({
  children,
  align = 'flex-end',
}: {
  children: ReactNode
  align?: 'flex-start' | 'center' | 'flex-end'
}) {
  return (
    <Stack
      direction={{ xs: 'column-reverse', sm: 'row' }}
      justifyContent={align}
      alignItems={{ xs: 'stretch', sm: 'center' }}
      gap={1.25}
      className="reskin-form-actions"
    >
      {children}
    </Stack>
  )
}
