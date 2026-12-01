import { useState } from 'react';
import { useForm, Controller } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { z } from 'zod';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Alert, Button, Chip, Dialog, DialogActions, DialogContent, DialogTitle, MenuItem, Pagination, Paper, Stack, Switch,
  Table, TableBody, TableCell, TableContainer, TableHead, TableRow, TextField,
} from '@mui/material';
import AddIcon from '@mui/icons-material/PersonAddOutlined';
import type { ApiError } from '@/api/apiError';
import { usersApi } from '@/api/endpoints';
import type { Role, User } from '@/api/types';
import { useAuth } from '@/auth/AuthContext';
import { DebouncedTextField } from '@/components/DebouncedTextField';
import { useNotify } from '@/components/Notifications';
import { PageHeader } from '@/components/PageHeader';
import { QueryState } from '@/components/QueryState';
import { passwordRule } from '@/features/auth/schemas';
import { applyServerErrors } from '@/utils/forms';

const ROLES: Role[] = ['Member', 'Librarian', 'Admin'];

/** Admin: create staff accounts, change roles, activate / deactivate users. */
export function UsersPage() {
  const { user: me } = useAuth();
  const queryClient = useQueryClient();
  const notify = useNotify();
  const [params, setParams] = useState<{ search?: string; role?: Role; page: number; pageSize: number }>({ page: 1, pageSize: 20 });
  const [creating, setCreating] = useState(false);
  const users = useQuery({ queryKey: ['users', params], queryFn: () => usersApi.search(params), placeholderData: keepPreviousData });

  const update = useMutation<User, ApiError, { id: number; role?: Role; isActive?: boolean }>({
    mutationFn: ({ id, ...body }) => usersApi.update(id, body),
    onSuccess: (u) => { void queryClient.invalidateQueries({ queryKey: ['users'] }); notify(`Updated ${u.fullName}.`); },
    onError: (e) => notify(e.message, 'error'),
  });

  return (
    <>
      <PageHeader title="Users" subtitle="Manage accounts and roles." actions={<Button variant="contained" startIcon={<AddIcon />} onClick={() => setCreating(true)}>New account</Button>} />
      <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2} sx={{ mb: 2 }}>
        <DebouncedTextField size="small" placeholder="Search name or email" aria-label="Search users" sx={{ flex: 1, maxWidth: 400 }}
          value={params.search ?? ''} onCommit={(search) => setParams((p) => ({ ...p, search: search || undefined, page: 1 }))} />
        <TextField select size="small" label="Role" sx={{ minWidth: 160 }} value={params.role ?? ''} onChange={(e) => setParams((p) => ({ ...p, role: (e.target.value || undefined) as Role | undefined, page: 1 }))}>
          <MenuItem value="">All roles</MenuItem>
          {ROLES.map((r) => <MenuItem key={r} value={r}>{r}</MenuItem>)}
        </TextField>
      </Stack>
      <QueryState isLoading={users.isLoading} error={users.error} isEmpty={users.data?.totalCount === 0} emptyMessage="No users found.">
        <TableContainer component={Paper}>
          <Table size="small">
            <TableHead>
              <TableRow>
                <TableCell>Name</TableCell>
                <TableCell sx={{ display: { xs: 'none', md: 'table-cell' } }}>Email</TableCell>
                <TableCell>Role</TableCell>
                <TableCell>Active</TableCell>
              </TableRow>
            </TableHead>
            <TableBody>
              {users.data?.items.map((u) => {
                const isMe = u.id === me?.id;
                return (
                  <TableRow key={u.id} hover>
                    <TableCell>{u.fullName} {isMe && <Chip size="small" label="you" sx={{ ml: 1 }} />}</TableCell>
                    <TableCell sx={{ display: { xs: 'none', md: 'table-cell' } }}>{u.email}</TableCell>
                    <TableCell>
                      <TextField select size="small" variant="standard" value={u.role} disabled={isMe || update.isPending}
                        onChange={(e) => update.mutate({ id: u.id, role: e.target.value as Role })} slotProps={{ htmlInput: { 'aria-label': `Role of ${u.fullName}` } }}>
                        {ROLES.map((r) => <MenuItem key={r} value={r}>{r}</MenuItem>)}
                      </TextField>
                    </TableCell>
                    <TableCell>
                      <Switch checked={u.isActive} disabled={isMe || update.isPending} onChange={(e) => update.mutate({ id: u.id, isActive: e.target.checked })}
                        slotProps={{ input: { 'aria-label': `${u.isActive ? 'Deactivate' : 'Activate'} ${u.fullName}` } }} />
                    </TableCell>
                  </TableRow>
                );
              })}
            </TableBody>
          </Table>
        </TableContainer>
        {(users.data?.totalPages ?? 0) > 1 && (
          <Stack alignItems="center" sx={{ mt: 2 }}>
            <Pagination count={users.data!.totalPages} page={params.page} onChange={(_, page) => setParams((p) => ({ ...p, page }))} />
          </Stack>
        )}
      </QueryState>
      <CreateUserDialog open={creating} onClose={() => setCreating(false)} />
    </>
  );
}

