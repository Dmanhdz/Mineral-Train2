import type { Config } from "@netlify/functions";
import { jsonResponse, optionsResponse } from "./_lib/http.mts";
import { claimOrderOnce, getNetlifyOrderStore, listUnclaimedPaidOrders } from "./_lib/orderStore.mts";

export default async (req: Request) => {
  if (req.method === "OPTIONS") return optionsResponse();

  const store = getNetlifyOrderStore();

  if (req.method === "GET") {
    const url = new URL(req.url);
    const playerId = url.searchParams.get("playerId")?.trim() ?? "";
    if (!playerId) {
      return jsonResponse({ ok: false, error: "Missing playerId." }, 400);
    }
    const orders = await listUnclaimedPaidOrders(store, playerId);
    return jsonResponse({
      ok: true,
      orders: orders.map((o) => ({
        orderCode: o.orderCode,
        productId: o.productId,
        amount: o.amount,
        status: o.status,
      })),
    });
  }

  let body: { orderCode?: number | string; playerId?: string } = {};
  try {
    body = (await req.json()) as { orderCode?: number | string; playerId?: string };
  } catch {
    return jsonResponse({ ok: false, error: "Invalid JSON body." }, 400);
  }

  const orderCode = body.orderCode;
  const playerId = (body.playerId ?? "").trim();
  if (!orderCode || !playerId) {
    return jsonResponse({ ok: false, error: "Missing orderCode or playerId." }, 400);
  }

  const result = await claimOrderOnce(store, orderCode, playerId);
  if (result.notFound) {
    return jsonResponse({ ok: false, error: "Order not found." }, 404);
  }
  if (result.playerMismatch) {
    return jsonResponse({ ok: false, error: "Order belongs to another player." }, 403);
  }
  if (result.notPaid) {
    return jsonResponse({ ok: false, error: "Order is not paid yet.", status: result.order?.status ?? "PENDING" }, 409);
  }

  return jsonResponse({
    ok: result.ok,
    alreadyClaimed: result.alreadyClaimed,
    orderCode: result.order?.orderCode ?? Number(orderCode),
    productId: result.order?.productId ?? "",
  });
};

export const config: Config = {
  path: "/api/payments/claim",
  method: ["POST", "GET", "OPTIONS"],
};

