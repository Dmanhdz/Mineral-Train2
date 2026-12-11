# Mineral Train 3D

**Đề tài Đồ án Tốt nghiệp:** *Nghiên cứu và ứng dụng thuật toán Grid-Based Logic trong phát triển trò chơi giải đố 3D: Vận chuyển khoáng sản trong mê cung.*

- **Engine:** Unity 6 (`6000.3.21f1`, Universal Render Pipeline)
- **WebGL Demo (Chơi trực tiếp trên trình duyệt):** [https://mineral-train-3d.netlify.app](https://mineral-train-3d.netlify.app)
- **Source Repository:** [https://github.com/Dmanhdz/Mineral-Train2](https://github.com/Dmanhdz/Mineral-Train2)

---

## Hướng dẫn trải nghiệm nhanh cho Giảng viên / Demo

Không cần cài đặt Unity — có thể mở trực tiếp bản WebGL tại [https://mineral-train-3d.netlify.app](https://mineral-train-3d.netlify.app):

1. **Bật Chế độ Demo (mở khóa nhanh toàn bộ 15 màn chơi):**
   - Tại màn hình chính hoặc trong màn chơi, mở **Cài đặt (⚙ Settings)** → **bấm giữ thanh tiêu đề `SETTINGS` màu vàng khoảng 2 giây**.
   - Hệ thống sẽ tự động mở khóa đủ **15 màn chơi**, nạp thêm Tim / Coin / Boost và bật chế độ luôn hiển thị lại hộp thoại giới thiệu **`NEW ITEM!`** mỗi lần vào các màn có chướng ngại vật mới:
     - **Màn 5:** Cầu vượt 2 tầng (`BRIDGE!`)
     - **Màn 10 – 11:** Hầm ống đá cong 3D & bản đồ 2 đảo tách rời (`TUNNEL!`)
     - **Màn 14:** Cổng vòm cam đảo chiều đồng bộ (`ARROWS!`)
     - **Màn 15:** Kết hợp cổng đảo chiều và cổng một chiều cố định (`ONE-WAY GATE!`)
2. **Mở công cụ trực quan AI Lab ngay trong màn chơi:**
   - Nhấn nút **`AI LAB`** (góc trên bên trái) hoặc phím **`F2`** để chọn và so sánh trực tiếp 4 thuật toán (**Greedy DFS**, **BFS**, **A\***, **Weighted A\***), vẽ quỹ đạo gợi ý 3D, bật tự động lái (**Auto-Play**) hoặc sinh mê cung mới (**Random Maze**).

---

## Tính năng nổi bật

- **15 màn chơi đã chứng thực (Certified Levels – `rules v5`):** Độ khó tăng tiến với sức chứa chuẩn **10 khoáng sản / thuyền**, tích hợp đầy đủ 4 nhóm chướng ngại vật:
  - **Cầu vượt 2 tầng (`Bridge`):** Phân tách cao độ mặt cầu trên và gầm cầu dưới, chống rẽ ngang khi đang trên cầu.
  - **Hầm ống đá cong 3D (`Tunnel`):** Đường hầm 1 chiều miệng vào (`openingDirection.Opposite()`), hỗ trợ cả ống cụt và dịch chuyển nối 2 đảo tách rời, bám quỹ đạo cong liên hoàn cho toàn bộ toa tàu.
  - **Cổng một chiều cố định (`One-Way Gate`):** Chắn ngược chiều bằng thanh chắn gỗ và mũi tên mặt đường.
  - **Cổng đảo chiều đồng bộ (`Reversible Arrow Gate`):** Cổng vòm cam có mũi tên 3D trên đỉnh, tự xoay `180°` đồng bộ cả nhóm hành lang sau khi đoàn tàu đi qua đủ hạn mức và thoát hết đuôi toa.
- **Chặn sớm hướng rẽ vào ngõ cụt có cổng/hầm chắn (`LeadsToBlockedCorridorDeadEnd`):** Kiểm tra nhìn trước dọc hành lang cưỡng bức ngay tại ngã tư để từ chối hướng rẽ chắc chắn đâm vào mặt sau cổng hoặc lưng hầm.
- **Hộp thoại giới thiệu `NEW ITEM!` dựng hình 3D trực tiếp:** Kết xuất mô hình 3D xoay trực tiếp qua `RenderTexture`, tự khóa điều khiển đầu tàu khi đang mở.
- **4 Trợ giúp chiến thuật (Boosts):** **Shovel** (Màn 2), **Boomerang** (Màn 3), **Undo** (Màn 4), **Magnet** (Màn 5).
- **Song ngữ Anh / Việt (EN / VI):** Chuyển đổi trực tiếp trong Cài đặt (`LocalizationService`).
- **Kinh tế & Thanh toán VietQR thực tế:** Coin, Hearts (hồi theo thời gian thực + tim vô hạn), Daily Reward 7 ngày, Win Streak x2, Shop & **PayOS VietQR** chạy trên **Netlify Functions + Netlify Blobs** (xem [Docs/PayOS_Payment_Setup.md](Docs/PayOS_Payment_Setup.md)).

---

## Thuật toán cốt lõi: Grid-Based Logic 2.5D (`Assets/Scripts/Grid/`)

Toàn bộ bản đồ 3D được rời rạc hóa thành ma trận lưới `13×21` (`Vector2Int`) để xử lý đồng nhất giữa mô phỏng thuần và thực thi 3D:

1. **Biểu diễn lưới & Ánh xạ hai chiều (`RuntimeLevelGrid`, `LevelGridCellRules`, `LevelGridDirectionRules`):**
   - Ma trận `mazeDataString` mã hóa 7 loại ô (`'0'` ray thường, `'1'` nền cỏ, `'3'` cầu vượt, `'4'` trạm giao hàng, `'5'` cổng, `'7'` hố nước, `'8'` vị trí xuất phát).
   - Ánh xạ hai chiều giữa tọa độ ô `(x, z)` và tọa độ thế giới 3D `(X, Z)` qua `WorldToCell` / `CellToWorld`.
2. **Xác thực bước đi & Ràng buộc động (`GetValidDirections`, `LeadsToBlockedCorridorDeadEnd`, `TrainGridNavigator`):**
   - Kiểm tra 4 hướng chính, chặn quay đầu `180°`, giữ thẳng trục trên cầu vượt (`Overpass` / `Underpass`), kiểm tra chiều hợp lệ của cổng cố định/đảo chiều và miệng hầm.
   - Nhìn trước dọc hành lang cưỡng bức để chặn sớm nước đi đâm vào mặt sau cổng hoặc lưng hầm.
3. **Tiền xử lý khoảng cách phi-Euclid qua hầm bằng Floyd–Warshall (`PureGameplaySimulator`):**
   - Xây dựng ma trận khoảng cách ngắn nhất qua mạng hầm `d_H` trên đồ thị các cửa hầm để hàm ước lượng không đánh giá quá cao chi phí thực tế khi có hầm dịch chuyển.
4. **Dựng hình thủ tục 3D & Va chạm (`LevelGridUtility`, `TrainController3D`, `TrackGeometry`):**
   - Sinh khối cỏ đa tầng bo góc bằng kỹ thuật triệt tiêu cạnh đối ngược, làm mượt góc cua bằng đường cong Bézier bậc ba kèm bảng tra độ dài cung 201 điểm, và quét an toàn đầu tàu – toa tàu bằng hộp bao định hướng **OBB / SAT**.

---

## Thuật toán Tìm kiếm & AI Lab (`Assets/Scripts/Solver/`)

Tất cả 4 bộ giải chạy trên mô hình trạng thái thuần C# (`PureGameplaySimulator`, nén hành lang giữa các ngã rẽ) với ngân sách dừng `40.000` nút hoặc `2.000 ms`:

1. **Greedy DFS:** Ngăn xếp kết hợp thang điểm dẫn hướng cục bộ — giải **15/15** màn trong **1–18 ms**, nhưng tổng quãng đường dài.
2. **Breadth-First Search (BFS):** Hàng đợi FIFO — giải **10/15** màn trong ngân sách `2.000 ms`, tối ưu **số lượt rẽ**.
3. **A\* Search:** Cây đống nhị phân (`MinPriorityQueue`) với hàm ước lượng chấp nhận được `h(n)` (kết hợp khoảng cách qua hầm `d_H` và số khoáng sản còn thiếu) — giải **11/15** màn, tối ưu **tổng số ô đi qua**.
4. **Weighted A\* (`w = 4`):** Kết hợp phóng đại `h(n)` và thưởng tiến độ giao hàng — giải **15/15** màn trong **2–1.096 ms**, cân bằng tốt nhất giữa tốc độ và độ ngắn lộ trình cho **AI Lab**.

Ngoài ra, **`LoopyTrackMazeGenerator`** sinh mê cung đường ray vòng lặp bằng phép hợp hình chữ nhật trên lưới thô `2×3`, gắn chướng ngại vật và chứng thực lời giải bằng **A\*** + dấu vân tay **SHA-256**. Số liệu chi tiết xem tại [Docs/Thesis_Solver_Benchmark.md](Docs/Thesis_Solver_Benchmark.md).

---

## Kiến trúc thư mục chính

```text
├── Assets/
│   ├── Editor/                 # BuildReleaseTool, Certification, DemoToolsMenu, Scene/Prefab builders
│   ├── LevelData/              # 15 LevelData ScriptableObjects (rules v5) + LevelCatalog
│   ├── Scenes/                 # Home.unity, LevelSelect.unity, Gameplay.unity
│   ├── Scripts/
│   │   ├── Economy/            # PlayerDataService (Demo Mode), ShopCatalog, PayOSPurchaseService
│   │   ├── Grid/               # RuntimeLevelGrid, LevelGridUtility, BridgeVisual3D, MineGateVisual3D, TunnelPortalObstacleVisual3D
│   │   ├── Solver/             # PureGameplaySimulator, PureGameplaySolver, LoopyTrackMazeGenerator
│   │   ├── Train/              # TrainController3D (Motion, Presentation, Coupler)
│   │   └── UI/                 # HomeUI, GameUI, GameplayTutorialUI (3D RenderTexture), GridAlgorithmHudUI, SettingsPopupUI...
│   ├── Tests/
│   │   ├── Editor/             # 318 EditMode tests
│   │   └── Runtime/            # 123 PlayMode tests
│   └── WebGLTemplates/         # Custom Thesis WebGL template
├── build/WebGL/                # Production WebGL build (published on Netlify)
├── Docs/                       # Benchmark CSV/MD & PayOS setup documentation
├── netlify/functions/          # 6 PayOS v2 API + Netlify Blobs endpoints + Node tests
├── netlify.toml                # Publish dir (build/WebGL), WASM/Brotli headers, Functions config
└── package.json                # TypeScript check & Node payment unit tests
```

---

## Hướng dẫn chạy & Kiểm thử

### 1. Chạy trong Unity Editor
- Mở project bằng **Unity `6000.3.21f1`**.
- Mở scene `Assets/Scenes/Home.unity` và nhấn **Play**.
- Menu hỗ trợ demo nhanh: `Tools → Mineral Train → Demo & QA`.
- Xuất bản WebGL bằng menu: `Tools → Mineral Train → Build WebGL (Build/WebGL)`.

### 2. Kiểm thử tự động
- **Unity Test Runner:** **441 / 441 tests passed** (`0` failed, `0` skipped)
  - EditMode: **318 / 318** tests passed.
  - PlayMode: **123 / 123** tests passed.
- **Backend PayOS (Node.js 22+):**
  ```bash
  npm install
  npm run typecheck
  npm run test:payments
  ```
