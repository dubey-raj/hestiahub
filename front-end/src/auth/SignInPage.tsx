import { useEffect, useRef, useState } from 'react'
import type { FormEvent } from 'react'
import { Box, Button, Stack, TextField, Typography } from '@mui/material'
import { describeRequestError, useSession } from './SessionProvider'
import FormActions from '../components/ui/FormActions'
import PageState from '../components/ui/PageState'
import SectionCard from '../components/ui/SectionCard'

type SignInPageProps = {
  onBack: () => void
}

function SignInPage({ onBack }: SignInPageProps) {
  const headingRef = useRef<HTMLHeadingElement>(null)
  const { signIn, changePassword } = useSession()
  const [username, setUsername] = useState('')
  const [password, setPassword] = useState('')
  const [newPassword, setNewPassword] = useState('')
  const [forcedUsername, setForcedUsername] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    headingRef.current?.focus()
  }, [])

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setBusy(true)
    setError(null)
    try {
      const requiredUsername = await signIn(username, password)
      if (requiredUsername) {
        setForcedUsername(requiredUsername)
      } else {
        setPassword('')
      }
    } catch (reason) {
      setPassword('')
      setError(describeRequestError(reason))
    } finally {
      setBusy(false)
    }
  }

  async function replacePassword(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!forcedUsername) return
    setBusy(true)
    setError(null)
    try {
      await changePassword(forcedUsername, password, newPassword)
      await signIn(forcedUsername, newPassword)
      setForcedUsername(null)
      setPassword('')
      setNewPassword('')
    } catch (reason) {
      setError(describeRequestError(reason))
    } finally {
      setBusy(false)
    }
  }

  return (
    <Box className="signin-layout">
      <Box className="signin-intro">
        <Typography component="p" className="eyebrow">
          WELCOME TO SMART SOCIETY
        </Typography>
        <Typography component="h1" tabIndex={-1} ref={headingRef} className="signin-title">
          Your community, all in one place.
        </Typography>
        <Typography component="p" color="text.secondary" className="signin-description">
          Sign in to access the information and services available to your society.
        </Typography>
        <Button onClick={onBack} className="back-button">
          Back to overview
        </Button>
      </Box>

      <SectionCard
        className="signin-card"
        headingId="signin-heading"
        title="Sign in"
        description="Use the account provided by your society."
      >
        {error && <PageState kind="error" message={error} />}

        {forcedUsername ? (
          <Stack
            component="form"
            spacing={2.5}
            onSubmit={replacePassword}
            className="signin-form"
          >
            <Typography color="text.secondary">
              Replace the temporary password for <strong>{forcedUsername}</strong>.
            </Typography>
            <TextField
              id="signin-new-password"
              label="New password"
              type="password"
              autoComplete="new-password"
              fullWidth
              required
              value={newPassword}
              onChange={(event) => setNewPassword(event.target.value)}
              disabled={busy}
            />
            <FormActions align="flex-start">
              <Button type="submit" variant="contained" size="large" fullWidth disabled={busy}>
                {busy ? 'Updating password...' : 'Set new password and sign in'}
              </Button>
            </FormActions>
          </Stack>
        ) : (
          <Stack component="form" spacing={2.5} onSubmit={submit} className="signin-form">
            <TextField
              id="signin-username"
              label="Username"
              autoComplete="username"
              fullWidth
              required
              value={username}
              onChange={(event) => setUsername(event.target.value)}
              disabled={busy}
            />
            <TextField
              id="signin-password"
              label="Password"
              type="password"
              autoComplete="current-password"
              fullWidth
              required
              value={password}
              onChange={(event) => setPassword(event.target.value)}
              disabled={busy}
            />
            <FormActions align="flex-start">
              <Button type="submit" variant="contained" size="large" fullWidth disabled={busy}>
                {busy ? 'Signing in...' : 'Sign in'}
              </Button>
            </FormActions>
          </Stack>
        )}
      </SectionCard>
    </Box>
  )
}

export default SignInPage
