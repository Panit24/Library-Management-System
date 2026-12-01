import { useState, type ReactNode } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import {
  Alert, Box, Button, Dialog, DialogActions, DialogContent, DialogTitle, IconButton, Paper, Stack, Tab, Table, TableBody,
  TableCell, TableContainer, TableHead, TableRow, Tabs, TextField,
} from '@mui/material';
import EditIcon from '@mui/icons-material/EditOutlined';
import DeleteIcon from '@mui/icons-material/DeleteOutline';
import AddIcon from '@mui/icons-material/Add';
import type { UseQueryResult } from '@tanstack/react-query';
import type { ApiError } from '@/api/apiError';
import { authorsApi, categoriesApi, publishersApi, shelvesApi } from '@/api/endpoints';
import { queryKeys } from '@/api/queryKeys';
import { ConfirmDialog } from '@/components/ConfirmDialog';
import { useNotify } from '@/components/Notifications';
import { PageHeader } from '@/components/PageHeader';
import { QueryState } from '@/components/QueryState';
import { useAuthors, useCategories, usePublishers, useShelves } from './lookupHooks';

/** Field definition for the generic reference-data editor. */
interface Field<T> {
  key: string;
  label: string;
  required?: boolean;
  read: (item: T) => string;
}

interface LookupConfig<T extends { id: number }> {
  title: string;
  query: UseQueryResult<T[], Error>;
  queryKey: readonly unknown[];
  fields: Field<T>[];
  create: (values: Record<string, string | null>) => Promise<unknown>;
  update: (id: number, values: Record<string, string | null>) => Promise<unknown>;
  remove: (id: number) => Promise<unknown>;
}

export function ReferenceDataPage() {
  const [tab, setTab] = useState(0);
  const authors = useAuthors();
  const publishers = usePublishers();
  const categories = useCategories();
  const shelves = useShelves();
  const nullable = (v: string | null | undefined) => (v?.trim() ? v.trim() : null);

  const tabs: ReactNode[] = [
    <LookupTable key="a" config={{
      title: 'author', query: authors, queryKey: queryKeys.authors,
      fields: [
        { key: 'firstName', label: 'First name(s)', read: (a) => a.firstName ?? '' },
        { key: 'lastName', label: 'Last name', required: true, read: (a) => a.lastName },
      ],
      create: (v) => authorsApi.create({ firstName: nullable(v.firstName), lastName: v.lastName ?? '' }),
      update: (id, v) => authorsApi.update(id, { firstName: nullable(v.firstName), lastName: v.lastName ?? '' }),
      remove: authorsApi.remove,
    }} />,
    <LookupTable key="p" config={{
      title: 'publisher', query: publishers, queryKey: queryKeys.publishers,
      fields: [{ key: 'name', label: 'Name', required: true, read: (p) => p.name }],
      create: (v) => publishersApi.create({ name: v.name ?? '' }),
      update: (id, v) => publishersApi.update(id, { name: v.name ?? '' }),
      remove: publishersApi.remove,
    }} />,
    <LookupTable key="c" config={{
      title: 'category', query: categories, queryKey: queryKeys.categories,
      fields: [
        { key: 'name', label: 'Name', required: true, read: (c) => c.name },
        { key: 'slug', label: 'Slug (optional, generated from the name)', read: (c) => c.slug },
      ],
      create: (v) => categoriesApi.create({ name: v.name ?? '', slug: nullable(v.slug) }),
      update: (id, v) => categoriesApi.update(id, { name: v.name ?? '', slug: nullable(v.slug) }),
      remove: categoriesApi.remove,
    }} />,
    <LookupTable key="s" config={{
      title: 'shelf', query: shelves, queryKey: queryKeys.shelves,
      fields: [
        { key: 'code', label: 'Code', required: true, read: (s) => s.code },
        { key: 'name', label: 'Name', required: true, read: (s) => s.name },
        { key: 'floor', label: 'Floor', read: (s) => s.floor ?? '' },
        { key: 'section', label: 'Section', read: (s) => s.section ?? '' },
      ],
      create: (v) => shelvesApi.create({ code: v.code ?? '', name: v.name ?? '', floor: nullable(v.floor), section: nullable(v.section) }),
      update: (id, v) => shelvesApi.update(id, { code: v.code ?? '', name: v.name ?? '', floor: nullable(v.floor), section: nullable(v.section) }),
      remove: shelvesApi.remove,
    }} />,
  ];

  return (
    <>
      <PageHeader title="Reference data" subtitle="Authors, publishers, categories and shelf locations used by the catalog." />
      <Tabs value={tab} onChange={(_, v: number) => setTab(v)} variant="scrollable" sx={{ mb: 2 }}>
        <Tab label="Authors" />
        <Tab label="Publishers" />
        <Tab label="Categories" />
        <Tab label="Shelves" />
      </Tabs>
      {tabs[tab]}
    </>
  );
}

