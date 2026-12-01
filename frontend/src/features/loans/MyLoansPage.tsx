import { useState } from 'react';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { Button, Pagination, Stack, Tab, Tabs } from '@mui/material';
import { loansApi, type LoanSearchParams } from '@/api/endpoints';
import { queryKeys } from '@/api/queryKeys';
import type { Loan, LoanStatus } from '@/api/types';
import { ConfirmDialog } from '@/components/ConfirmDialog';
import { LoanTable } from '@/components/LoanTable';
import { PageHeader } from '@/components/PageHeader';
import { QueryState } from '@/components/QueryState';
import { useLibraryMutation } from '@/features/catalog/bookMutations';

const TABS: { label: string; status?: LoanStatus }[] = [
  { label: 'All' },
  { label: 'Active', status: 'Active' },
  { label: 'Overdue', status: 'Overdue' },
  { label: 'Returned', status: 'Returned' },
];

/** Personal borrowing history with self-service returns. */
export function MyLoansPage() {
  const [tab, setTab] = useState(0);
  const [page, setPage] = useState(1);
  const [returning, setReturning] = useState<Loan | null>(null);
  const params: LoanSearchParams = { status: TABS[tab]!.status, page, pageSize: 10, sort: 'newest' };
  const loans = useQuery({ queryKey: queryKeys.myLoans(params), queryFn: () => loansApi.mine(params), placeholderData: keepPreviousData });
  const giveBack = useLibraryMutation((loanId: number) => loansApi.return(loanId), { success: (l) => `Returned "${l.bookTitle}". Thank you!` });

  return (
    <>
      <PageHeader title="My loans" subtitle="Your borrowing history. Return books here when you're done." />
      <Tabs value={tab} onChange={(_, v: number) => { setTab(v); setPage(1); }} sx={{ mb: 2 }} variant="scrollable">
        {TABS.map((t) => <Tab key={t.label} label={t.label} />)}
      </Tabs>
      <QueryState isLoading={loans.isLoading} error={loans.error} isEmpty={loans.data?.totalCount === 0} emptyMessage="No loans in this list.">
        <LoanTable
          loans={loans.data?.items ?? []}
          action={(loan) => loan.status !== 'Returned' && (
            <Button size="small" variant="outlined" onClick={() => setReturning(loan)}>Return</Button>
          )}
        />
        {(loans.data?.totalPages ?? 0) > 1 && (
          <Stack alignItems="center" sx={{ mt: 2 }}>
            <Pagination count={loans.data!.totalPages} page={page} onChange={(_, p) => setPage(p)} />
          </Stack>
        )}
      </QueryState>
      <ConfirmDialog
        open={!!returning}
        title="Return this book?"
        message={`"${returning?.bookTitle}" (copy ${returning?.copyBarcode}) will be marked as returned.`}
        confirmLabel="Return"
        busy={giveBack.isPending}
        onConfirm={() => returning && giveBack.mutate(returning.id, { onSettled: () => setReturning(null) })}
        onClose={() => setReturning(null)}
      />
    </>
  );
}
