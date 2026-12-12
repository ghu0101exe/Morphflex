/* Developer A feasibility fixture. It registers one temporary icon and no production tray actions. */
#include <windows.h>
#include <shellapi.h>
#include <psapi.h>
#include <stdio.h>

static const UINT FixtureIcon = 1;
static const UINT FixtureMessage = WM_APP + 10;
static UINT taskbarCreated;
static HICON icon;
static BOOL registered;

static BOOL AddFixtureIcon(HWND hwnd)
{
    NOTIFYICONDATAW item = {0};
    item.cbSize = sizeof(item);
    item.hWnd = hwnd;
    item.uID = FixtureIcon;
    item.uFlags = NIF_ICON | NIF_MESSAGE | NIF_TIP | NIF_SHOWTIP;
    item.uCallbackMessage = FixtureMessage;
    item.hIcon = icon;
    wcscpy_s(item.szTip, ARRAYSIZE(item.szTip), L"MORPHFLEX feasibility fixture");
    if (!Shell_NotifyIconW(NIM_ADD, &item)) return FALSE;
    item.uVersion = NOTIFYICON_VERSION_4;
    return Shell_NotifyIconW(NIM_SETVERSION, &item);
}

static void DeleteFixtureIcon(HWND hwnd)
{
    NOTIFYICONDATAW item = {0};
    item.cbSize = sizeof(item);
    item.hWnd = hwnd;
    item.uID = FixtureIcon;
    Shell_NotifyIconW(NIM_DELETE, &item);
}

static BOOL IconRect(HWND hwnd, RECT *rect)
{
    NOTIFYICONIDENTIFIER item = {0};
    item.cbSize = sizeof(item);
    item.hWnd = hwnd;
    item.uID = FixtureIcon;
    return SUCCEEDED(Shell_NotifyIconGetRect(&item, rect));
}

static LRESULT CALLBACK HostProc(HWND hwnd, UINT message, WPARAM wParam, LPARAM lParam)
{
    if (message == taskbarCreated && taskbarCreated != 0)
    {
        registered = AddFixtureIcon(hwnd);
        return 0;
    }
    if (message == WM_DESTROY)
    {
        DeleteFixtureIcon(hwnd);
        PostQuitMessage(0);
        return 0;
    }
    return DefWindowProcW(hwnd, message, wParam, lParam);
}

static HWND OpenFixtureWindow(HWND owner)
{
    RECT iconRect = {0};
    MONITORINFO monitor = {0};
    monitor.cbSize = sizeof(monitor);
    HMONITOR handle = IconRect(owner, &iconRect)
        ? MonitorFromRect(&iconRect, MONITOR_DEFAULTTONEAREST)
        : MonitorFromWindow(owner, MONITOR_DEFAULTTONEAREST);
    if (!GetMonitorInfoW(handle, &monitor)) return NULL;
    UINT dpi = GetDpiForWindow(owner);
    int width = MulDiv(370, dpi == 0 ? 96 : (int)dpi, 96);
    int height = MulDiv(155, dpi == 0 ? 96 : (int)dpi, 96);
    HWND view = CreateWindowExW(WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE, L"STATIC", L"MORPHFLEX feasibility fixture",
        WS_POPUP | WS_BORDER | SS_CENTER | SS_CENTERIMAGE, monitor.rcWork.right - width - 12,
        monitor.rcWork.bottom - height - 12, width, height, owner, NULL, GetModuleHandleW(NULL), NULL);
    if (view != NULL)
    {
        ShowWindow(view, SW_SHOWNOACTIVATE);
        UpdateWindow(view);
    }
    return view;
}

static unsigned long long WorkingSet(void)
{
    PROCESS_MEMORY_COUNTERS counters = {0};
    if (!GetProcessMemoryInfo(GetCurrentProcess(), &counters, sizeof(counters))) return 0;
    return (unsigned long long)counters.WorkingSetSize;
}

