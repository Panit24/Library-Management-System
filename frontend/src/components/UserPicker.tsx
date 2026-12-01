import { useState } from 'react';
import { Autocomplete, TextField } from '@mui/material';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { usersApi } from '@/api/endpoints';
import { queryKeys } from '@/api/queryKeys';
import type { User } from '@/api/types';

/** Server-side user search (staff only) for the circulation desk: type a name or email. */
export function UserPicker({ value, onChange, label = 'Borrower', autoFocus }: { value: User | null; onChange: (user: User | null) => void; label?: string; autoFocus?: boolean }) {
  const [input, setInput] = useState('');
  const params = { search: input.trim() || undefined, isActive: true, pageSize: 10 };
  const users = useQuery({ queryKey: queryKeys.users(params), queryFn: () => usersApi.search(params), placeholderData: keepPreviousData });

  return (
    <Autocomplete
      options={users.data?.items ?? []}
      value={value}
      onChange={(_, user) => onChange(user)}
      inputValue={input}
      onInputChange={(_, text) => setInput(text)}
      filterOptions={(options) => options} // filtering happens on the server
      getOptionLabel={(u) => `${u.fullName} (${u.email})`}
      isOptionEqualToValue={(a, b) => a.id === b.id}
      loading={users.isFetching}
      noOptionsText="No active users found"
      renderInput={(props) => <TextField {...props} label={label} autoFocus={autoFocus} placeholder="Search by name or email" />}
    />
  );
}
