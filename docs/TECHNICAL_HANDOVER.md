# MochiDesk v1.0 — Tài liệu Kỹ thuật & Vận hành Nội bộ (Technical Handover)

> **Lưu ý:** Tài liệu này dành riêng cho lập trình viên và người quản trị hệ thống. Tài liệu bàn giao cho khách hàng cuối (0% thuật ngữ IT) nằm riêng tại [`docs/handover/MochiDesk_Tai_Lieu_Ban_Giao.docx`](handover/MochiDesk_Tai_Lieu_Ban_Giao.docx).

---

## 1. Cấu trúc Mã nguồn & Kiến trúc

```text
D:\MochiDesk
├── MochiDesk.sln
├── TASK_CHECKLIST.md
├── scripts/
│   └── publish-win-x64.ps1                # Script test Release & đóng gói Single-File MochiDesk.exe
├── src/MochiDesk.App/                     # Ứng dụng Windows 11 (C# / WPF .NET 8, PerMonitorV2)
│   ├── Models/                            # WindowContext, ActivityCategory, FocusSession, UserSettings, TransparencyLogEntry
│   ├── Services/
│   │   ├── ActiveWindowMonitor.cs         # Event-driven Win32 SetWinEventHook (CPU ~0% khi nhàn rỗi)
│   │   ├── PrivacyBlocklist.cs            # Blocklist mặc định + tùy chỉnh (bỏ qua & ẩn danh tuyệt đối)
│   │   ├── TitleSanitizer.cs              # Regex Sanitizer xóa email, SĐT, số >= 9 chữ số, URL query, secret
│   │   ├── LocalContextClassifier.cs      # Luật cục bộ (Work/Distraction/Ambiguous) + Session/Permanent Whitelist
│   │   ├── AiClassificationCache.cs       # Cache JSON cục bộ (TTL 7 ngày) tại %LocalAppData%\MochiDesk\ai-cache.json
│   │   ├── AiProxyClient.cs               # Gọi Cloudflare Proxy (timeout 5s), fallback im lặng khi offline/429
│   │   ├── FocusSessionService.cs         # Vòng đời Phiên tập trung (Idle/Running/Paused/Completed)
│   │   ├── FocusTrackerService.cs         # Điều phối luồng nhận diện & đếm ngưỡng xao nhãng
│   │   ├── FullscreenDetector.cs          # Win32 SHQueryUserNotificationState chặn nhắc khi Fullscreen
│   │   ├── SettingsStore.cs               # Lưu/đọc atomic %LocalAppData%\MochiDesk\settings.json
│   │   ├── StartupRegistrationService.cs  # HKCU\Software\Microsoft\Windows\CurrentVersion\Run
│   │   ├── TrayIconService.cs             # System Tray (NotifyIcon)
│   │   └── DialogueRepository.cs          # 45 câu thoại tiếng Việt (3 mức) + 5 mẫu chúc mừng hoàn thành
│   └── Views/                             # PetWindow, SpeechBubbleControl, FocusSessionPopover, PrivacyCenterWindow, LogWindow
├── tests/MochiDesk.Tests/                 # 69 unit tests xUnit (bao gồm STA UI tests)
└── backend/mochi-ai-proxy/                # Cloudflare Workers (TypeScript) + Gemini Flash-Lite
```

---

## 2. Build, Kiểm thử & Đóng gói `.exe` từ đầu

### Yêu cầu môi trường
- Windows 11 (64-bit)
- `.NET SDK 8.0+` (đã xác nhận build tốt trên `.NET SDK 10.0.401` với target `net8.0-windows`)
- `Node.js 20+` (chỉ cần nếu chỉnh sửa/deploy Backend Proxy)

### Lệnh Build, Test & Publish

```powershell
# 1. Build Release & chạy toàn bộ 69 unit tests .NET
dotnet build MochiDesk.sln --configuration Release
dotnet test MochiDesk.sln --configuration Release --no-build

# 2. Kiểm thử Cloudflare Worker (5 tests Vitest)
cd backend/mochi-ai-proxy
npm install
npm run typecheck
npm test

# 3. Đóng gói Single-File Self-Contained win-x64 -> dist/win-x64/MochiDesk.exe
cd ../..
powershell -ExecutionPolicy Bypass -File scripts/publish-win-x64.ps1
```

File đầu ra duy nhất: `dist\win-x64\MochiDesk.exe` (~68.3 MB, tự chứa `.NET 8 Runtime`).

---

## 3. Triển khai Backend Proxy AI (Cloudflare Workers + Gemini Flash-Lite)

### 3.1. Cấu hình Cloudflare KV & Secret
Trong `backend/mochi-ai-proxy/wrangler.toml`:
1. Tạo KV namespace cho bộ đếm hạn mức theo ngày:
   ```powershell
   npx wrangler kv namespace create QUOTA_KV
   ```
2. Bỏ chú thích khối `[[kv_namespaces]]` trong `wrangler.toml` và điền `id` vừa nhận.
3. Gắn `GEMINI_API_KEY` (gói trả phí **Pay-as-you-go** để Google không dùng dữ liệu huấn luyện) bằng secret CLI — **tuyệt đối không commit key vào Git**:
   ```powershell
   npx wrangler secret put GEMINI_API_KEY
   ```
4. Deploy Worker:
   ```powershell
   npm run deploy
   ```
5. Dán URL `https://<worker-subdomain>.workers.dev/classify` vào mục **Địa chỉ máy chủ phân loại AI** trong *Trung tâm Quyền riêng tư & Cài đặt* của `MochiDesk` (hoặc cấu hình sẵn `AiProxyEndpoint` trong `UserSettings`).

### 3.2. Biến môi trường trên Worker
| Biến | Loại | Giá trị mặc định | Mô tả |
| :--- | :--- | :--- | :--- |
| `GEMINI_API_KEY` | Secret (`wrangler secret`) | *(Bắt buộc)* | API key Gemini gói trả phí |
| `GEMINI_MODEL` | `[vars]` | `gemini-2.5-flash-lite` | Model nhẹ chi phí thấp |
| `DAILY_LIMIT_PER_DEVICE` | `[vars]` | `30` | Trần lượt gọi AI/thiết bị/ngày UTC |
| `QUOTA_KV` | KV Binding | *(Tùy chọn)* | Lưu bộ đếm quota bền vững theo ngày UTC |

---

## 4. Cảnh báo Trần Chi phí AI (Billing Alert — Bắt buộc)

Dù client đã lọc **80–90%** qua luật cục bộ + cache 7 ngày và Worker chặn cứng **30 lượt/thiết bị/ngày**, quản trị viên vẫn bắt buộc thiết lập 2 lớp bảo vệ chi phí trên Google Cloud Console:
1. **Google Cloud Billing Budget & Alerts:**
   - Truy cập *Google Cloud Console → Billing → Budgets & alerts*.
   - Tạo Budget theo tháng cho Project chứa `GEMINI_API_KEY` (ví dụ ngưỡng `$5` hoặc `$10` cho giai đoạn đầu) và đặt cảnh báo email tại **50%**, **90%**, **100%**.
2. **Gemini API Quotas (RPM / RPD):**
   - Trong *APIs & Services → Generative Language API → Quotas*, giới hạn *Requests per minute* (ví dụ `60 RPM`) để chặn trường hợp bất thường ngay cả khi Worker bị gọi dồn dập.
