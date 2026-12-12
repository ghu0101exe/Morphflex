#include "BridgeClient.h"

#include <Windows.h>
#include <algorithm>
#include <array>
#include <chrono>
#include <cstdint>
#include <filesystem>
#include <fstream>
#include <future>
#include <iostream>
#include <stdexcept>
#include <string_view>

using namespace std::chrono_literals;
using namespace morphflex::tray;

namespace
{
    constexpr std::string_view validSnapshot = R"({"version":1,"ok":true,"result":{"capturedAt":"2026-12-12T00:00:00Z","registeredSeats":0,"runningSeats":0,"standbySeats":0,"knownQuotaSeats":0,"lowQuotaSeats":null,"seats":[],"preferences":{"privacyMode":true,"closeBehavior":"close","startAtSignIn":false},"resources":null}})";

    void Check(bool condition, const char* message)
    {
        if (!condition) throw std::runtime_error(message);
    }

    void WriteMode(const std::filesystem::path& root, const char* mode)
    {
        std::ofstream stream(root / L"fixture-mode.txt", std::ios::trunc);
        stream << mode;
        stream.close();
        Check(stream.good(), "Cannot configure child fixture");
    }

    void WriteFrame(std::string_view body, DWORD declaredSize, bool fragmented = false)
    {
        const HANDLE output = GetStdHandle(STD_OUTPUT_HANDLE);
        for (unsigned index = 0; index != 4; ++index)
        {
            const auto byte = static_cast<unsigned char>(declaredSize >> (index * 8));
            DWORD written = 0;
            Check(WriteFile(output, &byte, 1, &written, nullptr) && written == 1, "Cannot write fixture prefix");
            if (fragmented) Sleep(4);
        }
        for (size_t offset = 0; offset < body.size();)
        {
            const auto count = static_cast<DWORD>(fragmented ? 7 : body.size());
            DWORD written = 0;
            Check(WriteFile(output, body.data() + offset,
                (std::min)(count, static_cast<DWORD>(body.size() - offset)), &written, nullptr) && written != 0,
                "Cannot write fixture payload");
            offset += written;
            if (fragmented) Sleep(2);
        }
    }

