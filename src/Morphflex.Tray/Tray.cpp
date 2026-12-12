#include "Bridge.hpp"
#include <windowsx.h>
#include <shellapi.h>
#include <shellscalingapi.h>
#include <psapi.h>
#include <algorithm>
#include <array>
#include <cmath>
#include <cstdio>
#include <ctime>
#include <mutex>
#include <optional>
#include <thread>
#include <vector>

using namespace morphflex;

namespace {
constexpr wchar_t HostClass[] = L"Morphflex.Tray.Host.v1";
constexpr wchar_t FlyoutClass[] = L"Morphflex.Tray.Flyout.v1";
constexpr UINT Notify = WM_APP + 10;
constexpr UINT IsReady = WM_APP + 11;
constexpr UINT Completed = WM_APP + 12;
constexpr UINT ClickTimer = 1, ClockTimer = 2, RecoveryTimer = 3;
constexpr UINT IconId = 1;
enum Control { Rows = 100, Details, Dashboard, Refresh, Hibernate, Activate, CloseSeat, Standby, CancelReview, Approve, ExitTray };
enum class Operation { Snapshot, Refresh, Preview, Hibernate, Activate };
constexpr COLORREF Canvas = RGB(13, 15, 19), Surface = RGB(25, 29, 37), ControlFace = RGB(34, 40, 51);
constexpr COLORREF Primary = RGB(241, 243, 245), Muted = RGB(168, 176, 190), Line = RGB(50, 58, 72);
constexpr COLORREF Accent = RGB(255, 171, 114), Focus = RGB(255, 193, 153), Good = RGB(74, 222, 128);
constexpr COLORREF Warning = RGB(251, 191, 70), Selected = RGB(53, 37, 29);

std::wstring DisplayDate(const SYSTEMTIME& local) {
    wchar_t date[60]{}, clock[40]{};
    GetDateFormatEx(LOCALE_NAME_USER_DEFAULT, DATE_SHORTDATE, &local, nullptr, date, static_cast<int>(std::size(date)), nullptr);
    GetTimeFormatEx(LOCALE_NAME_USER_DEFAULT, TIME_NOSECONDS, &local, nullptr, clock, static_cast<int>(std::size(clock)));
    return std::wstring(date) + L" " + clock;
}

std::optional<uint64_t> TimeStamp(const std::string& text) {
    SYSTEMTIME system{};
    int read = 0;
    if (sscanf_s(text.c_str(), "%4hu-%2hu-%2huT%2hu:%2hu:%2hu%n", &system.wYear,
        &system.wMonth, &system.wDay, &system.wHour, &system.wMinute, &system.wSecond, &read) != 6) return {};
    int offset = 0;
    auto zone = text.find_first_of("+-", read);
    if (zone != std::string::npos) {
        int hours = 0, minutes = 0;
        if (sscanf_s(text.c_str() + zone + 1, "%2d:%2d", &hours, &minutes) != 2 || hours > 14 || minutes >= 60) return {};
        offset = (hours * 60 + minutes) * (text[zone] == '-' ? -1 : 1);
    }
    FILETIME file{};
    if (!SystemTimeToFileTime(&system, &file)) return {};
    auto utc = ((static_cast<int64_t>(file.dwHighDateTime) << 32) | file.dwLowDateTime) - static_cast<int64_t>(offset) * 600'000'000;
    return utc < 0 ? std::optional<uint64_t>{} : static_cast<uint64_t>(utc);
}

std::wstring Date(const std::string& text) {
    auto date = TimeStamp(text);
    if (!date) return {};
    FILETIME file{static_cast<DWORD>(*date), static_cast<DWORD>(*date >> 32)};
    SYSTEMTIME utc{}, local{};
    if (!FileTimeToSystemTime(&file, &utc) || !SystemTimeToTzSpecificLocalTime(nullptr, &utc, &local)) return {};
    return DisplayDate(local);
}

std::wstring Countdown(const std::string& text) {
    auto reset = TimeStamp(text);
    if (!reset) return {};
    FILETIME file{};
    GetSystemTimeAsFileTime(&file);
    uint64_t now = (static_cast<uint64_t>(file.dwHighDateTime) << 32) | file.dwLowDateTime;
    if (*reset <= now) return L"00:00";
    auto minutes = 1 + (*reset - now - 1) / 600'000'000;
    wchar_t result[48]{};
    swprintf_s(result, L"%llu:%02llu", minutes / 60, minutes % 60);
    return result;
}

std::wstring Memory(double bytes) {
    wchar_t value[40]{};
    swprintf_s(value, L"%.1f MiB", bytes / 1048576.);
    return value;
}

std::wstring ProviderMark(const Json& seat) {
    auto name = Text(seat, "provider");
    if (name == "OpenAI") return L"◎";
    if (name == "Google") return L"✦";
    if (name == "Anthropic") return L"AI";
    if (name == "Microsoft") return L"▦";
    if (name == "xAI") return L"xAI";
    return Widen(Text(seat, "badge"));
}

int ProviderIcon(const Json& seat) {
    auto name = Text(seat, "provider");
    if (name == "OpenAI") return 102;
    if (name == "Google") return 103;
    if (name == "Anthropic") return 104;
    if (name == "Microsoft") return 105;
    return 0;
}

Object TargetPair(const Json& row) {
    return {{"seatId", Json(Text(row, "seatId"))}, {"sessionId", Json(Text(row, "sessionId"))}};
}

struct FindDashboard {
    const std::wstring& property;
    const std::wstring& image;
    HWND result = nullptr;
};

BOOL CALLBACK DashboardCandidate(HWND candidate, LPARAM argument) {
    auto& search = *reinterpret_cast<FindDashboard*>(argument);
    if (!GetPropW(candidate, search.property.c_str()) || !IsWindowVisible(candidate)) return TRUE;
    DWORD pid = 0;
    GetWindowThreadProcessId(candidate, &pid);
    if (CompareStringOrdinal(ProcessImage(pid).c_str(), -1, search.image.c_str(), -1, TRUE) != CSTR_EQUAL) return TRUE;
    search.result = candidate;
    return FALSE;
}

class Tray {
    HWND host_ = nullptr, view_ = nullptr, list_ = nullptr, details_ = nullptr;
    HINSTANCE app_;
    const std::wstring directory_, root_, scope_;
    HICON icon_ = nullptr;
    HFONT normal_ = nullptr, headline_ = nullptr;
    HBRUSH background_ = nullptr, surface_ = nullptr;
    UINT taskbarCreated_ = 0, dpi_ = 96;
    UINT retries_ = 0;
    bool registered_ = false, vietnamese_ = false, highContrast_ = false;
    bool showStandby_ = false, busy_ = false, hasSnapshot_ = false, reviewing_ = false;
    bool followupSnapshot_ = false;
    ULONGLONG lastClick_ = 0, lastDouble_ = 0;
    std::wstring notice_;
    Json snapshot_;
    Json preferredTarget_;
    Array review_;
    std::vector<size_t> shown_;
    Operation operation_ = Operation::Snapshot;
    std::mutex completionLock_;
    std::optional<Json> completion_;
    std::jthread worker_;

