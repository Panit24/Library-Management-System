import type { ReactNode } from 'react';
import { Alert, Box, Button, CircularProgress, Stack, Typography } from '@mui/material';
import InboxOutlinedIcon from '@mui/icons-material/InboxOutlined';
import type { ApiError } from '@/api/apiError';

interface QueryStateProps {
  isLoading: boolean;
  error: ApiError | Error | null;
  isEmpty?: boolean;
  emptyMessage?: string;
  emptyAction?: ReactNode;
  onRetry?: () => void;
  children: ReactNode;
}

/** Uniform loading / error / empty / content rendering for every data-driven view. */
export function QueryState({ isLoading, error, isEmpty, emptyMessage = 'Nothing here yet.', emptyAction, onRetry, children }: QueryStateProps) {
  if (isLoading) {
    return (
      <Box role="status" aria-label="Loading" sx={{ display: 'flex', justifyContent: 'center', py: 6 }}>
        <CircularProgress />
      </Box>
    );
  }
  if (error) {
    return (
      <Alert
        severity="error"
        action={onRetry ? <Button color="inherit" size="small" onClick={onRetry}>Retry</Button> : undefined}
      >
        {error.message}
      </Alert>
    );
  }
  if (isEmpty) {
    return (
      <Stack alignItems="center" spacing={1} sx={{ py: 6, color: 'text.secondary' }}>
        <InboxOutlinedIcon fontSize="large" />
        <Typography>{emptyMessage}</Typography>
        {emptyAction}
      </Stack>
    );
  }
  return <>{children}</>;
}
