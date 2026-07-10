import { apiClient } from "@/lib/api-client";
import type { PublicOrderingSettings, PublicOrderingToken } from "@/lib/types";
import { authHeaders, type ApiResponse } from "./utils";

export const publicOrderingService = {
  async getSettings(): Promise<PublicOrderingSettings> {
    const response = await apiClient<ApiResponse<PublicOrderingSettings>>(
      "/admin/public-ordering/settings",
      authHeaders(),
    );
    return response.data;
  },
  async updateSettings(
    settings: Omit<PublicOrderingSettings, "branchId" | "kioskConfigured">,
  ): Promise<PublicOrderingSettings> {
    const response = await apiClient<ApiResponse<PublicOrderingSettings>>(
      "/admin/public-ordering/settings",
      {
        method: "PUT",
        body: JSON.stringify(settings),
        ...authHeaders(),
      },
    );
    return response.data;
  },
  async rotateKioskToken(): Promise<PublicOrderingToken> {
    const response = await apiClient<ApiResponse<PublicOrderingToken>>(
      "/admin/public-ordering/kiosk-token",
      {
        method: "POST",
        ...authHeaders(),
      },
    );
    return response.data;
  },
  async rotateSourceToken(sourceId: string): Promise<PublicOrderingToken> {
    const response = await apiClient<ApiResponse<PublicOrderingToken>>(
      `/admin/public-ordering/sources/${sourceId}/token`,
      {
        method: "POST",
        ...authHeaders(),
      },
    );
    return response.data;
  },
};
