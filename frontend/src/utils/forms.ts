import type { FieldValues, Path, UseFormSetError } from 'react-hook-form';
import { ApiError, toFormField } from '@/api/apiError';

/**
 * Shows server-side validation errors (400 ProblemDetails "errors") next to the matching inputs.
 * Client-side Zod validation gives instant feedback; the SERVER remains the authority.
 * Returns the message for errors that couldn't be attached to a field.
 */
export function applyServerErrors<T extends FieldValues>(error: unknown, setError: UseFormSetError<T>, fields: readonly string[]): string | null {
  const apiError = ApiError.from(error);
  let unmatched = false;
  for (const [serverField, messages] of Object.entries(apiError.fieldErrors)) {
    const field = toFormField(serverField);
    if (fields.includes(field)) {
      setError(field as Path<T>, { type: 'server', message: messages[0] });
    } else {
      unmatched = true;
    }
  }
  return unmatched || Object.keys(apiError.fieldErrors).length === 0 ? apiError.message : null;
}
