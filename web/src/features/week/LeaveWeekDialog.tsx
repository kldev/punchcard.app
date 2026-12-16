import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'

/** Asked before changing the week with unsaved changes. */
export function LeaveWeekDialog({ changes, open, onStay, onLeave }: { changes: number; open: boolean; onStay: () => void; onLeave: () => void }) {
  return (
    <Dialog open={open} onOpenChange={(o) => !o && onStay()}>
      <DialogContent className="sm:max-w-md">
        <DialogHeader>
          <DialogTitle>Leave the week without saving?</DialogTitle>
          <DialogDescription>
            {changes === 1 ? '1 changed cell is' : `${changes} changed cells are`} not saved. Leaving drops {changes === 1 ? 'it' : 'them'}.
          </DialogDescription>
        </DialogHeader>
        <DialogFooter>
          <Button variant="outline" onClick={onStay}>
            Stay and save
          </Button>
          <Button variant="destructive" onClick={onLeave}>
            Drop changes
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
