import { Box, Table, TableContainer } from '@mui/material'
import type { ReactNode } from 'react'

type ResponsiveTableProps = {
  children: ReactNode
  label: string
  minWidth?: number
}

export default function ResponsiveTable({
  children,
  label,
  minWidth = 720,
}: ResponsiveTableProps) {
  return (
    <Box className="reskin-table-region">
      <TableContainer className="reskin-table-container">
        <Table size="small" aria-label={label} sx={{ minWidth }}>
          {children}
        </Table>
      </TableContainer>
    </Box>
  )
}
