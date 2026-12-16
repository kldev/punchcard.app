import { useState } from 'react'
import { CheckIcon, CopyIcon } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'

/** Shown once after a reset or a new account: the owner passes it on in person; there is no e-mail in Punchcard. */
export function TemporaryPasswordDialog({ shown, onClose }: { shown: { username: string; password: string } | null; onClose: () => void }) {
  const [copied, setCopied] = useState(false)
  const { username, password } = shown ?? { username: '', password: '' }
  return (
    <Dialog open={shown !== null} onOpenChange={(o) => {
      if (!o) {
        setCopied(false)
        onClose()
      }
    }}>
      <DialogContent className="sm:max-w-md">
        <DialogHeader>
          <DialogTitle>Temporary password for {username}</DialogTitle>
          <DialogDescription>Shown only now. Give it to the person yourself; at the first sign-in they must set their own.</DialogDescription>
        </DialogHeader>
        <div className="flex items-center gap-2 rounded-md border bg-secondary/60 p-3">
          <code className="flex-1 font-mono text-lg tracking-wider">{password}</code>
          <Button
            variant="outline"
            size="sm"
            onClick={() => {
              void navigator.clipboard?.writeText(password)
              setCopied(true)
            }}
          >
            {copied ? <CheckIcon /> : <CopyIcon />} {copied ? 'Copied' : 'Copy'}
          </Button>
        </div>
        <p className="text-xs text-muted-foreground">Any open session of {username} has ended; a lock after wrong passwords is lifted.</p>
        <DialogFooter>
          <Button
            onClick={() => {
              setCopied(false)
              onClose()
            }}
          >
            Done
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
