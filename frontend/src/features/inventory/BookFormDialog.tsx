import { useEffect, useState } from 'react';
import { Controller, useFieldArray, useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { z } from 'zod';
import { useNavigate } from 'react-router';
import {
  Alert, Autocomplete, Button, Dialog, DialogActions, DialogContent, DialogTitle, IconButton, MenuItem, Stack, TextField, Typography,
} from '@mui/material';
import DeleteIcon from '@mui/icons-material/DeleteOutline';
import { booksApi, type BookInput } from '@/api/endpoints';
import type { BookDetails } from '@/api/types';
import { useLibraryMutation } from '@/features/catalog/bookMutations';
import { applyServerErrors } from '@/utils/forms';
import { useAuthors, useCategories, usePublishers, useShelves } from './lookupHooks';

const currentYear = new Date().getFullYear();

const bookSchema = z.object({
  isbn: z.string().trim().min(10, 'Enter an ISBN-10 or ISBN-13.').max(17),
  title: z.string().trim().min(1, 'Title is required.').max(300),
  publisherId: z.number({ error: 'Choose a publisher.' }).int().positive('Choose a publisher.'),
  publicationYear: z.number({ error: 'Enter a year.' }).int().min(1000).max(currentYear + 1, `Year cannot be after ${currentYear + 1}.`),
  description: z.string().max(4000).optional(),
  authorIds: z.array(z.number()).min(1, 'Choose at least one author (the first is the primary author).'),
  categoryIds: z.array(z.number()),
  copies: z.array(z.object({
    barcode: z.string().trim().min(1, 'Barcode is required.').max(50),
    shelfId: z.number({ error: 'Choose a shelf.' }).int().positive('Choose a shelf.'),
  })),
});
type BookForm = z.infer<typeof bookSchema>;
const FIELDS = ['isbn', 'title', 'publisherId', 'publicationYear', 'description', 'authorIds', 'categoryIds'] as const;

/** Create a new title (optionally with copies) or edit an existing one. Staff only. */
export function BookFormDialog({ open, book, onClose }: { open: boolean; book?: BookDetails; onClose: () => void }) {
  const navigate = useNavigate();
  const authors = useAuthors();
  const categories = useCategories();
  const publishers = usePublishers();
  const shelves = useShelves();
  const [formError, setFormError] = useState<string | null>(null);

  const defaults: BookForm = book
    ? {
        isbn: book.isbn, title: book.title, publisherId: book.publisher.id, publicationYear: book.publicationYear,
        description: book.description ?? '', authorIds: book.authors.map((a) => a.id), categoryIds: book.categories.map((c) => c.id), copies: [],
      }
    : { isbn: '', title: '', publisherId: 0, publicationYear: currentYear, description: '', authorIds: [], categoryIds: [], copies: [] };

  const { register, control, handleSubmit, reset, setError, formState: { errors } } = useForm<BookForm>({ resolver: zodResolver(bookSchema), defaultValues: defaults });
  const copies = useFieldArray({ control, name: 'copies' });

  useEffect(() => {
    if (open) {
      reset(defaults);
      setFormError(null);
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [open, book?.id]);

  const save = useLibraryMutation(
    (input: BookInput) => (book ? booksApi.update(book.id, input) : booksApi.create(input)),
    {
      success: book ? 'Book updated.' : 'Book added to the catalog.',
      onSuccess: (saved) => { onClose(); if (!book) navigate(`/catalog/${saved.id}`); },
      silentError: true,
    },
  );

  const onSubmit = handleSubmit((values) => {
    setFormError(null);
    save.mutate(
      { ...values, description: values.description || null, copies: book ? undefined : values.copies },
      { onError: (e) => setFormError(applyServerErrors(e, setError, FIELDS)) },
    );
  });

  return (
    <Dialog open={open} onClose={onClose} fullWidth maxWidth="md">
      <form onSubmit={onSubmit} noValidate>
        <DialogTitle>{book ? 'Edit book' : 'Add a book'}</DialogTitle>
        <DialogContent>
          <Stack spacing={2} sx={{ mt: 1 }}>
            {formError && <Alert severity="error">{formError}</Alert>}
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
              <TextField label="ISBN" fullWidth {...register('isbn')} error={!!errors.isbn} helperText={errors.isbn?.message ?? 'Hyphens are fine; the checksum is verified.'} />
              <TextField label="Publication year" type="number" sx={{ minWidth: 180 }} {...register('publicationYear', { valueAsNumber: true })}
                error={!!errors.publicationYear} helperText={errors.publicationYear?.message} />
            </Stack>
            <TextField label="Title" fullWidth {...register('title')} error={!!errors.title} helperText={errors.title?.message} />
            <Controller
              name="authorIds"
              control={control}
              render={({ field }) => (
                <Autocomplete
                  multiple
                  options={authors.data ?? []}
                  getOptionLabel={(a) => a.fullName}
                  value={(authors.data ?? []).filter((a) => field.value.includes(a.id)).sort((a, b) => field.value.indexOf(a.id) - field.value.indexOf(b.id))}
                  onChange={(_, value) => field.onChange(value.map((a) => a.id))}
                  isOptionEqualToValue={(a, b) => a.id === b.id}
                  renderInput={(p) => <TextField {...p} label="Authors (in order)" error={!!errors.authorIds} helperText={errors.authorIds?.message ?? 'The first author is used for author sorting.'} />}
                />
              )}
            />
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
              <Controller
                name="publisherId"
                control={control}
                render={({ field }) => (
                  <TextField select fullWidth label="Publisher" value={field.value || ''} onChange={(e) => field.onChange(Number(e.target.value))}
                    error={!!errors.publisherId} helperText={errors.publisherId?.message}>
                    {(publishers.data ?? []).map((p) => <MenuItem key={p.id} value={p.id}>{p.name}</MenuItem>)}
                  </TextField>
                )}
              />
              <Controller
                name="categoryIds"
                control={control}
                render={({ field }) => (
                  <Autocomplete
                    multiple
                    fullWidth
                    options={categories.data ?? []}
                    getOptionLabel={(c) => c.name}
                    value={(categories.data ?? []).filter((c) => field.value.includes(c.id))}
                    onChange={(_, value) => field.onChange(value.map((c) => c.id))}
                    isOptionEqualToValue={(a, b) => a.id === b.id}
                    renderInput={(p) => <TextField {...p} label="Categories" />}
                  />
                )}
              />
            </Stack>
            <TextField label="Description" multiline minRows={2} {...register('description')} error={!!errors.description} helperText={errors.description?.message} />

            {!book && (
              <Stack spacing={1}>
                <Stack direction="row" justifyContent="space-between" alignItems="center">
                  <Typography variant="subtitle2">Physical copies</Typography>
                  <Button size="small" onClick={() => copies.append({ barcode: '', shelfId: shelves.data?.[0]?.id ?? 0 })}>Add copy</Button>
                </Stack>
                {copies.fields.length === 0 && <Typography variant="body2" color="text.secondary">No copies yet. You can add them later too.</Typography>}
                {copies.fields.map((item, index) => (
                  <Stack key={item.id} direction="row" spacing={1} alignItems="flex-start">
                    <TextField size="small" label="Barcode" fullWidth {...register(`copies.${index}.barcode`)}
                      error={!!errors.copies?.[index]?.barcode} helperText={errors.copies?.[index]?.barcode?.message} />
                    <Controller
                      name={`copies.${index}.shelfId`}
                      control={control}
                      render={({ field }) => (
                        <TextField select size="small" label="Shelf" sx={{ minWidth: 200 }} value={field.value || ''} onChange={(e) => field.onChange(Number(e.target.value))}
                          error={!!errors.copies?.[index]?.shelfId}>
                          {(shelves.data ?? []).map((s) => <MenuItem key={s.id} value={s.id}>{s.code} · {s.name}</MenuItem>)}
                        </TextField>
                      )}
                    />
                    <IconButton aria-label="Remove copy" onClick={() => copies.remove(index)}><DeleteIcon /></IconButton>
                  </Stack>
                ))}
              </Stack>
            )}
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={onClose}>Cancel</Button>
          <Button type="submit" variant="contained" disabled={save.isPending}>{save.isPending ? 'Saving…' : 'Save'}</Button>
        </DialogActions>
      </form>
    </Dialog>
  );
}
