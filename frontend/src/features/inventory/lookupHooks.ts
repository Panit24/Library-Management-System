import { useQuery } from '@tanstack/react-query';
import { authorsApi, categoriesApi, publishersApi, shelvesApi } from '@/api/endpoints';
import { queryKeys } from '@/api/queryKeys';

// Reference data changes rarely: cache it for 5 minutes and share it between all screens.
const REFERENCE_STALE_TIME = 5 * 60_000;

export const useCategories = () => useQuery({ queryKey: queryKeys.categories, queryFn: categoriesApi.list, staleTime: REFERENCE_STALE_TIME });
export const useAuthors = () => useQuery({ queryKey: queryKeys.authors, queryFn: authorsApi.list, staleTime: REFERENCE_STALE_TIME });
export const usePublishers = () => useQuery({ queryKey: queryKeys.publishers, queryFn: publishersApi.list, staleTime: REFERENCE_STALE_TIME });
export const useShelves = () => useQuery({ queryKey: queryKeys.shelves, queryFn: shelvesApi.list, staleTime: REFERENCE_STALE_TIME });
