import { getStore } from "@netlify/blobs";

export type OrderStatus = "PENDING" | "PAID" | "CANCELLED" | "EXPIRED";

export interface StoredOrder {
  orderCode: number;
  playerId: string;
  productId: string;
  amount: number;
  description: string;
  status: OrderStatus;
  fulfilled: boolean;
  fulfilledAt: string | null;
  checkoutUrl: string;
  qrCode: string;
  paymentLinkId: string;
  accountName: string;
  accountNumber: string;
  bin: string;
  createdAt: string;
  updatedAt: string;
}

export interface BlobStoreAdapter {
  getJSON<T>(key: string): Promise<T | null>;
  getWithETag<T>(key: string): Promise<{ data: T; etag: string } | null>;
  setJSON(key: string, value: unknown): Promise<void>;
}

export function getNetlifyOrderStore(): BlobStoreAdapter {
  const store = getStore({ name: "payment-orders", consistency: "strong" });
  return {
    async getJSON<T>(key: string): Promise<T | null> {
      const val = await store.get(key, { type: "json", consistency: "strong" });
      return (val as T | null) ?? null;
    },
    async getWithETag<T>(key: string): Promise<{ data: T; etag: string } | null> {
      const entry = await store.getWithMetadata(key, { type: "json", consistency: "strong" });
      if (!entry || entry.data === null || entry.data === undefined) return null;
      return { data: entry.data as T, etag: entry.etag ?? "" };
    },
    async setJSON(key: string, value: unknown): Promise<void> {
      await store.setJSON(key, value);
    },
  };
}

export function createMemoryOrderStore(): BlobStoreAdapter {
  const map = new Map<string, { json: string; etag: number }>();
  return {
    async getJSON<T>(key: string): Promise<T | null> {
      const item = map.get(key);
      return item ? (JSON.parse(item.json) as T) : null;
    },
    async getWithETag<T>(key: string): Promise<{ data: T; etag: string } | null> {
      const item = map.get(key);
      if (!item) return null;
      return { data: JSON.parse(item.json) as T, etag: String(item.etag) };
    },
    async setJSON(key: string, value: unknown): Promise<void> {
      const existing = map.get(key);
      const nextEtag = existing ? existing.etag + 1 : 1;
      map.set(key, { json: JSON.stringify(value), etag: nextEtag });
    },
  };
}

function orderKey(orderCode: number | string): string {
  return `orders/${orderCode}`;
}

function playerIndexKey(playerId: string): string {
  return `players/${playerId}`;
}

export async function saveNewOrder(store: BlobStoreAdapter, order: StoredOrder): Promise<void> {
  await store.setJSON(orderKey(order.orderCode), order);
  if (order.playerId) {
    const idxKey = playerIndexKey(order.playerId);
    const existing = (await store.getJSON<number[]>(idxKey)) ?? [];
    if (!existing.includes(order.orderCode)) {
      const next = [order.orderCode, ...existing].slice(0, 50);
      await store.setJSON(idxKey, next);
    }
  }
}

export async function getOrder(store: BlobStoreAdapter, orderCode: number | string): Promise<StoredOrder | null> {
  return store.getJSON<StoredOrder>(orderKey(orderCode));
}

export async function updateOrderStatus(
  store: BlobStoreAdapter,
  orderCode: number | string,
  status: OrderStatus
): Promise<StoredOrder | null> {
  const existing = await getOrder(store, orderCode);
  if (!existing) return null;
  if (existing.status === status) return existing;
  // Never downgrade a PAID order back to PENDING/CANCELLED
  if (existing.status === "PAID" && status !== "PAID") return existing;

  const updated: StoredOrder = {
    ...existing,
    status,
    updatedAt: new Date().toISOString(),
  };
  await store.setJSON(orderKey(orderCode), updated);
  return updated;
}

export interface ClaimResult {
  ok: boolean;
  alreadyClaimed: boolean;
  notPaid?: boolean;
  notFound?: boolean;
  playerMismatch?: boolean;
  order: StoredOrder | null;
}

export async function claimOrderOnce(
  store: BlobStoreAdapter,
  orderCode: number | string,
  playerId: string
): Promise<ClaimResult> {
  const entry = await store.getWithETag<StoredOrder>(orderKey(orderCode));
  if (!entry) {
    return { ok: false, alreadyClaimed: false, notFound: true, order: null };
  }
  const order = entry.data;
  if (order.playerId && playerId && order.playerId !== playerId) {
    return { ok: false, alreadyClaimed: false, playerMismatch: true, order: null };
  }
  if (order.status !== "PAID") {
    return { ok: false, alreadyClaimed: false, notPaid: true, order };
  }
  if (order.fulfilled) {
    return { ok: true, alreadyClaimed: true, order };
  }

  const now = new Date().toISOString();
  const claimed: StoredOrder = {
    ...order,
    fulfilled: true,
    fulfilledAt: now,
    updatedAt: now,
  };
  await store.setJSON(orderKey(orderCode), claimed);
  return { ok: true, alreadyClaimed: false, order: claimed };
}

export async function listUnclaimedPaidOrders(store: BlobStoreAdapter, playerId: string): Promise<StoredOrder[]> {
  if (!playerId) return [];
  const codes = (await store.getJSON<number[]>(playerIndexKey(playerId))) ?? [];
  const results: StoredOrder[] = [];
  for (const code of codes) {
    const order = await getOrder(store, code);
    if (order && order.playerId === playerId && order.status === "PAID" && !order.fulfilled) {
      results.push(order);
    }
  }
  return results;
}