    int Child(const std::filesystem::path& root)
    {
        std::string mode;
        std::ifstream(root / L"fixture-mode.txt") >> mode;
        if (mode == "hang")
        {
            std::ofstream(root / L"fixture-pid.txt") << GetCurrentProcessId() << '\n';
            Sleep(15'000);
            return 0;
        }

        std::array<char, 1024> input{};
        DWORD read = 0;
        while (ReadFile(GetStdHandle(STD_INPUT_HANDLE), input.data(), static_cast<DWORD>(input.size()), &read, nullptr) &&
            read != 0) {}
        if (mode == "nonzero") return 7;
        if (mode == "oversized") WriteFrame({}, 2 * 1024 * 1024 + 1);
        else if (mode == "short") WriteFrame("{", 32);
        else if (mode == "version")
        {
            constexpr std::string_view response = R"({"version":2,"ok":false,"error":"bad-request"})";
            WriteFrame(response, static_cast<DWORD>(response.size()));
        }
        else if (mode == "utf8") WriteFrame("\xFF", 1);
        else if (mode == "json") WriteFrame("{", 1);
        else if (mode == "shape")
        {
            constexpr std::string_view response = R"({"version":1,"ok":true,"result":{}})";
            WriteFrame(response, static_cast<DWORD>(response.size()));
        }
        else if (mode == "seat-shape")
        {
            std::string response(validSnapshot);
            response.replace(response.find(R"("registeredSeats":0)"), 19, R"("registeredSeats":1)");
            response.replace(response.find(R"("seats":[])"), 10,
                R"("seats":[{"seatId":"10000000-0000-4000-8000-000000000001","sessionId":null,"quota":[]}])");
            WriteFrame(response, static_cast<DWORD>(response.size()));
        }
        else if (mode == "inheritance")
        {
            uintptr_t unrelatedHandle = 0;
            std::ifstream(root / L"sentinel-handle.txt") >> unrelatedHandle;
            SetEvent(reinterpret_cast<HANDLE>(unrelatedHandle));
            WriteFrame(validSnapshot, static_cast<DWORD>(validSnapshot.size()));
        }
        else if (mode == "trailing")
        {
            WriteFrame(validSnapshot, static_cast<DWORD>(validSnapshot.size()));
            WriteFrame({}, 1);
        }
        else if (mode == "valid")
            WriteFrame(validSnapshot, static_cast<DWORD>(validSnapshot.size()), true);
        else return 6;
        return 0;
    }

    std::future<BridgeReply> Start(BridgeClient& client, BridgeRequest request)
    {
        auto done = std::make_shared<std::promise<BridgeReply>>();
        auto result = done->get_future();
        Check(client.Submit(std::move(request), [done](BridgeReply reply) { done->set_value(std::move(reply)); }),
            "Bridge request was not accepted");
        return result;
    }

    BridgeReply Await(std::future<BridgeReply>& result)
    {
        Check(result.wait_for(8s) == std::future_status::ready, "Bridge completion was not delivered");
        return result.get();
    }

    BridgeReply Invoke(BridgeClient& client, BridgeRequest request)
    {
        auto result = Start(client, std::move(request));
        return Await(result);
    }

    BridgeReply Expect(BridgeClient& client, BridgeRequest request, BridgeStatus status)
    {
        auto result = Invoke(client, std::move(request));
        if (result.status != status)
            throw std::runtime_error("Expected Bridge status " + std::to_string(static_cast<int>(status)) +
                ", got " + std::to_string(static_cast<int>(result.status)));
        return result;
    }

    void Contains(const BridgeReply& reply, std::string_view value)
    {
        Check(reply.result && reply.result->find(value) != std::string::npos, "Missing Bridge result");
    }

    void RealBridge(const std::filesystem::path& root)
    {
        BridgeClient client(root.wstring(), 8s);
        auto snapshot = Expect(client, SnapshotRequest{ true }, BridgeStatus::Ok);
        Contains(snapshot, R"("registeredSeats":0)");
        Contains(snapshot, R"("complete":true)");
        Check(client.ReadCache().result == snapshot.result && !client.ReadCache().stale, "Snapshot was not cached");
        Contains(Expect(client, RefreshRequest{}, BridgeStatus::Ok), R"("results":[])");
        Contains(Expect(client, PreviewHibernateRequest{}, BridgeStatus::Ok), R"("sessions":[])");

        const SessionKey key{ L"10000000-0000-4000-8000-000000000001", L"20000000-0000-4000-8000-000000000001" };
        Contains(Expect(client, ActivationTargetRequest{ key }, BridgeStatus::Ok), "session-changed");
        Contains(Expect(client, HibernateRequest{ { key } }, BridgeStatus::Ok), "already-stopped");
        Contains(Expect(client, PreferencePatch{ {}, CloseBehavior::Tray, {} }, BridgeStatus::Ok),
            R"("closeBehavior":"tray")");
        Contains(Expect(client, SnapshotRequest{}, BridgeStatus::Ok), R"("closeBehavior":"tray")");

        Expect(client, HibernateRequest{ { key, key } }, BridgeStatus::BadRequest);
        Expect(client, PreferencePatch{}, BridgeStatus::InvalidRequest);
        Expect(client, PreferencePatch{ false, {}, {} }, BridgeStatus::Ok);
        Contains(Expect(client, SnapshotRequest{}, BridgeStatus::Ok), R"("privacyMode":false)");
        Expect(client, PreferencePatch{ true, {}, {} }, BridgeStatus::Ok);
        Check(!client.ReadCache().result, "Enabling privacy kept a less private cached snapshot");
        std::cout << "PASS all six operations against the pinned Bridge, cache, and safe request errors\n";
    }

    void InvalidFrames(const std::filesystem::path& root)
    {
        BridgeClient client(root.wstring(), 4s);
        WriteMode(root, "valid");
        const auto good = Expect(client, SnapshotRequest{}, BridgeStatus::Ok).result;
        for (const auto* mode : { "oversized", "short", "utf8", "json", "shape", "seat-shape", "trailing" })
        {
            WriteMode(root, mode);
            Expect(client, SnapshotRequest{}, BridgeStatus::InvalidResponse);
            Check(client.ReadCache().result == good && client.ReadCache().stale, "Bad response replaced the cache");
        }
        WriteMode(root, "version");
        Expect(client, SnapshotRequest{}, BridgeStatus::UnsupportedVersion);
        WriteMode(root, "nonzero");
        Expect(client, SnapshotRequest{}, BridgeStatus::Unavailable);
        std::cout << "PASS fragmented reads, frame bounds, malformed UTF-8/JSON, version, and exit status\n";
    }

    DWORD WaitForFixturePid(const std::filesystem::path& root)
    {
        const auto end = std::chrono::steady_clock::now() + 1500ms;
        do
        {
            DWORD pid = 0;
            if (std::ifstream(root / L"fixture-pid.txt") >> pid && pid != 0) return pid;
            Sleep(5);
        } while (std::chrono::steady_clock::now() < end);
        throw std::runtime_error("Hung fixture did not start");
    }

    void Watchdog(const std::filesystem::path& root)
    {
        BridgeClient client(root.wstring(), 2200ms);
        WriteMode(root, "hang");
        const auto start = std::chrono::steady_clock::now();
        auto running = Start(client, RefreshRequest{});
        Check(std::chrono::steady_clock::now() - start < 400ms, "Submission blocked the caller");
        Check(!client.Submit(SnapshotRequest{}, [](BridgeReply) {}), "Concurrent request was accepted");

        const HANDLE child = OpenProcess(SYNCHRONIZE, FALSE, WaitForFixturePid(root));
        Check(child != nullptr, "Cannot verify watchdog fixture");
        const auto reply = Await(running);
        const auto childStopped = WaitForSingleObject(child, 1000);
        CloseHandle(child);
        Check(reply.status == BridgeStatus::Timeout && childStopped == WAIT_OBJECT_0, "Watchdog did not stop its helper");
        Check(std::chrono::steady_clock::now() - start < 4500ms, "Watchdog did not bound the exchange");

        Expect(client, PreferencePatch{ true, {}, {} }, BridgeStatus::SnapshotRequired);
        WriteMode(root, "seat-shape");
        Expect(client, SnapshotRequest{}, BridgeStatus::InvalidResponse);
        Expect(client, RefreshRequest{}, BridgeStatus::SnapshotRequired);
        WriteMode(root, "valid");
        Expect(client, SnapshotRequest{}, BridgeStatus::Ok);
        WriteMode(root, "nonzero");
        Expect(client, RefreshRequest{}, BridgeStatus::Unavailable);
        std::cout << "PASS nonblocking submission, watchdog, and snapshot required before retry\n";
    }

    void IsolationAndShutdown(const std::filesystem::path& root)
    {
        const auto runtime = root / L"shutdown";
        std::filesystem::create_directory(runtime);
        auto client = std::make_unique<BridgeClient>(runtime.wstring(), 8s);
        SECURITY_ATTRIBUTES inheritable{ sizeof(inheritable), nullptr, TRUE };
        const std::unique_ptr<void, decltype(&CloseHandle)> sentinel(
            CreateEventW(&inheritable, TRUE, FALSE, nullptr), CloseHandle);
        Check(sentinel != nullptr, "Cannot create inheritance fixture");
        std::ofstream(runtime / L"sentinel-handle.txt") << reinterpret_cast<uintptr_t>(sentinel.get()) << '\n';
        WriteMode(runtime, "inheritance");
        Expect(*client, SnapshotRequest{}, BridgeStatus::Ok);
        Check(WaitForSingleObject(sentinel.get(), 0) == WAIT_TIMEOUT, "Child inherited an unrelated handle");

        WriteMode(runtime, "hang");
        auto running = Start(*client, SnapshotRequest{});
        const std::unique_ptr<void, decltype(&CloseHandle)> child(
            OpenProcess(SYNCHRONIZE, FALSE, WaitForFixturePid(runtime)), CloseHandle);
        Check(child != nullptr, "Cannot verify shutdown fixture");
        const auto start = std::chrono::steady_clock::now();
        client.reset();
        Check(std::chrono::steady_clock::now() - start < 2s, "Client shutdown was blocked by its helper");
        Check(Await(running).status == BridgeStatus::Cancelled &&
            WaitForSingleObject(child.get(), 1000) == WAIT_OBJECT_0, "Client shutdown left its helper running");
        std::cout << "PASS explicit handle isolation and cancellation during client shutdown\n";
    }
}

int wmain(int argc, wchar_t** argv)
{
    try
    {
        if (argc == 3 && std::wstring_view(argv[1]) == L"--root") return Child(argv[2]);
        Check(argc == 3, "Expected suite and fixture root");
        const std::filesystem::path root(argv[2]);
        const std::wstring_view suite(argv[1]);
        if (suite == L"real") RealBridge(root);
        else if (suite == L"fixture")
        {
            InvalidFrames(root);
            Watchdog(root);
            IsolationAndShutdown(root);
        }
        else if (suite == L"missing")
        {
            BridgeClient client(root.wstring(), 2s);
            Expect(client, SnapshotRequest{}, BridgeStatus::Unavailable);
            Check(!client.ReadCache().result, "A missing helper created a cache");
            std::cout << "PASS missing sibling Bridge\n";
        }
        else Check(false, "Unknown suite");
        return 0;
    }
    catch (const std::exception& error)
    {
        std::cerr << error.what() << '\n';
        return 1;
    }
}
