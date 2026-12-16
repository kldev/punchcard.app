import { Card, CardContent } from '@/components/ui/card'
import { PageHeader } from './PageHeader'
import type { Section } from './sections'

/** A section whose screen is not built yet: its header from the design and a note. Replaced screen by screen. */
export function EmptySection({ section }: { section: Section }) {
  return (
    <div className="space-y-6">
      <PageHeader eyebrow={section.group} title={section.label} description={section.description} />
      <Card className="border-dashed">
        <CardContent className="flex items-center gap-3 py-8 text-sm text-muted-foreground">
          <section.icon className="size-5 shrink-0 text-signal" />
          This screen comes next. What it shows and which endpoints feed it is in docs/frontend.md.
        </CardContent>
      </Card>
    </div>
  )
}
