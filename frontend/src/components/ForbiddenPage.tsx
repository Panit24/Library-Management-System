import { Button, Stack, Typography } from '@mui/material';
import { Link } from 'react-router';

export function ForbiddenPage() {
  return (
    <Stack alignItems="center" spacing={2} sx={{ py: 8 }}>
      <Typography variant="h4">403: Not allowed</Typography>
      <Typography color="text.secondary">Your role does not have access to this page.</Typography>
      <Button component={Link} to="/" variant="contained">Go to dashboard</Button>
    </Stack>
  );
}

export function NotFoundPage() {
  return (
    <Stack alignItems="center" spacing={2} sx={{ py: 8 }}>
      <Typography variant="h4">404: Page not found</Typography>
      <Button component={Link} to="/" variant="contained">Go to dashboard</Button>
    </Stack>
  );
}
