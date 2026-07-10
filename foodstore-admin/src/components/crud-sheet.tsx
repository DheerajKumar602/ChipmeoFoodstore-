"use client"

import * as React from "react"
import { Loader2, Plus } from "lucide-react"

import { Button } from "@/components/ui/button"
import {
  Sheet,
  SheetContent,
  SheetDescription,
  SheetFooter,
  SheetHeader,
  SheetTitle,
  SheetTrigger,
} from "@/components/ui/sheet"

interface CrudSheetProps {
  open: boolean
  onOpenChange: (open: boolean) => void
  title: string
  description?: string
  children: React.ReactNode
  onSubmit?: () => void
  submitting?: boolean
  submitLabel?: string
  trigger?: React.ReactNode
  triggerLabel?: string
}

export function CrudSheet({
  open,
  onOpenChange,
  title,
  description,
  children,
  onSubmit,
  submitting,
  submitLabel = "Save",
  trigger,
  triggerLabel,
}: CrudSheetProps) {
  return (
    <Sheet open={open} onOpenChange={onOpenChange}>
      {trigger && <SheetTrigger>{trigger}</SheetTrigger>}
      {triggerLabel && !trigger && (
        <SheetTrigger>
          <Button className="gap-1.5">
            <Plus className="size-4" />
            {triggerLabel}
          </Button>
        </SheetTrigger>
      )}
      <SheetContent side="right" className="!w-screen !max-w-none border-l-border/80 bg-card p-0 sm:!w-[min(90vw,56rem)]">
        <SheetHeader className="border-b border-border/70 px-6 py-5">
          <SheetTitle>{title}</SheetTitle>
          {description && <SheetDescription>{description}</SheetDescription>}
        </SheetHeader>
        <div className="flex-1 overflow-y-auto px-6 py-4">{children}</div>
        {onSubmit && (
          <SheetFooter className="border-t border-border/70 bg-muted/25 px-6 py-4">
            <Button variant="outline" onClick={() => onOpenChange(false)}>
              Cancel
            </Button>
            <Button onClick={onSubmit} disabled={submitting}>
              {submitting && <Loader2 className="mr-2 size-4 animate-spin" />}
              {submitLabel}
            </Button>
          </SheetFooter>
        )}
      </SheetContent>
    </Sheet>
  )
}
