using System;
using System.Collections.Generic;
using UnityEngine;

public static class LocalizationService
{
    public const int EnglishIndex = 0;
    public const int VietnameseIndex = 1;
    public const int LanguageCount = 2;

    public static event Action OnLanguageChanged;

    private static readonly Dictionary<string, string[]> Table = new Dictionary<string, string[]>
    {
        // Languages & Common
        { "lang.name", new[] { "ENGLISH", "TIẾNG VIỆT" } },
        { "common.on", new[] { "ON", "BẬT" } },
        { "common.off", new[] { "OFF", "TẮT" } },
        { "common.ok", new[] { "OK", "ĐỒNG Ý" } },
        { "common.confirm", new[] { "CONFIRM", "XÁC NHẬN" } },
        { "common.cancel", new[] { "CANCEL", "HỦY" } },
        { "common.continue", new[] { "CONTINUE", "TIẾP TỤC" } },
        { "common.claim", new[] { "CLAIM", "NHẬN" } },
        { "common.claimed", new[] { "CLAIMED", "ĐÃ NHẬN" } },
        { "common.full", new[] { "FULL", "ĐẦY" } },
        { "common.level_n", new[] { "LEVEL {0}", "MÀN {0}" } },
        { "common.day_n", new[] { "DAY {0}", "NGÀY {0}" } },
        { "common.home", new[] { "HOME", "TRANG CHỦ" } },
        { "common.level_map", new[] { "LEVEL MAP", "BẢN ĐỒ MÀN" } },

        // Home & Nav
        { "nav.shop", new[] { "SHOP", "CỬA HÀNG" } },
        { "nav.home", new[] { "HOME", "TRANG CHỦ" } },
        { "nav.levels", new[] { "LEVELS", "BẢN ĐỒ" } },
        { "home.daily", new[] { "DAILY", "ĐIỂM DANH" } },
        { "home.streak", new[] { "STREAK", "CHUỖI" } },
        { "home.help", new[] { "GUIDE", "HƯỚNG DẪN" } },
        { "home.subtitle", new[] { "MINERAL EXPRESS", "TÀU HỎA KHOÁNG SẢN" } },
        { "home.lives_full_toast", new[] { "Lives are already full!", "Tim đã đầy rồi!" } },

        // Level Select
        { "levelselect.title", new[] { "SELECT LEVEL", "CHỌN MÀN CHƠI" } },
        { "levelselect.coming_soon", new[] { "MORE LEVELS SOON", "SẮP RA MẮT" } },

        // Hearts / Refill
        { "hearts.refill_title", new[] { "REFILL YOUR LIVES!", "HỒI ĐẦY TIM!" } },
        { "hearts.next_life", new[] { "Time to next life: {0}", "Thời gian hồi tim kế: {0}" } },
        { "hearts.full_desc", new[] { "Your lives are full!", "Tim của bạn đã đầy!" } },
        { "hearts.refill_all", new[] { "REFILL ALL", "HỒI ĐẦY TẤT CẢ" } },

        // Shop
        { "shop.title", new[] { "SHOP", "CỬA HÀNG" } },
        { "shop.fresh_pick", new[] { "FRESH PICK", "ƯU ĐÃI NỔI BẬT" } },
        { "shop.fresh_desc", new[] { "2,800 Coins + 1 Shovel + 30m Infinite Heart", "2.800 Coin + 1 Xẻng + 30p Tim Vô Hạn" } },
        { "shop.bundles", new[] { "BUNDLES", "GÓI ƯU ĐÃI" } },
        { "shop.coins", new[] { "COINS", "GÓI COIN" } },
        { "shop.starter_pack", new[] { "Starter Pack", "Gói Khởi Đầu" } },
        { "shop.small_pack", new[] { "Small Pack", "Gói Nhỏ" } },
        { "shop.medium_pack", new[] { "Medium Pack", "Gói Vừa" } },
        { "shop.large_pack", new[] { "Large Pack", "Gói Lớn" } },
        { "shop.xl_pack", new[] { "XL Pack", "Gói XL" } },
        { "shop.xxl_pack", new[] { "XXL Pack", "Gói XXL" } },
        { "shop.coin_pack_fmt", new[] { "{0} Coins", "{0} Coin" } },
        { "shop.restore", new[] { "RESTORE PURCHASES", "KHÔI PHỤC GIAO DỊCH" } },
        { "shop.restore_toast", new[] { "No purchases found to restore", "Không có giao dịch cần khôi phục" } },
        { "shop.confirm_title", new[] { "DEMO CHECKOUT", "THANH TOÁN THỬ NGHIỆM" } },
        { "shop.confirm_body", new[] { "Simulated Demo Purchase - no real money will be charged.\nBuy {0} for {1}?", "Thanh toán thử nghiệm (Demo) - không trừ tiền thật.\nMua {0} với giá {1}?" } },
        { "shop.confirm_buy", new[] { "CONFIRM", "XÁC NHẬN" } },
        { "shop.processing", new[] { "Processing...", "Đang xử lý..." } },
        { "shop.success", new[] { "Purchase successful!", "Mua thành công!" } },
        { "shop.payos_confirm_title", new[] { "VIETQR PAYMENT", "THANH TOÁN VIETQR" } },
        { "shop.payos_confirm_body", new[] { "Pay via VietQR bank transfer (PayOS).\nBuy {0} for {1}?", "Thanh toán chuyển khoản VietQR qua PayOS.\nMua {0} với giá {1}?" } },
        { "shop.payos_waiting_title", new[] { "WAITING FOR PAYMENT", "ĐANG CHỜ THANH TOÁN" } },
        { "shop.payos_waiting_body", new[] { "Complete the VietQR transfer in the opened browser tab.\nItems will unlock automatically once confirmed!", "Hãy hoàn tất chuyển khoản VietQR ở tab vừa mở.\nVật phẩm sẽ tự động cộng ngay sau khi xác nhận!" } },
        { "shop.payos_open_qr", new[] { "OPEN VIETQR PAGE", "MỞ TRANG VIETQR" } },
        { "shop.payos_check_now", new[] { "CHECK NOW", "KIỂM TRA NGAY" } },
        { "shop.payos_checking", new[] { "Checking payment status...", "Đang kiểm tra giao dịch..." } },
        { "shop.payos_cancelled", new[] { "Payment cancelled.", "Đã hủy thanh toán." } },
        { "shop.payos_error", new[] { "Payment connection error. Please try again.", "Lỗi kết nối thanh toán. Vui lòng thử lại." } },
        { "shop.payos_restored_fmt", new[] { "Restored {0} paid purchase(s)!", "Đã khôi phục {0} đơn đã thanh toán!" } },
        { "shop.payos_bank_info_fmt", new[] { "Order #{0} • {1:N0} đ\n{2} • {3}\nNote: {4}", "Đơn #{0} • {1:N0} đ\n{2} • {3}\nNội dung: {4}" } },

        // Boosts
        { "boost.buy_title", new[] { "GET MORE BOOSTS", "MUA THÊM TRỢ GIÚP" } },
        { "boost.shovel_name", new[] { "Shovel", "Xẻng Đào" } },
        { "boost.shovel_desc", new[] { "Break any rock or obstacle blocking the track.", "Phá bỏ 1 tảng đá hoặc chướng ngại trên bản đồ." } },
        { "boost.boomerang_name", new[] { "Boomerang", "Boomerang" } },
        { "boost.boomerang_desc", new[] { "Collect a matching mineral directly into the active tray.", "Thu hồi 1 khoáng sản bất kỳ đưa thẳng vào khay." } },
        { "boost.undo_name", new[] { "Undo", "Hoàn Tác" } },
        { "boost.undo_desc", new[] { "Rewind the train to the previous junction.", "Đưa đoàn tàu lùi lại ngã rẽ trước đó." } },
        { "boost.magnet_name", new[] { "Magnet", "Nam Châm" } },
        { "boost.magnet_desc", new[] { "Auto-collect adjacent matching minerals along the route.", "Hút thêm khoáng sản lân cận cùng màu khi tàu chạy." } },
        { "boost.unlocked_title", new[] { "NEW BOOST UNLOCKED!", "MỞ KHÓA TRỢ GIÚP MỚI!" } },
        { "boost.unlocked_gift", new[] { "+3 Free Uses!", "Tặng 3 lượt miễn phí!" } },
        { "boost.not_enough_coins", new[] { "Not enough Coins!", "Không đủ Coin!" } },
        { "boost.magnet_active", new[] { "Magnet active for {0} moves", "Nam châm hoạt động {0} bước" } },
        { "hud.level", new[] { "Level\n{0}", "Màn\n{0}" } },

        // Daily Reward
        { "daily.title", new[] { "DAILY REWARD", "QUÀ HẰNG NGÀY" } },
        { "daily.subtitle", new[] { "Claim your reward every day!", "Nhận quà mỗi ngày để giữ chuỗi!" } },
        { "daily.comeback", new[] { "Come back tomorrow for Day {0}!", "Quay lại ngày mai để nhận Ngày {0}!" } },
        { "daily.claimed_toast", new[] { "Daily reward claimed!", "Đã nhận quà hôm nay!" } },

        // Win Streak
        { "streak.title", new[] { "MINER'S STREAK", "CHUỖI CHIẾN THẮNG" } },
        { "streak.subtitle", new[] { "Win 5 levels in a row to get x2 Coins!", "Thắng liên tiếp 5 màn để nhận x2 Coin thưởng!" } },
        { "streak.active_badge", new[] { "x2 COINS ACTIVE!", "ĐANG BẬT x2 COIN!" } },
        { "streak.progress", new[] { "Current streak: {0}/5", "Chuỗi hiện tại: {0}/5" } },

        // How To Play
        { "howto.title", new[] { "HOW TO PLAY", "HƯỚNG DẪN CHƠI" } },
        { "howto.page_fmt", new[] { "PAGE {0} / 4", "TRANG {0} / 4" } },
        { "howto.p1_title", new[] { "1. STEER THE TRAIN", "1. LÁI ĐOÀN TÀU" } },
        { "howto.p1_body", new[] { "Swipe (or press WASD / Arrow Keys on Web) to drive the locomotive from junction to junction. The wagons follow smoothly behind!", "Vuốt (hoặc bấm WASD / Mũi tên trên Web) để lái đầu tàu di chuyển giữa các ngã rẽ. Các toa sẽ bám theo mượt mà!" } },
        { "howto.p2_title", new[] { "2. MATCH TRAY COLORS", "2. GOM KHOÁNG SẢN ĐÚNG MÀU" } },
        { "howto.p2_body", new[] { "Pick up minerals along the rails and deliver them to the unloading tray at the dock. Only the top tray color can be filled first!", "Nhặt khoáng sản trên đường ray và đưa vào khay ở bến dỡ hàng. Khay màu nào ở trên cùng thì gom đủ 10 viên màu đó trước!" } },
        { "howto.p3_title", new[] { "3. TRACK ELEMENTS", "3. CHƯỚNG NGẠI & ĐƯỜNG RAY" } },
        { "howto.p3_body", new[] { "Watch out for locked gates, color bridges, tunnels, and obstacles. Unlock paths or use the right route to avoid dead ends!", "Quan sát cổng khóa, cầu màu, đường hầm và đá chắn. Mở đúng tuyến hoặc tránh ngõ cụt để không bị kẹt tàu!" } },
        { "howto.p4_title", new[] { "4. USE POWER BOOSTS", "4. SỬ DỤNG TRỢ GIÚP" } },
        { "howto.p4_body", new[] { "Shovel removes obstacles • Boomerang grabs a distant mineral • Undo rewinds 1 move • Magnet pulls nearby gems!", "Xẻng phá chướng ngại • Boomerang lấy quặng từ xa • Hoàn tác lùi 1 bước • Nam châm hút quặng lân cận!" } },

        // Terms
        { "terms.title", new[] { "TERMS & PRIVACY", "ĐIỀU KHOẢN & BẢO MẬT" } },
        { "terms.body", new[] { "Mineral Train stores your game progress, coins, lives, boost inventory, and preferences locally on your device. No personal data is transmitted externally in this build.\n\nYou can reset all local progress at any time below.", "Mineral Train lưu toàn bộ tiến trình màn chơi, Coin, tim, vật phẩm và cài đặt ngay trên thiết bị của bạn. Phiên bản này không gửi dữ liệu cá nhân ra bên ngoài.\n\nBạn có thể đặt lại toàn bộ dữ liệu bên dưới bất kỳ lúc nào." } },
        { "terms.reset_btn", new[] { "RESET PROGRESS", "ĐẶT LẠI TIẾN TRÌNH" } },
        { "terms.reset_confirm_title", new[] { "RESET ALL DATA?", "XÓA TOÀN BỘ DỮ LIỆU?" } },
        { "terms.reset_confirm_body", new[] { "All levels, coins, boosts, and streaks will be reset to default. Continue?", "Mọi màn đã mở, Coin, Boost và chuỗi thắng sẽ về mặc định. Tiếp tục?" } },
        { "terms.reset_done", new[] { "Progress has been reset.", "Đã đặt lại dữ liệu về mặc định." } },

        // Settings
        { "settings.title", new[] { "SETTINGS", "CÀI ĐẶT" } },
        { "settings.music", new[] { "MUSIC", "NHẠC NỀN" } },
        { "settings.haptics", new[] { "HAPTICS", "RUNG" } },
        { "settings.sound", new[] { "SOUND", "ÂM THANH" } },
        { "settings.language", new[] { "LANGUAGE", "NGÔN NGỮ" } },
        { "settings.level_select", new[] { "LEVEL SELECT", "CHỌN MÀN" } },
        { "settings.help", new[] { "HELP & SUPPORT", "HƯỚNG DẪN & HỖ TRỢ" } },
        { "settings.terms", new[] { "TERMS & PRIVACY", "ĐIỀU KHOẢN & BẢO MẬT" } },
        { "settings.dev_refill", new[] { "Demo Mode: All Levels & Boosts Unlocked!", "Chế độ Demo: Đã mở toàn bộ màn & Boost!" } },
        { "settings.quit_title", new[] { "LEAVE LEVEL?", "THOÁT MÀN CHƠI?" } },
        { "settings.quit_body", new[] { "Leaving now will cost 1 life and reset your win streak!", "Thoát giữa chừng bạn sẽ mất 1 tim và mất chuỗi thắng!" } },
        { "settings.quit_btn", new[] { "LEAVE", "THOÁT" } },

        // Victory & GameOver
        { "victory.title", new[] { "VICTORY!", "CHIẾN THẮNG!" } },
        { "victory.subtitle", new[] { "ALL CARGO DELIVERED", "ĐÃ GIAO ĐỦ KHOÁNG SẢN" } },
        { "victory.next_level", new[] { "NEXT LEVEL", "MÀN TIẾP THEO" } },
        { "victory.more_soon", new[] { "MORE LEVELS SOON", "SẮP CÓ MÀN MỚI" } },
        { "victory.level_select", new[] { "LEVEL SELECT", "BẢN ĐỒ MÀN" } },
        { "victory.double_streak", new[] { "x2 STREAK!", "x2 CHUỖI!" } },

        // Game Over
        { "gameover.title", new[] { "OH NO!", "ÔI KHÔNG!" } },
        { "gameover.main_msg", new[] { "THE TRAIN CAN'T CONTINUE", "ĐOÀN TÀU KHÔNG THỂ ĐI TIẾP" } },
        { "gameover.play_on", new[] { "PLAY ON", "CHƠI TIẾP" } },
        { "gameover.retry", new[] { "RETRY", "CHƠI LẠI" } },
        { "gameover.try_again", new[] { "TRY AGAIN", "THỬ LẠI" } },
        { "gameover.level_select", new[] { "LEVEL SELECT", "BẢN ĐỒ" } },
        { "gameover.inf_for", new[] { "INFINITE LIVES FOR: {0}", "TIM VÔ HẠN CÒN: {0}" } },
        { "gameover.lives_left", new[] { "Lives left: {0}", "Số tim còn lại: {0}" } },
        { "gameover.reason_self", new[] { "THE TRAIN HIT ITS OWN WAGONS", "TÀU ĐÂM VÀO TOA CỦA MÌNH" } },
        { "gameover.reason_deadend", new[] { "THE TRAIN REACHED A DEAD END", "TÀU LAO VÀO NGÕ CỤT" } },
        { "gameover.reason_default", new[] { "TRY A DIFFERENT ROUTE", "HÃY THỬ LỘ TRÌNH KHÁC" } },

        // Undo Dialog & Tutorial
        { "undo.title", new[] { "REWIND LAST MOVE?", "LÙI LẠI BƯỚC TRƯỚC?" } },
        { "undo.desc", new[] { "Return the train to the previous junction", "Đưa đoàn tàu trở lại ngã rẽ trước đó" } },
        { "undo.confirm", new[] { "UNDO", "HOÀN TÁC" } },
        { "tutorial.swipe", new[] { "SWIPE OR PRESS WASD / ARROWS", "VUỐT HOẶC BẤM WASD / MŨI TÊN" } },
        { "tutorial.boost_tap", new[] { "Tap to try your new boost!", "Chạm để dùng thử trợ giúp mới!" } },
        { "tutorial.new_obstacle_header", new[] { "NEW ITEM!", "CHƯỚNG NGẠI MỚI!" } },
        { "tutorial.got_it", new[] { "CONTINUE", "TIẾP TỤC" } },
        { "tutorial.bridge_title", new[] { "BRIDGE!", "CẦU VƯỢT!" } },
        { "tutorial.bridge_body", new[] { "DRIVE STRAIGHT OVER THE TOP OR UNDERNEATH!", "CHẠY THẲNG QUA MẶT CẦU HOẶC CHUI BÊN DƯỚI GẦM CẦU!" } },
        { "tutorial.gate_title", new[] { "ONE-WAY GATE!", "CỬA 1 CHIỀU!" } },
        { "tutorial.gate_body", new[] { "FOLLOW THE ARROW! ONLY ONE DIRECTION IS ALLOWED.", "ĐI THEO HƯỚNG MŨI TÊN! CHỈ CHO PHÉP ĐI THEO 1 CHIỀU." } },
        { "tutorial.tunnel_title", new[] { "TUNNEL!", "HẦM DỊCH CHUYỂN!" } },
        { "tutorial.tunnel_body", new[] { "DIVE IN ONE SIDE, LEAVE FROM THE OTHER!", "CHUI VÀO MỘT ĐẦU HẦM, THOÁT RA Ở ĐẦU CÙNG MÀU!" } },
        { "tutorial.reversible_gate_title", new[] { "ARROWS!", "CỔNG ĐẢO CHIỀU!" } },
        { "tutorial.reversible_gate_body", new[] { "MAKES THE ROAD ONE WAY, CHANGES THE DIRECTION WHEN YOU PASS!", "CHỈ CHO ĐI 1 CHIỀU, TỰ ĐẢO CHIỀU TOÀN BỘ CỔNG TRÊN ĐƯỜNG KHI ĐI QUA!" } },
        { "levelstart.hint_bridge", new[] { "CROSS BRIDGES STRAIGHT", "ĐI THẲNG QUA CẦU VƯỢT" } },
        { "levelstart.hint_gate", new[] { "GATES ONLY ALLOW ONE DIRECTION", "CỬA CHỈ CHO ĐI 1 CHIỀU" } },
        { "levelstart.hint_tunnel", new[] { "USE PAIRED TUNNELS TO WARP", "DÙNG HẦM ĐÔI ĐỂ DỊCH CHUYỂN" } },
        { "levelstart.hint_reversible_gate", new[] { "ARROWS FLIP DIRECTION AFTER PASSING", "CỔNG MŨI TÊN ĐẢO CHIỀU SAU KHI ĐI QUA" } },

        // AI Lab / Thesis Overlay
        { "ailab.title", new[] { "AI LAB", "AI LAB" } },
        { "ailab.hint", new[] { "AI HINT", "GỢI Ý AI" } },
        { "ailab.autoplay_on", new[] { "AUTO: ON", "TỰ CHƠI: BẬT" } },
        { "ailab.autoplay_off", new[] { "AUTO: OFF", "TỰ CHƠI: TẮT" } },
        { "ailab.random_maze", new[] { "RANDOM MAZE", "SINH MÊ CUNG" } },
        { "ailab.no_solution", new[] { "No solution found from current state", "Không tìm thấy lời giải từ trạng thái hiện tại" } },
    };

    public static int CurrentLanguage => Mathf.Clamp(GameSettingsService.LanguageIndex, 0, LanguageCount - 1);

    public static void SetLanguage(int index)
    {
        int clamped = ((index % LanguageCount) + LanguageCount) % LanguageCount;
        if (GameSettingsService.LanguageIndex == clamped)
        {
            OnLanguageChanged?.Invoke();
            return;
        }
        GameSettingsService.SetLanguageIndex(clamped);
        OnLanguageChanged?.Invoke();
    }

    public static void CycleLanguage(int delta)
    {
        SetLanguage(CurrentLanguage + delta);
    }

    public static string Get(string key)
    {
        if (string.IsNullOrEmpty(key)) return string.Empty;
        if (Table.TryGetValue(key, out string[] variants) && variants != null && variants.Length > 0)
        {
            int lang = Mathf.Clamp(CurrentLanguage, 0, variants.Length - 1);
            return variants[lang];
        }
        return key;
    }

    public static string Format(string key, params object[] args)
    {
        string template = Get(key);
        try
        {
            return string.Format(template, args);
        }
        catch
        {
            return template;
        }
    }
}
