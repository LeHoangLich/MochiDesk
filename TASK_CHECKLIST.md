# TASK CHECKLIST — MochiDesk Tech Spike (PoC Windows 11)

> **Quy tắc khóa tuần tự:** Luôn đọc file này trên nhánh `develop` mới nhất và thực hiện đúng **Task `[ ]` đầu tiên** từ trên xuống dưới. Tuyệt đối không nhảy giai đoạn hoặc làm Task sau khi Task trước chưa hoàn thành và chưa được Merge PR vào `develop`.

---

## Khởi đầu: Khóa Checklist & Vệ sinh Repo

- [x] **Task 0.1: Đóng gói `TASK_CHECKLIST.md` & Khôi phục `.gitignore`**
  - **Mục tiêu:** Tạo file `TASK_CHECKLIST.md` tại gốc dự án theo đúng kế hoạch đã chốt; khôi phục và cập nhật `.gitignore` (bỏ qua `bin/`, `obj/`, `.vs/`, file lock Word `~$*.docx`).
  - **File / Module tác động:** `TASK_CHECKLIST.md`, `.gitignore`.
  - **Phụ thuộc:** Không (Task đầu tiên).
  - **Cách kiểm chứng (DoD):** `TASK_CHECKLIST.md` đủ 3 giai đoạn và danh sách Task tuần tự; `git status` không còn báo rác file lock Word hay file build .NET.

---

## Giai đoạn 1: Nền tảng & Lõi đọc ngữ cảnh cục bộ (Core Engine)

- [x] **Task 1.1: Khởi tạo Solution WPF (.NET 8) & Project Unit Test**
  - **Mục tiêu:** Dựng cấu trúc Solution gồm app WPF `net8.0-windows` (bật `PerMonitorV2` DPI-aware để không lệch tọa độ trên màn hình 125%–150%) và project test xUnit.
  - **File / Module tác động:** `MochiDesk.sln`, `src/MochiDesk.App/MochiDesk.App.csproj`, `src/MochiDesk.App/App.xaml`, `src/MochiDesk.App/App.xaml.cs`, `src/MochiDesk.App/app.manifest`, `tests/MochiDesk.Tests/MochiDesk.Tests.csproj`.
  - **Phụ thuộc:** Task 0.1.
  - **Cách kiểm chứng (DoD):** `dotnet build` và `dotnet test` xanh 100%, không lỗi cấu hình; chạy thử `dotnet run` mở được tiến trình WPF nền.

- [x] **Task 1.2: Bộ theo dõi cửa sổ Event-Driven (Win32 `SetWinEventHook`)**
  - **Mục tiêu:** Đọc tên tiến trình (`ProcessName`) và tiêu đề cửa sổ đang active (`WindowTitle`) bằng cơ chế lắng nghe sự kiện hệ điều hành (`EVENT_SYSTEM_FOREGROUND`, `EVENT_OBJECT_NAMECHANGE`) thay vì polling vòng lặp; tự bỏ qua cửa sổ của chính MochiDesk và giải phóng hook sạch khi thoát.
  - **File / Module tác động:** `src/MochiDesk.App/Models/WindowContext.cs`, `src/MochiDesk.App/Services/NativeWindowInterop.cs`, `src/MochiDesk.App/Services/ActiveWindowMonitor.cs`.
  - **Phụ thuộc:** Task 1.1.
  - **Cách kiểm chứng (DoD):** `dotnet build` xanh; chuyển qua lại giữa các ứng dụng và đổi tab trình duyệt phát sự kiện chính xác `ProcessName` + `WindowTitle`, CPU lúc đứng yên ~0%, thoát app không treo tiến trình.

---

## Giai đoạn 2: Quyền riêng tư, Bộ luật cục bộ & Chống bắt nhầm (Privacy & Logic)

- [x] **Task 2.1: Danh sách loại trừ mặc định (Privacy Blocklist) & Nhật ký minh bạch ẩn danh**
  - **Mục tiêu:** Cài đặt Blocklist mặc định tại máy (Zalo, Messenger, Telegram, Discord, trình quản lý mật khẩu, từ khóa ẩn danh EN + VI: `Incognito`, `Ẩn danh`, `InPrivate`, `Private Browsing`...). Hễ khớp Blocklist thì bỏ qua tuyệt đối, **không lưu tên tiến trình hay tiêu đề** vào Nhật ký (chỉ ghi mốc thời gian + nhãn `[Đã bỏ qua theo danh sách loại trừ]`). Xây `TransparencyLogService` lưu lịch sử trong RAM (ring buffer).
  - **File / Module tác động:** `src/MochiDesk.App/Models/TransparencyLogEntry.cs`, `src/MochiDesk.App/Services/PrivacyBlocklist.cs`, `src/MochiDesk.App/Services/TransparencyLogService.cs`, `tests/MochiDesk.Tests/PrivacyBlocklistTests.cs`.
  - **Phụ thuộc:** Task 1.2.
  - **Cách kiểm chứng (DoD):** Unit test pass 100% cho các ca Zalo/Messenger/Incognito/Ẩn danh; khẳng định không có bất kỳ chuỗi nhạy cảm nào xuất hiện trong log entry của các app bị chặn.

