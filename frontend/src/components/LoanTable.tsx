import type { ReactNode } from 'react';
import { Link as RouterLink } from 'react-router';
import { Link, Paper, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, Typography } from '@mui/material';
import type { Loan } from '@/api/types';
import { StatusChip } from './StatusChip';
import { formatDate, formatDateTime } from '@/utils/format';

interface LoanTableProps {
  loans: Loan[];
  showBorrower?: boolean;
  /** For lists of OPEN loans, where "Returned" would always be empty. */
  hideReturned?: boolean;
  action?: (loan: Loan) => ReactNode;
}

/** Transaction rows: user, book, borrow date, due date, return date and status. */
export function LoanTable({ loans, showBorrower, hideReturned, action }: LoanTableProps) {
  return (
    <TableContainer component={Paper}>
      <Table size="small">
        <TableHead>
          <TableRow>
            <TableCell>Book</TableCell>
            {showBorrower && <TableCell>Borrower</TableCell>}
            <TableCell sx={{ display: { xs: 'none', md: 'table-cell' } }}>Borrowed</TableCell>
            <TableCell>Due</TableCell>
            {!hideReturned && <TableCell sx={{ display: { xs: 'none', sm: 'table-cell' } }}>Returned</TableCell>}
            <TableCell>Status</TableCell>
            {action && <TableCell align="right" />}
          </TableRow>
        </TableHead>
        <TableBody>
          {loans.map((loan) => (
            <TableRow key={loan.id} hover>
              <TableCell>
                <Link component={RouterLink} to={`/catalog/${loan.bookId}`}>{loan.bookTitle}</Link>
                <Typography variant="caption" display="block" color="text.secondary" sx={{ fontFamily: 'monospace' }}>{loan.copyBarcode}</Typography>
              </TableCell>
              {showBorrower && (
                <TableCell>
                  {loan.borrowerName}
                  <Typography variant="caption" display="block" color="text.secondary">{loan.borrowerEmail}</Typography>
                </TableCell>
              )}
              <TableCell sx={{ display: { xs: 'none', md: 'table-cell' } }}>
                {formatDateTime(loan.borrowedAt)}
                <Typography variant="caption" display="block" color="text.secondary">by {loan.issuedByName}</Typography>
              </TableCell>
              <TableCell>{formatDate(loan.dueAt)}</TableCell>
              {!hideReturned && (
                <TableCell sx={{ display: { xs: 'none', sm: 'table-cell' } }}>
                  {formatDateTime(loan.returnedAt)}
                  {loan.returnedToName && <Typography variant="caption" display="block" color="text.secondary">to {loan.returnedToName}</Typography>}
                </TableCell>
              )}
              <TableCell><StatusChip status={loan.status} /></TableCell>
              {action && <TableCell align="right">{action(loan)}</TableCell>}
            </TableRow>
          ))}
        </TableBody>
      </Table>
    </TableContainer>
  );
}
