import { Chip, type ChipProps } from '@mui/material';
import type { BookAvailability, CopyStatus, LoanStatus } from '@/api/types';

const colors: Record<CopyStatus | LoanStatus | BookAvailability, ChipProps['color']> = {
  Available: 'success',
  OnLoan: 'info',
  Maintenance: 'warning',
  Lost: 'error',
  Active: 'info',
  Overdue: 'error',
  Returned: 'default',
  Unavailable: 'warning',
};

const labels: Partial<Record<string, string>> = { OnLoan: 'On loan' };

export function StatusChip({ status, size = 'small' }: { status: CopyStatus | LoanStatus | BookAvailability; size?: ChipProps['size'] }) {
  return <Chip size={size} color={colors[status]} label={labels[status] ?? status} variant={status === 'Returned' ? 'outlined' : 'filled'} />;
}
