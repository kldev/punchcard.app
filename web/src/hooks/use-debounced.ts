import { useEffect, useState } from 'react'

/** The value once it has not changed for [ms]: a search asks the API when one stops typing, not on every key. */
export function useDebounced<T>(value: T, ms = 250) {
  const [settled, setSettled] = useState(value)
  useEffect(() => {
    const timer = setTimeout(() => setSettled(value), ms)
    return () => clearTimeout(timer)
  }, [value, ms])
  return settled
}