- [x] **Task 2.2: Bộ phân loại luật cục bộ (Local Rule Engine) & Whitelist nhanh chống bắt nhầm**
  - **Mục tiêu:** Phân loại cửa sổ không thuộc Blocklist thành 3 nhóm (`Work`, `Distraction`, `Ambiguous`) bằng bộ luật cục bộ mẫu; cài đặt **Local Whitelist trong phiên** (phục vụ nút *"Đang làm việc mà!"*) để người dùng ghi đè ngay ca bị bắt nhầm sang `Work`; kèm bộ đếm ngưỡng thời gian xao nhãng (cho phép đặt ngưỡng ngắn ~10 giây trong chế độ Tech Spike để dễ nghiệm thu).
  - **File / Module tác động:** `src/MochiDesk.App/Models/ActivityCategory.cs`, `src/MochiDesk.App/Services/LocalContextClassifier.cs`, `src/MochiDesk.App/Services/FocusTrackerService.cs`, `tests/MochiDesk.Tests/LocalContextClassifierTests.cs`.
  - **Phụ thuộc:** Task 2.1.
  - **Cách kiểm chứng (DoD):** Unit test pass 100% cho ca Work (VS Code, Word, Excel...), Distraction (Facebook, TikTok, Reddit...), Ambiguous (YouTube), và ca Whitelist chuyển trạng thái tức thì về `Work`.

---

## Giai đoạn 3: Giao diện Pet trong suốt, Phản hồi cà khịa & Nghiệm thu PoC

- [x] **Task 3.1: Cửa sổ Pet trong suốt Always-on-top, Click-through & Không cướp Focus**
  - **Mục tiêu:** Dựng cửa sổ Pet (`AllowsTransparency="True"`, `Topmost="True"`, Win32 `WS_EX_NOACTIVATE` + `WS_EX_TOOLWINDOW`) với tạo hình 2D placeholder cho 3 trạng thái (`Working`, `Sleeping/Paused`, `Distracted`). Vùng trống click xuyên 100% xuống app dưới; bấm trúng thân pet kéo-thả đổi vị trí (tính theo `WorkArea` chuẩn DPI) và click phải mở menu nhanh (*Tạm dừng*, *Ẩn 1 giờ*, *Xem Nhật ký*, *Thoát*).
  - **File / Module tác động:** `src/MochiDesk.App/Services/Win32WindowStyles.cs`, `src/MochiDesk.App/Views/PetWindow.xaml`, `src/MochiDesk.App/Views/PetWindow.xaml.cs`.
  - **Phụ thuộc:** Task 2.2.
  - **Cách kiểm chứng (DoD):** Chạy thực tế trên Windows 11: click xuyên vùng trống quanh pet 100% không khựng; kéo thả thân pet mượt; đang gõ trong Notepad/VS Code khi pet đổi trạng thái không bị mất con trỏ bàn phím; không bị thanh Taskbar che ở DPI 125%/150%.

- [x] **Task 3.2: Bong bóng thoại cà khịa tiếng Việt, nút *"Đang làm việc mà!"* & Cửa sổ Nhật ký**
  - **Mục tiêu:** Xây kho câu thoại tiếng Việt nội bộ (3 mức: *Hiền lành* / *Bạn thân nhắc bài* / *Cà khịa mặn* đổi được từ menu pet); hiển thị bong bóng thoại cạnh pet tự ẩn mượt mà **không cướp focus**, có nút 1 chạm *"Đang làm việc mà!"* nối vào Local Whitelist; và dựng `LogWindow` hiển thị minh bạch các sự kiện đã đọc/phân loại/bỏ qua ẩn danh.
  - **File / Module tác động:** `src/MochiDesk.App/Services/DialogueRepository.cs`, `src/MochiDesk.App/Views/SpeechBubbleControl.xaml`, `src/MochiDesk.App/Views/SpeechBubbleControl.xaml.cs`, `src/MochiDesk.App/Views/LogWindow.xaml`, `src/MochiDesk.App/Views/LogWindow.xaml.cs`.
  - **Phụ thuộc:** Task 3.1.
  - **Cách kiểm chứng (DoD):** Khi xao nhãng quá ngưỡng, pet đổi trạng thái + hiện bong bóng tiếng Việt rồi tự ẩn không cướp focus; bấm *"Đang làm việc mà!"* tắt nhắc nhở và ghi nhận Whitelist; `LogWindow` hiển thị đúng và ẩn hoàn toàn tiêu đề của Blocklist.

- [x] **Task 3.3: Tích hợp hoàn chỉnh Tech Spike & Nghiệm thu hiệu năng PoC**
  - **Mục tiêu:** Nối trọn luồng đầu-cuối trong `App.xaml.cs`, kiểm tra vòng đời tài nguyên khi thoát app, đo RAM/CPU thực tế trên Task Manager và cập nhật hướng dẫn chạy/kiểm thử PoC trong `README.md`.
  - **File / Module tác động:** `src/MochiDesk.App/App.xaml.cs`, `README.md`.
  - **Phụ thuộc:** Task 3.2.
  - **Cách kiểm chứng (DoD):** `dotnet build` & `dotnet test` xanh 100%; RAM mục tiêu dưới 80 MB, CPU nhàn rỗi ~0%; đạt đủ 3 tiêu chí nghiệm thu Tech Spike của khách hàng + 3 điều chỉnh đã chốt.
