import type { Config, Context } from "@netlify/functions";
import { buildShortDescription, findServerProduct, resolveProductAmount } from "./_lib/catalog.mts";
import { jsonResponse, optionsResponse } from "./_lib/http.mts";
import { getNetlifyOrderStore, saveNewOrder, type StoredOrder } from "./_lib/orderStore.mts";
import { createPayOSPaymentLink, isDemoPriceModeEnabled, readPayOSCredentials } from "./_lib/payos.mts";

function generateOrderCode(): number {
  const sec = Math.floor(Date.now() / 1000);
  const rand = Math.floor(100 + Math.random() * 900);
  return Number(`${sec}${rand}`);
}

export default async (req: Request, context: Context) => {
  if (req.method === "OPTIONS") return optionsResponse();

  const creds = readPayOSCredentials();
  if (!creds) {
    return jsonResponse(
      { ok: false, error: "PayOS credentials (PAYOS_CLIENT_ID, PAYOS_API_KEY, PAYOS_CHECKSUM_KEY) are not configured." },
      500
    );
  }

  let body: { productId?: string; playerId?: string } = {};
  try {
    body = (await req.json()) as { productId?: string; playerId?: string };
  } catch {
    return jsonResponse({ ok: false, error: "Invalid JSON body." }, 400);
  }

  const product = findServerProduct(body.productId);
  if (!product) {
    return jsonResponse({ ok: false, error: "Unknown productId." }, 400);
  }

  const playerId = (body.playerId ?? "").trim();
  if (!playerId) {
    return jsonResponse({ ok: false, error: "Missing playerId." }, 400);
  }

  const demoPriceMode = isDemoPriceModeEnabled();
  const amount = resolveProductAmount(product, demoPriceMode);
  const orderCode = generateOrderCode();
  const description = buildShortDescription(orderCode, product.productId);

  const origin = new URL(req.url).origin || context.site?.url || "https://example.com";
  const returnUrl = `${origin}/payment-return?status=PAID&orderCode=${orderCode}`;
  const cancelUrl = `${origin}/payment-return?status=CANCELLED&orderCode=${orderCode}`;
  const expiredAt = Math.floor(Date.now() / 1000) + 15 * 60;

  try {
    const payosRes = await createPayOSPaymentLink(
      {
        orderCode,
        amount,
        description,
        returnUrl,
        cancelUrl,
        expiredAt,
        items: [{ name: product.title, quantity: 1, price: amount }],
      },
      creds
    );

    if (payosRes.code !== "00" || !payosRes.data) {
      return jsonResponse(
        { ok: false, error: payosRes.desc || `PayOS error (${payosRes.code})` },
        502
      );
    }

    const now = new Date().toISOString();
    const order: StoredOrder = {
      orderCode,
      playerId,
      productId: product.productId,
      amount,
      description,
      status: "PENDING",
      fulfilled: false,
      fulfilledAt: null,
      checkoutUrl: payosRes.data.checkoutUrl ?? "",
      qrCode: payosRes.data.qrCode ?? "",
      paymentLinkId: payosRes.data.paymentLinkId ?? "",
      accountName: payosRes.data.accountName ?? "",
      accountNumber: payosRes.data.accountNumber ?? "",
      bin: payosRes.data.bin ?? "",
      createdAt: now,
      updatedAt: now,
    };

    const store = getNetlifyOrderStore();
    await saveNewOrder(store, order);

    return jsonResponse({
      ok: true,
      orderCode: order.orderCode,
      productId: order.productId,
      amount: order.amount,
      demoPriceMode,
      description: order.description,
      checkoutUrl: order.checkoutUrl,
      qrCode: order.qrCode,
      accountName: order.accountName,
      accountNumber: order.accountNumber,
      bin: order.bin,
      status: order.status,
    });
  } catch (err) {
    console.error("payments-create failed:", err);
    return jsonResponse({ ok: false, error: "Failed to create PayOS payment link." }, 500);
  }
};

export const config: Config = {
  path: "/api/payments/create",
  method: ["POST", "OPTIONS"],
};