    const wchar_t* L(const wchar_t* english, const wchar_t* vietnamese) const {
        return vietnamese_ ? vietnamese : english;
    }
    int D(int dip) const { return MulDiv(dip, static_cast<int>(dpi_), 96); }
    COLORREF Bg() const { return highContrast_ ? GetSysColor(COLOR_WINDOW) : Canvas; }
    COLORREF Panel() const { return highContrast_ ? GetSysColor(COLOR_WINDOW) : Surface; }
    COLORREF Ink() const { return highContrast_ ? GetSysColor(COLOR_WINDOWTEXT) : Primary; }
    COLORREF Subtle() const { return highContrast_ ? GetSysColor(COLOR_WINDOWTEXT) : Muted; }
    COLORREF Edge() const { return highContrast_ ? GetSysColor(COLOR_WINDOWTEXT) : Line; }
    COLORREF ActiveBackground() const { return highContrast_ ? GetSysColor(COLOR_HIGHLIGHT) : Selected; }
    COLORREF ActiveText() const { return highContrast_ ? GetSysColor(COLOR_HIGHLIGHTTEXT) : Accent; }

    NOTIFYICONDATAW IconData() const {
        NOTIFYICONDATAW data{};
        data.cbSize = sizeof(data);
        data.hWnd = host_;
        data.uID = IconId;
        return data;
    }
    std::wstring Summary() const {
        return std::to_wstring(Number(snapshot_, "registeredAccounts")) + L" " + L(L"accounts", L"tài khoản") + L"  ·  " +
            std::to_wstring(Number(snapshot_, "registeredSeats")) + L" " + L(L"seats", L"môi trường") + L"  ·  " +
            std::to_wstring(Number(snapshot_, "runningSeats")) + L" " + L(L"running", L"đang chạy") + L"  ·  " +
            std::to_wstring(Number(snapshot_, "standbySeats")) + L" " + L(L"standby", L"chờ") + L"  ·  " +
            std::to_wstring(Number(snapshot_, "otherSeats")) + L" " + L(L"other", L"khác");
    }
    void SetTip(NOTIFYICONDATAW& data) const {
        std::wstring tip = L"MORPHFLEX";
        if (hasSnapshot_) tip += L"\n" + Summary();
        wcsncpy_s(data.szTip, tip.c_str(), _TRUNCATE);
    }
    bool RegisterIcon() {
        if (registered_) {
            auto old = IconData();
            Shell_NotifyIconW(NIM_DELETE, &old);
            registered_ = false;
        }
        auto data = IconData();
        data.uFlags = NIF_ICON | NIF_MESSAGE | NIF_TIP | NIF_SHOWTIP;
        data.uCallbackMessage = Notify;
        data.hIcon = icon_;
        SetTip(data);
        if (!Shell_NotifyIconW(NIM_ADD, &data)) return false;
        data.uVersion = NOTIFYICON_VERSION_4;
        registered_ = Shell_NotifyIconW(NIM_SETVERSION, &data) != FALSE;
        if (!registered_) Shell_NotifyIconW(NIM_DELETE, &data);
        return registered_;
    }
    void UpdateTip() const {
        if (!registered_) return;
        auto data = IconData();
        data.uFlags = NIF_TIP | NIF_SHOWTIP;
        SetTip(data);
        Shell_NotifyIconW(NIM_MODIFY, &data);
    }
    RECT Anchor() const {
        RECT result{};
        NOTIFYICONIDENTIFIER id{sizeof(id), host_, IconId};
        if (SUCCEEDED(Shell_NotifyIconGetRect(&id, &result)) && !IsRectEmpty(&result)) return result;
        POINT point{};
        GetCursorPos(&point);
        return {point.x, point.y, point.x + 1, point.y + 1};
    }

