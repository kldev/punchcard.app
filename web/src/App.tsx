import { useEffect } from 'react'
import { TooltipProvider } from '@/components/ui/tooltip'
import { onLinkClick } from '@/app/router'
import { SessionGate } from '@/app/session'
import { Shell } from '@/app/Shell'

export default function App() {
  // ordinary <a href="/week"> links move inside the page instead of loading it again
  useEffect(() => {
    document.addEventListener('click', onLinkClick)
    return () => document.removeEventListener('click', onLinkClick)
  }, [])

  return (
    <TooltipProvider>
      <SessionGate>
        <Shell />
      </SessionGate>
    </TooltipProvider>
  )
}
