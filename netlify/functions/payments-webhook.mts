import type { Config } from "@netlify/functions";
import { jsonResponse } from "./_lib/http.mts";
import { getNetlifyOrderStore, updateOrderStatus } from "./_lib/orderStore.mts";
import { readPayOSCredentials, verifyWebhookSignature } from "./_lib/payos.mts";

interface PayOSWebhookBody {
  code?: string;
  desc?: string;
  success?: boolean;
  data?: Record<string, unknown>;
  signature?: string;
}

export default async (req: Request) => {
  if (req.method === "GET") {
    return jsonResponse({ ok: true, message: "PayOS webhook endpoint ready." });
  }

  let payload: PayOSWebhookBody = {};
  try {
    payload = (await req.json()) as PayOSWebhookBody;
  } catch {
    return jsonResponse({ ok: false, error: "Invalid JSON payload." }, 400);
  }

  // PayOS sends a test ping when configuring the webhook URL in dashboard
  const rawOrderCode = payload.data?.orderCode;
  if (rawOrderCode === 123 || payload.data?.paymentLinkId === "124c33293c934a85be5b7f8761a27a07") {
    return jsonResponse({ ok: true, ping: true });
  }

  const creds = readPayOSCredentials();
  if (!creds) {
    return jsonResponse({ ok: false, error: "PayOS credentials missing." }, 500);
  }

  if (!verifyWebhookSignature(payload.data, payload.signature, creds.checksumKey)) {
    return jsonResponse({ ok: false, error: "Invalid webhook signature." }, 401);
  }

  const orderCode = Number(rawOrderCode);
  if (!Number.isFinite(orderCode) || orderCode <= 0) {
    return jsonResponse({ ok: true, ignored: true });
  }

  const paid = payload.code === "00" && payload.success !== false;
  if (paid) {
    const store = getNetlifyOrderStore();
    await updateOrderStatus(store, orderCode, "PAID");
  }

  return jsonResponse({ ok: true, orderCode, status: paid ? "PAID" : "IGNORED" });
};

export const config: Config = {
  path: "/api/payments/webhook",
  method: ["POST", "GET"],
};

