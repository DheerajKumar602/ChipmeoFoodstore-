"use client"

import * as React from "react"
import { FileText, FileCheck, XCircle, Ban, Building2 } from "lucide-react"
import { toast } from "sonner"

import { AdminPage, MetricCard } from "@/components/admin-page"
import { eInvoiceService } from "@/lib/services/e-invoice-service"
import type { EInvoiceDashboard } from "@/lib/types"

export default function EInvoiceDashboardPage() {
  const [data, setData] = React.useState<EInvoiceDashboard | null>(null)
  const [loading, setLoading] = React.useState(true)

  React.useEffect(() => {
    eInvoiceService.getDashboard()
      .then(setData)
      .catch(() => toast.error("Failed to load e-invoice stats"))
      .finally(() => setLoading(false))
  }, [])

  if (loading) return <AdminPage title="E-Invoice" eyebrow="Finance"><div className="admin-surface flex h-64 items-center justify-center"><div className="size-8 animate-spin rounded-full border-4 border-muted border-t-primary" /></div></AdminPage>

  const cards = [
    { title: "Total Invoices", value: data?.totalInvoices ?? 0, icon: FileText },
    { title: "Issued", value: data?.issuedInvoices ?? 0, icon: FileCheck },
    { title: "Draft", value: data?.draftInvoices ?? 0, icon: FileText },
    { title: "Failed", value: data?.failedInvoices ?? 0, icon: XCircle },
    { title: "Cancelled", value: data?.cancelledInvoices ?? 0, icon: Ban },
    { title: "Providers", value: data?.activeProviders ?? 0, icon: Building2 },
  ]

  return (
    <AdminPage title="E-Invoice" eyebrow="Finance" description="Track invoicing activity and connected providers.">
        <div className="grid gap-4 md:grid-cols-2 lg:grid-cols-3">
          {cards.map(c => (
            <MetricCard key={c.title} label={c.title} value={c.value} icon={c.icon} />
          ))}
        </div>
    </AdminPage>
  )
}
