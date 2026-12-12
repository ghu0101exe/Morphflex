# Kế hoạch triển khai MORPHFLEX v0.2.0 trên Windows

> Thực hiện theo từng task trên feat/windows-integration. Mỗi task có tiêu chí hoàn tất để review độc lập.

**Mục tiêu** — Hoàn thành MF-017 đến MF-021 trên nhánh Developer B và phối hợp Developer A thực hiện MF-026.

**Kiến trúc** — Giữ dashboard WPF và launcher hiện tại. Tray Agent Win32 x64 hoạt động độc lập, gọi Core Bridge qua pipe riêng khi có thao tác cần dữ liệu. Build Bridge từ checkout Core riêng ở commit đã chốt, rồi kiểm thử cùng ứng dụng Windows.

**Công cụ** — MSVC x64, Windows SDK, .NET 10 x64, PowerShell 7, Windows 10 và 11 x64.

[Đặc tả v0.2](../../requirements/V0.2-NATIVE-FLEET.md) · [Phân công](../../BACKLOG.md) · [Onboarding](../../handoff/DEVELOPER-B-ONBOARDING.md) · [Giao thức Bridge](../../architecture/TRAY_PROTOCOL.md)

## Phạm vi và điểm xuất phát

- Checkout sạch tại 383e99e, trùng ref theo dõi origin/feat/windows-integration. Kiểm tra ancestry với nhánh foundation đã đạt. Nhánh có script kiểm tra giao thức và tài liệu tích hợp.
- B sở hữu Tray Agent, flyout, giao diện appearance, các điểm đóng và kích hoạt dashboard, cùng Shortcuts.cs. A sở hữu Core, Bridge, database, quota và vòng đời phiên AI. Hai người review thay đổi giao thức, đóng gói và nghiệm thu.
- B giữ nguyên nguồn Morphflex-logo.png và dùng Morphflex.ico cho sản phẩm. Seat dùng hình provider khi có, có tùy chỉnh và giữ nguyên UUID.
- Mỗi lượt kiểm thử dùng runtime riêng và dữ liệu giả lập. Hạn mức chỉ gọi provider khi người dùng yêu cầu. Thao tác với phiên dựa trên xác minh Windows Job Object và log dùng mã sự kiện cố định.
- Sau thay đổi mã, build Release và chạy Morphflex.Tests.exe theo AGENTS.md. Chạy thêm tiêu chí của task đang làm.

## 0. Chạy lại baseline trong môi trường phát triển

**Phụ thuộc** — Không có. **Dùng** — Morphflex.sln, scripts/Test-TrayBridgeContract.ps1, hướng dẫn Developer B.

- [x] Kiểm tra .NET 10 x64, PowerShell 7, MSVC x64 và Windows SDK trong môi trường build.
- [x] Chạy build Release và bộ regression của nhánh Windows trong runtime kiểm thử riêng.
- [x] Publish Bridge từ checkout Core riêng tại 45752d934c717d75a6d7d2f573946a546abaebc0 vào thư mục .tooling/tray-bridge-v1 theo onboarding.
- [x] Chạy Test-TrayBridgeContract.ps1 với Bridge vừa publish. Hoàn tất khi build và regression Windows đạt, cả tám xác nhận hợp đồng phía B đạt và phiên bản công cụ được ghi lại.

Xác minh ngày 12/12/2026 trên Windows x64 build 26300. .NET SDK 10.0.405, Desktop Runtime 10.0.16, PowerShell 7.6.6, MSVC 14.51.36231 và Windows SDK 10.0.26100.0. Build Release đạt với 0 cảnh báo và 0 lỗi, regression 15/15 và kiểm tra Bridge 8/8. Nhật ký cục bộ nằm trong .tooling/task0-verification.

## 1. Kết nối Tray Agent với Bridge v1

**Phụ thuộc** — Task 0. **Dự kiến thêm** — dự án native src/Morphflex.TrayAgent và BridgeClient.h/.cpp trong dự án đó. **Bàn giao** — Client bất đồng bộ cho snapshot, refresh, previewHibernate, activationTarget, hibernate và setPreferences.

- [x] Mở Bridge bằng đường dẫn tuyệt đối cùng thư mục ứng dụng, truyền runtime root, chỉ cho kế thừa handle cần dùng và chạy một trao đổi qua stdin/stdout nhị phân mỗi process.
- [x] Xử lý frame little-endian và UTF-8, giới hạn request 16 KiB, response 2 MiB, đọc từng phần và kiểm tra version 1. Dùng watchdog độc lập theo thời hạn trong giao thức.
- [x] Giữ snapshot hợp lệ gần nhất khi Bridge lỗi. Sau timeout của thao tác có tác dụng phụ, nạp snapshot mới trước khi cho phép thử lại.
- [x] Hoàn tất khi client gọi được Bridge thật và ứng xử đúng với Bridge thiếu, frame bị cắt, sai version, quá giới hạn và timeout. Xác nhận luồng giao diện vẫn phản hồi và chỉ helper do client mở mới bị thu dọn khi treo.

