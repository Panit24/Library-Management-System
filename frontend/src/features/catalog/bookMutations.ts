import { useMutation, useQueryClient } from '@tanstack/react-query';
import { ApiError } from '@/api/apiError';
import { queryKeys } from '@/api/queryKeys';
import { useNotify } from '@/components/Notifications';

/**
 * A mutation that, on success, invalidates the caches it affects (books, loans, dashboard) so every
 * screen shows fresh data, and turns failures into a toast with the API's message.
 */
export function useLibraryMutation<TVariables, TResult>(
  mutationFn: (variables: TVariables) => Promise<TResult>,
  options: { success?: string | ((result: TResult) => string); onSuccess?: (result: TResult) => void; silentError?: boolean } = {},
) {
  const queryClient = useQueryClient();
  const notify = useNotify();
  return useMutation<TResult, ApiError, TVariables>({
    mutationFn,
    onSuccess: async (result) => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: queryKeys.books }),
        queryClient.invalidateQueries({ queryKey: queryKeys.loans }),
        queryClient.invalidateQueries({ queryKey: queryKeys.dashboard }),
      ]);
      if (options.success) notify(typeof options.success === 'function' ? options.success(result) : options.success);
      options.onSuccess?.(result);
    },
    onError: (error) => {
      if (!options.silentError) notify(error.message, 'error');
    },
  });
}
