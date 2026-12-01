import { useState } from 'react';
import { Link as RouterLink, useNavigate, useParams } from 'react-router';
import { useQuery } from '@tanstack/react-query';
import {
  Box, Breadcrumbs, Button, Card, CardContent, Chip, Grid, IconButton, Link, Menu, MenuItem, Stack, Table, TableBody,
  TableCell, TableContainer, TableHead, TableRow, Tooltip, Typography,
} from '@mui/material';
import MoreVertIcon from '@mui/icons-material/MoreVert';
import { booksApi, loansApi } from '@/api/endpoints';
import { queryKeys } from '@/api/queryKeys';
import type { BookCopy, BookDetails } from '@/api/types';
import { useAuth } from '@/auth/AuthContext';
import { ConfirmDialog } from '@/components/ConfirmDialog';
import { QueryState } from '@/components/QueryState';
import { StatusChip } from '@/components/StatusChip';
import { BookFormDialog } from '@/features/inventory/BookFormDialog';
import { formatDate, formatIsbn } from '@/utils/format';
import { useLibraryMutation } from './bookMutations';
import { AddCopyDialog, AssignCopyDialog, EditCopyDialog } from './CopyDialogs';

export function BookDetailsPage() {
  const bookId = Number(useParams().bookId);
  const { isStaff, hasRole } = useAuth();
  const navigate = useNavigate();
  const book = useQuery({ queryKey: queryKeys.book(bookId), queryFn: () => booksApi.get(bookId), enabled: Number.isInteger(bookId) });

  const [editing, setEditing] = useState(false);
  const [deleting, setDeleting] = useState(false);
  const [addingCopy, setAddingCopy] = useState(false);

  const borrow = useLibraryMutation(() => loansApi.borrow(bookId), {
    success: (loan) => `Borrowed! Copy ${loan.copyBarcode} is due ${formatDate(loan.dueAt)}.`,
  });
  const remove = useLibraryMutation(() => booksApi.remove(bookId), {
    success: 'Book removed from the catalog.',
    onSuccess: () => navigate('/catalog'),
  });

  return (
    <QueryState isLoading={book.isLoading} error={book.error} onRetry={() => book.refetch()}>
      {book.data && (
        <>
          <Breadcrumbs sx={{ mb: 2 }}>
            <Link component={RouterLink} to="/catalog" underline="hover">Catalog</Link>
            <Typography color="text.primary">{book.data.title}</Typography>
          </Breadcrumbs>

          <Grid container spacing={3}>
            <Grid size={{ xs: 12, md: 8 }}>
              <BookInfo book={book.data} />
            </Grid>
            <Grid size={{ xs: 12, md: 4 }}>
              <Card>
                <CardContent>
                  <Stack spacing={1.5}>
                    <StatusChip status={book.data.availability} size="medium" />
                    <Typography variant="h5">{book.data.availableCopies} / {book.data.totalCopies}</Typography>
                    <Typography color="text.secondary">copies available</Typography>
                    {hasRole('Member') && (
                      <Tooltip title={book.data.availableCopies === 0 ? 'All copies are currently unavailable.' : ''}>
                        <span>
                          <Button fullWidth variant="contained" size="large" disabled={book.data.availableCopies === 0 || borrow.isPending} onClick={() => borrow.mutate(undefined)}>
                            {borrow.isPending ? 'Borrowing…' : 'Borrow this book'}
                          </Button>
                        </span>
                      </Tooltip>
                    )}
                    {isStaff && (
                      <Stack direction="row" spacing={1}>
                        <Button variant="outlined" fullWidth onClick={() => setEditing(true)}>Edit</Button>
                        <Button variant="outlined" color="error" fullWidth onClick={() => setDeleting(true)}>Delete</Button>
                      </Stack>
                    )}
                  </Stack>
                </CardContent>
              </Card>
            </Grid>

            <Grid size={12}>
              <CopiesTable book={book.data} onAdd={isStaff ? () => setAddingCopy(true) : undefined} />
            </Grid>
          </Grid>

          {isStaff && (
            <>
              <BookFormDialog open={editing} book={book.data} onClose={() => setEditing(false)} />
              <AddCopyDialog open={addingCopy} bookId={bookId} onClose={() => setAddingCopy(false)} />
              <ConfirmDialog
                open={deleting}
                title="Delete this book?"
                message="The title and its copies are removed from the catalog. Loan history is kept. Books with a copy on loan cannot be deleted."
                confirmLabel="Delete"
                destructive
                busy={remove.isPending}
                onConfirm={() => remove.mutate(undefined, { onSettled: () => setDeleting(false) })}
                onClose={() => setDeleting(false)}
              />
            </>
          )}
        </>
      )}
    </QueryState>
  );
}

