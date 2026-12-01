import type { ReactNode } from 'react';
import { Box, Card, CardContent, Typography } from '@mui/material';

export function AuthCard({ title, children }: { title: string; children: ReactNode }) {
  return (
    <Box sx={{ minHeight: '100vh', display: 'grid', placeItems: 'center', p: 2, bgcolor: 'background.default' }}>
      <Card sx={{ width: '100%', maxWidth: 420 }}>
        <CardContent sx={{ p: { xs: 3, sm: 4 } }}>
          <Typography variant="h5" component="h1" gutterBottom sx={{ fontWeight: 700 }}>📚 {title}</Typography>
          {children}
        </CardContent>
      </Card>
    </Box>
  );
}
