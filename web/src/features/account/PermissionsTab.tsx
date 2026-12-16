import { cn } from 'cn'
import { useSession } from '@/app/useSession'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { accessOf, type Level } from './access'

const tone: Record<Level, string> = {
  Decide: 'bg-primary text-primary-foreground',
  Edit: 'bg-primary/15 text-primary',
  View: 'bg-secondary text-foreground ring-1 ring-border',
  'Own only': 'bg-signal/25 text-foreground',
  None: 'bg-secondary text-muted-foreground ring-1 ring-border',
}

/** What I may do, screen by screen, and why - so a hidden menu item is never a mystery. */
export function PermissionsTab() {
  const session = useSession()
  return (
    <Card>
      <CardHeader>
        <CardTitle>What you may do</CardTitle>
        <CardDescription>From your roles and from who reports to you. Screens you may not use are not in your menu.</CardDescription>
      </CardHeader>
      <CardContent>
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Screen</TableHead>
              <TableHead>Access</TableHead>
              <TableHead>Why</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {accessOf(session).map((a) => (
              <TableRow key={a.screen} className={a.level === 'None' ? 'text-muted-foreground' : ''}>
                <TableCell className="font-medium">{a.screen}</TableCell>
                <TableCell>
                  <span className={cn('rounded-full px-2 py-0.5 text-xs font-medium whitespace-nowrap', tone[a.level])}>{a.level}</span>
                </TableCell>
                <TableCell className="text-sm">{a.why}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  )
}
