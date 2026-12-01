import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { FilterPanel } from './FilterPanel';

const categories = [
  { id: 1, name: 'Science Fiction', slug: 'science-fiction' },
  { id: 2, name: 'Fantasy', slug: 'fantasy' },
  { id: 3, name: 'Children', slug: 'children' },
];

describe('FilterPanel', () => {
  it('adds a status to the OR-group when its checkbox is ticked', async () => {
    const onChange = vi.fn();
    render(<FilterPanel params={{ statuses: ['Available'] }} categories={categories} onChange={onChange} onClear={vi.fn()} />);

    await userEvent.click(screen.getByRole('checkbox', { name: 'On loan' }));

    expect(onChange).toHaveBeenCalledWith({ statuses: ['Available', 'OnLoan'] });
  });

  it('builds an AND filter from the "all of" picker', async () => {
    const onChange = vi.fn();
    render(<FilterPanel params={{}} categories={categories} onChange={onChange} onClear={vi.fn()} />);

    await userEvent.click(screen.getByLabelText('In ALL of (AND)'));
    await userEvent.click(await screen.findByRole('option', { name: 'Fantasy' }));

    expect(onChange).toHaveBeenCalledWith({ categoriesAll: [2] });
  });

  it('does not offer a category for exclusion when it is already required', async () => {
    render(<FilterPanel params={{ categoriesAll: [1] }} categories={categories} onChange={vi.fn()} onClear={vi.fn()} />);

    await userEvent.click(screen.getByLabelText('EXCLUDE (NOT)'));

    expect(screen.queryByRole('option', { name: 'Science Fiction' })).not.toBeInTheDocument();
    expect(screen.getByRole('option', { name: 'Children' })).toBeInTheDocument();
  });
});
