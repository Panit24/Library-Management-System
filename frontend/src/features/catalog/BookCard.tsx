import { Link as RouterLink } from 'react-router';
import { Card, CardActionArea, CardContent, Chip, Stack, Typography } from '@mui/material';
import type { BookSummary } from '@/api/types';
import { StatusChip } from '@/components/StatusChip';

export function BookCard({ book }: { book: BookSummary }) {
  return (
    <Card sx={{ height: '100%' }}>
      <CardActionArea component={RouterLink} to={`/catalog/${book.id}`} sx={{ height: '100%', alignItems: 'flex-start' }}>
        <CardContent>
          <Stack direction="row" justifyContent="space-between" spacing={1} alignItems="flex-start">
            <Typography variant="subtitle1" component="h2" sx={{ fontWeight: 600, lineHeight: 1.3 }}>{book.title}</Typography>
            <StatusChip status={book.availability} />
          </Stack>
          <Typography variant="body2" color="text.secondary" sx={{ mt: 0.5 }}>
            {book.authors.join(', ')} · {book.publicationYear}
          </Typography>
          <Typography variant="body2" sx={{ mt: 1 }}>
            {book.availableCopies} of {book.totalCopies} {book.totalCopies === 1 ? 'copy' : 'copies'} available
          </Typography>
          <Stack direction="row" spacing={0.5} sx={{ mt: 1, flexWrap: 'wrap', rowGap: 0.5 }}>
            {book.categories.map((c) => <Chip key={c.id} size="small" label={c.name} variant="outlined" />)}
          </Stack>
        </CardContent>
      </CardActionArea>
    </Card>
  );
}
