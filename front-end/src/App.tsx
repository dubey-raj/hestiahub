import { useEffect, useMemo, useRef, useState } from 'react'
import {
  Box,
  Button,
  Chip,
  Container,
  CssBaseline,
  Divider,
  Stack,
  ThemeProvider,
  Typography,
} from '@mui/material'
import type { PaletteMode } from '@mui/material'
import SignInPage from './auth/SignInPage'
import SocietySelection from './auth/SocietySelection'
import { describeRequestError, rolesForSociety, useSession } from './auth/SessionProvider'
import SocietySetupPage from './features/societies/SocietySetupPage'
import type { SocietySelectionItem } from './features/societies/SocietySetupPage'
import { createAppTheme } from './theme/AppTheme'
import MetricCard from './components/ui/MetricCard'
import PageState from './components/ui/PageState'
import SectionCard from './components/ui/SectionCard'
import PlatformWorkspace from './features/platform/PlatformWorkspace'

const areas = [
  {
    number: '01',
    title: 'Society records',
    description: 'Bring buildings, flats, and resident records together in one place.',
  },
  {
    number: '02',
    title: 'Maintenance & dues',
    description: 'Keep maintenance charges and payment records clear and traceable.',
  },
  {
    number: '03',
    title: 'Insights & reports',
    description: 'Review role-appropriate dashboards, reports, notifications, and exports.',
  },
]

