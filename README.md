# MochiDesk — Tech Spike (PoC Windows 11)

Bản nháp kỹ thuật (**Tech Spike / PoC**) cho **MochiDesk** — trợ lý thú cưng màn hình đồng hành tập trung trên Windows 11 theo triết lý *Ambient Companion* & *Privacy-by-Default* (chưa nối Backend Proxy / AI API).

## Công nghệ sử dụng
- **Nền tảng:** Windows 11 (64-bit), DPI-aware `PerMonitorV2`
- **Framework:** C# / WPF (`.NET 8` — `net8.0-windows`)
- **Theo dõi cửa sổ:** Event-driven qua Win32 `SetWinEventHook` (`EVENT_SYSTEM_FOREGROUND`, `EVENT_OBJECT_NAMECHANGE`) để giữ CPU nhàn rỗi ~0%
- **Chống cướp focus:** Win32 `WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE` + chặn `WM_MOUSEACTIVATE`

## Lệnh Build, Test & Chạy thử

```powershell
# Build bản Release
dotnet build MochiDesk.sln --configuration Release

# Chạy toàn bộ Unit Test
dotnet test MochiDesk.sln --configuration Release --no-build

# Chạy ứng dụng PoC
dotnet run --project src/MochiDesk.App --configuration Release
```

## Checklist Nghiệm thu Thủ công (Tech Spike)

1. **Vỏ hiển thị Pet trong suốt & Không cướp Focus:**
   - Vùng trống xung quanh nhân vật Mochi click xuyên 100% xuống các ứng dụng bên dưới.
   - Bấm giữ chuột trái vào thân Mochi để kéo-thả đổi vị trí; bấm chuột phải mở menu nhanh (*Tạm dừng*, *Mức độ cà khịa*, *Ẩn 1 giờ*, *Xem Nhật ký minh bạch*, *Thoát*).
   - Đang gõ trong Notepad / VS Code khi Mochi đổi trạng thái hoặc hiện bong bóng thoại không bị mất con trỏ bàn phím.
2. **Privacy Blocklist & Nhật ký minh bạch:**
   - Mở Zalo, Messenger, Telegram, hoặc cửa sổ trình duyệt *Incognito* / *Ẩn danh* / *InPrivate*.
   - Mở *Xem Nhật ký minh bạch*: hệ thống chỉ ghi `[Đã bỏ qua theo danh sách loại trừ]`, tuyệt đối không lưu tên tiến trình hay tiêu đề cửa sổ bị chặn.
3. **Phân loại cục bộ, Bong bóng cà khịa & Chống bắt nhầm:**
   - Mở Facebook / TikTok / Reddit quá **10 giây** (ngưỡng rút gọn phục vụ PoC): Mochi đổi trạng thái và hiện bong bóng thoại tiếng Việt theo mức độ đã chọn (*Hiền lành* / *Bạn thân nhắc bài* / *Cà khịa mặn*).
   - Bấm nút **"Đang làm việc mà!"** trên bong bóng để đưa cửa sổ đó vào Session Whitelist ngay lập tức.
