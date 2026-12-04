import crypto from "node:crypto";

const PAYOS_BASE_URL = "https://api-merchant.payos.vn";

export interface PayOSCredentials {
  clientId: string;
  apiKey: string;
  checksumKey: string;
}

export interface CreatePaymentInput {
  orderCode: number;
  amount: number;
  description: string;
  returnUrl: string;
  cancelUrl: string;
  items?: Array<{ name: string; quantity: number; price: number }>;
  expiredAt?: number;
}

export interface PayOSLinkData {
  bin?: string;
  accountNumber?: string;
  accountName?: string;
  amount: number;
  description: string;
  orderCode: number;
  currency?: string;
  paymentLinkId: string;
  status: string;
  checkoutUrl: string;
  qrCode: string;
}

export interface PayOSApiResponse<T> {
  code: string;
  desc: string;
  data: T | null;
  signature?: string;
}

export function readPayOSCredentials(): PayOSCredentials | null {
  const clientId = getEnv("PAYOS_CLIENT_ID");
  const apiKey = getEnv("PAYOS_API_KEY");
  const checksumKey = getEnv("PAYOS_CHECKSUM_KEY");
  if (!clientId || !apiKey || !checksumKey) return null;
  return { clientId, apiKey, checksumKey };
}

export function isDemoPriceModeEnabled(): boolean {
  return getEnv("PAYOS_DEMO_PRICE_MODE").toLowerCase() === "true";
}

function getEnv(name: string): string {
  const netlifyGlobal = (globalThis as { Netlify?: { env?: { get?: (k: string) => string | undefined } } }).Netlify;
  const fromNetlify = netlifyGlobal?.env?.get?.(name);
  if (typeof fromNetlify === "string" && fromNetlify.trim().length > 0) {
    return fromNetlify.trim();
  }
  const fromNode = process.env[name];
  return typeof fromNode === "string" ? fromNode.trim() : "";
}

export function signCreatePayment(
  input: Pick<CreatePaymentInput, "amount" | "cancelUrl" | "description" | "orderCode" | "returnUrl">,
  checksumKey: string
): string {
  const canonical =
    `amount=${input.amount}` +
    `&cancelUrl=${input.cancelUrl}` +
    `&description=${input.description}` +
    `&orderCode=${input.orderCode}` +
    `&returnUrl=${input.returnUrl}`;
  return crypto.createHmac("sha256", checksumKey).update(canonical).digest("hex");
}

function sortObjDataByKey(object: Record<string, unknown>): Record<string, unknown> {
  const ordered: Record<string, unknown> = {};
  for (const key of Object.keys(object).sort()) {
    ordered[key] = object[key];
  }
  return ordered;
}

function convertObjToQueryStr(object: Record<string, unknown>): string {
  return Object.keys(object)
    .filter((key) => object[key] !== undefined)
    .map((key) => {
      let value = object[key];
      if (value && Array.isArray(value)) {
        value = JSON.stringify(
          value.map((val) =>
            val && typeof val === "object" && !Array.isArray(val)
              ? sortObjDataByKey(val as Record<string, unknown>)
              : val
          )
        );
      } else if (value && typeof value === "object") {
        value = JSON.stringify(sortObjDataByKey(value as Record<string, unknown>));
      }
      if ([null, undefined, "undefined", "null"].includes(value as string | null | undefined)) {
        value = "";
      }
      return `${key}=${value}`;
    })
    .join("&");
}

export function computePayOSDataSignature(
  data: Record<string, unknown>,
  checksumKey: string
): string {
  const sortedData = sortObjDataByKey(data);
  const queryStr = convertObjToQueryStr(sortedData);
  return crypto.createHmac("sha256", checksumKey).update(queryStr).digest("hex");
}

export function verifyWebhookSignature(
  data: Record<string, unknown> | null | undefined,
  receivedSignature: string | null | undefined,
  checksumKey: string
): boolean {
  if (!data || !receivedSignature || !checksumKey) return false;
  const expected = computePayOSDataSignature(data, checksumKey);
  const a = Buffer.from(expected.toLowerCase(), "utf8");
  const b = Buffer.from(receivedSignature.trim().toLowerCase(), "utf8");
  if (a.length !== b.length) return false;
  return crypto.timingSafeEqual(a, b);
}

export async function createPayOSPaymentLink(
  input: CreatePaymentInput,
  creds: PayOSCredentials
): Promise<PayOSApiResponse<PayOSLinkData>> {
  const signature = signCreatePayment(input, creds.checksumKey);
  const res = await fetch(`${PAYOS_BASE_URL}/v2/payment-requests`, {
    method: "POST",
    headers: {
      "Content-Type": "application/json",
      "x-client-id": creds.clientId,
      "x-api-key": creds.apiKey,
    },
    body: JSON.stringify({
      ...input,
      signature,
    }),
  });
  return (await res.json()) as PayOSApiResponse<PayOSLinkData>;
}

export async function getPayOSPaymentStatus(
  orderCode: number | string,
  creds: PayOSCredentials
): Promise<PayOSApiResponse<PayOSLinkData>> {
  const res = await fetch(`${PAYOS_BASE_URL}/v2/payment-requests/${encodeURIComponent(String(orderCode))}`, {
    method: "GET",
    headers: {
      "x-client-id": creds.clientId,
      "x-api-key": creds.apiKey,
    },
  });
  return (await res.json()) as PayOSApiResponse<PayOSLinkData>;
}

export async function cancelPayOSPaymentLink(
  orderCode: number | string,
  cancellationReason: string,
  creds: PayOSCredentials
): Promise<PayOSApiResponse<PayOSLinkData>> {
  const res = await fetch(`${PAYOS_BASE_URL}/v2/payment-requests/${encodeURIComponent(String(orderCode))}/cancel`, {
    method: "POST",
    headers: {
      "Content-Type": "application/json",
      "x-client-id": creds.clientId,
      "x-api-key": creds.apiKey,
    },
    body: JSON.stringify({ cancellationReason }),
  });
  return (await res.json()) as PayOSApiResponse<PayOSLinkData>;
}

