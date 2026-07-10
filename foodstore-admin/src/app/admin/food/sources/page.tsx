"use client";

import * as React from "react";
import { Copy, Edit, Plus, QrCode, Trash2 } from "lucide-react";
import QRCode from "qrcode";
import { toast } from "sonner";

import {
  Breadcrumb,
  BreadcrumbItem,
  BreadcrumbList,
  BreadcrumbPage,
} from "@/components/ui/breadcrumb";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Separator } from "@/components/ui/separator";
import { SidebarTrigger } from "@/components/ui/sidebar";
import { Switch } from "@/components/ui/switch";
import { DataTable } from "@/components/data-table";
import { CrudSheet } from "@/components/crud-sheet";
import { DeleteConfirmDialog } from "@/components/confirm-dialog";
import { StatusBadge } from "@/components/status-badge";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { sourceService } from "@/lib/services/source-service";
import { publicOrderingService } from "@/lib/services/public-ordering-service";
import type { PublicOrderingToken } from "@/lib/types";
import type { Source, SourceCreateDto, SourceUpdateDto } from "@/lib/types";
import type { ColumnDef } from "@tanstack/react-table";

export default function SourcesPage() {
  const [data, setData] = React.useState<Source[]>([]);
  const [loading, setLoading] = React.useState(true);
  const [sheetOpen, setSheetOpen] = React.useState(false);
  const [editing, setEditing] = React.useState<Source | null>(null);
  const [submitting, setSubmitting] = React.useState(false);
  const [deleteOpen, setDeleteOpen] = React.useState(false);
  const [deleting, setDeleting] = React.useState(false);
  const [deleteTarget, setDeleteTarget] = React.useState<Source | null>(null);
  const [formName, setFormName] = React.useState("");
  const [formIsActive, setFormIsActive] = React.useState(true);
  const [qrOpen, setQrOpen] = React.useState(false);
  const [sourceLaunch, setSourceLaunch] =
    React.useState<PublicOrderingToken | null>(null);
  const [qrDataUrl, setQrDataUrl] = React.useState("");
  const storeOrigin =
    process.env.NEXT_PUBLIC_STORE_URL ?? "http://localhost:5173";
  const sourceUrl = sourceLaunch
    ? `${storeOrigin}${sourceLaunch.relativeUrl}`
    : "";

  const loadData = async () => {
    setLoading(true);
    try {
      setData(await sourceService.getAll());
    } catch {
      toast.error("Failed to load data");
    } finally {
      setLoading(false);
    }
  };

  React.useEffect(() => {
    loadData();
  }, []);
  React.useEffect(() => {
    if (!sourceUrl) return;
    QRCode.toDataURL(sourceUrl, {
      width: 360,
      margin: 2,
      color: { dark: "#173f2d", light: "#ffffff" },
    }).then(setQrDataUrl);
  }, [sourceUrl]);

  const generateTableQr = async (source: Source) => {
    if (
      !confirm(
        `Generate a new QR code for ${source.name}? Any previous code for this source will stop working.`,
      )
    )
      return;
    try {
      setSourceLaunch(await publicOrderingService.rotateSourceToken(source.id));
      setQrOpen(true);
    } catch (error) {
      toast.error((error as Error).message);
    }
  };

  const resetForm = () => {
    setFormName("");
    setFormIsActive(true);
    setEditing(null);
  };
  const openCreate = () => {
    resetForm();
    setSheetOpen(true);
  };
  const openEdit = (item: Source) => {
    setEditing(item);
    setFormName(item.name);
    setFormIsActive(item.isActive);
    setSheetOpen(true);
  };

  const handleSubmit = async () => {
    if (!formName) {
      toast.error("Please enter a source name");
      return;
    }
    setSubmitting(true);
    try {
      if (editing) {
        await sourceService.update(editing.id, {
          name: formName,
          isActive: formIsActive,
        } as SourceUpdateDto);
        toast.success("Source updated successfully");
      } else {
        await sourceService.create({
          name: formName,
          isActive: formIsActive,
        } as SourceCreateDto);
        toast.success("Source added successfully");
      }
      setSheetOpen(false);
      loadData();
    } catch (e) {
      toast.error((e as Error).message);
    } finally {
      setSubmitting(false);
    }
  };

  const confirmDelete = (item: Source) => {
    setDeleteTarget(item);
    setDeleteOpen(true);
  };
  const handleDelete = async () => {
    if (!deleteTarget) return;
    setDeleting(true);
    try {
      await sourceService.delete(deleteTarget.id);
      toast.success("Source deleted successfully");
      setDeleteOpen(false);
      loadData();
    } catch {
      toast.error("Failed to delete source");
    } finally {
      setDeleting(false);
    }
  };

  const columns: ColumnDef<Source>[] = [
    { id: "name", accessorKey: "name", header: "Source Name" },
    {
      id: "isActive",
      header: "Status",
      cell: ({ row }) => <StatusBadge status={row.original.isActive} />,
    },
    {
      id: "actions",
      header: "",
      cell: ({ row }) => (
        <div className="flex justify-end gap-1">
          <Button
            variant="ghost"
            size="icon-sm"
            title="Generate table QR"
            onClick={() => generateTableQr(row.original)}
          >
            <QrCode className="size-4" />
          </Button>
          <Button
            variant="ghost"
            size="icon-sm"
            onClick={() => openEdit(row.original)}
          >
            <Edit className="size-4" />
          </Button>
          <Button
            variant="ghost"
            size="icon-sm"
            onClick={() => confirmDelete(row.original)}
          >
            <Trash2 className="size-4 text-destructive" />
          </Button>
        </div>
      ),
    },
  ];

  return (
    <>
      <header className="flex h-16 shrink-0 items-center gap-2 transition-[width,height] ease-linear group-has-data-[collapsible=icon]/sidebar-wrapper:h-12">
        <div className="flex items-center gap-2 px-4">
          <SidebarTrigger className="-ml-1" />
          <Separator orientation="vertical" className="mr-2 h-4" />
          <Breadcrumb>
            <BreadcrumbList>
              <BreadcrumbItem>
                <BreadcrumbPage>Order Sources</BreadcrumbPage>
              </BreadcrumbItem>
            </BreadcrumbList>
          </Breadcrumb>
        </div>
      </header>
      <div className="flex flex-1 flex-col gap-4 p-4 pt-0">
        <DataTable
          columns={columns}
          data={data}
          searchKey="name"
          searchPlaceholder="Search sources..."
          loading={loading}
          toolbarActions={
            <Button className="gap-1.5" onClick={openCreate}>
              <Plus className="size-4" />
              Add Source
            </Button>
          }
        />
      </div>
      <CrudSheet
        open={sheetOpen}
        onOpenChange={setSheetOpen}
        title={editing ? "Edit Source" : "Add Source"}
        onSubmit={handleSubmit}
        submitting={submitting}
      >
        <div className="space-y-4">
          <div className="space-y-2">
            <Label htmlFor="name">Source Name</Label>
            <Input
              id="name"
              value={formName}
              onChange={(e) => setFormName(e.target.value)}
              placeholder="e.g. Dine-in, Takeaway"
            />
          </div>
          <div className="flex items-center gap-2">
            <Switch
              id="isActive"
              checked={formIsActive}
              onCheckedChange={setFormIsActive}
            />
            <Label htmlFor="isActive">Active</Label>
          </div>
        </div>
      </CrudSheet>
      <DeleteConfirmDialog
        open={deleteOpen}
        onOpenChange={setDeleteOpen}
        onConfirm={handleDelete}
        loading={deleting}
        itemName={deleteTarget?.name}
      />
      <Dialog open={qrOpen} onOpenChange={setQrOpen}>
        <DialogContent className="sm:max-w-md">
          <DialogHeader>
            <DialogTitle>Table ordering QR</DialogTitle>
            <DialogDescription>
              Print and place this code on the matching table. The raw link is
              only shown now.
            </DialogDescription>
          </DialogHeader>
          {qrDataUrl && (
            <img
              src={qrDataUrl}
              alt="Table ordering QR code"
              className="mx-auto size-72"
            />
          )}
          <div className="flex gap-2">
            <Input readOnly value={sourceUrl} className="text-xs" />
            <Button
              size="icon"
              variant="outline"
              onClick={async () => {
                await navigator.clipboard.writeText(sourceUrl);
                toast.success("Link copied");
              }}
            >
              <Copy className="size-4" />
            </Button>
          </div>
          <Button onClick={() => window.print()}>Print table QR</Button>
        </DialogContent>
      </Dialog>
    </>
  );
}