Xác minh ngày 12/12/2026 trên Windows x64 build 26300. Thư viện native build qua MSBuild riêng để giữ lệnh build .NET của solution. Đạt cả 5 nhóm smoke native, regression .NET 15/15 và hợp đồng Bridge 8/8. Nhật ký nằm trong .tooling/task1-verification.

## 2. MF-017 và phần tương tác MF-019 — Biểu tượng Tray

**Phụ thuộc** — Dự án native từ Task 1. **Dự kiến thêm** — TrayIcon.h/.cpp và resource icon trong src/Morphflex.TrayAgent. **Bàn giao** — Callback Shell, trình đơn, tooltip và tín hiệu mở/đóng flyout.

- [ ] Đăng ký một icon bằng cửa sổ top-level ẩn và Morphflex.ico. Giới hạn một instance theo user và runtime root chuẩn hóa. Khôi phục icon sau thông báo TaskbarCreated.
- [ ] Dùng khoảng double-click của Windows để xử lý single-click và hủy thao tác đang chờ khi double-click. Nối phím và chuột vào cùng các lệnh.
- [ ] Thêm menu Open MORPHFLEX, Quick Fleet Overview, Refresh active seat quotas, Hibernate Fleet, Settings và Exit Tray Agent. Tooltip dùng các số đếm sẵn có từ snapshot và loại thông tin tài khoản.
- [ ] Hoàn tất khi menu và keyboard hoạt động, hai instance cùng root chỉ tạo một icon, hai root riêng chạy độc lập, và double-click không kích hoạt lại flyout do timer cũ. Task 6 kiểm tra lại với Explorer restart thật.

## 3. MF-018 — Quick Fleet Flyout và thao tác với phiên

**Phụ thuộc** — Task 1–2. **Dự kiến thêm** — FleetFlyout.h/.cpp trong src/Morphflex.TrayAgent. **Bàn giao** — Flyout sử dụng snapshot và các thao tác qua Bridge.

- [ ] Dựng cửa sổ 340–400 DIPs bám icon Tray và nằm trong vùng làm việc của màn hình. Hỗ trợ focus, Escape, click ngoài, mở dashboard và cuộn tối đa theo chiều cao khả dụng.
- [ ] Vẽ snapshot cũ ngay khi có, rồi yêu cầu snapshot mới bất đồng bộ. Xếp phiên hoạt động lên đầu, cho thu gọn standby, hiển thị nguồn và thời điểm quan sát quota, trạng thái thiếu hoặc cũ, countdown, cảnh báo và tài nguyên tách riêng giữa MORPHFLEX và phiên AI. Dùng alias trong chế độ riêng tư.
- [ ] Nối refresh theo yêu cầu và đưa cửa sổ phiên lên trước thông qua activationTarget. Kiểm tra lại PID và thời điểm tạo process của HWND ngay trước khi kích hoạt.
- [ ] Dùng previewHibernate để hiện phiên cần duyệt và cảnh báo công việc chưa lưu. Chỉ gửi các cặp seatId/sessionId người dùng đã duyệt. Phiên thay thế phải được duyệt lại.
- [ ] Hoàn tất với fixture 100 seat, quota null/cũ và riêng tư, điều hướng bàn phím, DPI 100/150/200%, hai màn hình, đích kích hoạt cũ và hibernation có cả phiên được quản lý lẫn cửa sổ ngoài MORPHFLEX.

## 4. MF-019 — Vòng đời Tray, dashboard và launcher

**Phụ thuộc** — Task 1–3. **Sửa** — src/Morphflex.App/App.xaml.cs, MainWindow.xaml.cs, Pages.cs và tài nguyên ngôn ngữ theo các điểm tích hợp hiện có. **Dự kiến thêm** — TrayLifecycle.h/.cpp ở phía ứng dụng native.

