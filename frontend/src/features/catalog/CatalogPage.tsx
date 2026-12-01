import { useMemo, useState } from 'react';
import { useSearchParams } from 'react-router';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import {
  Badge, Box, Button, Drawer, FormControl, Grid, InputAdornment, InputLabel, LinearProgress, MenuItem,
  Pagination, Paper, Select, Stack, Typography, useMediaQuery, useTheme,
} from '@mui/material';
import SearchIcon from '@mui/icons-material/Search';
import FilterListIcon from '@mui/icons-material/FilterList';
import { booksApi, type BookSearchParams, type BookSort } from '@/api/endpoints';
import { queryKeys } from '@/api/queryKeys';
import { DebouncedTextField } from '@/components/DebouncedTextField';
import { PageHeader } from '@/components/PageHeader';
import { QueryState } from '@/components/QueryState';
import { useCategories } from '@/features/inventory/lookupHooks';
import { BookCard } from './BookCard';
import { FilterPanel } from './FilterPanel';
import { activeFilterCount, parseCatalogParams, SORT_OPTIONS, toSearchParams } from './catalogParams';

export function CatalogPage() {
  const [searchParams, setSearchParams] = useSearchParams();
  const params = useMemo(() => parseCatalogParams(searchParams), [searchParams]);
  const categories = useCategories();
  const theme = useTheme();
  const isDesktop = useMediaQuery(theme.breakpoints.up('md'));
  const [filtersOpen, setFiltersOpen] = useState(false);

  const search = useQuery({
    queryKey: queryKeys.bookSearch(params),
    queryFn: () => booksApi.search(params),
    placeholderData: keepPreviousData, // keep showing the previous page while the next one loads
  });

  function update(patch: Partial<BookSearchParams>, resetPage = true) {
    setSearchParams(toSearchParams({ ...params, ...patch, ...(resetPage ? { page: 1 } : {}) }));
  }

  const filters = (
    <FilterPanel
      params={params}
      categories={categories.data ?? []}
      onChange={(patch) => update(patch)}
      onClear={() => setSearchParams(new URLSearchParams())}
    />
  );
  const data = search.data;

  return (
    <>
      <PageHeader title="Catalog" subtitle="Search the collection, filter by category and availability." />
      <Grid container spacing={3}>
        {isDesktop && (
          <Grid size={{ md: 4, lg: 3 }}>
            <Paper sx={{ p: 2, position: 'sticky', top: 88 }}>{filters}</Paper>
          </Grid>
        )}
        <Grid size={{ xs: 12, md: 8, lg: 9 }}>
          <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1.5} sx={{ mb: 2 }}>
            <DebouncedTextField
              fullWidth
              size="small"
              placeholder="Search by title, author or ISBN"
              aria-label="Search the catalog"
              value={params.q ?? ''}
              onCommit={(q) => update({ q })}
              slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchIcon /></InputAdornment> } }}
            />
            <FormControl size="small" sx={{ minWidth: 220 }}>
              <InputLabel id="sort-label">Sort by</InputLabel>
              <Select labelId="sort-label" label="Sort by" value={params.sort} onChange={(e) => update({ sort: e.target.value as BookSort })}>
                {SORT_OPTIONS.map((o) => <MenuItem key={o.value} value={o.value}>{o.label}</MenuItem>)}
              </Select>
            </FormControl>
            {!isDesktop && (
              <Button variant="outlined" onClick={() => setFiltersOpen(true)}
                startIcon={<Badge color="primary" badgeContent={activeFilterCount(params)}><FilterListIcon /></Badge>}>
                Filters
              </Button>
            )}
          </Stack>

          <Box sx={{ minHeight: 4, mb: 1 }}>{search.isFetching && !search.isLoading && <LinearProgress />}</Box>

          <QueryState
            isLoading={search.isLoading}
            error={search.error}
            onRetry={() => search.refetch()}
            isEmpty={data?.totalCount === 0}
            emptyMessage="No books match your search. Try removing a filter."
          >
            {data && (
              <>
                <Typography variant="body2" color="text.secondary" sx={{ mb: 1.5 }}>
                  {data.totalCount} {data.totalCount === 1 ? 'book' : 'books'} · page {data.page} of {Math.max(data.totalPages, 1)}
                </Typography>
                <Grid container spacing={2}>
                  {data.items.map((book) => (
                    <Grid key={book.id} size={{ xs: 12, sm: 6, xl: 4 }}>
                      <BookCard book={book} />
                    </Grid>
                  ))}
                </Grid>
                {data.totalPages > 1 && (
                  <Stack alignItems="center" sx={{ mt: 3 }}>
                    <Pagination count={data.totalPages} page={data.page} onChange={(_, page) => update({ page }, false)} color="primary" />
                  </Stack>
                )}
              </>
            )}
          </QueryState>
        </Grid>
      </Grid>

      {!isDesktop && (
        <Drawer anchor="right" open={filtersOpen} onClose={() => setFiltersOpen(false)}>
          <Box sx={{ width: 320, p: 2 }}>
            {filters}
            <Button fullWidth variant="contained" sx={{ mt: 2 }} onClick={() => setFiltersOpen(false)}>Show results</Button>
          </Box>
        </Drawer>
      )}
    </>
  );
}
