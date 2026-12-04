# Mineral Train 3D

**Đề tài Đồ án Tốt nghiệp:** *Nghiên cứu và ứng dụng thuật toán Grid-Based Logic trong phát triển trò chơi giải đố 3D: Vận chuyển khoáng sản trong mê cung.*

- **Engine:** Unity 6 (`6000.3.21f1`, Universal Render Pipeline)
- **WebGL Demo & Payment Backend:** [https://mineral-train-3d.netlify.app](https://mineral-train-3d.netlify.app)
- **Source Repository:** [https://github.com/Dmanhdz/Mineral-Train2](https://github.com/Dmanhdz/Mineral-Train2)

---

## Tính năng nổi bật

- **15 màn chơi đã chứng thực (Certified Levels):** Thiết kế tăng tiến từ cơ bản đến nâng cao, tích hợp **Cầu vượt (Overpass Bridge)** từ Level 5 và **Cửa chặn 1 chiều (One-Way Gate)** từ Level 14.
- **4 Trợ giúp chiến thuật (Boosts):** Mở khóa dần theo tiến trình — **Shovel** (Level 2), **Boomerang** (Level 3), **Undo** (Level 4), **Magnet** (Level 5), kèm popup hướng dẫn lần đầu cho từng Boost và chướng ngại vật.
- **Song ngữ Anh / Việt (EN / VI):** Chuyển đổi trực tiếp trong Cài đặt (`LocalizationService`).
- **Hệ thống Kinh tế & Thanh toán VietQR thực tế:** Coin, Hearts (hồi theo thời gian thực + tim vô hạn), Daily Reward 7 ngày, Win Streak x2, Shop & **PayOS VietQR** chạy trên **Netlify Functions + Netlify Blobs** (chi tiết cấu hình tại [Docs/PayOS_Payment_Setup.md](Docs/PayOS_Payment_Setup.md)).

---

## Thuật toán cốt lõi: Grid-Based Logic (`Assets/Scripts/Grid/`)

Đây là kiến trúc trung tâm của đề tài, rời rạc hóa toàn bộ bản đồ 3D thành lưới tọa độ 2D (`Vector2Int`) để xử lý logic di chuyển, chướng ngại vật, tự va chạm và mô phỏng:

1. **Biểu diễn bản đồ lưới & Ánh xạ tọa độ (`RuntimeLevelGrid`, `LevelGridCellRules`, `LevelGridDirectionRules`):**
   - Ma trận mê cung (`mazeDataString`) mã hóa từng ô lưới (`'0'`, `'3'`, `'4'`, `'5'`, `'8'` là đường ray hợp lệ qua `LevelGridCellRules.IsTrack`).
   - Chuyển đổi hai chiều giữa tọa độ thế giới 3D `(x, y, z)` và tọa độ ô lưới `(cx, cz)` qua `WorldToCell` / `CellToWorld`, kết hợp chuẩn hóa 4 hướng chuẩn (`RotationToCellDelta`, `WorldToCellDelta`).
2. **Xác thực bước đi & Ràng buộc chướng ngại (`GetValidDirections`, `TrainGridNavigator`):**
   - **Ngã rẽ & Đường ray:** Tại mỗi ô, kiểm tra 4 hướng lân cận có nằm trong lưới và là ô đường ray hợp lệ hay không.
   - **Cửa chặn 1 chiều (One-Way Gate):** Kiểm tra tích vô hướng `Vector3.Dot(direction, gate.allowedDirection) > 0.5f` — chỉ cho phép tàu đi vào ô cổng đúng 1 chiều quy định, đi ngược chiều bị chặn.
   - **Cầu vượt 2 tầng (Overpass / Underpass Bridge):** Phân biệt hướng đi **trên mặt cầu** (`IsOverpassDirection` → nâng cao độ `bridgeTrainY` và chuyển layer `Overpass`) và **dưới gầm cầu** (giữ `pathTrainY` và layer `Underpass`), đồng thời cấm rẽ khi đang ở trên/dưới cầu.
3. **Mô phỏng thuần tách rời Engine (`PureGameplaySimulator`):**
   - Kế thừa cùng quy tắc Grid-Based Logic (di chuyển theo ô, thu thập khoáng sản, giao hàng tại bến `UnloadStation`, kiểm tra tự va chạm thân tàu và cửa 1 chiều) dưới dạng mô hình trạng thái thuần C# không phụ thuộc `MonoBehaviour`, phục vụ cho cả **AI Solver** lẫn kiểm chứng tự động.

---

## Thuật toán Tìm kiếm & AI Lab (`Assets/Scripts/Solver/`)

Từ mô hình trạng thái lưới của `PureGameplaySimulator`, hệ thống tích hợp **AI Lab** ngay trong màn chơi (nút `AI LAB` / phím `F2`) để so sánh 4 thuật toán tìm lời giải (`PureGameplaySolver`) và sinh màn chơi tự động:

1. **Greedy DFS**
2. **Breadth-First Search (BFS)**
3. **A\* Search** (`MinPriorityQueue` Min-Heap + Admissible Manhattan Heuristic)
4. **Weighted A\*** (`w > 1.0`)

Ngoài ra, tính năng **Random Maze** (`LoopyTrackMazeGenerator`) tự động sinh mê cung đường ray đa chu trình kèm cầu vượt và cửa 1 chiều đã được **A\*** kiểm chứng giải được trước khi nạp vào game.  
Số liệu thực nghiệm trên 15 màn xem tại [Docs/Thesis_Solver_Benchmark.md](Docs/Thesis_Solver_Benchmark.md).

---

## Kiến trúc thư mục chính

```text
├── Assets/
│   ├── Editor/                 # BuildReleaseTool, Certification, Scene/Prefab builders
│   ├── LevelData/              # 15 LevelData ScriptableObjects + LevelCatalog
│   ├── Scenes/                 # Home.unity, LevelSelect.unity, Gameplay.unity
│   ├── Scripts/
│   │   ├── Economy/            # PlayerDataService, ShopCatalog, PayOSPurchaseService
│   │   ├── Grid/               # LevelGridUtility, BridgeVisual3D, MineGateVisual3D
│   │   ├── Solver/             # PureGameplaySimulator, PureGameplaySolver, LoopyTrackMazeGenerator
│   │   ├── Train/              # TrainController3D (Motion, Presentation, Coupler)
│   │   └── UI/                 # HomeUI, GameUI, ShopPopupUI, LocalizationService, Tutorials...
│   ├── Tests/
│   │   ├── Editor/             # 303 EditMode tests
│   │   └── Runtime/            # 117 PlayMode tests
│   └── WebGLTemplates/         # Custom Thesis WebGL template
├── Docs/                       # Benchmark & PayOS setup documentation
├── netlify/functions/          # 6 PayOS v2 API + Netlify Blobs endpoints + Node tests
├── netlify.toml                # Publish dir (Build/WebGL), WASM/Brotli headers, Functions config
└── package.json                # TypeScript check & Node payment unit tests
```

---

## Hướng dẫn chạy & Kiểm thử

### 1. Chạy trong Unity Editor
- Mở project bằng **Unity `6000.3.21f1`**.
- Mở scene `Assets/Scenes/Home.unity` và nhấn **Play**.
- Xuất bản WebGL bằng menu: `Tools → Mineral Train → Build WebGL (Build/WebGL)`.

### 2. Chạy Automated Tests
- **Unity Test Runner:**
  - EditMode: **303 / 303** tests passed.
  - PlayMode: **117 / 117** tests passed.
- **Backend PayOS (Node.js 22+):**
  ```bash
  npm install
  npm run typecheck
  npm run test:payments
  ```

