"use client"

import * as React from "react"
import { FileText, Eye, Edit, Clock, Calendar } from "lucide-react"
import { toast } from "sonner"
import { AdminPage, MetricCard } from "@/components/admin-page"
import { blogService } from "@/lib/services/blog-service"
import { blogCategoryService } from "@/lib/services/blog-category-service"
import { blogTagService } from "@/lib/services/blog-tag-service"
import type { CmsDashboardStats } from "@/lib/types"

export default function CmsDashboard() {
  const [stats, setStats] = React.useState<CmsDashboardStats | null>(null)
  const [categoryCount, setCategoryCount] = React.useState(0)
  const [tagCount, setTagCount] = React.useState(0)

  React.useEffect(() => {
    (async () => {
      try {
        const [s, cats, tags] = await Promise.all([
          blogService.getDashboardStats(),
          blogCategoryService.getAll(),
          blogTagService.getAll(),
        ])
        setStats(s)
        setCategoryCount(cats.length)
        setTagCount(tags.length)
      } catch {
        toast.error("Failed to load CMS stats")
      }
    })()
  }, [])

  const cards = [
    { label: "Total Posts", value: stats?.totalPosts ?? "…", icon: FileText },
    { label: "Published", value: stats?.publishedPosts ?? "…", icon: Eye },
    { label: "Drafts", value: stats?.draftPosts ?? "…", icon: Edit },
    { label: "Scheduled", value: stats?.scheduledPosts ?? "…", icon: Clock },
    { label: "Categories", value: categoryCount, icon: FileText },
    { label: "Tags", value: tagCount, icon: FileText },
    { label: "Total Views", value: stats?.totalViews?.toLocaleString() ?? "…", icon: Eye },
    { label: "Featured Posts", value: stats?.featuredPostsCount ?? "…", icon: Calendar },
  ]

  return (
    <AdminPage title="Content Overview" eyebrow="CMS" description="Keep your restaurant content, publishing schedule, and audience reach in view.">
        <div className="grid auto-rows-min gap-4 md:grid-cols-4">
          {cards.map((card) => (
            <MetricCard key={card.label} label={card.label} value={card.value} icon={card.icon} />
          ))}
        </div>
    </AdminPage>
  )
}