    bool Start(Operation operation, Json request) {
        if (busy_) return false;
        busy_ = true;
        operation_ = operation;
        worker_ = std::jthread([this, request = std::move(request)](std::stop_token stop) {
            auto result = Exchange(directory_, root_, request, stop);
            {
                std::lock_guard guard(completionLock_);
                completion_ = std::move(result);
            }
            if (!stop.stop_requested()) PostMessageW(host_, Completed, 0, 0);
        });
        UpdateControls();
        if (view_) InvalidateRect(view_, nullptr, TRUE);
        return true;
    }
    void Snapshot() {
        Start(Operation::Snapshot, Request("snapshot", {{"includeResources", Json(true)}}));
    }
    void Complete() {
        Json response;
        {
            std::lock_guard guard(completionLock_);
            if (!completion_) return;
            response = std::move(*completion_);
            completion_.reset();
        }
        busy_ = false;
        auto result = Field(response, "result");
        if (!Flag(response, "ok")) {
            if (!hasSnapshot_) { DestroyWindow(host_); return; }
            notice_ = L(L"Fleet data unavailable. Open again to retry.", L"Không đọc được dữ liệu. Mở lại để thử.");
        } else if (operation_ == Operation::Snapshot) {
            if (Text(Field(result, "preferences"), "mode") != "lightweightTray") { DestroyWindow(host_); return; }
            bool first = !hasSnapshot_;
            snapshot_ = std::move(result);
            hasSnapshot_ = true;
            vietnamese_ = Text(snapshot_, "language") == "vi";
            if (first && !RegisterIcon()) SetTimer(host_, RecoveryTimer, 2000, nullptr);
            UpdateTip();
            UpdateLabels();
            if (!followupSnapshot_) notice_.clear();
            followupSnapshot_ = false;
        } else if (operation_ == Operation::Activate) {
            if (ActivateTarget(result)) Hide();
            else notice_ = L(L"Window unavailable. Open the Dashboard for details.", L"Không mở được cửa sổ. Xem trong bảng điều khiển.");
        } else if (operation_ == Operation::Preview) {
            review_.clear();
            for (const auto& item : Items(result, "sessions")) {
                if (preferredTarget_.is<picojson::null>() ||
                    (Text(item, "seatId") == Text(preferredTarget_, "seatId") &&
                     Text(item, "sessionId") == Text(preferredTarget_, "sessionId"))) review_.push_back(item);
            }
            preferredTarget_ = Json();
            if (review_.empty() || review_.size() > 100) {
                notice_ = review_.empty() ? L(L"No matching sessions to review.", L"Không có phiên phù hợp để xem xét.") :
                    L(L"Review smaller groups in the Dashboard.", L"Xem xét nhóm nhỏ hơn trong bảng điều khiển.");
            } else if (view_ && IsWindowVisible(view_)) {
                reviewing_ = true;
                notice_ = L(L"Review exact sessions before closing.", L"Kiểm tra các phiên trước khi đóng.");
            }
        } else {
            size_t successful = 0;
            size_t total = 0;
            for (const auto& item : Items(result, "results")) {
                auto code = Text(item, "status");
                if (code == "closed-gracefully" || code == "already-stopped" || code == "quota-refreshed") ++successful;
                ++total;
            }
            notice_ = std::to_wstring(successful) + L"/" + std::to_wstring(total) +
                (operation_ == Operation::Refresh ? L(L" quota refreshes succeeded.", L" cập nhật hạn mức thành công.") :
                 L(L" sessions closed. See Dashboard for remaining sessions.", L" phiên đã đóng. Xem các phiên còn lại trong bảng điều khiển."));
            if (operation_ == Operation::Refresh && total == 0)
                notice_ = L(L"No active seats support quota refresh.", L"Không có môi trường đang chạy hỗ trợ cập nhật hạn mức.");
            followupSnapshot_ = true;
            if (view_ && IsWindowVisible(view_)) Snapshot();
        }
        if (reviewing_ && view_ && IsWindowVisible(view_)) Position();
        UpdateRows();
    }

    int SelectedIndex() const {
        return list_ ? static_cast<int>(SendMessageW(list_, LB_GETCURSEL, 0, 0)) : LB_ERR;
    }
    const Json* SelectedSeat() const {
        int position = SelectedIndex();
        if (reviewing_ || position < 0 || static_cast<size_t>(position) >= shown_.size()) return nullptr;
        return &Items(snapshot_, "seats")[shown_[position]];
    }
    bool Running(const Json& seat) const { return Text(seat, "state") == "running"; }
    bool CanRefresh() const {
        const auto& seats = Items(snapshot_, "seats");
        return std::any_of(seats.begin(), seats.end(), [&](const Json& seat) { return Running(seat) && Flag(seat, "canRefresh"); });
    }
    const wchar_t* State(const Json& seat) const {
        auto state = Text(seat, "state");
        if (state == "running") return L(L"Running", L"Đang chạy");
        if (state == "standby") return L(L"Standby", L"Chờ");
        if (state == "launching") return L(L"Starting", L"Đang mở");
        if (state == "stopping") return L(L"Closing", L"Đang đóng");
        if (state == "authenticationRequired") return L(L"Sign-in required", L"Cần đăng nhập");
        if (state == "unavailable") return L(L"Unavailable", L"Không khả dụng");
        if (state == "failed") return L(L"Launch failed", L"Không mở được");
        return L(L"Ownership unknown", L"Chưa rõ quyền quản lý");
    }
    std::wstring QuotaLine(const Json& bucket) const {
        std::wstring out = Widen(Text(bucket, "product")) + L" · " + Widen(Text(bucket, "window")) + L" · ";
        const auto& amount = Field(bucket, "remaining");
        if (amount.is<double>()) {
            wchar_t number[28]{};
            swprintf_s(number, L"%.0f%%", amount.get<double>());
            out += std::wstring(number) + L" " + L(L"left", L"còn lại");
        } else out += L(L"Unavailable", L"Không có dữ liệu");
        if (Flag(bucket, "stale") || Countdown(Text(bucket, "resetAt")) == L"00:00")
            out += std::wstring(L" · ") + L(L"Stale", L"Dữ liệu cũ");
        return out;
    }

    void UpdateDetails() {
        if (!details_) return;
        std::wstring text;
        if (reviewing_) {
            text = L(L"Activity is unknown. Save work before closing. Only reviewed session IDs are submitted.",
                     L"Chưa rõ hoạt động. Lưu công việc trước khi đóng. Chỉ gửi những phiên đã xem xét.");
        } else if (auto seat = SelectedSeat()) {
            const auto& buckets = Items(*seat, "quota");
            if (Flag(*seat, "identityWarning")) text += L(L"Seat identity needs review.\r\n", L"Cần kiểm tra danh tính môi trường.\r\n");
            if (Flag(*seat, "refreshPending")) text += L(L"Quota refresh in progress.\r\n", L"Đang cập nhật hạn mức.\r\n");
            if (buckets.empty()) text += L(L"Quota unavailable for this seat.", L"Chưa có hạn mức cho môi trường này.");
            for (const auto& bucket : buckets) {
                if (!text.empty()) text += L"\r\n";
                text += QuotaLine(bucket);
                auto reset = Countdown(Text(bucket, "resetAt"));
                auto observed = Date(Text(bucket, "observedAt"));
                if (!reset.empty()) text += std::wstring(L"\r\n  ") + L(L"Reset in ", L"Đặt lại sau ") + reset;
                if (!observed.empty()) text += std::wstring(L" · ") + L(L"Observed ", L"Ghi nhận ") + observed;
            }
        } else if (hasSnapshot_) {
            text = Number(snapshot_, "registeredSeats") == 0 ? L(L"Add a seat in the Dashboard to see it here.", L"Thêm môi trường trong bảng điều khiển.") :
                L(L"Show all seats or select an active seat.", L"Hiện tất cả hoặc chọn môi trường đang chạy.");
        } else text = busy_ ? L(L"Loading fleet…", L"Đang tải nhóm…") :
            L(L"Fleet data unavailable. Close and reopen to retry.", L"Không đọc được dữ liệu. Mở lại để thử.");
        // Keep scroll and keyboard selection intact when the countdown did not change.
        if (text != detailText_) {
            detailText_ = std::move(text);
            SetWindowTextW(details_, detailText_.c_str());
            ShowScrollBar(details_, SB_VERT, SendMessageW(details_, EM_GETLINECOUNT, 0, 0) > 5);
        }
    }
    std::wstring detailText_;

