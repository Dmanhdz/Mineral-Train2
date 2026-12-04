import type { Config } from "@netlify/functions";
import { jsonResponse, optionsResponse } from "./_lib/http.mts";
import { getNetlifyOrderStore, getOrder, updateOrderStatus } from "./_lib/orderStore.mts";
import { cancelPayOSPaymentLink, readPayOSCredentials } from "./_lib/payos.mts";

export default async (req: Request) => {
  if (req.method === "OPTIONS") return optionsResponse();

  let body: { orderCode?: number | string; reason?: string } = {};
  try {
    body = (await req.json()) as { orderCode?: number | string; reason?: string };
  } catch {
    return jsonResponse({ ok: false, error: "Invalid JSON body." }, 400);
  }

  const orderCode = body.orderCode;
  if (!orderCode) {
    return jsonResponse({ ok: false, error: "Missing orderCode." }, 400);
  }

  const store = getNetlifyOrderStore();
  const existing = await getOrder(store, orderCode);
  if (!existing) {
    return jsonResponse({ ok: false, error: "Order not found." }, 404);
  }

  if (existing.status === "PAID") {
    return jsonResponse({ ok: true, orderCode: existing.orderCode, status: "PAID" });
  }

  const creds = readPayOSCredentials();
  if (creds) {
    try {
      await cancelPayOSPaymentLink(orderCode, body.reason || "Cancelled by player", creds);
    } catch (err) {
      console.warn("PayOS cancel warning:", err);
    }
  }

  const updated = await updateOrderStatus(store, orderCode, "CANCELLED");
  return jsonResponse({
    ok: true,
    orderCode: updated?.orderCode ?? existing.orderCode,
    status: updated?.status ?? "CANCELLED",
  });
};

export const config: Config = {
  path: "/api/payments/cancel",
  method: ["POST", "OPTIONS"],
};

