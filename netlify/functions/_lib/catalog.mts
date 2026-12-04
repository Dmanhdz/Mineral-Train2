export interface ServerProduct {
  productId: string;
  title: string;
  amountVnd: number;
  demoAmountVnd: number;
  oneTimeOnly: boolean;
}

const CATALOG: readonly ServerProduct[] = [
  { productId: "fresh_pick", title: "Fresh Pick", amountVnd: 149000, demoAmountVnd: 2000, oneTimeOnly: false },
  { productId: "starter_pack", title: "Starter Pack", amountVnd: 149000, demoAmountVnd: 2000, oneTimeOnly: true },
  { productId: "small_pack", title: "Small Pack", amountVnd: 199000, demoAmountVnd: 3000, oneTimeOnly: false },
  { productId: "medium_pack", title: "Medium Pack", amountVnd: 399000, demoAmountVnd: 5000, oneTimeOnly: false },
  { productId: "large_pack", title: "Large Pack", amountVnd: 799000, demoAmountVnd: 7000, oneTimeOnly: false },
  { productId: "xl_pack", title: "XL Pack", amountVnd: 1499000, demoAmountVnd: 8000, oneTimeOnly: false },
  { productId: "xxl_pack", title: "XXL Pack", amountVnd: 2999000, demoAmountVnd: 10000, oneTimeOnly: false },
  { productId: "coins_1000", title: "1000 Coins", amountVnd: 59000, demoAmountVnd: 2000, oneTimeOnly: false },
  { productId: "coins_5000", title: "5000 Coins", amountVnd: 249000, demoAmountVnd: 3000, oneTimeOnly: false },
  { productId: "coins_10000", title: "10000 Coins", amountVnd: 499000, demoAmountVnd: 5000, oneTimeOnly: false },
  { productId: "coins_25000", title: "25000 Coins", amountVnd: 999000, demoAmountVnd: 7000, oneTimeOnly: false },
  { productId: "coins_50000", title: "50000 Coins", amountVnd: 1799000, demoAmountVnd: 8000, oneTimeOnly: false },
  { productId: "coins_100000", title: "100000 Coins", amountVnd: 2999000, demoAmountVnd: 10000, oneTimeOnly: false },
];

export function findServerProduct(productId: string | undefined | null): ServerProduct | null {
  if (!productId) return null;
  return CATALOG.find((item) => item.productId === productId) ?? null;
}

export function resolveProductAmount(product: ServerProduct, demoPriceMode: boolean): number {
  return demoPriceMode ? product.demoAmountVnd : product.amountVnd;
}

export function buildShortDescription(orderCode: number, productId: string): string {
  // PayOS / VietQR bank transfer descriptions are safest <= 25 ASCII chars
  const suffix = String(orderCode).slice(-6);
  const tag = productId.replace(/[^a-zA-Z0-9]/g, "").toUpperCase().slice(0, 10);
  return `MT ${tag} ${suffix}`.slice(0, 25);
}

export function getAllServerProducts(): readonly ServerProduct[] {
  return CATALOG;
}

