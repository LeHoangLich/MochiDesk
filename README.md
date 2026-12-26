# MochiDesk v1.0 — Desktop Focus Companion (Windows 11)

**MochiDesk** là trợ lý thú cưng màn hình giúp người dùng văn phòng tập trung làm việc trên Windows 11 theo triết lý *Ambient Companion* & *Privacy-by-Default*.

## Tài liệu Bàn giao
- **Tài liệu Khách hàng (0% thuật ngữ IT, có ảnh chụp khoanh số từng bước):** [docs/handover/MochiDesk_Tai_Lieu_Ban_Giao.docx](docs/handover/MochiDesk_Tai_Lieu_Ban_Giao.docx)
- **Tài liệu Kỹ thuật & Vận hành nội bộ:** [docs/TECHNICAL_HANDOVER.md](docs/TECHNICAL_HANDOVER.md)

## Thành phần chính trong Repository
- `src/MochiDesk.App/`: Ứng dụng WPF `.NET 8` (`net8.0-windows`, `PerMonitorV2`, Single-File `MochiDesk.exe`).
- `tests/MochiDesk.Tests/`: Bộ kiểm thử xUnit (69 tests).
- `backend/mochi-ai-proxy/`: Backend Proxy Cloudflare Workers (TypeScript + Gemini Flash-Lite, rate-limit 30 lượt/thiết bị/ngày).
- `scripts/publish-win-x64.ps1`: Script kiểm thử Release và đóng gói `dist/win-x64/MochiDesk.exe`.

## Lệnh Build, Test & Đóng gói nhanh

```powershell
# Chạy toàn bộ 69 unit tests (.NET Release)
dotnet test MochiDesk.sln --configuration Release

# Chạy kiểm thử Backend Proxy (Vitest)
cd backend/mochi-ai-proxy; npm test; cd ../..

# Đóng gói file MochiDesk.exe độc lập (win-x64)
powershell -ExecutionPolicy Bypass -File scripts/publish-win-x64.ps1
```
