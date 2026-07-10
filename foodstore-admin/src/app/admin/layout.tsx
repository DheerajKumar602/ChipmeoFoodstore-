"use client"

import { AppSidebar } from "@/components/app-sidebar"
import {
  SidebarInset,
  SidebarProvider,
} from "@/components/ui/sidebar"

export default function AdminLayout({ children }: { children: React.ReactNode }) {
  return (
    <SidebarProvider className="min-h-svh bg-background">
      <AppSidebar />
      <SidebarInset className="min-h-svh bg-transparent">{children}</SidebarInset>
    </SidebarProvider>
  )
}