- [ ] Áp dụng Close, Minimize to Tray và Ask tại điểm đóng dashboard. Chỉ thoát hẳn PID dashboard sau khi Tray Agent báo đã sẵn sàng. Khi Tray lỗi, giữ dashboard hoạt động và báo trạng thái.
- [ ] Nối mở hoặc kích hoạt dashboard từ Tray, đồng thời đóng flyout. Áp dụng tự khởi động khi đăng nhập theo lựa chọn người dùng, mặc định tắt. Ghi cách giữ icon hiển thị qua thiết lập overflow của Windows.
- [ ] Hoàn tất khi xác minh Full Mode, Tray Mode, Launcher Only và Full Exit bằng trạng thái process thực. Thoát Tray và Full Exit giữ các phiên AI đang chạy.

## 5. MF-020 — Seat Appearance Editor

**Phụ thuộc** — Có thể làm độc lập sau Task 0. Ghép vào flyout sau Task 3. **Sửa** — phần editor trong Pages.cs, SeatIcon.cs, AccountView.cs, tài nguyên ngôn ngữ và Morphflex.Platform/Shortcuts.cs theo ranh giới đã phân công.

- [ ] Thêm mặc định theo provider, fallback nhận diện MORPHFLEX, badge, màu/viền/nền, preview và reset.
- [ ] Xác thực định dạng PNG/ICO, kích thước và đường dẫn, rồi lưu trong runtime riêng. Chốt cách đọc appearance giữa dashboard và Tray với A nếu cần chạm storage chung. Dùng UUID để tra cứu ở flyout.
- [ ] Sinh ICO đa kích cỡ cho shortcut, đồng bộ hình trên dashboard và flyout. Giữ nguyên UUID và AppUserModelID của Shell Link khi sửa alias hoặc appearance.
- [ ] Hoàn tất khi preview, apply, restart, reset và cập nhật shortcut đều đúng với seat cũ và mới. Fixture bao gồm PNG/ICO không hợp lệ, đường dẫn ngoài runtime cho dữ liệu đã lưu và kiểm tra icon ở cỡ 16–32 px.

## 6. MF-021 — Danh tính Taskbar và tương thích theo provider

**Phụ thuộc** — Có thể khảo sát sớm sau Task 0. Chạy xác nhận tích hợp sau Task 2–5. **Cập nhật** — docs/architecture/PROVIDER_CAPABILITIES.md và báo cáo nghiệm thu.

- [ ] Xác minh tài liệu công khai trước khi đổi hành vi provider. Dùng hai seat giả lập cùng adapter có icon khác nhau và kiểm tra độc lập shortcut, nhóm cửa sổ thật, activation, pin và relaunch.
- [ ] Triển khai danh tính cửa sổ thật ở adapter có cơ chế được tài liệu hỗ trợ. Ghi mức hỗ trợ hoặc tình trạng chưa kiểm thử theo từng adapter.
- [ ] Hoàn tất khi có bằng chứng riêng trên Windows 10 và 11. Kiểm tra khả năng phục hồi sau Explorer restart thật và ghi cấu hình màn hình, DPI, phiên bản Windows và adapter.

## 7. MF-026 — Đóng gói và nghiệm thu cùng Developer A

**Phụ thuộc** — Task 0–6. **Cập nhật** — scripts/Publish-Morphflex.ps1, docs/testing/V0.2-TRAY-ACCEPTANCE.md và docs/PROJECT_STATUS.md ở cột mốc tích hợp.

- [ ] Phối hợp A đóng gói Tray Agent, toàn bộ payload Bridge, dashboard, launcher và tài nguyên từ bản được review. Xác minh checksum và chạy từ ZIP giải nén mới.
- [ ] Chạy đủ 25 mục nghiệm thu trên Windows 10 và 11 với runtime riêng. Thu ảnh icon/flyout, phiên bản, kết quả kiểm tra riêng tư và phạm vi đóng phiên. Dùng đúng các trạng thái trong ma trận.
- [ ] Đo working set Tray resident với mục tiêu dưới 10 MB, CPU khi rảnh, flyout mở, dashboard riêng, tổng tiến trình, độ trễ mở và độ ổn định sau nhiều lần đóng/mở. Đo bản tích hợp bằng số liệu thô.
- [ ] Cập nhật trạng thái và các mục còn vướng. Chuẩn bị PR Windows theo thứ tự tích hợp của foundation, kèm bằng chứng build và kiểm thử.

## Các ca cần xem kỹ khi review

- Bridge thiếu hoặc phản hồi hỏng trong lúc mở flyout — Task 1.
- Double-click trong khi single-click đang chờ — Task 2.
- HWND hoặc phiên đổi giữa snapshot, preview và thao tác — Task 3.
- Tray chưa sẵn sàng khi dashboard nhận yêu cầu đóng — Task 4.
- Icon nhập sai định dạng hoặc thay đổi alias làm đổi danh tính shortcut — Task 5.
