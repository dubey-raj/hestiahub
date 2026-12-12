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
  const { signIn } = useSession()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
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
      await signIn(email, password)
      setPassword('')
    } catch (reason) {
      setPassword('')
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

        <Stack component="form" spacing={2.5} onSubmit={submit} className="signin-form">
          <TextField
            id="signin-email"
            label="Email address"
            type="email"
            autoComplete="username"
            fullWidth
            required
            value={email}
            onChange={(event) => setEmail(event.target.value)}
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
      </SectionCard>
    </Box>
  )
}

export default SignInPage