    void UpdateRows() {
        if (!list_) return;
        std::string id;
        if (auto selected = SelectedSeat()) id = Text(*selected, "seatId");
        shown_.clear();
        SendMessageW(list_, WM_SETREDRAW, FALSE, 0);
        SendMessageW(list_, LB_RESETCONTENT, 0, 0);
        int selected = -1;
        if (reviewing_) {
            for (const auto& item : review_) {
                auto label = Widen(Text(item, "alias")) + L" · " + State(item) + L" · " +
                    (Flag(item, "supportsGracefulClose") ? L(L"Graceful close", L"Đóng an toàn") :
                     L(L"Close in provider", L"Đóng trong ứng dụng"));
                SendMessageW(list_, LB_ADDSTRING, 0, reinterpret_cast<LPARAM>(label.c_str()));
            }
        } else {
            const auto& seats = Items(snapshot_, "seats");
            for (size_t i = 0; i < seats.size(); ++i) {
                const auto& seat = seats[i];
                if (!showStandby_ && Text(seat, "sessionId").empty()) continue;
                auto label = Widen(Text(seat, "alias")) + L" · " + Widen(Text(seat, "provider")) + L" · " + State(seat);
                if (Text(seat, "seatId") == id) selected = static_cast<int>(shown_.size());
                shown_.push_back(i);
                SendMessageW(list_, LB_ADDSTRING, 0, reinterpret_cast<LPARAM>(label.c_str()));
            }
        }
        if (SendMessageW(list_, LB_GETCOUNT, 0, 0) > 0) SendMessageW(list_, LB_SETCURSEL, selected < 0 ? 0 : selected, 0);
        SendMessageW(list_, WM_SETREDRAW, TRUE, 0);
        InvalidateRect(list_, nullptr, TRUE);
        UpdateDetails();
        UpdateControls();
        InvalidateRect(view_, nullptr, TRUE);
    }

    void UpdateLabels() const {
        if (!view_) return;
        auto title = std::wstring(L(L"MORPHFLEX Quick Fleet", L"MORPHFLEX Nhóm nhanh"));
        if (hasSnapshot_) title += L" · " + Summary();
        SetWindowTextW(view_, title.c_str());
        SetDlgItemTextW(view_, Standby, showStandby_ ? L(L"Show active only", L"Chỉ hiện phiên mở") : L(L"Show all seats", L"Hiện tất cả"));
        SetDlgItemTextW(view_, Dashboard, L(L"Dashboard", L"Bảng điều khiển"));
        SetDlgItemTextW(view_, Refresh, L(L"Refresh quota", L"Cập nhật hạn mức"));
        SetDlgItemTextW(view_, Hibernate, L(L"Close All Sessions", L"Đóng tất cả phiên"));
        SetDlgItemTextW(view_, Activate, L(L"Activate", L"Kích hoạt"));
        SetDlgItemTextW(view_, CloseSeat, L(L"Review close", L"Xem trước khi đóng"));
        SetDlgItemTextW(view_, CancelReview, L(L"Back", L"Quay lại"));
        SetDlgItemTextW(view_, Approve, L(L"Request graceful close", L"Yêu cầu đóng an toàn"));
    }

    void UpdateControls() const {
        if (!view_) return;
        auto seat = SelectedSeat();
        for (int id : {Standby, Dashboard, Refresh, Hibernate, Activate, CloseSeat}) {
            ShowWindow(GetDlgItem(view_, id), reviewing_ ? SW_HIDE : SW_SHOWNA);
            bool enabled = id == Dashboard || id == Standby ||
                (!busy_ && (id == Refresh ? CanRefresh() :
                 id == Hibernate ? Number(snapshot_, "activeSessions") > 0 :
                 seat && Running(*seat) && (id != CloseSeat || Flag(*seat, "supportsGracefulClose"))));
            EnableWindow(GetDlgItem(view_, id), enabled);
        }
        for (int id : {CancelReview, Approve})
            ShowWindow(GetDlgItem(view_, id), reviewing_ ? SW_SHOWNA : SW_HIDE);
        EnableWindow(GetDlgItem(view_, Approve), reviewing_ && !busy_);
    }

