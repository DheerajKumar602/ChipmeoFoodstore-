"use client";

import * as React from "react";
import { Building2, Pencil, Plus } from "lucide-react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Separator } from "@/components/ui/separator";
import { SidebarTrigger } from "@/components/ui/sidebar";
import {
  Breadcrumb,
  BreadcrumbItem,
  BreadcrumbList,
  BreadcrumbPage,
} from "@/components/ui/breadcrumb";
import { CrudSheet } from "@/components/crud-sheet";
import {
  formatOpeningHours,
  isValidWeeklyOpeningHours,
  OpeningHoursEditor,
  parseOpeningHours,
  serializeOpeningHours,
  defaultWeeklyOpeningHours,
} from "@/components/opening-hours-editor";
import {
  organizationService,
  type BranchInput,
  type OrganizationOnboardingInput,
} from "@/lib/services/organization-service";
import { useAuth } from "@/lib/auth-context";
import type {
  Organization,
  OrganizationBranch,
  OrganizationMembership,
} from "@/lib/types";

const emptyForm: BranchInput = {
  name: "",
  code: "",
  address: "",
  city: "",
  phone: "",
  openingHoursJson: serializeOpeningHours(defaultWeeklyOpeningHours()),
  taxSettingsJson: "",
  kitchenRouting: "",
  isActive: true,
};
const emptyOrganizationForm: OrganizationOnboardingInput = {
  name: "",
  slug: "",
  primaryBranchName: "",
  primaryBranchCode: "",
  legalName: "",
  taxId: "",
  address: "",
  city: "",
  phone: "",
  openingHoursJson: serializeOpeningHours(defaultWeeklyOpeningHours()),
  ownerFullName: "",
  ownerUsername: "",
  ownerPassword: "",
  ownerEmail: "",
  ownerPhone: "",
};
const vatRateOf = (json?: string) => {
  try {
    const value = Number(JSON.parse(json || "{}").vatRate ?? 0);
    return Number.isFinite(value) ? value : 0;
  } catch {
    return 0;
  }
};

