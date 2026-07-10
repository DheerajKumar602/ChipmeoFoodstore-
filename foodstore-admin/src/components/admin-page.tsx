"use client"

import * as React from "react"
import { ChevronRight } from "lucide-react"

import { Breadcrumb, BreadcrumbItem, BreadcrumbList, BreadcrumbPage, BreadcrumbSeparator } from "@/components/ui/breadcrumb"
import { SidebarTrigger } from "@/components/ui/sidebar"
import { cn } from "@/lib/utils"

interface AdminPageProps {
  title: string
  eyebrow?: string
  description?: string
  actions?: React.ReactNode
  children: React.ReactNode
  className?: string
}

export function AdminPage({ title, eyebrow, description, actions, children, className }: AdminPageProps) {
  return (
    <>
      <header className="admin-page-header">
        <div className="flex min-w-0 flex-1 items-center gap-3">
          <SidebarTrigger className="-ml-1 rounded-lg" />
          <div className="hidden h-5 w-px bg-border sm:block" />
          <Breadcrumb className="hidden md:block">
            <BreadcrumbList>
              {eyebrow && <><BreadcrumbItem className="text-muted-foreground">{eyebrow}</BreadcrumbItem><BreadcrumbSeparator><ChevronRight className="size-3" /></BreadcrumbSeparator></>}
              <BreadcrumbItem><BreadcrumbPage>{title}</BreadcrumbPage></BreadcrumbItem>
            </BreadcrumbList>
          </Breadcrumb>
          <div className="min-w-0 md:hidden">
            <p className="truncate text-sm font-semibold">{title}</p>
          </div>
        </div>
        {actions && <div className="ml-3 flex shrink-0 items-center gap-2">{actions}</div>}
      </header>
      <main className={cn("admin-page-content", className)}>
        <div className="flex flex-col gap-1 sm:flex-row sm:items-end sm:justify-between">
          <div>
            {eyebrow && <p className="text-xs font-semibold uppercase tracking-[0.14em] text-primary">{eyebrow}</p>}
            <h1 className="mt-1 text-2xl font-semibold tracking-tight md:text-3xl">{title}</h1>
            {description && <p className="mt-1 max-w-2xl text-sm text-muted-foreground">{description}</p>}
          </div>
        </div>
        {children}
      </main>
    </>
  )
}

export function MetricCard({ label, value, icon: Icon, detail, className }: { label: string; value: React.ReactNode; icon: React.ElementType; detail?: React.ReactNode; className?: string }) {
  return <section className={cn("admin-metric-card", className)}>
    <div className="flex items-start justify-between gap-3">
      <div><p className="text-sm font-medium text-muted-foreground">{label}</p><p className="mt-2 text-2xl font-semibold tracking-tight">{value}</p></div>
      <div className="flex size-10 items-center justify-center rounded-xl bg-primary/10 text-primary"><Icon className="size-5" /></div>
    </div>
    {detail && <p className="mt-3 text-xs text-muted-foreground">{detail}</p>}
  </section>
}

export function SectionCard({ title, description, action, children, className }: { title?: string; description?: string; action?: React.ReactNode; children: React.ReactNode; className?: string }) {
  return <section className={cn("admin-surface", className)}>
    {(title || action) && <div className="flex items-start justify-between gap-4 border-b border-border/70 px-5 py-4"><div>{title && <h2 className="font-semibold">{title}</h2>}{description && <p className="mt-1 text-sm text-muted-foreground">{description}</p>}</div>{action}</div>}
    <div className="p-5">{children}</div>
  </section>
}