static BOOL WriteMarker(const wchar_t *path, HWND host, BOOL hasRect, BOOL readded, int cycles,
    double totalMs, double maxMs, unsigned long long pre, unsigned long long post, DWORD preGdi, DWORD postGdi)
{
    wchar_t temp[32768];
    if (swprintf_s(temp, ARRAYSIZE(temp), L"%ls.tmp", path) < 0) return FALSE;
    char json[768];
    int size = sprintf_s(json, ARRAYSIZE(json),
        "{\"host\":%llu,\"iconRegistered\":%s,\"iconRect\":%s,\"syntheticReadd\":%s,"
        "\"cycles\":%d,\"openMeanMs\":%.3f,\"openMaxMs\":%.3f,"
        "\"workingSetBeforeCyclesBytes\":%llu,\"workingSetAfterCyclesBytes\":%llu,\"gdiBefore\":%lu,\"gdiAfter\":%lu}",
        (unsigned long long)(UINT_PTR)host, registered ? "true" : "false", hasRect ? "true" : "false",
        readded ? "true" : "false", cycles, cycles ? totalMs / cycles : 0.0, maxMs, pre, post, preGdi, postGdi);
    if (size < 0) return FALSE;
    HANDLE file = CreateFileW(temp, GENERIC_WRITE, 0, NULL, CREATE_NEW, FILE_ATTRIBUTE_NORMAL, NULL);
    if (file == INVALID_HANDLE_VALUE) return FALSE;
    DWORD written = 0;
    BOOL success = WriteFile(file, json, (DWORD)size, &written, NULL) && written == (DWORD)size;
    CloseHandle(file);
    if (!success || !MoveFileExW(temp, path, MOVEFILE_WRITE_THROUGH))
    {
        DeleteFileW(temp);
        return FALSE;
    }
    return TRUE;
}

int WINAPI wWinMain(HINSTANCE instance, HINSTANCE previous, PWSTR command, int show)
{
    UNREFERENCED_PARAMETER(previous);
    UNREFERENCED_PARAMETER(command);
    UNREFERENCED_PARAMETER(show);
    int argc = 0;
    LPWSTR *argv = CommandLineToArgvW(GetCommandLineW(), &argc);
    if (argv == NULL || argc != 4) return 2;
    int exitCode = 3;
    HWND host = NULL;
    SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
    icon = (HICON)LoadImageW(NULL, argv[2], IMAGE_ICON, 0, 0, LR_LOADFROMFILE | LR_DEFAULTSIZE);
    if (icon == NULL) goto cleanup;
    taskbarCreated = RegisterWindowMessageW(L"TaskbarCreated");
    WNDCLASSW type = {0};
    type.lpfnWndProc = HostProc;
    type.hInstance = instance;
    type.lpszClassName = L"MorphflexTrayFeasibilityFixture";
    if (taskbarCreated == 0 || !RegisterClassW(&type)) goto cleanup;
    host = CreateWindowExW(WS_EX_TOOLWINDOW, type.lpszClassName, L"MORPHFLEX tray fixture",
        WS_POPUP, 0, 0, 0, 0, NULL, NULL, instance, NULL);
    if (host == NULL) goto cleanup;
    registered = AddFixtureIcon(host);
    BOOL readded = FALSE;
    int cycles = 0;
    double totalMs = 0.0, maxMs = 0.0;
    unsigned long long before = WorkingSet(), after = before;
    DWORD preGdi = GetGuiResources(GetCurrentProcess(), GR_GDIOBJECTS), postGdi = preGdi;
    if (wcscmp(argv[1], L"visible") == 0 && OpenFixtureWindow(host) == NULL) goto cleanup;
    if (wcscmp(argv[1], L"recovery") == 0 && registered)
    {
        DeleteFixtureIcon(host);
        registered = FALSE;
        SendMessageW(host, taskbarCreated, 0, 0);
        readded = registered;
    }
    if (wcscmp(argv[1], L"cycle") == 0)
    {
        LARGE_INTEGER frequency;
        if (!QueryPerformanceFrequency(&frequency)) goto cleanup;
        for (cycles = 0; cycles < 200; cycles++)
        {
            LARGE_INTEGER start, end;
            QueryPerformanceCounter(&start);
            HWND view = OpenFixtureWindow(host);
            if (view == NULL) goto cleanup;
            QueryPerformanceCounter(&end);
            double ms = 1000.0 * (double)(end.QuadPart - start.QuadPart) / (double)frequency.QuadPart;
            totalMs += ms;
            if (ms > maxMs) maxMs = ms;
            DestroyWindow(view);
        }
        after = WorkingSet();
        postGdi = GetGuiResources(GetCurrentProcess(), GR_GDIOBJECTS);
    }
    RECT rect = {0};
    if (!WriteMarker(argv[3], host, IconRect(host, &rect), readded, cycles, totalMs, maxMs,
        before, after, preGdi, postGdi)) goto cleanup;
    MSG message;
    int status;
    while ((status = (int)GetMessageW(&message, NULL, 0, 0)) > 0)
    {
        TranslateMessage(&message);
        DispatchMessageW(&message);
    }
    exitCode = status == 0 ? 0 : 4;
cleanup:
    if (host != NULL && IsWindow(host)) DestroyWindow(host);
    if (icon != NULL) DestroyIcon(icon);
    LocalFree(argv);
    return exitCode;
}
