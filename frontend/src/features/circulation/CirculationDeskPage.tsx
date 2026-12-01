import { useState } from 'react';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { Alert, Box, Button, Card, CardContent, Grid, Pagination, Stack, TextField, Typography } from '@mui/material';
import { loansApi, type LoanSearchParams } from '@/api/endpoints';
import { queryKeys } from '@/api/queryKeys';
import type { User } from '@/api/types';
import { DebouncedTextField } from '@/components/DebouncedTextField';
import { LoanTable } from '@/components/LoanTable';
import { PageHeader } from '@/components/PageHeader';
import { QueryState } from '@/components/QueryState';
import { UserPicker } from '@/components/UserPicker';
import { useLibraryMutation } from '@/features/catalog/bookMutations';
import { formatDate } from '@/utils/format';

/** Librarian desk: lend a scanned copy to a user, and process returns. */
export function CirculationDeskPage() {
  return (
    <>
      <PageHeader title="Circulation desk" subtitle="Assign books to users and process returns." />
      <Grid container spacing={3}>
        <Grid size={{ xs: 12, lg: 4 }}><AssignCard /></Grid>
        <Grid size={{ xs: 12, lg: 8 }}><ReturnsCard /></Grid>
      </Grid>
    </>
  );
}

function AssignCard() {
  const [user, setUser] = useState<User | null>(null);
  const [barcode, setBarcode] = useState('');
  const assign = useLibraryMutation((input: { userId: number; barcode: string }) => loansApi.assign(input), {
    success: (loan) => `"${loan.bookTitle}" lent to ${loan.borrowerName}, due ${formatDate(loan.dueAt)}.`,
    onSuccess: () => setBarcode(''),
    silentError: true,
  });

  return (
    <Card>
      <CardContent>
        <Typography variant="h6" gutterBottom>Assign a book</Typography>
        <Box component="form" noValidate onSubmit={(e) => { e.preventDefault(); if (user && barcode.trim()) assign.mutate({ userId: user.id, barcode: barcode.trim() }); }}>
          <Stack spacing={2}>
            {assign.error && <Alert severity="error">{assign.error.message}</Alert>}
            <UserPicker value={user} onChange={setUser} />
            <TextField label="Copy barcode" value={barcode} onChange={(e) => setBarcode(e.target.value)} helperText="Scan or type the barcode on the book, e.g. LIB-000002" />
            <Button type="submit" variant="contained" disabled={!user || !barcode.trim() || assign.isPending}>Lend</Button>
          </Stack>
        </Box>
      </CardContent>
    </Card>
  );
}

function ReturnsCard() {
  const [q, setQ] = useState('');
  const [page, setPage] = useState(1);
  const [overduePage, setOverduePage] = useState(1);
  // Overdue loans are listed first (most urgent), then the remaining active loans; the API computes "Overdue".
  const params: LoanSearchParams = { q: q || undefined, page, pageSize: 10, sort: 'due_asc' };
  const active = useQuery({ queryKey: queryKeys.loanHistory({ ...params, status: 'Active' }), queryFn: () => loansApi.history({ ...params, status: 'Active' }), placeholderData: keepPreviousData });
  const overdueParams: LoanSearchParams = { ...params, status: 'Overdue', page: overduePage };
  const overdue = useQuery({ queryKey: queryKeys.loanHistory(overdueParams), queryFn: () => loansApi.history(overdueParams), placeholderData: keepPreviousData });
  const giveBack = useLibraryMutation((loanId: number) => loansApi.return(loanId), { success: (l) => `Returned "${l.bookTitle}" from ${l.borrowerName}.` });

  const returnButton = (loan: { id: number }) => (
    <Button size="small" variant="outlined" disabled={giveBack.isPending} onClick={() => giveBack.mutate(loan.id)}>Return</Button>
  );

  return (
    <Card>
      <CardContent>
        <Typography variant="h6" gutterBottom>Process returns</Typography>
        <DebouncedTextField fullWidth size="small" sx={{ mb: 2 }} placeholder="Find by book, barcode, borrower name or email" aria-label="Find loans"
          value={q} onCommit={(v) => { setQ(v.trim()); setPage(1); setOverduePage(1); }} />

        {(overdue.data?.totalCount ?? 0) > 0 && (
          <Box sx={{ mb: 3 }}>
            <Typography variant="subtitle2" color="error" gutterBottom>Overdue ({overdue.data!.totalCount})</Typography>
            <LoanTable loans={overdue.data!.items} showBorrower hideReturned action={returnButton} />
            {overdue.data!.totalPages > 1 && (
              <Stack alignItems="center" sx={{ mt: 1 }}>
                <Pagination size="small" count={overdue.data!.totalPages} page={overduePage} onChange={(_, p) => setOverduePage(p)} />
              </Stack>
            )}
          </Box>
        )}

        <Typography variant="subtitle2" gutterBottom>On loan (by due date)</Typography>
        <QueryState isLoading={active.isLoading} error={active.error} isEmpty={active.data?.totalCount === 0} emptyMessage="No active loans match.">
          <LoanTable loans={active.data?.items ?? []} showBorrower hideReturned action={returnButton} />
          {(active.data?.totalPages ?? 0) > 1 && (
            <Stack alignItems="center" sx={{ mt: 2 }}>
              <Pagination count={active.data!.totalPages} page={page} onChange={(_, p) => setPage(p)} />
            </Stack>
          )}
        </QueryState>
      </CardContent>
    </Card>
  );
}
