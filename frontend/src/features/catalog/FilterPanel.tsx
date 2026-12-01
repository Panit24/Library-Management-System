import { Autocomplete, Box, Button, Checkbox, Chip, FormControlLabel, FormGroup, FormLabel, Stack, TextField, Typography } from '@mui/material';
import type { BookSearchParams } from '@/api/endpoints';
import type { Category, CopyStatus } from '@/api/types';
import { DebouncedTextField } from '@/components/DebouncedTextField';
import { STATUS_OPTIONS } from './catalogParams';

interface FilterPanelProps {
  params: BookSearchParams;
  categories: Category[];
  onChange: (patch: Partial<BookSearchParams>) => void;
  onClear: () => void;
}

type CategoryKey = 'categoriesAny' | 'categoriesAll' | 'categoriesExclude';

const CATEGORY_FILTERS: { key: CategoryKey; label: string; help: string }[] = [
  { key: 'categoriesAny', label: 'In ANY of (OR)', help: 'e.g. Mystery OR History' },
  { key: 'categoriesAll', label: 'In ALL of (AND)', help: 'e.g. Science Fiction AND Fantasy' },
  { key: 'categoriesExclude', label: 'EXCLUDE (NOT)', help: 'e.g. not Children' },
];

/** Advanced, multi-select boolean filters. It only BUILDS the query; the API does all filtering. */
export function FilterPanel({ params, categories, onChange, onClear }: FilterPanelProps) {
  const byId = new Map(categories.map((c) => [c.id, c]));
  const selected = (key: CategoryKey) => (params[key] ?? []).map((id) => byId.get(id)).filter((c): c is Category => !!c);
  // A category already used in one group is not offered in the others (the API rejects include+exclude).
  const usedElsewhere = (key: CategoryKey) =>
    new Set(CATEGORY_FILTERS.filter((f) => f.key !== key).flatMap((f) => params[f.key] ?? []));

  const toggleStatus = (status: CopyStatus, checked: boolean) => {
    const current = new Set(params.statuses ?? []);
    if (checked) current.add(status);
    else current.delete(status);
    onChange({ statuses: [...current] });
  };

  return (
    <Stack spacing={2.5} component="section" aria-label="Filters">
      <Stack direction="row" justifyContent="space-between" alignItems="center">
        <Typography variant="subtitle1" sx={{ fontWeight: 600 }}>Filters</Typography>
        <Button size="small" onClick={onClear}>Clear all</Button>
      </Stack>

      <Stack spacing={1.5}>
        <DebouncedTextField size="small" label="Title contains" value={params.title ?? ''} onCommit={(title) => onChange({ title })} />
        <DebouncedTextField size="small" label="Author contains" value={params.author ?? ''} onCommit={(author) => onChange({ author })} />
        <DebouncedTextField size="small" label="ISBN" value={params.isbn ?? ''} onCommit={(isbn) => onChange({ isbn })} />
      </Stack>

      {CATEGORY_FILTERS.map(({ key, label, help }) => (
        <Autocomplete
          key={key}
          multiple
          size="small"
          options={categories.filter((c) => !usedElsewhere(key).has(c.id))}
          getOptionLabel={(c) => c.name}
          isOptionEqualToValue={(a, b) => a.id === b.id}
          value={selected(key)}
          onChange={(_, value) => onChange({ [key]: value.map((c) => c.id) })}
          renderValue={(value, getItemProps) =>
            value.map((c, index) => {
              const { key: itemKey, ...itemProps } = getItemProps({ index });
              return <Chip key={itemKey} size="small" label={c.name} color={key === 'categoriesExclude' ? 'error' : 'primary'} variant="outlined" {...itemProps} />;
            })}
          renderInput={(props) => <TextField {...props} label={label} helperText={help} />}
        />
      ))}

      <Box>
        <FormLabel component="legend" sx={{ fontSize: 14 }}>Copy availability (OR)</FormLabel>
        <FormGroup row>
          {STATUS_OPTIONS.map((s) => (
            <FormControlLabel
              key={s.value}
              label={s.label}
              control={<Checkbox size="small" checked={params.statuses?.includes(s.value) ?? false} onChange={(e) => toggleStatus(s.value, e.target.checked)} />}
            />
          ))}
        </FormGroup>
      </Box>
    </Stack>
  );
}
