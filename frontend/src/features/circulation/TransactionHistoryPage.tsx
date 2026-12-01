import { useState } from 'react';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { MenuItem, Pagination, Paper, Stack, TextField, Typography } from '@mui/material';
import { loansApi, type LoanSearchParams } from '@/api/endpoints';
import { queryKeys } from '@/api/queryKeys';
import type { LoanStatus } from '@/api/types';
import { DebouncedTextField } from '@/components/DebouncedTextField';
import { LoanTable } from '@/components/LoanTable';
import { PageHeader } from '@/components/PageHeader';
import { QueryState } from '@/components/QueryState';

/** Complete borrowing & return history for staff, with server-side filters and paging. */
export function TransactionHistoryPage() {
  const [params, setParams] = useState<LoanSearchParams>({ page: 1, pageSize: 20, sort: 'newest' });
  const history = useQuery({ queryKey: queryKeys.loanHistory(params), queryFn: () => loansApi.history(params), placeholderData: keepPreviousData });
  const set = (patch: Partial<LoanSearchParams>) => setParams((p) => ({ ...p, ...patch, page: patch.page ?? 1 }));
  // <input type="date"> gives "yyyy-mm-dd" in local time; the API expects ISO-8601 instants.
  const toIso = (date: string) => (date ? new Date(`${date}T00:00:00`).toISOString() : undefined);

  return (
    <>
      <PageHeader title="Transaction history" subtitle="Every borrowing and return, with user, book, dates and status." />
      <Paper sx={{ p: 2, mb: 2 }}>
        <Stack direction={{ xs: 'column', md: 'row' }} spacing={2}>
          <DebouncedTextField size="small" label="Search" placeholder="Book, ISBN, barcode, borrower" sx={{ flex: 2 }}
            value={params.q ?? ''} onCommit={(q) => set({ q: q || undefined })} />
          <TextField select size="small" label="Status" sx={{ minWidth: 150 }} value={params.status ?? ''} onChange={(e) => set({ status: (e.target.value || undefined) as LoanStatus | undefined })}>
            <MenuItem value="">All</MenuItem>
            <MenuItem value="Active">Active</MenuItem>
            <MenuItem value="Overdue">Overdue</MenuItem>
            <MenuItem value="Returned">Returned</MenuItem>
          </TextField>
          <TextField size="small" type="date" label="Borrowed from" slotProps={{ inputLabel: { shrink: true } }} onChange={(e) => set({ from: toIso(e.target.value) })} />
          <TextField size="small" type="date" label="Borrowed before" slotProps={{ inputLabel: { shrink: true } }} onChange={(e) => set({ to: toIso(e.target.value) })} />
          <TextField select size="small" label="Sort" sx={{ minWidth: 150 }} value={params.sort} onChange={(e) => set({ sort: e.target.value as LoanSearchParams['sort'] })}>
            <MenuItem value="newest">Newest first</MenuItem>
            <MenuItem value="oldest">Oldest first</MenuItem>
            <MenuItem value="due_asc">Due date</MenuItem>
          </TextField>
        </Stack>
      </Paper>
      <QueryState isLoading={history.isLoading} error={history.error} onRetry={() => history.refetch()} isEmpty={history.data?.totalCount === 0} emptyMessage="No transactions match these filters.">
        <Typography variant="body2" color="text.secondary" sx={{ mb: 1 }}>{history.data?.totalCount} transactions</Typography>
        <LoanTable loans={history.data?.items ?? []} showBorrower />
        {(history.data?.totalPages ?? 0) > 1 && (
          <Stack alignItems="center" sx={{ mt: 2 }}>
            <Pagination count={history.data!.totalPages} page={params.page} onChange={(_, page) => set({ page })} />
          </Stack>
        )}
      </QueryState>
    </>
  );
}
