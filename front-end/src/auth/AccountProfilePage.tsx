import { Stack, Typography } from '@mui/material'
import SectionCard from '../components/ui/SectionCard'
import { useSession } from './SessionProvider'

export default function AccountProfilePage() {
  const { session } = useSession()
  return (
    <SectionCard
      title="My profile"
      description="Basic information from your authenticated account."
    >
      <Stack spacing={1.5}>
        <Typography>
          <strong>Name:</strong> {session?.displayName ?? '—'}
        </Typography>
        <Typography>
          <strong>Username:</strong> {session?.username ?? '—'}
        </Typography>
        <Typography>
          <strong>Platform administrator:</strong>{' '}
          {session?.isPlatformAdmin ? 'Yes' : 'No'}
        </Typography>
      </Stack>
    </SectionCard>
  )
}
