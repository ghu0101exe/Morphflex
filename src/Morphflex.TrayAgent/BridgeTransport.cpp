#include "BridgeTransport.h"

#include <Windows.h>
#include <winrt/base.h>
#include <array>
#include <atomic>
#include <cstdint>
#include <exception>
#include <filesystem>
#include <span>
#include <thread>

namespace morphflex::tray::detail
{
    namespace
    {
        // Declare storage before the initialized list so the list is released first.
        class ProcessAttributes
        {
        public:
            ProcessAttributes()
            {
                SIZE_T size = 0;
                InitializeProcThreadAttributeList(nullptr, 2, 0, &size);
                if (size == 0) winrt::throw_last_error();
                storage_.resize(size);
                auto* list = reinterpret_cast<LPPROC_THREAD_ATTRIBUTE_LIST>(storage_.data());
                winrt::check_bool(InitializeProcThreadAttributeList(list, 2, 0, &size));
                list_ = list;
            }

            ~ProcessAttributes() { DeleteProcThreadAttributeList(list_); }
            ProcessAttributes(const ProcessAttributes&) = delete;
            ProcessAttributes& operator=(const ProcessAttributes&) = delete;

            LPPROC_THREAD_ATTRIBUTE_LIST Get() const { return list_; }

        private:
            std::vector<std::byte> storage_;
            LPPROC_THREAD_ATTRIBUTE_LIST list_ = nullptr;
        };

        struct Pipe
        {
            winrt::handle read;
            winrt::handle write;

            explicit Pipe(bool childReads)
            {
                SECURITY_ATTRIBUTES security{ sizeof(security), nullptr, TRUE };
                winrt::check_bool(CreatePipe(read.put(), write.put(), &security, 0));
                winrt::check_bool(SetHandleInformation(childReads ? write.get() : read.get(), HANDLE_FLAG_INHERIT, 0));
            }
        };

        std::filesystem::path BridgePath()
        {
            std::wstring module(32'768, L'\0');
            const auto length = GetModuleFileNameW(nullptr, module.data(), static_cast<DWORD>(module.size()));
            if (length == 0 || length == module.size()) winrt::throw_last_error();
            module.resize(length);
            return std::filesystem::path(module).parent_path() / L"Morphflex.TrayBridge.exe";
        }

        std::wstring QuotePath(std::wstring_view path)
        {
            // Valid Windows paths cannot contain quotes. Double trailing backslashes before the closing quote.
            const auto last = path.find_last_not_of(L'\\');
            return L"\"" + std::wstring(path) + std::wstring(path.size() - (last + 1), L'\\') + L"\"";
        }

        class Child
        {
        public:
            Child(const std::filesystem::path& executable, std::wstring_view root, HANDLE input, HANDLE output)
            {
                SECURITY_ATTRIBUTES security{ sizeof(security), nullptr, TRUE };
                const HANDLE sink = CreateFileW(L"NUL", GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE,
                    &security, OPEN_EXISTING, FILE_ATTRIBUTE_NORMAL, nullptr);
                if (sink == INVALID_HANDLE_VALUE) winrt::throw_last_error();
                winrt::handle errorOutput(sink);

                job_.attach(CreateJobObjectW(nullptr, nullptr));
                if (!job_) winrt::throw_last_error();
                HANDLE jobList[] = { job_.get() };
                HANDLE inherited[] = { input, output, errorOutput.get() };
                ProcessAttributes attributes;
                winrt::check_bool(UpdateProcThreadAttribute(attributes.Get(), 0, PROC_THREAD_ATTRIBUTE_HANDLE_LIST,
                    inherited, sizeof(inherited), nullptr, nullptr));
                winrt::check_bool(UpdateProcThreadAttribute(attributes.Get(), 0, PROC_THREAD_ATTRIBUTE_JOB_LIST,
                    jobList, sizeof(jobList), nullptr, nullptr));

                STARTUPINFOEXW startup{};
                startup.StartupInfo.cb = sizeof(startup);
                startup.StartupInfo.dwFlags = STARTF_USESTDHANDLES;
                startup.StartupInfo.hStdInput = input;
                startup.StartupInfo.hStdOutput = output;
                startup.StartupInfo.hStdError = errorOutput.get();
                startup.lpAttributeList = attributes.Get();
                const auto directory = executable.parent_path();
                auto command = QuotePath(executable.native()) + L" --root " + QuotePath(root);
                PROCESS_INFORMATION process{};
                winrt::check_bool(CreateProcessW(executable.c_str(), command.data(), nullptr, nullptr, TRUE,
                    EXTENDED_STARTUPINFO_PRESENT | CREATE_NO_WINDOW, nullptr, directory.c_str(),
                    &startup.StartupInfo, &process));
                process_.attach(process.hProcess);
                CloseHandle(process.hThread);
            }

            ~Child() { Stop(); }
            Child(const Child&) = delete;
            Child& operator=(const Child&) = delete;

            HANDLE Get() const { return process_.get(); }

            void Stop() const noexcept
            {
                BOOL owned = FALSE;
                if (WaitForSingleObject(process_.get(), 0) == WAIT_TIMEOUT &&
                    IsProcessInJob(process_.get(), job_.get(), &owned) && owned)
                {
                    // Target only this Bridge process, even if its job contains other processes.
                    TerminateProcess(process_.get(), ERROR_CANCELLED);
                }
            }

        private:
            winrt::handle job_;
            winrt::handle process_;
        };

        bool WriteFrame(HANDLE pipe, std::string_view payload, const std::atomic_bool& cancelled)
        {
            const auto size = static_cast<uint32_t>(payload.size());
            std::string frame(4, '\0');
            for (unsigned index = 0; index < 4; ++index)
                frame[index] = static_cast<char>(size >> (index * 8));
            frame.append(payload);

            size_t offset = 0;
            while (offset < frame.size() && !cancelled)
            {
                DWORD count = 0;
                if (!WriteFile(pipe, frame.data() + offset, static_cast<DWORD>(frame.size() - offset), &count, nullptr) ||
                    count == 0)
                    return false;
                offset += count;
            }
            return offset == frame.size();
        }

        bool ReadExact(HANDLE pipe, std::span<char> bytes, const std::atomic_bool& cancelled)
        {
            while (!bytes.empty() && !cancelled)
            {
                DWORD count = 0;
                if (!ReadFile(pipe, bytes.data(), static_cast<DWORD>(bytes.size()), &count, nullptr) || count == 0)
                    return false;
                bytes = bytes.subspan(count);
            }
            return bytes.empty();
        }

        bool WaitForCleanExit(HANDLE process, HANDLE stopEvent)
        {
            const HANDLE handles[] = { stopEvent, process };
            DWORD exitCode = 0;
            return WaitForMultipleObjects(2, handles, FALSE, INFINITE) == WAIT_OBJECT_0 + 1 &&
                GetExitCodeProcess(process, &exitCode) && exitCode == 0;
        }

        FrameReply ReadFrame(HANDLE pipe, HANDLE process, HANDLE stopEvent, const std::atomic_bool& cancelled)
        {
            std::array<char, 4> prefix{};
            if (!ReadExact(pipe, prefix, cancelled))
                return { WaitForCleanExit(process, stopEvent) ? BridgeStatus::InvalidResponse : BridgeStatus::Unavailable, {} };

            uint32_t size = 0;
            for (unsigned index = 0; index < prefix.size(); ++index)
                size |= static_cast<uint32_t>(static_cast<unsigned char>(prefix[index])) << (index * 8);
            if (size == 0 || size > responseLimit) return { BridgeStatus::InvalidResponse, {} };

            std::string payload(size, '\0');
            if (!ReadExact(pipe, payload, cancelled) || cancelled) return { BridgeStatus::InvalidResponse, {} };
            char trailing = 0;
            DWORD count = 0;
            if (ReadFile(pipe, &trailing, 1, &count, nullptr) ? count != 0 : GetLastError() != ERROR_BROKEN_PIPE)
                return { BridgeStatus::InvalidResponse, {} };
            if (!WaitForCleanExit(process, stopEvent)) return { BridgeStatus::Unavailable, {} };
            return { BridgeStatus::Ok, std::move(payload) };
        }
    }

