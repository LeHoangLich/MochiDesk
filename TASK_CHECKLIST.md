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

---

## Cập nhật lộ trình MVP v1.0

- [x] **Task 4.0: Cập nhật `TASK_CHECKLIST.md` bổ sung lộ trình MVP v1.0**
  - **Mục tiêu:** Bổ sung toàn bộ 4 Giai đoạn (Giai đoạn 4–7) và danh sách Task tuần tự của bản MVP v1.0 vào `TASK_CHECKLIST.md` (giữ nguyên phần Tech Spike đã `[x]`).
  - **File / Module tác động:** `TASK_CHECKLIST.md`.
  - **Phụ thuộc:** Hoàn tất Tech Spike (PR #9).
  - **Cách kiểm chứng (DoD):** `TASK_CHECKLIST.md` hiển thị rõ đầy đủ các Task `[ ]` mới theo đúng thứ tự tuần tự; `git status` sạch.

---

## Giai đoạn 4: Lưu trữ cục bộ, Regex Sanitizer & Luồng Phiên tập trung (Local Data & Focus Core)

- [x] **Task 4.1: Hệ thống lưu trữ cài đặt & Cache AI cục bộ (`%LocalAppData%\MochiDesk\`)**
  - **Mục tiêu:** Lưu/đọc cấu hình người dùng (`UserSettings`: Blocklist tùy chỉnh, Whitelist vĩnh viễn, mức cà khịa, ngưỡng nhắc mặc định 3 phút, vị trí pet, bật/tắt khởi động cùng Windows, `DeviceId` ẩn danh ngẫu nhiên) và bộ đệm phân loại AI (`AiClassificationCache`, TTL 7 ngày theo khóa `process + sanitizedTitle + focusGoal`) dưới dạng JSON cục bộ an toàn (ghi atomic, tự phục hồi mặc định nếu file hỏng).
  - **File / Module tác động:** `src/MochiDesk.App/Models/UserSettings.cs`, `src/MochiDesk.App/Services/SettingsStore.cs`, `src/MochiDesk.App/Services/AiClassificationCache.cs`, `tests/MochiDesk.Tests/SettingsAndCacheTests.cs`.
  - **Phụ thuộc:** Task 4.0.
  - **Cách kiểm chứng (DoD):** Unit test pass 100% cho lưu/đọc JSON, khôi phục khi file rỗng/lỗi, cache hit/miss và hết hạn TTL.

- [x] **Task 4.2: Bộ lọc ẩn thông tin nhạy cảm (`Regex Sanitizer`) & Nhật ký *"Đã gửi gì đi"***
  - **Mục tiêu:** Xây dựng `TitleSanitizer` tự động xóa email, SĐT VN/quốc tế, dãy số dài >= 9 ký tự (số tài khoản/thẻ/CCCD), query/token trên URL và chuỗi tài liệu nhạy cảm ngay trên máy trước khi gọi AI; mở rộng `TransparencyLogService` thêm loại `AiSent` lưu nguyên văn payload đã lọc (chỉ giữ trong RAM phiên chạy, tự xóa khi thoát app).
  - **File / Module tác động:** `src/MochiDesk.App/Services/TitleSanitizer.cs`, `src/MochiDesk.App/Models/TransparencyLogEntry.cs`, `src/MochiDesk.App/Services/TransparencyLogService.cs`, `tests/MochiDesk.Tests/TitleSanitizerTests.cs`.
  - **Phụ thuộc:** Task 4.1.
  - **Cách kiểm chứng (DoD):** Unit test pass 100% với mẫu chứa email, SĐT, số tài khoản, URL token — khẳng định 0% thông tin nhạy cảm lọt qua đầu ra `Sanitize()`.

- [x] **Task 4.3: Động cơ Phiên tập trung (`FocusSessionService`) & Chế độ chờ ngoài phiên**
  - **Mục tiêu:** Quản lý vòng đời Phiên tập trung (mục tiêu phiên, thời lượng 25/45/60 phút hoặc tùy chỉnh, Bắt đầu / Tạm dừng / Kết thúc, đếm ngược, ngưỡng nhắc mặc định 3 phút). Khi chưa bật phiên, Mochi ở chế độ thư giãn (`Idle`) và không theo dõi/không làm phiền; đồng bộ Whitelist vĩnh viễn và Blocklist tùy chỉnh từ `SettingsStore`.
  - **File / Module tác động:** `src/MochiDesk.App/Models/FocusSession.cs`, `src/MochiDesk.App/Services/FocusSessionService.cs`, `src/MochiDesk.App/Services/FocusTrackerService.cs`, `src/MochiDesk.App/Services/PrivacyBlocklist.cs`, `src/MochiDesk.App/Services/LocalContextClassifier.cs`, `tests/MochiDesk.Tests/FocusSessionTests.cs`.
  - **Phụ thuộc:** Task 4.2.
  - **Cách kiểm chứng (DoD):** Unit test kiểm chứng vòng đời `Idle -> Running -> Paused -> Completed`, ngoài phiên không báo xao nhãng, trong phiên áp dụng đúng ngưỡng 3 phút và Blocklist/Whitelist bền vững.

---

## Giai đoạn 5: Backend Proxy AI (Cloudflare Workers + Gemini Flash-Lite) & Kết nối Client (AI Tier 2)

- [x] **Task 5.1: Backend Proxy AI trên Cloudflare Workers (`backend/mochi-ai-proxy`)**
  - **Mục tiêu:** Dựng Cloudflare Worker (TypeScript) nhận `POST /classify` gồm `{ deviceId, focusGoal, processName, sanitizedTitle }`, áp dụng giới hạn 30 lượt/thiết bị/ngày (theo ngày UTC), gọi Gemini Flash-Lite (qua secret `GEMINI_API_KEY`, không nhúng cứng key) trả về JSON `{ category: "Work" | "Distraction", reason }`, kèm kiểm tra độ dài dữ liệu đầu vào.
  - **File / Module tác động:** `backend/mochi-ai-proxy/package.json`, `backend/mochi-ai-proxy/tsconfig.json`, `backend/mochi-ai-proxy/wrangler.toml`, `backend/mochi-ai-proxy/src/index.ts`, `backend/mochi-ai-proxy/src/rateLimit.ts`, `backend/mochi-ai-proxy/src/geminiClient.ts`, `backend/mochi-ai-proxy/test/worker.test.ts`.
  - **Phụ thuộc:** Task 4.3.
  - **Cách kiểm chứng (DoD):** Build/typecheck TypeScript sạch; unit test Worker pass 100% (phân loại hợp lệ, chặn HTTP 429 khi vượt 30 lượt/ngày, chặn HTTP 400 khi payload sai/quá dài).

- [x] **Task 5.2: Tầng gọi AI Client (`AiProxyClient`) kèm Cache cục bộ & Fallback an toàn**
  - **Mục tiêu:** Chỉ gọi Proxy cho các cửa sổ `Ambiguous` trong Phiên tập trung theo đúng thứ tự: kiểm tra `AiClassificationCache` -> lọc `TitleSanitizer` -> gọi Cloudflare Worker (timeout 5 giây) -> lưu cache và ghi Nhật ký *"Đã gửi gì đi"*. Mọi tình huống mất mạng, timeout, HTTP 429 hết quota hoặc chưa cấu hình Proxy đều âm thầm fallback về luật cục bộ, không văng thông báo lỗi kỹ thuật.
  - **File / Module tác động:** `src/MochiDesk.App/Services/AiProxyClient.cs`, `src/MochiDesk.App/Services/FocusTrackerService.cs`, `tests/MochiDesk.Tests/AiProxyClientTests.cs`.
  - **Phụ thuộc:** Task 5.1.
  - **Cách kiểm chứng (DoD):** Unit test dùng mock `HttpMessageHandler` pass 100% cho 4 kịch bản: Cache hit (0 request), Proxy trả `Work`/`Distraction` + ghi log `AiSent`, HTTP 429 fallback mượt, mất mạng/timeout fallback mượt.

---

## Giai đoạn 6: Nâng cấp Giao diện MVP, Animation Mochi, Fullscreen Guard & System Tray

- [ ] **Task 6.1: Mochi Vector 2D có chuyển động nhẹ + Tự im lặng khi Fullscreen + Nhớ vị trí**
  - **Mục tiêu:** Nâng cấp tạo hình Mochi Vector 2D trong `PetWindow` với chuyển động nhẹ (nhịp thở, chớp mắt, trạng thái nghỉ `Idle`, tập trung `Working`, ngủ `Paused`, cầm bắp rang `Distracted`), lưu/khôi phục tọa độ kéo-thả theo `WorkArea` chuẩn DPI; bổ sung `FullscreenDetector` (Win32) để tự im lặng/ẩn bong bóng khi có ứng dụng toàn màn hình (họp/thuyết trình).
  - **File / Module tác động:** `src/MochiDesk.App/Services/FullscreenDetector.cs`, `src/MochiDesk.App/Views/PetWindow.xaml`, `src/MochiDesk.App/Views/PetWindow.xaml.cs`, `tests/MochiDesk.Tests/FullscreenDetectorTests.cs`.
  - **Phụ thuộc:** Task 5.2.
  - **Cách kiểm chứng (DoD):** `dotnet build` & `dotnet test` xanh; chạy thực tế trên Windows 11 xác nhận animation nhẹ không tăng CPU nhàn rỗi, mở lại app nhớ đúng vị trí pet, và không hiện bong bóng khi đang mở ứng dụng Fullscreen.

- [ ] **Task 6.2: Popover Phiên tập trung, Trung tâm Quyền riêng tư & Khay hệ thống (System Tray)**
  - **Mục tiêu:** Xây dựng đầy đủ giao diện tương tác MVP: (1) Popover bắt đầu/tạm dừng/kết thúc Phiên tập trung (mục tiêu + 25/45/60p + đếm ngược); (2) Trung tâm Quyền riêng tư & Cài đặt (thêm/xóa Blocklist & Whitelist, chỉnh ngưỡng nhắc 1–5 phút, bật/tắt *"Khởi động cùng Windows"*, và xem Nhật ký *"Đã gửi gì đi"*); (3) Biểu tượng System Tray ở khay góc dưới phải màn hình để mở nhanh / hiện lại Mochi / thoát app.
  - **File / Module tác động:** `src/MochiDesk.App/Services/StartupRegistrationService.cs`, `src/MochiDesk.App/Services/TrayIconService.cs`, `src/MochiDesk.App/Views/FocusSessionPopover.xaml/.cs`, `src/MochiDesk.App/Views/PrivacyCenterWindow.xaml/.cs`, `src/MochiDesk.App/Views/LogWindow.xaml/.cs`, `src/MochiDesk.App/App.xaml.cs`, `tests/MochiDesk.Tests/StartupRegistrationTests.cs`.
  - **Phụ thuộc:** Task 6.1.
  - **Cách kiểm chứng (DoD):** Chạy thông suốt toàn luồng người dùng cuối từ mở app -> bắt đầu phiên -> xao nhãng -> bấm *"Đang làm việc mà!"* -> mở Trung tâm Quyền riêng tư & System Tray; `dotnet test` pass 100%.

- [ ] **Task 6.3: Mở rộng kho thoại tiếng Việt & Kiểm thử tích hợp toàn luồng MVP**
  - **Mục tiêu:** Mở rộng kho câu thoại tiếng Việt tự nhiên (tối thiểu 15 câu/cấp độ x 3 cấp độ + lời chúc khi hoàn thành phiên), kiểm thử tích hợp toàn bộ tiêu chí nghiệm thu bản MVP và đo lại RAM/CPU bản Release.
  - **File / Module tác động:** `src/MochiDesk.App/Services/DialogueRepository.cs`, `tests/MochiDesk.Tests/DialogueAndViewsTests.cs`.
  - **Phụ thuộc:** Task 6.2.
  - **Cách kiểm chứng (DoD):** `dotnet build -c Release` 0 warnings/errors, 100% unit test pass, đo Private Memory < 80 MB và CPU nhàn rỗi ~0%.

---

## Giai đoạn 7: Đóng gói `.exe` Độc lập & Bộ Tài liệu Bàn giao Khách hàng

- [ ] **Task 7.1: Đóng gói Single-File Self-Contained `.exe` (`win-x64`) & Kiểm thử môi trường sạch**
  - **Mục tiêu:** Cấu hình publish `win-x64` (`PublishSingleFile=true`, `SelfContained=true`) và script đóng gói xuất 1 file `MochiDesk.exe` chạy độc lập không cần cài `.NET Runtime`; kiểm thử chạy từ thư mục sạch ở DPI 125%–150%.
  - **File / Module tác động:** `src/MochiDesk.App/MochiDesk.App.csproj`, `scripts/publish-win-x64.ps1`.
  - **Phụ thuộc:** Task 6.3.
  - **Cách kiểm chứng (DoD):** Chạy script xuất thành công `MochiDesk.exe` duy nhất, mở lên chạy đầy đủ tính năng không lỗi thiếu thư viện.

- [ ] **Task 7.2: Đóng gói Bộ tài liệu bàn giao (`.docx` khách hàng 0% IT có ảnh khoanh số + Tài liệu kỹ thuật nội bộ)**
  - **Mục tiêu:** Tách bạch hoàn toàn 2 gói tài liệu bàn giao: (1) `docs/handover/MochiDesk_Tai_Lieu_Ban_Giao.docx` đủ 7 phần bắt buộc, 0% thuật ngữ IT, ảnh chụp thật 100% có khung khoanh vùng & đánh số bước khớp hướng dẫn; (2) `docs/TECHNICAL_HANDOVER.md` dành cho kỹ thuật nội bộ (cấu trúc mã nguồn, lệnh build/publish, deploy Cloudflare Workers, biến môi trường `GEMINI_API_KEY` và cảnh báo trần chi phí *Billing Alert*).
  - **File / Module tác động:** `docs/handover/MochiDesk_Tai_Lieu_Ban_Giao.docx`, `docs/TECHNICAL_HANDOVER.md`, `README.md`.
  - **Phụ thuộc:** Task 7.1.
  - **Cách kiểm chứng (DoD):** Rà soát 100% trang file `.docx` (không lỗi dấu tiếng Việt, không méo/tràn ảnh, 0% từ IT sót lại), gửi đường dẫn để người dùng mở xem duyệt trực tiếp trước khi commit/PR vào `develop` -> `main`.