function LookupTable<T extends { id: number }>({ config }: { config: LookupConfig<T> }) {
  const queryClient = useQueryClient();
  const notify = useNotify();
  const [editing, setEditing] = useState<{ item?: T; values: Record<string, string> } | null>(null);
  const [deleting, setDeleting] = useState<T | null>(null);

  const done = (message: string) => {
    void queryClient.invalidateQueries({ queryKey: config.queryKey });
    void queryClient.invalidateQueries({ queryKey: queryKeys.books });
    notify(message);
  };
  const save = useMutation<unknown, ApiError, { id?: number; values: Record<string, string> }>({
    mutationFn: ({ id, values }) => (id ? config.update(id, values) : config.create(values)),
    onSuccess: (_, { id }) => { done(id ? `Saved ${config.title}.` : `Added ${config.title}.`); setEditing(null); },
  });
  const remove = useMutation<unknown, ApiError, number>({
    mutationFn: config.remove,
    onSuccess: () => done(`Deleted ${config.title}.`),
    onError: (e) => notify(e.message, 'error'),
    onSettled: () => setDeleting(null),
  });

  const blank = Object.fromEntries(config.fields.map((f) => [f.key, '']));
  const missingRequired = !!editing && config.fields.some((f) => f.required && !editing.values[f.key]?.trim());

  return (
    <>
      <Box sx={{ mb: 1.5 }}>
        <Button startIcon={<AddIcon />} variant="contained" onClick={() => { save.reset(); setEditing({ values: blank }); }}>Add {config.title}</Button>
      </Box>
      <QueryState isLoading={config.query.isLoading} error={config.query.error} isEmpty={config.query.data?.length === 0}>
        <TableContainer component={Paper}>
          <Table size="small">
            <TableHead>
              <TableRow>
                {config.fields.map((f) => <TableCell key={f.key}>{f.label.replace(/ \(.*\)/, '')}</TableCell>)}
                <TableCell align="right">Actions</TableCell>
              </TableRow>
            </TableHead>
            <TableBody>
              {config.query.data?.map((item) => (
                <TableRow key={item.id} hover>
                  {config.fields.map((f) => <TableCell key={f.key}>{f.read(item) || '-'}</TableCell>)}
                  <TableCell align="right">
                    <IconButton size="small" aria-label="Edit" onClick={() => { save.reset(); setEditing({ item, values: Object.fromEntries(config.fields.map((f) => [f.key, f.read(item)])) }); }}>
                      <EditIcon fontSize="small" />
                    </IconButton>
                    <IconButton size="small" aria-label="Delete" onClick={() => setDeleting(item)}><DeleteIcon fontSize="small" /></IconButton>
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </TableContainer>
      </QueryState>

      <Dialog open={!!editing} onClose={() => setEditing(null)} fullWidth maxWidth="xs">
        <DialogTitle>{editing?.item ? `Edit ${config.title}` : `Add ${config.title}`}</DialogTitle>
        <DialogContent>
          <Stack spacing={2} sx={{ mt: 1 }}>
            {save.error && <Alert severity="error">{save.error.message}</Alert>}
            {config.fields.map((f, i) => (
              <TextField key={f.key} label={f.label} required={f.required} autoFocus={i === 0} value={editing?.values[f.key] ?? ''}
                onChange={(e) => setEditing((s) => s && { ...s, values: { ...s.values, [f.key]: e.target.value } })} />
            ))}
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setEditing(null)}>Cancel</Button>
          <Button variant="contained" disabled={missingRequired || save.isPending} onClick={() => editing && save.mutate({ id: editing.item?.id, values: editing.values })}>Save</Button>
        </DialogActions>
      </Dialog>

      <ConfirmDialog
        open={!!deleting}
        title={`Delete ${config.title}?`}
        message={`Items still used by books cannot be deleted (the server will refuse).`}
        confirmLabel="Delete"
        destructive
        busy={remove.isPending}
        onConfirm={() => deleting && remove.mutate(deleting.id)}
        onClose={() => setDeleting(null)}
      />
    </>
  );
}
