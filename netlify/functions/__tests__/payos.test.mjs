import test from "node:test";
import assert from "node:assert/strict";
import {
  computePayOSDataSignature,
  signCreatePayment,
  verifyWebhookSignature,
} from "../_lib/payos.mts";
import {
  buildShortDescription,
  findServerProduct,
  getAllServerProducts,
  resolveProductAmount,
} from "../_lib/catalog.mts";
import {
  claimOrderOnce,
  createMemoryOrderStore,
  listUnclaimedPaidOrders,
  saveNewOrder,
  updateOrderStatus,
} from "../_lib/orderStore.mts";

const TEST_KEY = "test_checksum_key_123456";

test("signCreatePayment produces deterministic HMAC-SHA256 hex", () => {
  const sig1 = signCreatePayment(
    {
      orderCode: 123456789,
      amount: 59000,
      description: "MT COINS1000 456789",
      returnUrl: "https://example.com/payment-return?status=PAID",
      cancelUrl: "https://example.com/payment-return?status=CANCELLED",
    },
    TEST_KEY
  );
  const sig2 = signCreatePayment(
    {
      orderCode: 123456789,
      amount: 59000,
      description: "MT COINS1000 456789",
      returnUrl: "https://example.com/payment-return?status=PAID",
      cancelUrl: "https://example.com/payment-return?status=CANCELLED",
    },
    TEST_KEY
  );

  assert.equal(sig1.length, 64);
  assert.equal(sig1, sig2);
});

test("verifyWebhookSignature validates genuine payload and rejects tampering", () => {
  const data = {
    orderCode: 987654321,
    amount: 149000,
    description: "MT STARTER 654321",
    accountNumber: "12345678",
    reference: "TF23042",
    transactionDateTime: "2026-12-04 08:30:00",
    virtualAccountName: null,
    currency: "VND",
  };

  const validSig = computePayOSDataSignature(data, TEST_KEY);
  assert.equal(verifyWebhookSignature(data, validSig, TEST_KEY), true);
  assert.equal(
    verifyWebhookSignature({ ...data, amount: 1000 }, validSig, TEST_KEY),
    false
  );
  assert.equal(verifyWebhookSignature(data, "invalid_sig", TEST_KEY), false);
});

test("server catalog matches all 13 products and supports demo pricing", () => {
  assert.equal(getAllServerProducts().length, 13);

  const starter = findServerProduct("starter_pack");
  assert.ok(starter);
  assert.equal(resolveProductAmount(starter, false), 149000);
  assert.equal(resolveProductAmount(starter, true), 2000);
  assert.equal(findServerProduct("missing_id"), null);

  const desc = buildShortDescription(1733290123456, "coins_100000");
  assert.ok(desc.length <= 25);
});

test("orderStore enforces atomic one-time claim and lists unclaimed paid orders", async () => {
  const store = createMemoryOrderStore();
  await saveNewOrder(store, {
    orderCode: 111222333,
    playerId: "player-abc",
    productId: "coins_1000",
    amount: 59000,
    description: "MT COINS1000 222333",
    status: "PENDING",
    fulfilled: false,
    fulfilledAt: null,
    checkoutUrl: "https://pay.payos.vn/web/abc",
    qrCode: "000201",
    paymentLinkId: "link-1",
    accountName: "TEST",
    accountNumber: "00112233",
    bin: "970422",
    createdAt: "2026-12-04T00:00:00Z",
    updatedAt: "2026-12-04T00:00:00Z",
  });

  // Cannot claim before PAID
  const beforePaid = await claimOrderOnce(store, 111222333, "player-abc");
  assert.equal(beforePaid.ok, false);
  assert.equal(beforePaid.notPaid, true);

  // Mark PAID
  await updateOrderStatus(store, 111222333, "PAID");
  const pendingList = await listUnclaimedPaidOrders(store, "player-abc");
  assert.equal(pendingList.length, 1);

  // Wrong player rejected
  const wrongPlayer = await claimOrderOnce(store, 111222333, "other-player");
  assert.equal(wrongPlayer.ok, false);
  assert.equal(wrongPlayer.playerMismatch, true);

  // First claim succeeds once
  const firstClaim = await claimOrderOnce(store, 111222333, "player-abc");
  assert.equal(firstClaim.ok, true);
  assert.equal(firstClaim.alreadyClaimed, false);

  // Second claim is idempotent and does NOT double-grant
  const secondClaim = await claimOrderOnce(store, 111222333, "player-abc");
  assert.equal(secondClaim.ok, true);
  assert.equal(secondClaim.alreadyClaimed, true);

  // Unclaimed list is now empty
  const afterClaimList = await listUnclaimedPaidOrders(store, "player-abc");
  assert.equal(afterClaimList.length, 0);
});

