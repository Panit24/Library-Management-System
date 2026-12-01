import { useState } from 'react';
import { useForm, Controller } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { z } from 'zod';
import { Alert, Button, Dialog, DialogActions, DialogContent, DialogTitle, MenuItem, Stack, TextField } from '@mui/material';
import { booksApi, loansApi } from '@/api/endpoints';
import type { BookCopy, User } from '@/api/types';
import { UserPicker } from '@/components/UserPicker';
import { useShelves } from '@/features/inventory/lookupHooks';
import { formatDate } from '@/utils/format';
import { useLibraryMutation } from './bookMutations';

const addCopySchema = z.object({
  barcode: z.string().trim().min(1, 'Barcode is required.').max(50),
  shelfId: z.number({ error: 'Choose a shelf.' }).int().positive('Choose a shelf.'),
});
type AddCopyForm = z.infer<typeof addCopySchema>;

export function AddCopyDialog({ open, bookId, onClose }: { open: boolean; bookId: number; onClose: () => void }) {
  const shelves = useShelves();
  const { register, control, handleSubmit, reset, formState: { errors } } = useForm<AddCopyForm>({ resolver: zodResolver(addCopySchema) });
  const add = useLibraryMutation((input: AddCopyForm) => booksApi.addCopy(bookId, input), {
    success: 'Copy added.',
    onSuccess: () => { reset(); onClose(); },
    silentError: true,
  });

  return (
    <Dialog open={open} onClose={onClose} fullWidth maxWidth="xs">
      <form onSubmit={handleSubmit((v) => add.mutate(v))} noValidate>
        <DialogTitle>Add a physical copy</DialogTitle>
        <DialogContent>
          <Stack spacing={2} sx={{ mt: 1 }}>
            {add.error && <Alert severity="error">{add.error.message}</Alert>}
            <TextField label="Barcode" autoFocus {...register('barcode')} error={!!errors.barcode} helperText={errors.barcode?.message} />
            <Controller
              name="shelfId"
              control={control}
              render={({ field }) => (
                <TextField select label="Shelf / location" value={field.value ?? ''} onChange={(e) => field.onChange(Number(e.target.value))}
                  error={!!errors.shelfId} helperText={errors.shelfId?.message}>
                  {(shelves.data ?? []).map((s) => <MenuItem key={s.id} value={s.id}>{s.code} · {s.name}</MenuItem>)}
                </TextField>
              )}
            />
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={onClose}>Cancel</Button>
          <Button type="submit" variant="contained" disabled={add.isPending}>Add copy</Button>
        </DialogActions>
      </form>
    </Dialog>
  );
}

type EditableStatus = 'Available' | 'Maintenance' | 'Lost';

export function EditCopyDialog({ copy, onClose }: { copy: BookCopy | null; onClose: () => void }) {
  const shelves = useShelves();
  const [shelfId, setShelfId] = useState<number | null>(null);
  const [status, setStatus] = useState<EditableStatus | null>(null);
  const update = useLibraryMutation((c: BookCopy) => booksApi.updateCopy(c.id, { shelfId: shelfId ?? c.shelfId, status: status ?? (c.status as EditableStatus) }), {
    success: 'Copy updated.',
    onSuccess: () => close(),
    silentError: true,
  });

  function close() {
    setShelfId(null);
    setStatus(null);
    update.reset();
    onClose();
  }

  return (
    <Dialog open={!!copy} onClose={close} fullWidth maxWidth="xs">
      <DialogTitle>Copy {copy?.barcode}</DialogTitle>
      <DialogContent>
        <Stack spacing={2} sx={{ mt: 1 }}>
          {update.error && <Alert severity="error">{update.error.message}</Alert>}
          <TextField select label="Status" value={status ?? copy?.status ?? ''} onChange={(e) => setStatus(e.target.value as EditableStatus)}>
            <MenuItem value="Available">Available</MenuItem>
            <MenuItem value="Maintenance">Maintenance</MenuItem>
            <MenuItem value="Lost">Lost</MenuItem>
          </TextField>
          <TextField select label="Shelf / location" value={shelfId ?? copy?.shelfId ?? ''} onChange={(e) => setShelfId(Number(e.target.value))}>
            {(shelves.data ?? []).map((s) => <MenuItem key={s.id} value={s.id}>{s.code} · {s.name}</MenuItem>)}
          </TextField>
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={close}>Cancel</Button>
        <Button variant="contained" disabled={update.isPending} onClick={() => copy && update.mutate(copy)}>Save</Button>
      </DialogActions>
    </Dialog>
  );
}

/** Librarian lends THIS copy to a chosen user (the desk flow, starting from a book page). */
export function AssignCopyDialog({ copy, onClose }: { copy: BookCopy | null; onClose: () => void }) {
  const [user, setUser] = useState<User | null>(null);
  const assign = useLibraryMutation((input: { userId: number; copyId: number }) => loansApi.assign(input), {
    success: (loan) => `Lent to ${loan.borrowerName}, due ${formatDate(loan.dueAt)}.`,
    onSuccess: () => close(),
    silentError: true,
  });

  function close() {
    setUser(null);
    assign.reset();
    onClose();
  }

  return (
    <Dialog open={!!copy} onClose={close} fullWidth maxWidth="sm">
      <DialogTitle>Lend copy {copy?.barcode}</DialogTitle>
      <DialogContent>
        <Stack spacing={2} sx={{ mt: 1 }}>
          {assign.error && <Alert severity="error">{assign.error.message}</Alert>}
          <UserPicker value={user} onChange={setUser} autoFocus />
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={close}>Cancel</Button>
        <Button variant="contained" disabled={!user || assign.isPending} onClick={() => copy && user && assign.mutate({ userId: user.id, copyId: copy.id })}>
          Lend
        </Button>
      </DialogActions>
    </Dialog>
  );
}
