#include "Bridge.hpp"
#include <bcrypt.h>
#include <algorithm>
#include <array>
#include <cstdint>
#include <cwctype>
#include <climits>
#include <span>
#include <stdexcept>
#include <vector>

namespace morphflex {
namespace {
constexpr DWORD RequestLimit = 16 * 1024;
constexpr DWORD ResponseLimit = 2 * 1024 * 1024;

struct AttributeList {
    std::vector<unsigned char> bytes;
    LPPROC_THREAD_ATTRIBUTE_LIST list = nullptr;

    explicit AttributeList(HANDLE (&handles)[2]) {
        SIZE_T size = 0;
        InitializeProcThreadAttributeList(nullptr, 1, 0, &size);
        if (size == 0) throw std::runtime_error("attributes");
        bytes.resize(size);
        auto* attrs = reinterpret_cast<LPPROC_THREAD_ATTRIBUTE_LIST>(bytes.data());
        if (!InitializeProcThreadAttributeList(attrs, 1, 0, &size)) throw std::runtime_error("attributes");
        list = attrs;
        if (!UpdateProcThreadAttribute(list, 0, PROC_THREAD_ATTRIBUTE_HANDLE_LIST, handles, sizeof(handles), nullptr, nullptr)) {
            DeleteProcThreadAttributeList(list);
            list = nullptr;
            throw std::runtime_error("handles");
        }
    }
    ~AttributeList() { if (list) DeleteProcThreadAttributeList(list); }
};

void Pipe(Handle& reader, Handle& writer, bool keepReader) {
    SECURITY_ATTRIBUTES security{sizeof(security), nullptr, TRUE};
    HANDLE input = nullptr, output = nullptr;
    if (!CreatePipe(&input, &output, &security, 64 * 1024)) throw std::runtime_error("pipe");
    reader.reset(input);
    writer.reset(output);
    if (!SetHandleInformation(keepReader ? input : output, HANDLE_FLAG_INHERIT, 0))
        throw std::runtime_error("inheritance");
}

class ExchangeReader {
    HANDLE pipe_;
    ULONGLONG deadline_ = GetTickCount64() + 72'000;
    std::stop_token stop_;
public:
    ExchangeReader(HANDLE pipe, std::stop_token stop) : pipe_(pipe), stop_(stop) {}
    void Read(void* target, DWORD size) {
        auto* bytes = static_cast<char*>(target);
        while (size) {
            if (stop_.stop_requested() || GetTickCount64() >= deadline_) throw std::runtime_error("timeout");
            DWORD available = 0, count = 0;
            if (!PeekNamedPipe(pipe_, nullptr, 0, nullptr, &available, nullptr)) throw std::runtime_error("reply");
            if (available == 0) { Sleep(15); continue; }
            if (!ReadFile(pipe_, bytes, std::min(size, available), &count, nullptr) || count == 0)
                throw std::runtime_error("reply");
            bytes += count;
            size -= count;
        }
    }
};

bool Decimal(std::string_view value, uint64_t& result) {
    result = 0;
    if (value.empty() || value.size() > 20) return false;
    for (char c : value) {
        if (c < '0' || c > '9' || result > (UINT64_MAX - (c - '0')) / 10) return false;
        result = result * 10 + (c - '0');
    }
    return result != 0;
}
}

std::wstring Widen(std::string_view text) {
    if (text.empty()) return {};
    int length = MultiByteToWideChar(CP_UTF8, MB_ERR_INVALID_CHARS, text.data(), static_cast<int>(text.size()), nullptr, 0);
    if (!length) return {};
    std::wstring result(length, L'\0');
    MultiByteToWideChar(CP_UTF8, MB_ERR_INVALID_CHARS, text.data(), static_cast<int>(text.size()), result.data(), length);
    return result;
}

std::string Narrow(std::wstring_view text) {
    if (text.empty()) return {};
    int length = WideCharToMultiByte(CP_UTF8, WC_ERR_INVALID_CHARS, text.data(), static_cast<int>(text.size()), nullptr, 0, nullptr, nullptr);
    if (!length) return {};
    std::string result(length, '\0');
    WideCharToMultiByte(CP_UTF8, WC_ERR_INVALID_CHARS, text.data(), static_cast<int>(text.size()), result.data(), length, nullptr, nullptr);
    return result;
}

std::wstring Quote(std::wstring_view text) {
    std::wstring value(1, L'"');
    size_t slashes = 0;
    for (wchar_t c : text) {
        if (c == L'\\') { ++slashes; continue; }
        value.append(c == L'"' ? slashes * 2 + 1 : slashes, L'\\');
        value.push_back(c);
        slashes = 0;
    }
    value.append(slashes * 2, L'\\');
    value.push_back(L'"');
    return value;
}

std::wstring RuntimeRoot(int argc, wchar_t** argv) {
    std::array<wchar_t, 32768> buffer{};
    std::wstring path;
    if (argc == 3 && wcscmp(argv[1], L"--root") == 0) path = argv[2];
    else if (argc == 1) {
        DWORD length = GetEnvironmentVariableW(L"MORPHFLEX_ROOT", buffer.data(), static_cast<DWORD>(buffer.size()));
        if (length >= buffer.size()) return {};
        path = length ? std::wstring(buffer.data(), length) : L"D:\\Morphflex\\runtime";
    }
    if (path.size() <= 3 || !iswalpha(path[0]) || path[1] != L':' ||
        (path[2] != L'\\' && path[2] != L'/') || path.find(L':', 2) != std::wstring::npos) return {};
    size_t start = 3;
    while (start < path.size()) {
        size_t end = path.find_first_of(L"\\/", start);
        if (end == std::wstring::npos) end = path.size();
        auto part = std::wstring_view(path).substr(start, end - start);
        if ((!part.empty() && (part.back() == L'.' || part.back() == L' ')) ||
            part.find_first_of(L"\"<>|?*") != std::wstring_view::npos ||
            std::any_of(part.begin(), part.end(), [](wchar_t c) { return iswcntrl(c) != 0; })) return {};
        start = end + 1;
    }
    DWORD length = GetFullPathNameW(path.c_str(), static_cast<DWORD>(buffer.size()), buffer.data(), nullptr);
    if (length <= 3 || length >= buffer.size()) return {};
    path.assign(buffer.data(), length);
    while (path.size() > 3 && path.back() == L'\\') path.pop_back();
    return path.size() > 3 ? path : std::wstring{};
}

std::wstring Scope(std::wstring_view root) {
    // Invariant uppercase + UTF-8 SHA-256, matching RuntimePaths.RuntimeScope.
    std::wstring upper(root.size(), L'\0');
    if (!LCMapStringEx(LOCALE_NAME_INVARIANT, LCMAP_UPPERCASE, root.data(),
        static_cast<int>(root.size()), upper.data(), static_cast<int>(upper.size()), nullptr, nullptr, 0)) return {};
    auto bytes = Narrow(upper);
    std::array<unsigned char, 32> hash{};
    BCRYPT_ALG_HANDLE algorithm = nullptr;
    if (BCryptOpenAlgorithmProvider(&algorithm, BCRYPT_SHA256_ALGORITHM, nullptr, 0) < 0) return {};
    auto status = BCryptHash(algorithm, nullptr, 0, reinterpret_cast<PUCHAR>(bytes.data()),
        static_cast<ULONG>(bytes.size()), hash.data(), static_cast<ULONG>(hash.size()));
    BCryptCloseAlgorithmProvider(algorithm, 0);
    if (status < 0) return {};
    std::wstring scope;
    for (unsigned char byte : std::span(hash).first(12)) {
        scope.push_back(L"0123456789ABCDEF"[byte >> 4]);
        scope.push_back(L"0123456789ABCDEF"[byte & 15]);
    }
    return scope;
}

std::wstring ModuleDirectory() {
    std::array<wchar_t, 32768> file{};
    DWORD length = GetModuleFileNameW(nullptr, file.data(), static_cast<DWORD>(file.size()));
    if (!length || length >= file.size()) return {};
    std::wstring path(file.data(), length);
    return path.substr(0, path.find_last_of(L'\\') + 1);
}

bool Spawn(const std::wstring& executable, const std::wstring& arguments) {
    std::wstring command = Quote(executable) + L" " + arguments;
    STARTUPINFOW startup{sizeof(startup)};
    PROCESS_INFORMATION child{};
    if (!CreateProcessW(executable.c_str(), command.data(), nullptr, nullptr, FALSE, 0, nullptr, nullptr, &startup, &child))
        return false;
    CloseHandle(child.hThread);
    CloseHandle(child.hProcess);
    return true;
}

Json Request(std::string operation, Object arguments) {
    arguments.emplace("version", Json(1.0));
    arguments.emplace("operation", Json(std::move(operation)));
    return Json(std::move(arguments));
}

Json Exchange(const std::wstring& directory, const std::wstring& root, const Json& request, std::stop_token stop) {
    try {
        auto payload = request.serialize();
        if (payload.empty() || payload.size() > RequestLimit) throw std::runtime_error("request");
        Handle bridgeInput, inputWriter, outputReader, bridgeOutput;
        Pipe(bridgeInput, inputWriter, false);
        Pipe(outputReader, bridgeOutput, true);
        HANDLE inherited[]{bridgeInput.get(), bridgeOutput.get()};
        AttributeList attributes(inherited);
        auto executable = directory + L"Morphflex.TrayBridge.exe";
        auto command = Quote(executable) + L" --root " + Quote(root);
        STARTUPINFOEXW startup{};
        startup.StartupInfo.cb = sizeof(startup);
        startup.StartupInfo.dwFlags = STARTF_USESTDHANDLES;
        startup.StartupInfo.hStdInput = bridgeInput.get();
        startup.StartupInfo.hStdOutput = bridgeOutput.get();
        startup.StartupInfo.hStdError = bridgeOutput.get();
        startup.lpAttributeList = attributes.list;

        Handle job(CreateJobObjectW(nullptr, nullptr));
        JOBOBJECT_EXTENDED_LIMIT_INFORMATION limits{};
        limits.BasicLimitInformation.LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
        if (!job || !SetInformationJobObject(job.get(), JobObjectExtendedLimitInformation, &limits, sizeof(limits)))
            throw std::runtime_error("job");

        PROCESS_INFORMATION started{};
        if (!CreateProcessW(executable.c_str(), command.data(), nullptr, nullptr, TRUE,
            CREATE_NO_WINDOW | CREATE_SUSPENDED | EXTENDED_STARTUPINFO_PRESENT, nullptr,
            directory.c_str(), &startup.StartupInfo, &started)) throw std::runtime_error("start");
        Handle process(started.hProcess), thread(started.hThread);
        bridgeInput.reset();
        bridgeOutput.reset();
        if (!AssignProcessToJobObject(job.get(), process.get())) {
            TerminateProcess(process.get(), 1);
            throw std::runtime_error("job");
        }
        if (ResumeThread(thread.get()) == static_cast<DWORD>(-1)) throw std::runtime_error("resume");
        DWORD length = static_cast<DWORD>(payload.size()), written = 0;
        if (!WriteFile(inputWriter.get(), &length, sizeof(length), &written, nullptr) || written != sizeof(length) ||
            !WriteFile(inputWriter.get(), payload.data(), length, &written, nullptr) || written != length)
            throw std::runtime_error("request");
        inputWriter.reset();

        ExchangeReader reader(outputReader.get(), stop);
        reader.Read(&length, sizeof(length));
        if (!length || length > ResponseLimit) throw std::runtime_error("reply-size");
        std::string reply(length, '\0');
        reader.Read(reply.data(), length);
        Json parsed;
        if (!picojson::parse(parsed, reply).empty() || Number(parsed, "version") != 1) throw std::runtime_error("reply-json");
        WaitForSingleObject(process.get(), 300);
        return parsed;
    } catch (const std::exception&) {
        return Json(Object{{"ok", Json(false)}, {"error", Json(std::string("bridge-unavailable"))}});
    }
}

bool ActivateTarget(const Json& target) {
    uint64_t address = 0, created = 0;
    int pid = Number(target, "processId");
    if (Text(target, "status") != "available" || pid <= 0 ||
        !Decimal(Text(target, "windowHandle"), address) || !Decimal(Text(target, "processStartFileTime"), created)) return false;
    auto window = reinterpret_cast<HWND>(static_cast<UINT_PTR>(address));
    Handle process(OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, static_cast<DWORD>(pid)));
    FILETIME creation{}, exit{}, kernel{}, user{};
    if (!process || !GetProcessTimes(process.get(), &creation, &exit, &kernel, &user) ||
        ((static_cast<uint64_t>(creation.dwHighDateTime) << 32) | creation.dwLowDateTime) != created ||
        exit.dwHighDateTime || exit.dwLowDateTime) return false;
    DWORD owner = 0;
    if (!GetWindowThreadProcessId(window, &owner) || owner != static_cast<DWORD>(pid) || !IsWindowVisible(window)) return false;
    if (IsIconic(window)) ShowWindowAsync(window, SW_RESTORE);
    return SetForegroundWindow(window) != FALSE;
}

