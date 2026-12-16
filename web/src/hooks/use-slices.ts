import { useInfiniteQuery, type QueryKey } from '@tanstack/react-query'

/**
 * Slices of a list one after another (SliceResponse with hasMore): the first on open, the next on "Load more". A change
 * of the filters is a new key, so the list starts again from its first slice.
 */
export function useSlices<T>(
  key: QueryKey,
  read: (page: number, signal: AbortSignal) => Promise<{ content: T[]; hasMore: boolean }>,
) {
  const query = useInfiniteQuery({
    queryKey: key,
    initialPageParam: 1,
    queryFn: ({ pageParam, signal }) => read(pageParam, signal),
    getNextPageParam: (last, all) => (last.hasMore ? all.length + 1 : undefined),
  })
  return { ...query, rows: query.data?.pages.flatMap((p) => p.content) ?? [] }
}
