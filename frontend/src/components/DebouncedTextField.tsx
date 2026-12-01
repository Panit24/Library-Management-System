import { useEffect, useRef, useState } from 'react';
import { TextField, type TextFieldProps } from '@mui/material';

type Props = Omit<TextFieldProps, 'value' | 'onChange'> & { value: string; onCommit: (value: string) => void; delay?: number };

/**
 * Text input that reports its value only after the user pauses typing, so a search box triggers one API
 * request per pause instead of one per keystroke. External value changes (e.g. "Clear all") are reflected.
 */
export function DebouncedTextField({ value, onCommit, delay = 350, 'aria-label': ariaLabel, slotProps, ...props }: Props) {
  const [draft, setDraft] = useState(value);
  const [synced, setSynced] = useState(value);
  const commit = useRef(onCommit);
  commit.current = onCommit;

  if (value !== synced) {
    setSynced(value);
    setDraft(value);
  }

  useEffect(() => {
    if (draft === value) return undefined;
    const handle = window.setTimeout(() => commit.current(draft), delay);
    return () => window.clearTimeout(handle);
  }, [draft, value, delay]);

  // An aria-label must sit on the <input> itself: on MUI's TextField root <div> screen readers never announce it.
  const htmlInput = { ...(slotProps?.htmlInput as object | undefined), ...(ariaLabel ? { 'aria-label': ariaLabel } : {}) };
  return <TextField {...props} slotProps={{ ...slotProps, htmlInput }} value={draft} onChange={(e) => setDraft(e.target.value)} />;
}
