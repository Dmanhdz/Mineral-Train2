import type { Config } from "@netlify/functions";
import { jsonResponse, optionsResponse } from "./_lib/http.mts";
import { getNetlifyOrderStore, getOrder, updateOrderStatus, type OrderStatus } from "./_lib/orderStore.mts";
import { getPayOSPaymentStatus, readPayOSCredentials } from "./_lib/payos.mts";

function mapPayOSStatus(raw: string | undefined): OrderStatus {
  switch ((raw ?? "").toUpperCase()) {
    case "PAID":
      return "PAID";
    case "CANCELLED":
      return "CANCELLED";
    case "EXPIRED":
      return "EXPIRED";
    default:
      return "PENDING";
  }
}

export default async (req: Request) => {
  if (req.method === "OPTIONS") return optionsResponse();

  const url = new URL(req.url);
  const orderCode = url.searchParams.get("orderCode")?.trim();
  if (!orderCode) {
    return jsonResponse({ ok: false, error: "Missing orderCode." }, 400);
  }

  const store = getNetlifyOrderStore();
  let order = await getOrder(store, orderCode);
  if (!order) {
    return jsonResponse({ ok: false, error: "Order not found." }, 404);
  }

  if (order.status === "PENDING") {
    const creds = readPayOSCredentials();
    if (creds) {
      try {
        const payosRes = await getPayOSPaymentStatus(orderCode, creds);
        if (payosRes.code === "00" && payosRes.data) {
          const nextStatus = mapPayOSStatus(payosRes.data.status);
          if (nextStatus !== order.status) {
            order = (await updateOrderStatus(store, orderCode, nextStatus)) ?? order;
          }
        }
      } catch (err) {
        console.warn("PayOS status poll warning:", err);
      }
    }
  }

  return jsonResponse({
    ok: true,
    orderCode: order.orderCode,
    productId: order.productId,
    amount: order.amount,
    status: order.status,
    fulfilled: order.fulfilled,
  });
};

export const config: Config = {
  path: "/api/payments/status",
  method: ["GET", "OPTIONS"],
};

