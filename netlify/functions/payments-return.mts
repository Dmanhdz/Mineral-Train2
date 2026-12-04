import type { Config } from "@netlify/functions";
import { htmlResponse } from "./_lib/http.mts";

export default async (req: Request) => {
  const url = new URL(req.url);
  const status = (url.searchParams.get("status") ?? "").toUpperCase();
  const orderCode = url.searchParams.get("orderCode") ?? "";
  const isPaid = status === "PAID" || url.searchParams.get("cancel") === "false";

  const title = isPaid ? "Thanh toán thành công / Payment Complete" : "Đã hủy thanh toán / Payment Cancelled";
  const badgeColor = isPaid ? "#18a84a" : "#d9383a";
  const bodyText = isPaid
    ? "Giao dịch VietQR đã được ghi nhận. Bạn có thể đóng tab này và quay lại màn hình game Mineral Train để nhận vật phẩm tự động."
    : "Giao dịch đã bị hủy. Bạn có thể đóng tab này và quay lại game Mineral Train.";

  const html = `<!DOCTYPE html>
<html lang="vi">
<head>
  <meta charset="utf-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1.0" />
  <title>${title} - Mineral Train</title>
  <style>
    body { margin:0; font-family: system-ui, -apple-system, sans-serif; background:#1e1333; color:#fff; display:flex; align-items:center; justify-content:center; min-height:100vh; padding:24px; }
    .card { max-width:460px; width:100%; background:#fff8ea; color:#311b47; border-radius:24px; padding:32px; text-align:center; box-shadow:0 20px 50px rgba(0,0,0,0.4); }
    .pill { display:inline-block; padding:8px 18px; border-radius:999px; background:${badgeColor}; color:#fff; font-weight:700; font-size:14px; margin-bottom:16px; }
    h1 { margin:0 0 12px; font-size:24px; }
    p { margin:0 0 18px; line-height:1.55; font-size:15px; }
    .code { font-family: monospace; font-size:13px; color:#6d5488; margin-bottom:20px; }
    button { background:#3a7be8; color:#fff; border:none; border-radius:12px; padding:12px 24px; font-size:15px; font-weight:700; cursor:pointer; }
  </style>
</head>
<body>
  <div class="card">
    <div class="pill">MINERAL TRAIN • PAYOS VIETQR</div>
    <h1>${title}</h1>
    <p>${bodyText}</p>
    ${orderCode ? `<div class="code">Order #${orderCode}</div>` : ""}
    <button onclick="window.close()">Đóng tab / Close Tab</button>
  </div>
</body>
</html>`;

  return htmlResponse(html);
};

export const config: Config = {
  path: "/payment-return",
  method: ["GET"],
};
