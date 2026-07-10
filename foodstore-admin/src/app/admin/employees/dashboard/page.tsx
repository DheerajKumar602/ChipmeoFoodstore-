"use client"

import * as React from "react"
import { BadgeCheck, Users, UserCog } from "lucide-react"
import { toast } from "sonner"

import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card"
import { AdminPage, MetricCard } from "@/components/admin-page"
import { employeeService } from "@/lib/services/employee-service"
import { roleService } from "@/lib/services/role-service"

export default function EmployeeDashboard() {
  const [total, setTotal] = React.useState(0)
  const [active, setActive] = React.useState(0)
  const [roleCount, setRoleCount] = React.useState(0)
  const [loading, setLoading] = React.useState(true)

  React.useEffect(() => {
    async function load() {
      try {
        const [emps, roles] = await Promise.all([employeeService.getAll(), roleService.getAll()])
        setTotal(emps.length)
        setActive(emps.filter((e) => e.isActive).length)
        setRoleCount(roles.length)
      } catch { toast.error("Failed to load data") }
      finally { setLoading(false) }
    }
    load()
  }, [])

  return (
    <AdminPage title="Employee Overview" eyebrow="People" description="Monitor your team, active access, and role coverage.">
        {loading ? (
          <div className="grid gap-4 md:grid-cols-3">
            {Array.from({ length: 3 }).map((_, i) => (
              <Card key={i}><CardHeader className="pb-2"><div className="h-4 w-28 animate-pulse rounded bg-muted" /></CardHeader><CardContent><div className="h-8 w-16 animate-pulse rounded bg-muted" /></CardContent></Card>
            ))}
          </div>
        ) : (
          <div className="grid gap-4 md:grid-cols-3">
            <MetricCard label="Total Employees" value={total} icon={Users} />
            <MetricCard label="Active" value={active} icon={BadgeCheck} detail="Available for assigned shifts" />
            <MetricCard label="Roles" value={roleCount} icon={UserCog} detail="Configured access profiles" />
          </div>
        )}
    </AdminPage>
  )
}