    FrameReply Exchange(std::wstring_view runtimeRoot, std::string_view payload,
        std::chrono::milliseconds timeout, std::stop_token stop)
    {
        if (payload.empty() || payload.size() > requestLimit) return { BridgeStatus::InvalidRequest, {} };
        const auto deadline = std::chrono::steady_clock::now() + timeout;
        winrt::handle stopEvent(CreateEventW(nullptr, TRUE, FALSE, nullptr));
        if (!stopEvent) winrt::throw_last_error();
        std::stop_callback wake(stop, [&] { SetEvent(stopEvent.get()); });
        if (stop.stop_requested()) return { BridgeStatus::Cancelled, {} };

        Pipe request(true);
        Pipe response(false);
        const auto executable = BridgePath();
        const auto attributes = GetFileAttributesW(executable.c_str());
        if (attributes == INVALID_FILE_ATTRIBUTES || (attributes & (FILE_ATTRIBUTE_DIRECTORY | FILE_ATTRIBUTE_REPARSE_POINT)))
            return { BridgeStatus::Unavailable, {} };
        Child child(executable, runtimeRoot, request.read.get(), response.write.get());
        request.read.close();
        response.write.close();

        FrameReply reply{ BridgeStatus::Unavailable, {} };
        std::atomic_bool cancelled{ false };
        std::thread io([&]
        {
            try
            {
                const bool sent = WriteFrame(request.write.get(), payload, cancelled);
                request.write.close();
                if (sent) reply = ReadFrame(response.read.get(), child.Get(), stopEvent.get(), cancelled);
            }
            catch (const std::exception&)
            {
                // Allocation or transport failure is reported without raw process or path data.
            }
        });

        const HANDLE handles[] = { stopEvent.get(), io.native_handle() };
        const auto remaining = std::chrono::ceil<std::chrono::milliseconds>(deadline - std::chrono::steady_clock::now());
        const auto wait = WaitForMultipleObjects(2, handles, FALSE,
            remaining.count() <= 0 ? 0 : static_cast<DWORD>(remaining.count()));
        if (wait != WAIT_OBJECT_0 + 1)
        {
            cancelled = true;
            SetEvent(stopEvent.get());
            child.Stop();
            // Cancel any synchronous anonymous-pipe I/O, including a call racing the cancellation flag.
            while (WaitForSingleObject(io.native_handle(), 0) == WAIT_TIMEOUT)
            {
                CancelSynchronousIo(io.native_handle());
                if (WaitForSingleObject(io.native_handle(), 10) != WAIT_TIMEOUT) break;
            }
        }
        io.join();
        if (wait == WAIT_OBJECT_0) return { BridgeStatus::Cancelled, {} };
        if (wait == WAIT_TIMEOUT) return { BridgeStatus::Timeout, {} };
        if (wait != WAIT_OBJECT_0 + 1) return { BridgeStatus::Unavailable, {} };
        return reply;
    }
}