export default function OrganizationDashboardPage() {
  const { hasPermission, hasRole } = useAuth();
  const [organizations, setOrganizations] = React.useState<Organization[]>([]);
  const [organizationId, setOrganizationId] = React.useState("");
  const [memberships, setMemberships] = React.useState<
    OrganizationMembership[]
  >([]);
  const [branch, setBranch] = React.useState<OrganizationBranch | null>(null);
  const [form, setForm] = React.useState<BranchInput>(emptyForm);
  const [vatRate, setVatRate] = React.useState(0);
  const [open, setOpen] = React.useState(false);
  const [organizationOpen, setOrganizationOpen] = React.useState(false);
  const [saving, setSaving] = React.useState(false);
  const [organizationSaving, setOrganizationSaving] = React.useState(false);
  const [organizationForm, setOrganizationForm] =
    React.useState<OrganizationOnboardingInput>(emptyOrganizationForm);
  const [onboardingSuccess, setOnboardingSuccess] = React.useState<{
    username: string;
    loginPath: string;
  } | null>(null);
  const canManageOrganizations =
    hasRole("root") && hasPermission("organization.manage");
  const load = React.useCallback(async () => {
    try {
      const items = await organizationService.list();
      setOrganizations(items);
      setOrganizationId((current) => current || items[0]?.id || "");
    } catch {
      toast.error("Failed to load organizations");
    }
  }, []);
  React.useEffect(() => {
    void load();
  }, [load]);
  React.useEffect(() => {
    if (organizationId)
      organizationService
        .memberships(organizationId)
        .then(setMemberships)
        .catch(() => setMemberships([]));
  }, [organizationId]);
  const organization = organizations.find((item) => item.id === organizationId);
  // Non-empty JSON that cannot be parsed into a valid week fails validation;
  // an empty value is allowed (the branch simply has no hours configured).
  const openingHoursInvalid = (json?: string) => {
    if (!json?.trim()) return false;
    const parsed = parseOpeningHours(json);
    return !parsed || !isValidWeeklyOpeningHours(parsed);
  };
  function edit(item?: OrganizationBranch) {
    setBranch(item ?? null);
    setForm(
      item
        ? {
            ...item,
            openingHoursJson:
              item.openingHoursJson && parseOpeningHours(item.openingHoursJson)
                ? item.openingHoursJson
                : serializeOpeningHours(defaultWeeklyOpeningHours()),
          }
        : emptyForm,
    );
    setVatRate(vatRateOf(item?.taxSettingsJson));
    setOpen(true);
  }
  async function submit() {
    if (!organizationId || !form.name || (!branch && !form.code)) {
      toast.error("A branch name and code are required");
      return;
    }
    if (!Number.isFinite(vatRate) || vatRate < 0 || vatRate > 100) {
      toast.error("VAT rate must be from 0 to 100");
      return;
    }
    if (openingHoursInvalid(form.openingHoursJson)) {
      toast.error("Each open day needs valid, non-identical opening and closing times");
      return;
    }
    setSaving(true);
    try {
      const payload = { ...form, taxSettingsJson: JSON.stringify({ vatRate }) };
      branch
        ? await organizationService.updateBranch(
            organizationId,
            branch.id,
            payload,
          )
        : await organizationService.addBranch(organizationId, payload);
      toast.success(branch ? "Branch updated" : "Branch added");
      setOpen(false);
      await load();
    } catch (error) {
      toast.error((error as Error).message);
    } finally {
      setSaving(false);
    }
  }
  async function createOrganization() {
    const required = [
      organizationForm.name,
      organizationForm.slug,
      organizationForm.primaryBranchName,
      organizationForm.primaryBranchCode,
      organizationForm.ownerFullName,
      organizationForm.ownerUsername,
      organizationForm.ownerPassword,
    ];
    if (required.some((value) => !value.trim())) {
      toast.error("Company, first branch, and owner login details are required");
      return;
    }
    if (openingHoursInvalid(organizationForm.openingHoursJson)) {
      toast.error("Each open day needs valid, non-identical opening and closing times");
      return;
    }
    setOrganizationSaving(true);
    try {
      const created = await organizationService.onboard({
        ...organizationForm,
        name: organizationForm.name.trim(),
        slug: organizationForm.slug.trim().toLowerCase(),
        primaryBranchName: organizationForm.primaryBranchName.trim(),
        primaryBranchCode: organizationForm.primaryBranchCode.trim().toUpperCase(),
      });
      toast.success("Organization created");
      setOrganizationOpen(false);
      setOrganizationForm(emptyOrganizationForm);
      await load();
      setOrganizationId(created.organization.id);
      setOnboardingSuccess({
        username: created.ownerUsername,
        loginPath: created.loginPath,
      });
    } catch (error) {
      toast.error((error as Error).message);
    } finally {
      setOrganizationSaving(false);
    }
  }
  return (
    <>
      <header className="flex h-16 shrink-0 items-center gap-2">
        <div className="flex items-center gap-2 px-4">
          <SidebarTrigger className="-ml-1" />
          <Separator orientation="vertical" className="mr-2 h-4" />
          <Breadcrumb>
            <BreadcrumbList>
              <BreadcrumbItem>
                <BreadcrumbPage>Branches</BreadcrumbPage>
              </BreadcrumbItem>
            </BreadcrumbList>
          </Breadcrumb>
        </div>
      </header>
      <div className="flex flex-1 flex-col gap-4 p-4 pt-0">
        <div className="flex flex-wrap items-end justify-between gap-3">
          <div className="grid gap-2">
            <Label htmlFor="organization">Restaurant organization</Label>
            <select
              id="organization"
              value={organizationId}
              onChange={(event) => setOrganizationId(event.target.value)}
              className="h-9 min-w-64 rounded-md border bg-background px-3 text-sm"
            >
              {organizations.map((item) => (
                <option key={item.id} value={item.id}>
                  {item.name}
                </option>
              ))}
            </select>
          </div>
          <div className="flex gap-2">
            {canManageOrganizations && (
              <Button variant="outline" onClick={() => setOrganizationOpen(true)}>
                <Building2 className="size-4" /> Create company
              </Button>
            )}
            <Button onClick={() => edit()} disabled={!organizationId}>
              <Plus className="size-4" /> Add branch
            </Button>
          </div>
        </div>
        <div className="grid gap-4 md:grid-cols-2 xl:grid-cols-3">
          {organization?.branches.map((item) => (
            <Card key={item.id}>
              <CardHeader className="flex-row items-start justify-between gap-3">
                <div>
                  <CardTitle className="flex items-center gap-2">
                    <Building2 className="size-5" />
                    {item.name}
                  </CardTitle>
                  <p className="mt-1 text-sm text-muted-foreground">
                    {item.code} · {item.city || "Location not set"}
                  </p>
                </div>
                <Button variant="ghost" size="icon" onClick={() => edit(item)}>
                  <Pencil className="size-4" />
                  <span className="sr-only">Edit {item.name}</span>
                </Button>
              </CardHeader>
              <CardContent className="space-y-2 text-sm">
                <p>{item.address || "No address configured"}</p>
                <p>{formatOpeningHours(parseOpeningHours(item.openingHoursJson))}</p>
                <p>VAT: {vatRateOf(item.taxSettingsJson)}%</p>
                <p>Kitchen: {item.kitchenRouting || "Default routing"}</p>
                <p
                  className={
                    item.isActive ? "text-emerald-600" : "text-muted-foreground"
                  }
                >
                  {item.isActive ? "Active" : "Inactive"}
                </p>
              </CardContent>
            </Card>
          ))}
        </div>
        {onboardingSuccess && (
          <Card className="border-emerald-500/50">
            <CardHeader>
              <CardTitle>Company owner account created</CardTitle>
            </CardHeader>
            <CardContent className="space-y-1 text-sm">
              <p>
                Login: <span className="font-medium">{onboardingSuccess.username}</span>
              </p>
              <p>
                Sign in at <span className="font-medium">{onboardingSuccess.loginPath}</span>.
              </p>
              <p className="text-muted-foreground">
                The initial password is not shown again. Ask the owner to change it after signing in.
              </p>
            </CardContent>
          </Card>
        )}
        <Card>
          <CardHeader>
            <CardTitle>Organization access</CardTitle>
          </CardHeader>
          <CardContent className="space-y-3">
            {memberships.length === 0 && (
              <p className="text-sm text-muted-foreground">
                Membership management is available to organization owners.
              </p>
            )}
            {memberships.map((item) => (
              <div
                key={item.id}
                className="flex flex-wrap items-center justify-between gap-3 rounded border p-3"
              >
                <div>
                  <p className="font-medium">{item.name}</p>
                  <p className="text-xs text-muted-foreground">
                    {item.email || item.userId}
                    {item.branchName ? ` · ${item.branchName}` : ""}
                  </p>
                </div>
                <div className="flex items-center gap-2">
                  <select
                    className="h-9 rounded-md border bg-background px-2 text-sm"
                    value={item.role}
                    onChange={(event) => {
                      const role = event.target.value;
                      void organizationService
                        .updateMembership(
                          organizationId,
                          item.id,
                          role,
                          item.isActive,
                        )
                        .then((updated) =>
                          setMemberships((current) =>
                            current.map((entry) =>
                              entry.id === updated.id ? updated : entry,
                            ),
                          ),
                        )
                        .catch((error) =>
                          toast.error((error as Error).message),
                        );
                    }}
                  >
                    {["owner", "manager", "finance", "member"].map((role) => (
                      <option value={role} key={role}>
                        {role}
                      </option>
                    ))}
                  </select>
                  <label className="flex items-center gap-1 text-xs">
                    <input
                      type="checkbox"
                      checked={item.isActive}
                      onChange={(event) => {
                        const active = event.target.checked;
                        void organizationService
                          .updateMembership(
                            organizationId,
                            item.id,
                            item.role,
                            active,
                          )
                          .then((updated) =>
                            setMemberships((current) =>
                              current.map((entry) =>
                                entry.id === updated.id ? updated : entry,
                              ),
                            ),
                          )
                          .catch((error) =>
                            toast.error((error as Error).message),
                          );
                      }}
                    />{" "}
                    Active
                  </label>
                </div>
              </div>
            ))}
          </CardContent>
        </Card>
      </div>
      <CrudSheet
        open={open}
        onOpenChange={setOpen}
        title={branch ? "Edit branch" : "Add branch"}
        onSubmit={() => void submit()}
        submitting={saving}
      >
        <div className="grid gap-4">
          {(
            [
              ["name", "Branch name"],
              ["code", "Branch code"],
              ["address", "Address"],
              ["city", "City"],
              ["phone", "Phone"],
              ["kitchenRouting", "Kitchen route / station"],
            ] as const
          ).map(([key, label]) => (
            <div className="grid gap-2" key={key}>
              <Label htmlFor={key}>{label}</Label>
              <Input
                id={key}
                value={form[key] ?? ""}
                disabled={key === "code" && !!branch}
                onChange={(event) =>
                  setForm({ ...form, [key]: event.target.value })
                }
              />
            </div>
          ))}
          <div className="grid gap-2">
            <Label htmlFor="vatRate">VAT rate (%)</Label>
            <Input
              id="vatRate"
              type="number"
              min="0"
              max="100"
              step="0.01"
              value={vatRate}
              onChange={(event) => setVatRate(Number(event.target.value))}
            />
          </div>
          <OpeningHoursEditor
            value={form.openingHoursJson}
            onChange={(openingHoursJson) => setForm({ ...form, openingHoursJson })}
          />
          <label className="flex items-center gap-2 text-sm">
            <input
              type="checkbox"
              checked={form.isActive ?? true}
              onChange={(event) =>
                setForm({ ...form, isActive: event.target.checked })
              }
            />{" "}
            Active branch
          </label>
        </div>
      </CrudSheet>
      <CrudSheet
        open={organizationOpen}
        onOpenChange={setOrganizationOpen}
        title="Create company and owner"
        description="Create the organization, its first branch, and the owner login in one step."
        onSubmit={() => void createOrganization()}
        submitting={organizationSaving}
        submitLabel="Create company and owner"
      >
        <div className="grid gap-4">
          {(
            [
              ["name", "Company name"],
              ["slug", "Company slug"],
              ["primaryBranchName", "First branch name"],
              ["primaryBranchCode", "First branch code"],
              ["legalName", "Legal company name"],
              ["taxId", "Tax ID"],
              ["address", "First branch address"],
              ["city", "First branch city"],
              ["phone", "First branch phone"],
            ] as const
          ).map(([key, label]) => (
            <div className="grid gap-2" key={key}>
              <Label htmlFor={`organization-${key}`}>{label}</Label>
              <Input
                id={`organization-${key}`}
                value={organizationForm[key] ?? ""}
                onChange={(event) =>
                  setOrganizationForm({
                    ...organizationForm,
                    [key]: event.target.value,
                  })
                }
              />
            </div>
          ))}
          <OpeningHoursEditor
            value={organizationForm.openingHoursJson}
            onChange={(openingHoursJson) =>
              setOrganizationForm({ ...organizationForm, openingHoursJson })
            }
          />
          <div className="border-t pt-4">
            <p className="font-medium">Company owner login</p>
            <p className="mt-1 text-sm text-muted-foreground">
              The owner receives the company-admin role and can change this password after login.
            </p>
          </div>
          {(
            [
              ["ownerFullName", "Owner full name", "text"],
              ["ownerUsername", "Owner username", "text"],
              ["ownerPassword", "Initial password", "password"],
              ["ownerEmail", "Owner email", "email"],
              ["ownerPhone", "Owner phone", "tel"],
            ] as const
          ).map(([key, label, type]) => (
            <div className="grid gap-2" key={key}>
              <Label htmlFor={`organization-${key}`}>{label}</Label>
              <Input
                id={`organization-${key}`}
                type={type}
                value={organizationForm[key] ?? ""}
                onChange={(event) =>
                  setOrganizationForm({
                    ...organizationForm,
                    [key]: event.target.value,
                  })
                }
              />
            </div>
          ))}
          <p className="text-xs text-muted-foreground">
            The slug is used in public ordering URLs and may contain only
            letters, numbers, and hyphens.
          </p>
        </div>
      </CrudSheet>
    </>
  );
}
