import { useEffect, useRef, useState } from 'react'
import { Box } from '@mui/material'
import type { PaletteMode } from '@mui/material'
import type { ReactNode } from 'react'
import PageHeader from '../ui/PageHeader'
import PageState from '../ui/PageState'
import AppHeader from './AppHeader'
import AppSidebar from './AppSidebar'
import type {
  WorkspaceDestination,
  WorkspaceNavigationItem,
} from './navigation'

type AppShellProps = {
  societyName: string
  roleSummary: string
  items: readonly WorkspaceNavigationItem[]
  activeId: WorkspaceDestination | null
  onSelect: (id: WorkspaceDestination) => void
  onBack: () => void
  mode: PaletteMode
  onToggleTheme: () => void
  onSignOut: () => void
  signingOut: boolean
  showSocietySwitcher: boolean
  children: ReactNode
}

export default function AppShell({
  societyName,
  roleSummary,
  items,
  activeId,
  onSelect,
  onBack,
  mode,
  onToggleTheme,
  onSignOut,
  signingOut,
  showSocietySwitcher,
  children,
}: AppShellProps) {
  const [collapsed, setCollapsed] = useState(false)
  const [mobileOpen, setMobileOpen] = useState(false)
  const pageRef = useRef<HTMLDivElement>(null)
  const activeItem = items.find((item) => item.id === activeId) ?? null
  const unavailableDestination = activeId !== null && activeItem === null
  const selectAllowedDestination = (id: WorkspaceDestination) => {
    if (items.some((item) => item.id === id)) onSelect(id)
  }

  useEffect(() => {
    if (activeId) pageRef.current?.focus()
  }, [activeId])

  return (
    <Box className="workspace-shell">
      <AppSidebar
        items={items}
        activeId={activeId}
        collapsed={collapsed}
        mobileOpen={mobileOpen}
        onSelect={selectAllowedDestination}
        onToggleCollapsed={() => setCollapsed((value) => !value)}
        onMobileClose={() => setMobileOpen(false)}
      />
      <Box className="workspace-main-column">
        <AppHeader
          societyName={societyName}
          roleSummary={roleSummary}
          mode={mode}
          signingOut={signingOut}
          showSocietySwitcher={showSocietySwitcher}
          showNotifications={items.some((item) => item.id === 'notifications')}
          onMenu={() => setMobileOpen(true)}
          onBack={onBack}
          onToggleTheme={onToggleTheme}
          onNotifications={() => selectAllowedDestination('notifications')}
          onSignOut={onSignOut}
          onMyProfile={() => selectAllowedDestination('account-profile')}
          onChangePassword={() => selectAllowedDestination('security')}
        />
        <Box
          component="section"
          className="workspace-content"
          ref={pageRef}
          tabIndex={-1}
          aria-label={activeItem?.label ?? societyName}
        >
          <PageHeader
            title={activeItem?.label ?? societyName}
          />
          {unavailableDestination ? (
            <PageState
              kind="error"
              title="Destination unavailable"
              message="This destination is not available for your current society roles."
            />
          ) : children}
        </Box>
      </Box>
    </Box>
  )
}
