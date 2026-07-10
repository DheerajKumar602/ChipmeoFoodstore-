import type { NextConfig } from "next";

const backendUrl = (process.env.API_PROXY_URL || "http://localhost:5142/v2").replace(/\/+$/, "");
const backendOrigin = backendUrl.replace(/\/v2$/, "");

const nextConfig: NextConfig = {
  output: "standalone",
  async rewrites() {
    return [
      {
        source: "/api/proxy/hubs/:path*",
        destination: `${backendOrigin}/hubs/:path*`,
      },
      {
        source: "/api/proxy/:path*",
        destination: `${backendUrl}/api/:path*`,
      },
    ];
  },
};

export default nextConfig;
