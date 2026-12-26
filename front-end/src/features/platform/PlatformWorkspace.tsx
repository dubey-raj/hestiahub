import { useCallback, useEffect, useState } from 'react'
import { Box, Button, Stack } from '@mui/material'
import type { PaletteMode } from '@mui/material'
import { apiRequest, describeRequestError, useSession } from '../../auth/SessionProvider'
import SocietySelection from '../../auth/SocietySelection'
import AppShell from '../../components/app-shell/AppShell'
import {
  getPlatformNavigation,
  type WorkspaceDestination,
} from '../../components/app-shell/navigation'
import MetricCard from '../../components/ui/MetricCard'
import PageState from '../../components/ui/PageState'
import SectionCard from '../../components/ui/SectionCard'
import type { SocietySelectionItem } from '../societies/SocietySetupPage'
import { RegistrationForm } from '../societies/SocietySetupPage'
import PasswordChangePage from '../../auth/PasswordChangePage'
import AccountProfilePage from '../../auth/AccountProfilePage'

type PlatformDashboardData = {
  totalSocieties: number
  totalUsers: number
}

export default function PlatformWorkspace({
  onOpenSociety,
  mode,
  onToggleTheme,
  onSignOut,
  signingOut,
}: {
  onOpenSociety: (society: SocietySelectionItem) => void
  mode: PaletteMode
  onToggleTheme: () => void
  onSignOut: () => void
  signingOut: boolean
}) {
  const { session } = useSession()
  const [active, setActive] = useState<WorkspaceDestination>('platform-dashboard')
  const [data, setData] = useState<PlatformDashboardData | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)
  const [attempt, setAttempt] = useState(0)
  const items = getPlatformNavigation()

  const loadDashboard = useCallback(() => {
    if (!session) return
    setLoading(true)
    setError(null)
    apiRequest('/platform/dashboard', {
      headers: { Authorization: `Bearer ${session.accessToken}` },
    })
      .then((response) => response.json())
      .then((value: unknown) => {
        if (typeof value !== 'object' || value === null ||
            !('totalSocieties' in value) || typeof value.totalSocieties !== 'number' ||
            !('totalUsers' in value) || typeof value.totalUsers !== 'number') {
          throw new Error('Invalid platform dashboard response.')
        }
        setData({ totalSocieties: value.totalSocieties, totalUsers: value.totalUsers })
      })
      .catch((reason: unknown) => setError(describeRequestError(reason)))
      .finally(() => setLoading(false))
  }, [session])

  useEffect(loadDashboard, [loadDashboard, attempt])

  return (
    <AppShell
      societyName="Platform administration"
      roleSummary="PlatformAdministrator"
      items={items}
      activeId={active}
      onSelect={setActive}
      onBack={() => setActive('platform-dashboard')}
      mode={mode}
      onToggleTheme={onToggleTheme}
      onSignOut={onSignOut}
      signingOut={signingOut}
      showSocietySwitcher={false}
    >
      {active === 'platform-dashboard' && (
        <Stack spacing={3}>
          {loading ? (
            <PageState kind="loading" title="Loading platform dashboard" message="Counting societies and users..." />
          ) : error ? (
            <PageState
              kind="error"
              message={error}
              action={<Button color="inherit" size="small" onClick={() => setAttempt((value) => value + 1)}>Retry</Button>}
            />
          ) : data ? (
            <Box className="dashboard-card-grid">
              <MetricCard label="Total societies" value={data.totalSocieties} helper="Registered on the platform" />
              <MetricCard label="Total users" value={data.totalUsers} helper="Identity accounts across societies" />
            </Box>
          ) : null}
        </Stack>
      )}
      {active === 'platform-societies' && (
        <SocietySelection onManage={onOpenSociety} onRegister={() => setActive('platform-register')} embedded />
      )}
      {active === 'platform-register' && (
        <SectionCard title="Register society" description="Create the society and its initial administrator account together.">
          <RegistrationForm
            onCreated={(created) => {
              setAttempt((value) => value + 1)
              onOpenSociety(created)
            }}
          />
        </SectionCard>
      )}
      {active === 'security' && <PasswordChangePage />}
      {active === 'account-profile' && <AccountProfilePage />}
    </AppShell>
  )
}
