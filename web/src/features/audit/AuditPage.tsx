import { navigate, useLocation } from '@/app/router'
import { PageHeader } from '@/app/PageHeader'
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { ChangesTab } from './ChangesTab'
import { SignInsTab } from './SignInsTab'

const tabs = ['sign-ins', 'changes'] as const
type Tab = (typeof tabs)[number]

/**
 * Audit (design 21, an owner: manage_accounts): every sign-in attempt and every change, read only. Written by the
 * database itself, so no write skips it. ?tab=changes opens the changes.
 */
export function AuditPage() {
  const { search } = useLocation()
  const tab: Tab = tabs.find((t) => t === search.get('tab')) ?? 'sign-ins'

  return (
    <div className="space-y-5">
      <PageHeader
        eyebrow="Company · owner"
        title="Audit"
        description="Written by the database itself, so nothing that changes data can skip it. Nobody can edit or delete these lines."
      />
      <Tabs value={tab} onValueChange={(v) => navigate(`/audit?tab=${v}`, { replace: true })}>
        <TabsList>
          <TabsTrigger value="sign-ins">Sign-ins</TabsTrigger>
          <TabsTrigger value="changes">Changes</TabsTrigger>
        </TabsList>
        <TabsContent value="sign-ins" className="pt-4">
          <SignInsTab />
        </TabsContent>
        <TabsContent value="changes" className="pt-4">
          <ChangesTab />
        </TabsContent>
      </Tabs>
    </div>
  )
}
