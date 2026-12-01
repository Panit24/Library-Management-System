import { useState } from 'react';
import { Link as RouterLink } from 'react-router';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { Button, Link, Pagination, Paper, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow } from '@mui/material';
import AddIcon from '@mui/icons-material/Add';
import { booksApi, type BookSearchParams } from '@/api/endpoints';
import { queryKeys } from '@/api/queryKeys';
import { DebouncedTextField } from '@/components/DebouncedTextField';
import { PageHeader } from '@/components/PageHeader';
import { QueryState } from '@/components/QueryState';
import { StatusChip } from '@/components/StatusChip';
import { formatIsbn } from '@/utils/format';
import { BookFormDialog } from './BookFormDialog';

/** Staff overview of the collection with quick access to add/edit. */
export function InventoryPage() {
  const [params, setParams] = useState<BookSearchParams>({ page: 1, pageSize: 20, sort: 'title_asc' });
  const [adding, setAdding] = useState(false);
  const books = useQuery({ queryKey: queryKeys.bookSearch(params), queryFn: () => booksApi.search(params), placeholderData: keepPreviousData });

  return (
    <>
      <PageHeader
        title="Inventory"
        subtitle="Titles, copies and availability."
        actions={<Button variant="contained" startIcon={<AddIcon />} onClick={() => setAdding(true)}>Add book</Button>}
      />
      <DebouncedTextField
        size="small"
        fullWidth
        sx={{ mb: 2, maxWidth: 480 }}
        placeholder="Filter by title, author or ISBN"
        aria-label="Filter inventory"
        value={params.q ?? ''}
        onCommit={(q) => setParams((p) => ({ ...p, q, page: 1 }))}
      />
      <QueryState isLoading={books.isLoading} error={books.error} isEmpty={books.data?.totalCount === 0} emptyMessage="No books found.">
        <TableContainer component={Paper}>
          <Table size="small">
            <TableHead>
              <TableRow>
                <TableCell>Title</TableCell>
                <TableCell sx={{ display: { xs: 'none', md: 'table-cell' } }}>Author(s)</TableCell>
                <TableCell sx={{ display: { xs: 'none', lg: 'table-cell' } }}>ISBN</TableCell>
                <TableCell align="center">Copies</TableCell>
                <TableCell>Availability</TableCell>
              </TableRow>
            </TableHead>
            <TableBody>
              {books.data?.items.map((b) => (
                <TableRow key={b.id} hover>
                  <TableCell><Link component={RouterLink} to={`/catalog/${b.id}`}>{b.title}</Link></TableCell>
                  <TableCell sx={{ display: { xs: 'none', md: 'table-cell' } }}>{b.authors.join(', ')}</TableCell>
                  <TableCell sx={{ display: { xs: 'none', lg: 'table-cell' }, fontFamily: 'monospace' }}>{formatIsbn(b.isbn)}</TableCell>
                  <TableCell align="center">{b.availableCopies} / {b.totalCopies}</TableCell>
                  <TableCell><StatusChip status={b.availability} /></TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </TableContainer>
        {(books.data?.totalPages ?? 0) > 1 && (
          <Stack alignItems="center" sx={{ mt: 2 }}>
            <Pagination count={books.data!.totalPages} page={params.page} onChange={(_, page) => setParams((p) => ({ ...p, page }))} />
          </Stack>
        )}
      </QueryState>
      <BookFormDialog open={adding} onClose={() => setAdding(false)} />
    </>
  );
}
