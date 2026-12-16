import { DownloadIcon } from 'lucide-react'
import { Button } from '@/components/ui/button'

/** The file of a report: the same address with format=csv; the session cookie goes with it, the API names the file. */
export function CsvLink({ path, params }: { path: string; params: Record<string, string> }) {
  const href = `${path}?${new URLSearchParams({ ...params, Format: 'csv' })}`
  return (
    <Button variant="outline" render={<a href={href} download />}>
      <DownloadIcon /> Export CSV
    </Button>
  )
}

/** A report that did not load: the reason and Try again, never an empty report. */
export function ReportError({ error, onRetry }: { error: unknown; onRetry: () => void }) {
  return (
    <div role="alert" className="rounded-lg border border-deduction/40 bg-deduction/5 p-4 text-sm">
      {error instanceof Error ? error.message : 'The report did not load.'}{' '}
      <Button variant="link" className="px-0" onClick={onRetry}>
        Try again
      </Button>
    </div>
  )
}
