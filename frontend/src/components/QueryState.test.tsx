import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { ApiError } from '@/api/apiError';
import { QueryState } from './QueryState';

describe('QueryState', () => {
  it('shows a loading indicator', () => {
    render(<QueryState isLoading error={null}>content</QueryState>);
    expect(screen.getByRole('status', { name: 'Loading' })).toBeInTheDocument();
  });

  it('shows the API error with a retry button', async () => {
    const retry = vi.fn();
    render(<QueryState isLoading={false} error={new ApiError('Server unavailable', 503)} onRetry={retry}>content</QueryState>);

    expect(screen.getByText('Server unavailable')).toBeInTheDocument();
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }));
    expect(retry).toHaveBeenCalled();
  });

  it('shows the empty state, then the content', () => {
    const { rerender } = render(<QueryState isLoading={false} error={null} isEmpty emptyMessage="No books">content</QueryState>);
    expect(screen.getByText('No books')).toBeInTheDocument();

    rerender(<QueryState isLoading={false} error={null}>content</QueryState>);
    expect(screen.getByText('content')).toBeInTheDocument();
  });
});
