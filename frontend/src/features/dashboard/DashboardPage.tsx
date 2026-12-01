import { Link as RouterLink } from 'react-router';
import { useQuery } from '@tanstack/react-query';
import { Alert, Button, Card, CardContent, Grid, Stack, Typography } from '@mui/material';
import { dashboardApi } from '@/api/endpoints';
import { queryKeys } from '@/api/queryKeys';
import type { MemberDashboard, StaffDashboard } from '@/api/types';
import { useAuth } from '@/auth/AuthContext';
import { LoanTable } from '@/components/LoanTable';
import { PageHeader } from '@/components/PageHeader';
import { QueryState } from '@/components/QueryState';

function Stat({ label, value, color }: { label: string; value: number | string; color?: string }) {
  return (
    <Card sx={{ height: '100%' }}>
      <CardContent>
        <Typography variant="body2" color="text.secondary">{label}</Typography>
        <Typography variant="h4" sx={{ color, mt: 0.5 }}>{value}</Typography>
      </CardContent>
    </Card>
  );
}

export function DashboardPage() {
  const { user } = useAuth();
  const summary = useQuery({ queryKey: queryKeys.dashboard, queryFn: dashboardApi.summary });

  return (
    <>
      <PageHeader title={`Hello, ${user?.firstName ?? ''} 👋`} subtitle={user?.role === 'Member' ? 'Your library at a glance.' : 'Library operations at a glance.'} />
      <QueryState isLoading={summary.isLoading} error={summary.error} onRetry={() => summary.refetch()}>
        {summary.data?.member && <MemberView data={summary.data.member} />}
        {summary.data?.staff && <StaffView data={summary.data.staff} />}
      </QueryState>
    </>
  );
}

function MemberView({ data }: { data: MemberDashboard }) {
  return (
    <Stack spacing={3}>
      {data.overdueLoans > 0 && <Alert severity="error">You have {data.overdueLoans} overdue {data.overdueLoans === 1 ? 'book' : 'books'}. Please return them as soon as possible.</Alert>}
      <Grid container spacing={2}>
        <Grid size={{ xs: 6, md: 3 }}><Stat label="On loan" value={`${data.activeLoans} / ${data.maxActiveLoans}`} /></Grid>
        <Grid size={{ xs: 6, md: 3 }}><Stat label="Overdue" value={data.overdueLoans} color={data.overdueLoans ? 'error.main' : undefined} /></Grid>
        <Grid size={{ xs: 6, md: 3 }}><Stat label="Due within 3 days" value={data.dueSoon} color={data.dueSoon ? 'warning.main' : undefined} /></Grid>
        <Grid size={{ xs: 6, md: 3 }}><Stat label="Books returned" value={data.returnedLoans} /></Grid>
      </Grid>
      <div>
        <Stack direction="row" justifyContent="space-between" alignItems="center" sx={{ mb: 1 }}>
          <Typography variant="h6">Currently borrowed</Typography>
          <Button component={RouterLink} to="/my-loans">All my loans</Button>
        </Stack>
        {data.currentLoans.length === 0 ? (
          <Card><CardContent>
            <Typography color="text.secondary" sx={{ mb: 1 }}>You have no books on loan.</Typography>
            <Button component={RouterLink} to="/catalog" variant="contained">Browse the catalog</Button>
          </CardContent></Card>
        ) : (
          <LoanTable loans={data.currentLoans} hideReturned />
        )}
      </div>
    </Stack>
  );
}

function StaffView({ data }: { data: StaffDashboard }) {
  return (
    <Stack spacing={3}>
      <Grid container spacing={2}>
        <Grid size={{ xs: 6, md: 3 }}><Stat label="Titles" value={data.totalTitles} /></Grid>
        <Grid size={{ xs: 6, md: 3 }}><Stat label="Copies available" value={`${data.availableCopies} / ${data.totalCopies}`} /></Grid>
        <Grid size={{ xs: 6, md: 3 }}><Stat label="On loan" value={data.copiesOnLoan} /></Grid>
        <Grid size={{ xs: 6, md: 3 }}><Stat label="Overdue loans" value={data.overdueLoans} color={data.overdueLoans ? 'error.main' : undefined} /></Grid>
        <Grid size={{ xs: 6, md: 3 }}><Stat label="Maintenance / lost" value={data.copiesUnavailable} /></Grid>
        <Grid size={{ xs: 6, md: 3 }}><Stat label="Active members" value={data.activeMembers} /></Grid>
        <Grid size={{ xs: 6, md: 3 }}><Stat label="Loans (30 days)" value={data.loansLast30Days} /></Grid>
        <Grid size={{ xs: 6, md: 3 }}><Stat label="Active loans" value={data.activeLoans} /></Grid>
      </Grid>
      {data.overdueLoansList.length > 0 && (
        <div>
          <Typography variant="h6" gutterBottom color="error">Most overdue</Typography>
          <LoanTable loans={data.overdueLoansList} showBorrower hideReturned />
        </div>
      )}
      <div>
        <Stack direction="row" justifyContent="space-between" alignItems="center" sx={{ mb: 1 }}>
          <Typography variant="h6">Recent transactions</Typography>
          <Button component={RouterLink} to="/history">Full history</Button>
        </Stack>
        <LoanTable loans={data.recentTransactions} showBorrower />
      </div>
    </Stack>
  );
}
