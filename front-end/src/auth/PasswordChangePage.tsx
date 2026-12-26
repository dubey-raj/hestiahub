import { useState } from 'react'
import type { FormEvent } from 'react'
import { Button, Stack, TextField } from '@mui/material'
import FormActions from '../components/ui/FormActions'
import PageState from '../components/ui/PageState'
import SectionCard from '../components/ui/SectionCard'
import { describeRequestError, useSession } from './SessionProvider'

export default function PasswordChangePage() {
  const { changePassword } = useSession()
  const [values, setValues] = useState({
    username: '',
    currentPassword: '',
    newPassword: '',
  })
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setBusy(true)
    setError(null)
    try {
      await changePassword(
        values.username.trim(),
        values.currentPassword,
        values.newPassword,
      )
    } catch (reason) {
      setError(describeRequestError(reason))
      setBusy(false)
    }
  }

  return (
    <SectionCard
      title="Change password"
      description="Changing your password ends active sessions. Sign in again with the new password."
    >
      {error && <PageState kind="error" message={error} />}
      <Stack component="form" spacing={2.5} onSubmit={submit}>
        <TextField
          label="Username"
          autoComplete="username"
          required
          value={values.username}
          onChange={(event) => setValues({ ...values, username: event.target.value })}
          disabled={busy}
        />
        <TextField
          label="Current password"
          type="password"
          autoComplete="current-password"
          required
          value={values.currentPassword}
          onChange={(event) =>
            setValues({ ...values, currentPassword: event.target.value })
          }
          disabled={busy}
        />
        <TextField
          label="New password"
          type="password"
          autoComplete="new-password"
          required
          value={values.newPassword}
          onChange={(event) =>
            setValues({ ...values, newPassword: event.target.value })
          }
          disabled={busy}
        />
        <FormActions align="flex-start">
          <Button type="submit" variant="contained" disabled={busy}>
            {busy ? 'Changing...' : 'Change password'}
          </Button>
        </FormActions>
      </Stack>
    </SectionCard>
  )
}
