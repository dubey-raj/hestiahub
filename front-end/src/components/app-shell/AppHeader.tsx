import { useState } from 'react'
import { Avatar, Box, Button, Divider, IconButton, Menu, MenuItem, Stack, Typography } from '@mui/material'
import type { PaletteMode } from '@mui/material'
import { LogOutIcon, MenuTwoIcon } from '../ui/TailAdminIcons'
import NotificationDropdown from './NotificationDropdown'
import { useSession } from '../../auth/SessionProvider'

type AppHeaderProps = {
  societyName: string
  roleSummary: string
  mode: PaletteMode
  signingOut: boolean
  showSocietySwitcher: boolean
  showNotifications: boolean
  onMenu: () => void
  onBack: () => void
  onToggleTheme: () => void
  onNotifications: () => void
  onSignOut: () => void
  onMyProfile: () => void
  onChangePassword: () => void
}

export default function AppHeader({
  societyName,
  roleSummary,
  mode,
  signingOut,
  showSocietySwitcher,
  showNotifications,
  onMenu,
  onBack,
  onToggleTheme,
  onNotifications,
  onSignOut,
  onMyProfile,
  onChangePassword,
}: AppHeaderProps) {
  const [anchor, setAnchor] = useState<null | HTMLElement>(null)
  const { session } = useSession()
  const displayName = session?.displayName || session?.username || 'User'
  return (
    <Box component="header" className="workspace-header">
      <Stack direction="row" alignItems="center" justifyContent="space-between" gap={2}>
        <Stack direction="row" alignItems="center" gap={1.5} minWidth={0}>
          <IconButton
            className="workspace-mobile-menu"
            aria-label="Open workspace navigation"
            onClick={onMenu}
          >
            <MenuTwoIcon aria-hidden="true" />
          </IconButton>
          <Box minWidth={0}>
            <Typography variant="h6" className="workspace-header-title" noWrap>
              {societyName}
            </Typography>
            <Typography variant="caption" color="text.secondary" noWrap>
              {roleSummary}
            </Typography>
          </Box>
        </Stack>
        <Stack direction="row" spacing={0.75} alignItems="center" className="workspace-header-actions">
          {showSocietySwitcher &&
            <Button size="small" className="workspace-societies-button" onClick={onBack}>Societies</Button>}
          <IconButton
            onClick={onToggleTheme}
            aria-label={`Switch to ${mode === 'light' ? 'dark' : 'light'} theme`}
            className="workspace-header-icon-button"
          >
            <span aria-hidden="true">{mode === 'light' ? '☾' : '☀'}</span>
          </IconButton>
          {showNotifications && (
            <NotificationDropdown onViewAll={onNotifications} />
          )}
          <Button
            className="workspace-user-button"
            onClick={(event) => setAnchor(event.currentTarget)}
            aria-haspopup="menu"
            aria-expanded={Boolean(anchor)}
          >
            <Avatar className="workspace-user-avatar">
              {displayName.charAt(0).toUpperCase()}
            </Avatar>
            <Box textAlign="left">
              <Typography className="workspace-user-name">{displayName}</Typography>
              <Typography className="workspace-user-role" noWrap>{roleSummary}</Typography>
            </Box>
            <span className="workspace-user-chevron" aria-hidden="true">⌄</span>
          </Button>
          <Menu
            anchorEl={anchor}
            open={Boolean(anchor)}
            onClose={() => setAnchor(null)}
            anchorOrigin={{ vertical: 'bottom', horizontal: 'right' }}
            transformOrigin={{ vertical: 'top', horizontal: 'right' }}
          >
            <Box className="workspace-user-menu-summary">
              <Typography fontWeight={700}>{displayName}</Typography>
              <Typography variant="caption" color="text.secondary">{session?.username}</Typography>
              <Typography variant="caption" color="text.secondary">{roleSummary}</Typography>
            </Box>
            <Divider />
            <MenuItem onClick={() => { setAnchor(null); onMyProfile() }}>
              My profile
            </MenuItem>
            <MenuItem onClick={() => { setAnchor(null); onChangePassword() }}>
              Change password
            </MenuItem>
            {showSocietySwitcher && (
              <MenuItem
                onClick={() => {
                  setAnchor(null)
                  onBack()
                }}
              >
                Switch society
              </MenuItem>
            )}
            <MenuItem
              disabled={signingOut}
              onClick={() => {
                setAnchor(null)
                onSignOut()
              }}
            >
              <LogOutIcon className="workspace-menu-icon" />
              {signingOut ? 'Signing out...' : 'Sign out'}
            </MenuItem>
          </Menu>
        </Stack>
      </Stack>
    </Box>
  )
}