    HWND Child(DWORD ex, const wchar_t* klass, DWORD style, int id) {
        return CreateWindowExW(ex, klass, L"", WS_CHILD | style, 0, 0, 0, 0, view_,
            reinterpret_cast<HMENU>(static_cast<INT_PTR>(id)), app_, nullptr);
    }
    void Theme() {
        HIGHCONTRASTW current{sizeof(current)};
        highContrast_ = SystemParametersInfoW(SPI_GETHIGHCONTRAST, sizeof(current), &current, 0) &&
            (current.dwFlags & HCF_HIGHCONTRASTON) != 0;
        if (background_) DeleteObject(background_);
        if (surface_) DeleteObject(surface_);
        background_ = CreateSolidBrush(Bg());
        surface_ = CreateSolidBrush(Panel());
    }
    void Layout() {
        if (normal_) DeleteObject(normal_);
        if (headline_) DeleteObject(headline_);
        normal_ = CreateFontW(-D(13), 0, 0, 0, FW_NORMAL, 0, 0, 0, DEFAULT_CHARSET, 0, 0, CLEARTYPE_QUALITY, 0, L"Segoe UI");
        headline_ = CreateFontW(-D(20), 0, 0, 0, FW_SEMIBOLD, 0, 0, 0, DEFAULT_CHARSET, 0, 0, CLEARTYPE_QUALITY, 0, L"Segoe UI");
        RECT bounds{};
        GetClientRect(view_, &bounds);
        int width = bounds.right;
        int bottom = bounds.bottom;
        int left = D(14), gutter = D(6), usable = width - left * 2;
        int footer = bottom - D(107);
        int listTop = D(105);
        int listHeight = std::max(D(49), footer - listTop - D(112));
        MoveWindow(list_, left, listTop, usable, listHeight, TRUE);
        SendMessageW(list_, LB_SETITEMHEIGHT, 0, D(49));
        MoveWindow(details_, left, listTop + listHeight + gutter, usable, D(99), TRUE);
        int third = (usable - gutter * 2) / 3, half = (usable - gutter) / 2;
        auto place = [&](int id, int x, int y, int w) {
            MoveWindow(GetDlgItem(view_, id), x, y, w, D(31), TRUE);
        };
        place(Standby, left, D(66), D(131));
        place(Activate, left, footer, third);
        place(CloseSeat, left + third + gutter, footer, third);
        place(Refresh, left + (third + gutter) * 2, footer, third);
        place(Dashboard, left, footer + D(37), half);
        place(Hibernate, left + half + gutter, footer + D(37), half);
        place(CancelReview, left, footer + D(37), half);
        place(Approve, left + half + gutter, footer + D(37), half);
        for (int id : {Rows, Details, Standby, Dashboard, Refresh, Hibernate, Activate, CloseSeat, CancelReview, Approve})
            SendDlgItemMessageW(view_, id, WM_SETFONT, reinterpret_cast<WPARAM>(normal_), TRUE);
    }
    bool CreateView() {
        view_ = CreateWindowExW(WS_EX_TOOLWINDOW | WS_EX_TOPMOST | WS_EX_CONTROLPARENT, FlyoutClass,
            L"MORPHFLEX Quick Fleet", WS_POPUP | WS_BORDER, 0, 0, 10, 10, host_, nullptr, app_, this);
        if (!view_) return false;
        list_ = Child(0, L"LISTBOX", WS_VISIBLE | WS_VSCROLL | WS_TABSTOP |
            LBS_NOTIFY | LBS_HASSTRINGS | LBS_OWNERDRAWFIXED | LBS_NOINTEGRALHEIGHT, Rows);
        details_ = Child(0, L"EDIT", WS_VISIBLE | WS_TABSTOP | WS_VSCROLL |
            ES_MULTILINE | ES_READONLY | ES_AUTOVSCROLL, Details);
        if (!list_ || !details_) { DestroyWindow(view_); view_ = nullptr; return false; }
        for (int id : {Standby, Activate, CloseSeat, Refresh, Dashboard, Hibernate, CancelReview, Approve})
            if (!Child(0, L"BUTTON", WS_TABSTOP | BS_OWNERDRAW, id)) { DestroyWindow(view_); view_ = nullptr; return false; }
        Theme();
        SendMessageW(details_, EM_SETMARGINS, EC_LEFTMARGIN | EC_RIGHTMARGIN, MAKELPARAM(D(6), D(6)));
        UpdateLabels();
        return true;
    }
    void Position() {
        RECT anchor = Anchor();
        auto monitor = MonitorFromRect(&anchor, MONITOR_DEFAULTTONEAREST);
        MONITORINFO info{sizeof(info)};
        if (!GetMonitorInfoW(monitor, &info)) return;
        UINT horizontal = 96, vertical = 96;
        if (SUCCEEDED(GetDpiForMonitor(monitor, MDT_EFFECTIVE_DPI, &horizontal, &vertical))) dpi_ = horizontal;
        int width = std::min(static_cast<int>(info.rcWork.right - info.rcWork.left) - D(8), D(398));
        size_t rows = Items(snapshot_, "seats").size();
        if (reviewing_) rows = review_.size();
        else if (!showStandby_)
            rows = static_cast<size_t>(Number(snapshot_, "activeSessions"));
        int height = std::min(static_cast<int>(info.rcWork.bottom - info.rcWork.top) - D(8),
            D(319 + static_cast<int>(std::clamp(rows, size_t{1}, size_t{4})) * 49));
        int x = std::clamp(static_cast<int>(anchor.right) - width, static_cast<int>(info.rcWork.left),
            static_cast<int>(info.rcWork.right) - width);
        int y = anchor.top - height - D(6);
        if (y < info.rcWork.top) y = anchor.bottom + D(6);
        y = std::clamp(y, static_cast<int>(info.rcWork.top), static_cast<int>(info.rcWork.bottom) - height);
        SetWindowPos(view_, HWND_TOPMOST, x, y, width, height, SWP_NOACTIVATE);
        Layout();
    }
    void Open(bool refresh) {
        if (!view_ && !CreateView()) return;
        Position();
        ShowWindow(view_, SW_SHOW);
        SetForegroundWindow(view_);
        SetFocus(list_);
        SetTimer(host_, ClockTimer, 30'000, nullptr);
        if (refresh) Snapshot();
        UpdateRows();
    }
    void Hide() {
        if (view_) ShowWindow(view_, SW_HIDE);
        KillTimer(host_, ClockTimer);
        reviewing_ = false;
        review_.clear();
    }
    void Toggle() {
        if (view_ && IsWindowVisible(view_)) Hide();
        else Open(true);
    }

    void OpenDashboard() {
        Hide();
        const auto executable = directory_ + L"Morphflex.exe";
        const auto property = L"Morphflex.Dashboard." + scope_;
        FindDashboard search{property, executable};
        EnumWindows(DashboardCandidate, reinterpret_cast<LPARAM>(&search));
        if (search.result) {
            if (IsIconic(search.result)) ShowWindowAsync(search.result, SW_RESTORE);
            if (!SetForegroundWindow(search.result)) {
                FLASHWINFO flash{sizeof(flash), search.result, FLASHW_TRAY, 2, 0};
                FlashWindowEx(&flash);
            }
            return;
        }
        if (!Spawn(executable, L"--root " + Quote(root_)))
            MessageBoxW(host_, L(L"The Dashboard executable could not be started.", L"Không khởi chạy được bảng điều khiển."), L"MORPHFLEX", MB_OK | MB_ICONWARNING);
    }
    void Menu() {
        auto menu = CreatePopupMenu();
        if (!menu) return;
        AppendMenuW(menu, MF_STRING, Dashboard, L(L"Open Dashboard", L"Mở bảng điều khiển"));
        AppendMenuW(menu, MF_STRING, Standby, L(L"Quick Fleet", L"Nhóm nhanh"));
        AppendMenuW(menu, MF_STRING | (busy_ || !CanRefresh() ? MF_GRAYED : 0), Refresh, L(L"Refresh active quota", L"Cập nhật hạn mức"));
        AppendMenuW(menu, MF_STRING | (busy_ ? MF_GRAYED : 0), Hibernate, L(L"Close All Sessions…", L"Đóng tất cả phiên…"));
        AppendMenuW(menu, MF_SEPARATOR, 0, nullptr);
        AppendMenuW(menu, MF_STRING, ExitTray, L(L"Exit Tray", L"Thoát khay"));
        RECT icon = Anchor();
        SetForegroundWindow(host_);
        if (GetForegroundWindow() != host_ && view_ && IsWindowVisible(view_)) SetForegroundWindow(view_);
        UINT command = static_cast<UINT>(TrackPopupMenu(menu, TPM_RETURNCMD | TPM_NONOTIFY | TPM_RIGHTBUTTON |
            TPM_BOTTOMALIGN | TPM_RIGHTALIGN, icon.right, icon.top, 0, host_, nullptr));
        DestroyMenu(menu);
        PostMessageW(host_, WM_NULL, 0, 0);
        if (command == Standby) Toggle();
        else if (command == Refresh || command == Hibernate) { Open(false); Action(command); }
        else Action(command);
    }
    void Action(UINT control) {
        if (control == Dashboard) { OpenDashboard(); return; }
        if (control == ExitTray) { DestroyWindow(host_); return; }
        if (control == Standby) { showStandby_ = !showStandby_; Position(); UpdateLabels(); UpdateRows(); return; }
        if (control == CancelReview) { reviewing_ = false; review_.clear(); Position(); UpdateRows(); return; }
        if (busy_) return;
        if (control == Refresh && CanRefresh()) Start(Operation::Refresh, Request("refresh"));
        if (control == Hibernate || control == CloseSeat) {
            auto seat = SelectedSeat();
            if (control == CloseSeat && !seat) return;
            preferredTarget_ = control == CloseSeat ? Json(TargetPair(*seat)) : Json();
            Start(Operation::Preview, Request("previewHibernate"));
        }
        if (control == Activate) {
            auto seat = SelectedSeat();
            if (seat && Running(*seat)) Start(Operation::Activate, Request("activationTarget", {{"target", Json(TargetPair(*seat))}}));
        }
        if (control == Approve && reviewing_ && !review_.empty()) {
            Array exact;
            for (const auto& item : review_) exact.emplace_back(TargetPair(item));
            reviewing_ = false;
            review_.clear();
            Start(Operation::Hibernate, Request("hibernate", {{"reviewed", Json(std::move(exact))}}));
            UpdateRows();
        }
    }

    void DrawTextLine(HDC dc, std::wstring text, RECT rectangle, COLORREF color, UINT flags = DT_LEFT) const {
        SetBkMode(dc, TRANSPARENT);
        SetTextColor(dc, color);
        DrawTextW(dc, text.c_str(), static_cast<int>(text.size()), &rectangle, flags | DT_VCENTER | DT_SINGLELINE | DT_END_ELLIPSIS | DT_NOPREFIX);
    }
    void DrawItem(const DRAWITEMSTRUCT& draw) const {
        if (draw.CtlID == Rows && draw.itemID == static_cast<UINT>(-1)) return;
        bool selected = (draw.itemState & ODS_SELECTED) != 0;
        bool disabled = (draw.itemState & ODS_DISABLED) != 0;
        bool focus = (draw.itemState & ODS_FOCUS) != 0;
        COLORREF fill = draw.CtlID == Rows ? Panel() : highContrast_ ? GetSysColor(COLOR_BTNFACE) : ControlFace;
        if (selected) fill = ActiveBackground();
        auto brush = CreateSolidBrush(fill);
        FillRect(draw.hDC, &draw.rcItem, brush);
        DeleteObject(brush);
        SelectObject(draw.hDC, normal_);
        auto rect = draw.rcItem;
        if (draw.CtlID != Rows) {
            wchar_t caption[128]{};
            GetWindowTextW(draw.hwndItem, caption, static_cast<int>(std::size(caption)));
            auto stroke = CreateSolidBrush(focus ? (highContrast_ ? Edge() : Focus) : Edge());
            FrameRect(draw.hDC, &rect, stroke);
            DeleteObject(stroke);
            InflateRect(&rect, -D(4), -1);
            DrawTextLine(draw.hDC, caption, rect, selected ? ActiveText() : disabled ? Subtle() : Ink(), DT_CENTER);
            return;
        }
        if (reviewing_ && draw.itemID < review_.size()) {
            const auto& item = review_[draw.itemID];
            rect.left += D(9);
            DrawTextLine(draw.hDC, Widen(Text(item, "alias")) + L" · " + State(item) + L" · " +
                (Flag(item, "supportsGracefulClose") ? L(L"Graceful close", L"Đóng an toàn") : L(L"Close in provider", L"Đóng trong ứng dụng")),
                rect, selected ? ActiveText() : Ink());
        } else if (draw.itemID < shown_.size()) {
            const auto& seat = Items(snapshot_, "seats")[shown_[draw.itemID]];
            auto iconRect = rect;
            iconRect.left += D(7);
            iconRect.right = iconRect.left + D(31);
            int asset = highContrast_ ? 0 : ProviderIcon(seat);
            auto glyph = asset ? static_cast<HICON>(LoadImageW(app_, MAKEINTRESOURCEW(asset), IMAGE_ICON, 32, 32, LR_SHARED)) : nullptr;
            if (glyph) DrawIconEx(draw.hDC, iconRect.left + D(5), rect.top + D(12), glyph, D(22), D(22), 0, nullptr, DI_NORMAL);
            else DrawTextLine(draw.hDC, ProviderMark(seat), iconRect, selected ? ActiveText() : (highContrast_ ? Ink() : Accent), DT_CENTER);
            rect.left += D(45);
            rect.right -= D(7);
            RECT first = rect, second = rect;
            first.bottom = rect.top + D(26);
            second.top += D(22);
            std::wstring identity = Widen(Text(seat, "alias"));
            auto name = Widen(Text(seat, "displayName"));
            if (!name.empty() && name != identity) identity += L" · " + name;
            DrawTextLine(draw.hDC, identity, first, selected ? ActiveText() : Ink());
            std::wstring metadata = Widen(Text(seat, "provider"));
            auto plan = Widen(Text(seat, "subscription"));
            if (!plan.empty()) metadata += L" · " + plan;
            metadata += std::wstring(L" · ") + State(seat);
            const auto& quota = Items(seat, "quota");
            if (!quota.empty() && Field(quota.front(), "remaining").is<double>()) {
                metadata += L" · " + std::to_wstring(static_cast<int>(std::round(Field(quota.front(), "remaining").get<double>()))) + L"%";
                if (Flag(quota.front(), "stale")) metadata += std::wstring(L" · ") + L(L"Stale", L"Dữ liệu cũ");
            }
            DrawTextLine(draw.hDC, metadata, second, selected ? ActiveText() : Subtle());
        }
        if (focus) DrawFocusRect(draw.hDC, &draw.rcItem);
    }
    void PaintContents(HDC dc) const {
        RECT bounds{};
        GetClientRect(view_, &bounds);
        FillRect(dc, &bounds, background_);
        DrawIconEx(dc, D(14), D(11), icon_, D(29), D(29), 0, nullptr, DI_NORMAL);
        SelectObject(dc, headline_);
        DrawTextLine(dc, reviewing_ ? L(L"Review session close", L"Xem trước khi đóng phiên") : L"MORPHFLEX",
            {D(51), D(8), bounds.right - D(13), D(40)}, Ink());
        SelectObject(dc, normal_);
        auto line = reviewing_ ? std::to_wstring(review_.size()) + L" " + L(L"reviewed sessions", L"phiên đã xem xét") :
            hasSnapshot_ ? Summary() : L(L"Quick Fleet", L"Nhóm nhanh");
        DrawTextLine(dc, line, {D(14), D(40), bounds.right - D(13), D(64)}, Subtle());
        if (!reviewing_) {
            const auto& resources = Field(snapshot_, "resources");
            const auto& measured = Field(resources, "managedWorkingSetBytes");
            PROCESS_MEMORY_COUNTERS counts{sizeof(counts)};
            std::wstring memory = L(L"Fleet memory unavailable", L"Chưa có bộ nhớ của nhóm");
            if (measured.is<double>()) memory = Memory(measured.get<double>()) + L" " + L(L"fleet", L"nhóm") +
                (Flag(resources, "complete") ? L"" : L(L" (partial)", L" (một phần)"));
            if (GetProcessMemoryInfo(GetCurrentProcess(), &counts, sizeof(counts)))
                memory += L" · " + Memory(static_cast<double>(counts.WorkingSetSize)) + L" " + L(L"Tray", L"khay");
            DrawTextLine(dc, memory, {D(151), D(66), bounds.right - D(14), D(97)}, Subtle());
        }
        std::wstring status = busy_ ? L(L"Working…", L"Đang xử lý…") : notice_;
        if (status.empty()) status = L(L"Quota and resource snapshots are fetched on demand.", L"Dữ liệu chỉ được đọc khi có yêu cầu.");
        DrawTextLine(dc, status, {D(14), bounds.bottom - D(30), bounds.right - D(10), bounds.bottom - D(5)},
            busy_ ? Subtle() : highContrast_ ? Ink() : notice_.empty() ? Subtle() : Warning);
    }

    LRESULT HostMessage(HWND hwnd, UINT message, WPARAM wp, LPARAM lp) {
        if (message == taskbarCreated_ && taskbarCreated_) {
            if (!hasSnapshot_) return 0;
            retries_ = 0;
            if (!RegisterIcon()) SetTimer(host_, RecoveryTimer, 2000, nullptr);
            return 0;
        }
        switch (message) {
        case IsReady: return registered_ ? 1 : 0;
        case Completed: Complete(); return 0;
        case Notify:
            if (HIWORD(lp) != IconId) return 0;
            switch (LOWORD(lp)) {
            case WM_LBUTTONUP:
            case NIN_SELECT:
                if (GetTickCount64() - lastDouble_ < GetDoubleClickTime()) return 0;
                if (GetTickCount64() - lastClick_ > 45) {
                    lastClick_ = GetTickCount64();
                    SetTimer(host_, ClickTimer, GetDoubleClickTime(), nullptr);
                }
                return 0;
            case WM_LBUTTONDBLCLK:
                lastDouble_ = GetTickCount64();
                KillTimer(host_, ClickTimer);
                OpenDashboard();
                return 0;
            case NIN_KEYSELECT: Toggle(); return 0;
            case WM_CONTEXTMENU: KillTimer(host_, ClickTimer); Menu(); return 0;
            default: return 0;
            }
        case WM_TIMER:
            if (wp == ClickTimer) { KillTimer(host_, ClickTimer); Toggle(); }
            if (wp == ClockTimer) UpdateDetails();
            if (wp == RecoveryTimer && (RegisterIcon() || ++retries_ >= 15)) KillTimer(host_, RecoveryTimer);
            return 0;
        case WM_QUERYENDSESSION: return TRUE;
        case WM_ENDSESSION: if (wp) DestroyWindow(host_); return 0;
        case WM_CLOSE: DestroyWindow(host_); return 0;
        case WM_DESTROY: {
            worker_.request_stop();
            auto data = IconData();
            Shell_NotifyIconW(NIM_DELETE, &data);
            PostQuitMessage(0);
            return 0;
        }
        }
        return DefWindowProcW(hwnd, message, wp, lp);
    }
    LRESULT FlyoutMessage(HWND hwnd, UINT message, WPARAM wp, LPARAM lp) {
        switch (message) {
        case WM_ACTIVATE:
            if (LOWORD(wp) == WA_INACTIVE) Hide();
            return 0;
        case WM_DPICHANGED:
            dpi_ = HIWORD(wp);
            if (view_ && normal_) Layout();
            return 0;
        case WM_SETTINGCHANGE:
        case WM_SYSCOLORCHANGE: Theme(); InvalidateRect(hwnd, nullptr, TRUE); return 0;
        case WM_CLOSE: Hide(); return 0;
        case WM_PAINT: {
            PAINTSTRUCT paint{};
            auto dc = BeginPaint(hwnd, &paint);
            PaintContents(dc);
            EndPaint(hwnd, &paint);
            return 0;
        }
        case WM_PRINTCLIENT: PaintContents(reinterpret_cast<HDC>(wp)); return 0;
        case WM_DRAWITEM: DrawItem(*reinterpret_cast<const DRAWITEMSTRUCT*>(lp)); return TRUE;
        case WM_MEASUREITEM: reinterpret_cast<MEASUREITEMSTRUCT*>(lp)->itemHeight = D(49); return TRUE;
        case WM_ERASEBKGND: return 1;
        case WM_CTLCOLORLISTBOX:
        case WM_CTLCOLORSTATIC:
        case WM_CTLCOLOREDIT:
            SetTextColor(reinterpret_cast<HDC>(wp), Ink());
            SetBkColor(reinterpret_cast<HDC>(wp), Panel());
            return reinterpret_cast<LRESULT>(surface_);
        case WM_COMMAND:
            if (LOWORD(wp) == Rows) {
                if (HIWORD(wp) == LBN_SELCHANGE) { UpdateDetails(); UpdateControls(); }
                if (HIWORD(wp) == LBN_DBLCLK) Action(Activate);
            } else if (HIWORD(wp) == BN_CLICKED) Action(LOWORD(wp));
            return 0;
        }
        return DefWindowProcW(hwnd, message, wp, lp);
    }

    template<bool Flyout>
    static LRESULT CALLBACK Procedure(HWND window, UINT message, WPARAM wp, LPARAM lp) {
        auto* self = reinterpret_cast<Tray*>(GetWindowLongPtrW(window, GWLP_USERDATA));
        if (message == WM_NCCREATE) {
            self = reinterpret_cast<Tray*>(reinterpret_cast<CREATESTRUCTW*>(lp)->lpCreateParams);
            SetWindowLongPtrW(window, GWLP_USERDATA, reinterpret_cast<LONG_PTR>(self));
        }
        if (!self) return DefWindowProcW(window, message, wp, lp);
        if constexpr (Flyout) return self->FlyoutMessage(window, message, wp, lp);
        else return self->HostMessage(window, message, wp, lp);
    }

public:
    Tray(HINSTANCE instance, std::wstring directory, std::wstring root, std::wstring scope)
        : app_(instance), directory_(std::move(directory)), root_(std::move(root)), scope_(std::move(scope)) {}
    ~Tray() {
        if (worker_.joinable()) { worker_.request_stop(); worker_.join(); }
        if (icon_) DestroyIcon(icon_);
        for (auto object : {static_cast<HGDIOBJ>(normal_), static_cast<HGDIOBJ>(headline_), static_cast<HGDIOBJ>(background_), static_cast<HGDIOBJ>(surface_)})
            if (object) DeleteObject(object);
    }
    int Run() {
        icon_ = static_cast<HICON>(LoadImageW(app_, MAKEINTRESOURCEW(101), IMAGE_ICON, 0, 0, LR_DEFAULTSIZE));
        taskbarCreated_ = RegisterWindowMessageW(L"TaskbarCreated");
        WNDCLASSW host{};
        host.lpfnWndProc = Procedure<false>;
        host.hInstance = app_;
        host.lpszClassName = HostClass;
        WNDCLASSW view = host;
        view.lpfnWndProc = Procedure<true>;
        view.lpszClassName = FlyoutClass;
        view.hCursor = LoadCursorW(nullptr, IDC_ARROW);
        if (!icon_ || !taskbarCreated_ || !RegisterClassW(&host) || !RegisterClassW(&view)) return 1;

        // A hidden top-level window receives Explorer's TaskbarCreated broadcast.
        host_ = CreateWindowExW(WS_EX_TOOLWINDOW, HostClass, (L"Morphflex.Tray." + scope_).c_str(),
            WS_POPUP, 0, 0, 0, 0, nullptr, nullptr, app_, this);
        if (!host_) return 1;
        Snapshot();

        MSG event{};
        BOOL status;
        while ((status = GetMessageW(&event, nullptr, 0, 0)) > 0) {
            if (view_ && IsWindowVisible(view_) && (event.hwnd == view_ || IsChild(view_, event.hwnd))) {
                if (event.message == WM_KEYDOWN && event.wParam == VK_ESCAPE) { Hide(); continue; }
                if (event.message == WM_KEYDOWN && event.wParam == VK_RETURN && event.hwnd == list_ && !reviewing_) {
                    Action(Activate);
                    continue;
                }
                if (IsDialogMessageW(view_, &event)) continue;
            }
            TranslateMessage(&event);
            DispatchMessageW(&event);
        }
        return status == 0 ? 0 : 1;
    }
};
}

int WINAPI wWinMain(HINSTANCE instance, HINSTANCE, PWSTR, int) {
    int argc = 0;
    wchar_t** argv = CommandLineToArgvW(GetCommandLineW(), &argc);
    if (!argv) return 2;
    auto root = RuntimeRoot(argc, argv);
    LocalFree(argv);
    if (root.empty()) return 2;
    auto directory = ModuleDirectory(), scope = Scope(root);
    if (directory.empty() || scope.empty()) return 2;
    Handle singleton(CreateMutexW(nullptr, FALSE, (L"Local\\Morphflex.Tray." + scope).c_str()));
    if (!singleton) return 2;
    if (GetLastError() == ERROR_ALREADY_EXISTS) return 0;
    return Tray(instance, std::move(directory), std::move(root), std::move(scope)).Run();
}