function BookInfo({ book }: { book: BookDetails }) {
  return (
    <Card>
      <CardContent>
        <Typography variant="h4" component="h1">{book.title}</Typography>
        <Typography variant="h6" color="text.secondary" sx={{ fontWeight: 400 }}>
          by {book.authors.map((a) => a.fullName).join(', ')}
        </Typography>
        <Stack direction="row" spacing={0.5} sx={{ my: 2, flexWrap: 'wrap', rowGap: 0.5 }}>
          {book.categories.map((c) => <Chip key={c.id} label={c.name} size="small" />)}
        </Stack>
        {book.description && <Typography sx={{ mb: 2 }}>{book.description}</Typography>}
        <Box component="dl" sx={{ display: 'grid', gridTemplateColumns: 'max-content 1fr', columnGap: 3, rowGap: 1, m: 0 }}>
          <Typography component="dt" color="text.secondary">ISBN</Typography>
          <Typography component="dd" sx={{ m: 0 }}>{formatIsbn(book.isbn)}</Typography>
          <Typography component="dt" color="text.secondary">Publisher</Typography>
          <Typography component="dd" sx={{ m: 0 }}>{book.publisher.name}</Typography>
          <Typography component="dt" color="text.secondary">Published</Typography>
          <Typography component="dd" sx={{ m: 0 }}>{book.publicationYear}</Typography>
        </Box>
      </CardContent>
    </Card>
  );
}

function CopiesTable({ book, onAdd }: { book: BookDetails; onAdd?: () => void }) {
  const { isStaff } = useAuth();
  const [menu, setMenu] = useState<{ anchor: HTMLElement; copy: BookCopy } | null>(null);
  const [editCopy, setEditCopy] = useState<BookCopy | null>(null);
  const [assignCopy, setAssignCopy] = useState<BookCopy | null>(null);
  const [removeCopy, setRemoveCopy] = useState<BookCopy | null>(null);
  const remove = useLibraryMutation((copyId: number) => booksApi.removeCopy(copyId), { success: 'Copy withdrawn.' });

  return (
    <Card>
      <CardContent>
        <Stack direction="row" justifyContent="space-between" alignItems="center" sx={{ mb: 1 }}>
          <Typography variant="h6">Physical copies</Typography>
          {onAdd && <Button onClick={onAdd}>Add copy</Button>}
        </Stack>
        {book.copies.length === 0 ? (
          <Typography color="text.secondary">No copies yet.</Typography>
        ) : (
          <TableContainer>
            <Table size="small">
              <TableHead>
                <TableRow>
                  <TableCell>Barcode</TableCell>
                  <TableCell>Location</TableCell>
                  <TableCell>Status</TableCell>
                  {isStaff && <TableCell align="right">Actions</TableCell>}
                </TableRow>
              </TableHead>
              <TableBody>
                {book.copies.map((copy) => (
                  <TableRow key={copy.id}>
                    <TableCell sx={{ fontFamily: 'monospace' }}>{copy.barcode}</TableCell>
                    <TableCell>{copy.shelfCode} · {copy.shelfName}</TableCell>
                    <TableCell><StatusChip status={copy.status} /></TableCell>
                    {isStaff && (
                      <TableCell align="right">
                        <IconButton size="small" aria-label={`Actions for ${copy.barcode}`} onClick={(e) => setMenu({ anchor: e.currentTarget, copy })}>
                          <MoreVertIcon fontSize="small" />
                        </IconButton>
                      </TableCell>
                    )}
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </TableContainer>
        )}

        <Menu anchorEl={menu?.anchor} open={!!menu} onClose={() => setMenu(null)}>
          <MenuItem disabled={menu?.copy.status !== 'Available'} onClick={() => { setAssignCopy(menu!.copy); setMenu(null); }}>Lend to a user…</MenuItem>
          <MenuItem disabled={menu?.copy.status === 'OnLoan'} onClick={() => { setEditCopy(menu!.copy); setMenu(null); }}>Change status / shelf…</MenuItem>
          <MenuItem disabled={menu?.copy.status === 'OnLoan'} onClick={() => { setRemoveCopy(menu!.copy); setMenu(null); }} sx={{ color: 'error.main' }}>Withdraw copy</MenuItem>
        </Menu>

        <EditCopyDialog copy={editCopy} onClose={() => setEditCopy(null)} />
        <AssignCopyDialog copy={assignCopy} onClose={() => setAssignCopy(null)} />
        <ConfirmDialog
          open={!!removeCopy}
          title="Withdraw this copy?"
          message={`Copy ${removeCopy?.barcode} will no longer be lendable. Its loan history is kept.`}
          confirmLabel="Withdraw"
          destructive
          busy={remove.isPending}
          onConfirm={() => remove.mutate(removeCopy!.id, { onSettled: () => setRemoveCopy(null) })}
          onClose={() => setRemoveCopy(null)}
        />
      </CardContent>
    </Card>
  );
}
