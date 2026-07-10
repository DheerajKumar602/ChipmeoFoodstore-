"use client";

import * as React from "react";
import QRCode from "qrcode";
import { Copy, ExternalLink, QrCode, RefreshCw } from "lucide-react";
import { toast } from "sonner";
import {
  Breadcrumb,
  BreadcrumbItem,
  BreadcrumbList,
  BreadcrumbPage,
} from "@/components/ui/breadcrumb";
import { Button } from "@/components/ui/button";
import {
  Card,
  CardContent,
  CardDescription,
  CardHeader,
  CardTitle,
} from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Separator } from "@/components/ui/separator";
import { SidebarTrigger } from "@/components/ui/sidebar";
import { Switch } from "@/components/ui/switch";
import { publicOrderingService } from "@/lib/services/public-ordering-service";
import type { PublicOrderingSettings, PublicOrderingToken } from "@/lib/types";

export default function PublicOrderingPage() {
  const [settings, setSettings] = React.useState<PublicOrderingSettings | null>(
    null,
  );
  const [loading, setLoading] = React.useState(true);
  const [saving, setSaving] = React.useState(false);
  const [launch, setLaunch] = React.useState<PublicOrderingToken | null>(null);
  const [qrDataUrl, setQrDataUrl] = React.useState("");
  const storeOrigin =
    process.env.NEXT_PUBLIC_STORE_URL ?? "http://localhost:5173";
  const launchUrl = launch ? `${storeOrigin}${launch.relativeUrl}` : "";

  React.useEffect(() => {
    publicOrderingService
      .getSettings()
      .then(setSettings)
      .catch((error) => toast.error(error.message))
      .finally(() => setLoading(false));
  }, []);

  React.useEffect(() => {
    if (!launchUrl) {
      setQrDataUrl("");
      return;
    }
    QRCode.toDataURL(launchUrl, {
      width: 320,
      margin: 2,
      color: { dark: "#173f2d", light: "#ffffff" },
    }).then(setQrDataUrl);
  }, [launchUrl]);

  const save = async () => {
    if (!settings) return;
    setSaving(true);
    try {
      setSettings(
        await publicOrderingService.updateSettings({
          enabled: settings.enabled,
          digitalPaymentEnabled: settings.digitalPaymentEnabled,
          counterPaymentEnabled: settings.counterPaymentEnabled,
          expiryMinutes: settings.expiryMinutes,
        }),
      );
      toast.success("Public ordering settings saved");
    } catch (error) {
      toast.error((error as Error).message);
    } finally {
      setSaving(false);
    }
  };

  const rotate = async () => {
    if (
      !confirm(
        "Generate a new kiosk link? Any previous kiosk link will stop working.",
      )
    )
      return;
    try {
      const token = await publicOrderingService.rotateKioskToken();
      setLaunch(token);
      setSettings((current) =>
        current ? { ...current, kioskConfigured: true } : current,
      );
      toast.success("New kiosk link generated");
    } catch (error) {
      toast.error((error as Error).message);
    }
  };

  const copy = async () => {
    await navigator.clipboard.writeText(launchUrl);
    toast.success("Kiosk link copied");
  };

  return (
    <>
      <header className="flex h-16 shrink-0 items-center gap-2">
        <div className="flex items-center gap-2 px-4">
          <SidebarTrigger className="-ml-1" />
          <Separator orientation="vertical" className="mr-2 h-4" />
          <Breadcrumb>
            <BreadcrumbList>
              <BreadcrumbItem>
                <BreadcrumbPage>Public Ordering</BreadcrumbPage>
              </BreadcrumbItem>
            </BreadcrumbList>
          </Breadcrumb>
        </div>
      </header>
      <div className="grid flex-1 gap-5 p-4 pt-0 lg:grid-cols-[1fr_380px]">
        <Card>
          <CardHeader>
            <CardTitle>Customer self-ordering</CardTitle>
            <CardDescription>
              Control how customers order from kiosks and table QR codes at the
              selected branch.
            </CardDescription>
          </CardHeader>
          <CardContent className="space-y-6">
            {loading || !settings ? (
              <p className="text-sm text-muted-foreground">
                Loading branch settings…
              </p>
            ) : (
              <>
                <SettingRow
                  title="Enable customer ordering"
                  description="Allows valid kiosk and table links to load this branch menu."
                >
                  <Switch
                    checked={settings.enabled}
                    onCheckedChange={(enabled) =>
                      setSettings({ ...settings, enabled })
                    }
                  />
                </SettingRow>
                <Separator />
                <SettingRow
                  title="Digital payment"
                  description="Customers can confirm payment from their phone before kitchen release."
                >
                  <Switch
                    checked={settings.digitalPaymentEnabled}
                    onCheckedChange={(digitalPaymentEnabled) =>
                      setSettings({ ...settings, digitalPaymentEnabled })
                    }
                  />
                </SettingRow>
                <SettingRow
                  title="Pay at counter"
                  description="Creates a pending order that reaches the kitchen after staff confirms payment."
                >
                  <Switch
                    checked={settings.counterPaymentEnabled}
                    onCheckedChange={(counterPaymentEnabled) =>
                      setSettings({ ...settings, counterPaymentEnabled })
                    }
                  />
                </SettingRow>
                <div className="max-w-xs space-y-2">
                  <Label htmlFor="expiry">Unpaid order expiry</Label>
                  <div className="flex items-center gap-2">
                    <Input
                      id="expiry"
                      type="number"
                      min={5}
                      max={60}
                      value={settings.expiryMinutes}
                      onChange={(event) =>
                        setSettings({
                          ...settings,
                          expiryMinutes: Number(event.target.value),
                        })
                      }
                    />
                    <span className="text-sm text-muted-foreground">
                      minutes
                    </span>
                  </div>
                </div>
                <Button onClick={save} disabled={saving}>
                  {saving ? "Saving…" : "Save settings"}
                </Button>
              </>
            )}
          </CardContent>
        </Card>
        <Card>
          <CardHeader>
            <div className="flex size-11 items-center justify-center rounded-xl bg-primary/10">
              <QrCode className="size-5 text-primary" />
            </div>
            <CardTitle>Kiosk launch</CardTitle>
            <CardDescription>
              The raw token is shown only when generated. Store it on the kiosk
              before leaving this page.
            </CardDescription>
          </CardHeader>
          <CardContent className="space-y-4">
            <Button variant="outline" className="w-full gap-2" onClick={rotate}>
              <RefreshCw className="size-4" />
              {settings?.kioskConfigured
                ? "Rotate kiosk link"
                : "Generate kiosk link"}
            </Button>
            {launch && (
              <div className="space-y-4 rounded-xl border p-4">
                {qrDataUrl && (
                  <img
                    src={qrDataUrl}
                    alt="Kiosk ordering QR code"
                    className="mx-auto size-56"
                  />
                )}
                <div className="flex gap-2">
                  <Input readOnly value={launchUrl} className="text-xs" />
                  <Button size="icon" variant="outline" onClick={copy}>
                    <Copy className="size-4" />
                  </Button>
                  <Button
                    size="icon"
                    variant="outline"
                    onClick={() =>
                      window.open(launchUrl, "_blank", "noopener,noreferrer")
                    }
                  >
                    <ExternalLink className="size-4" />
                  </Button>
                </div>
                <Button className="w-full" onClick={() => window.print()}>
                  Print launch QR
                </Button>
              </div>
            )}
          </CardContent>
        </Card>
      </div>
    </>
  );
}

function SettingRow({
  title,
  description,
  children,
}: {
  title: string;
  description: string;
  children: React.ReactNode;
}) {
  return (
    <div className="flex items-center justify-between gap-5">
      <div>
        <p className="font-medium">{title}</p>
        <p className="text-sm text-muted-foreground">{description}</p>
      </div>
      {children}
    </div>
  );
}