const createSchema = z.object({
  firstName: z.string().trim().min(1, 'Required.').max(100),
  lastName: z.string().trim().min(1, 'Required.').max(100),
  email: z.email('Enter a valid email.'),
  password: passwordRule,
  role: z.enum(['Member', 'Librarian', 'Admin']),
});
type CreateForm = z.infer<typeof createSchema>;

function CreateUserDialog({ open, onClose }: { open: boolean; onClose: () => void }) {
  const queryClient = useQueryClient();
  const notify = useNotify();
  const [error, setError] = useState<string | null>(null);
  const { register, control, handleSubmit, reset, setError: setFieldError, formState: { errors } } =
    useForm<CreateForm>({ resolver: zodResolver(createSchema), defaultValues: { role: 'Librarian' } });
  const create = useMutation<User, ApiError, CreateForm>({
    mutationFn: usersApi.create,
    onSuccess: (u) => { void queryClient.invalidateQueries({ queryKey: ['users'] }); notify(`Created ${u.role.toLowerCase()} ${u.fullName}.`); reset(); onClose(); },
    onError: (e) => setError(applyServerErrors(e, setFieldError, ['firstName', 'lastName', 'email', 'password', 'role'])),
  });

  return (
    <Dialog open={open} onClose={onClose} fullWidth maxWidth="sm">
      <form noValidate onSubmit={handleSubmit((v) => { setError(null); create.mutate(v); })}>
        <DialogTitle>New account</DialogTitle>
        <DialogContent>
          <Stack spacing={2} sx={{ mt: 1 }}>
            {error && <Alert severity="error">{error}</Alert>}
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
              <TextField label="First name" fullWidth {...register('firstName')} error={!!errors.firstName} helperText={errors.firstName?.message} />
              <TextField label="Last name" fullWidth {...register('lastName')} error={!!errors.lastName} helperText={errors.lastName?.message} />
            </Stack>
            <TextField label="Email" type="email" {...register('email')} error={!!errors.email} helperText={errors.email?.message} />
            <TextField label="Initial password" type="password" autoComplete="new-password" {...register('password')} error={!!errors.password} helperText={errors.password?.message ?? '8+ characters with a letter and a digit.'} />
            <Controller name="role" control={control} render={({ field }) => (
              <TextField select label="Role" {...field}>
                {ROLES.map((r) => <MenuItem key={r} value={r}>{r}</MenuItem>)}
              </TextField>
            )} />
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={onClose}>Cancel</Button>
          <Button type="submit" variant="contained" disabled={create.isPending}>Create</Button>
        </DialogActions>
      </form>
    </Dialog>
  );
}