std::wstring ProcessImage(DWORD pid) {
    Handle process(OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, pid));
    std::array<wchar_t, 32768> path{};
    DWORD length = static_cast<DWORD>(path.size());
    if (process && QueryFullProcessImageNameW(process.get(), 0, path.data(), &length))
        return std::wstring(path.data(), length);
    return {};
}

const Json& Field(const Json& document, std::string_view key) {
    static const Json absent;
    if (!document.is<Object>()) return absent;
    const auto& object = document.get<Object>();
    auto item = object.find(std::string(key));
    return item == object.end() ? absent : item->second;
}
std::string Text(const Json& document, std::string_view key) {
    const auto& value = Field(document, key);
    return value.is<std::string>() ? value.get<std::string>() : std::string{};
}
bool Flag(const Json& document, std::string_view key) {
    const auto& value = Field(document, key);
    return value.is<bool>() && value.get<bool>();
}
int Number(const Json& document, std::string_view key) {
    const auto& value = Field(document, key);
    return value.is<double>() && value.get<double>() >= 0 && value.get<double>() <= INT_MAX ?
        static_cast<int>(value.get<double>()) : 0;
}
const Array& Items(const Json& document, std::string_view key) {
    static const Array empty;
    const auto& value = Field(document, key);
    return value.is<Array>() ? value.get<Array>() : empty;
}
}