function App() {
  const [mode, setMode] = useState<PaletteMode>('light')
  const [page, setPage] = useState<'overview' | 'sign-in'>('overview')
  const { status, error, session, signOut, retry, dismissChangedSession } = useSession()
  const [signOutError, setSignOutError] = useState<string | null>(null)
  const [signingOut, setSigningOut] = useState(false)
  const [managedSociety, setManagedSociety] = useState<SocietySelectionItem | null | undefined>(undefined)
  const overviewHeadingRef = useRef<HTMLHeadingElement>(null)
  const visitedSignIn = useRef(false)

  useEffect(() => {
    if (page === 'overview' && visitedSignIn.current) {
      overviewHeadingRef.current?.focus()
    }
  }, [page])

  const theme = useMemo(() => createAppTheme(mode), [mode])
  const selectedSocietyAuthorized = managedSociety == null ||
    session?.isPlatformAdmin === true ||
    rolesForSociety(session, managedSociety.id).length > 0
  const workspaceActive = status === 'signed-in' && selectedSocietyAuthorized &&
    (session?.isPlatformAdmin === true || managedSociety !== undefined && managedSociety !== null)

  async function handleSignOut() {
    if (!window.confirm('Sign out of Smart Society on this device?')) return
    setSigningOut(true)
    setSignOutError(null)
    try {
      await signOut()
      setManagedSociety(undefined)
      setPage('overview')
    } catch (reason) {
      setSignOutError(describeRequestError(reason))
    } finally {
      setSigningOut(false)
    }
  }

  return (
    <ThemeProvider theme={theme}>
      <CssBaseline />
      <Box className={`app-shell theme-${mode}`}>
        <a href="#main-content" className="skip-link">Skip to main content</a>
        {!workspaceActive && <Box component="header" className="site-header">
          <Container maxWidth="lg" className="header-content">
            <Box className="brand">
              <Box className="brand-mark" aria-hidden="true">
                S
              </Box>
              <Box>
                <Typography component="span" className="brand-name">
                  Smart Society
                </Typography>
                <Typography component="span" className="brand-caption">
                  Better living, together
                </Typography>
              </Box>
            </Box>
            <Stack direction="row" spacing={1} alignItems="center">
              {status === 'signed-in' && (
                <Button variant="contained" size="small" onClick={handleSignOut} disabled={signingOut}>
                  {signingOut ? 'Signing out...' : 'Sign out'}
                </Button>
              )}
              {status === 'signed-out' && page === 'overview' && (
                <Button
                  variant="contained"
                  size="small"
                  onClick={() => {
                    visitedSignIn.current = true
                    setPage('sign-in')
                  }}
                >
                  Sign in
                </Button>
              )}
              <Button
                variant="outlined"
                size="small"
                onClick={() => setMode((current) => (current === 'light' ? 'dark' : 'light'))}
                aria-label={`Switch to ${mode === 'light' ? 'dark' : 'light'} theme`}
              >
                {mode === 'light' ? 'Dark mode' : 'Light mode'}
              </Button>
            </Stack>
          </Container>
        </Box>}

        <Container
          component="main"
          id="main-content"
          maxWidth={workspaceActive ? false : 'lg'}
          disableGutters={workspaceActive}
          className={workspaceActive ? 'main-content workspace-main' : 'main-content'}
        >
          {status === 'signed-in' && signOutError &&
            <PageState kind="error" message={signOutError} />}
          {status === 'loading' ? (
            <PageState kind="loading" title="Checking your session" message="Restoring secure access..." />
          ) : status === 'changed' ? (
            <PageState kind="warning" message={error ?? ''} action={
              <Button color="inherit" size="small" onClick={() => {
                dismissChangedSession()
                setSignOutError(null)
                setPage('sign-in')
              }}>Sign in</Button>
            } />
          ) : status === 'error' ? (
            <PageState kind="error" message={error ?? ''} action={
              <Button color="inherit" size="small" onClick={retry}>Retry</Button>
            } />
          ) : status === 'signed-in' ? (
            managedSociety === undefined ? (
              session?.isPlatformAdmin ? (
                <PlatformWorkspace
                  onOpenSociety={(society) => setManagedSociety(society)}
                  mode={mode}
                  onToggleTheme={() => setMode((current) => (current === 'light' ? 'dark' : 'light'))}
                  onSignOut={handleSignOut}
                  signingOut={signingOut}
                />
              ) : !selectedSocietyAuthorized ? (
                <PageState
                  kind="error"
                  title="Society access unavailable"
                  message="Your account is not authorized for a workspace destination in this society."
                  action={<Button color="inherit" onClick={() => setManagedSociety(undefined)}>Choose a society</Button>}
                />
              ) : (
                <SocietySelection
                  onManage={(society) => setManagedSociety(society)}
                  onRegister={() => undefined}
                />
              )
            ) : (
              <SocietySetupPage
                society={managedSociety}
                onBack={() => setManagedSociety(undefined)}
                mode={mode}
                onToggleTheme={() => setMode((current) => (current === 'light' ? 'dark' : 'light'))}
                onSignOut={handleSignOut}
                signingOut={signingOut}
              />
            )
          ) : page === 'sign-in' ? (
            <SignInPage onBack={() => setPage('overview')} />
          ) : (
            <>
              <Box className="hero">
                <Box className="hero-copy">
                  <Typography component="p" className="eyebrow">
                    A simpler way to manage your community
                  </Typography>
                  <Typography component="h1" className="hero-title" tabIndex={-1} ref={overviewHeadingRef}>
                    A better home for your society.
                  </Typography>
                  <Typography component="p" className="hero-description">
                    Smart Society will bring the everyday work of your residential community into
                    one clear, organized space.
                  </Typography>
                  <Chip className="status-chip" label="Current-scope MVP available" size="small" />
                </Box>

                <SectionCard
                  className="status-card"
                  title="Getting the essentials ready"
                  description="Society, resident, billing, payment, dashboard, report, export, and notification workflows are available."
                >
                  <Divider className="status-divider" />
                  <Box className="status-line">
                    <Box component="span" className="status-dot" aria-hidden="true" />
                    <Typography variant="body2">
                      Current-scope workflows are integrated with authorized APIs
                    </Typography>
                  </Box>
                </SectionCard>
              </Box>

              <Box component="section" aria-labelledby="areas-heading" className="areas-section">
                <Box className="section-heading">
                  <Box>
                    <Typography component="p" className="eyebrow">
                      THE BIG PICTURE
                    </Typography>
                    <Typography component="h2" id="areas-heading" className="section-title">
                      Made for the everyday
                    </Typography>
                  </Box>
                  <Typography className="section-note" color="text.secondary">
                    Current capabilities
                  </Typography>
                </Box>
                <Box className="area-grid">
                  {areas.map((area) => (
                    <MetricCard
                      key={area.number}
                      label={area.number}
                      value={area.title}
                      helper={area.description}
                      className="area-card"
                    />
                  ))}
                </Box>
              </Box>
            </>
          )}
        </Container>

        {!workspaceActive && <Box component="footer" className="site-footer">
          <Container maxWidth="lg">
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1} justifyContent="space-between">
              <Typography variant="body2">Smart Society</Typography>
              <Typography variant="body2" color="text.secondary">
                Built for stronger communities.
              </Typography>
            </Stack>
          </Container>
        </Box>}
      </Box>
    </ThemeProvider>
  )
}

export default App
