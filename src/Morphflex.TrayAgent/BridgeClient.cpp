#include "BridgeClient.h"

#include <Windows.h>
#include <roapi.h>
#include <winrt/Windows.Data.Json.h>
#include <winrt/Windows.Foundation.Collections.h>
#include <algorithm>
#include <array>
#include <cmath>
#include <condition_variable>
#include <mutex>
#include <exception>
#include <thread>
#include "BridgeTransport.h"

namespace morphflex::tray
{
    namespace
    {
        using namespace winrt::Windows::Data::Json;

        struct MtaLease
        {
            CO_MTA_USAGE_COOKIE cookie{};
            const HRESULT result = CoIncrementMTAUsage(&cookie);
            ~MtaLease() { if (SUCCEEDED(result)) CoDecrementMTAUsage(cookie); }
        };

        struct Apartment
        {
            Apartment()
            {
                // Windows.Data.Json must survive a gap between two client workers on the same host.
                static const MtaLease processMta;
                result = FAILED(processMta.result) ? processMta.result : RoInitialize(RO_INIT_MULTITHREADED);
            }

            ~Apartment() { if (SUCCEEDED(result)) RoUninitialize(); }
            HRESULT result;
        };

        // Keep activation factories local to the initialized worker apartment.
        struct JsonFactories
        {
            const winrt::Windows::Foundation::IActivationFactory objects = winrt::get_activation_factory<JsonObject>();
            const winrt::Windows::Foundation::IActivationFactory arrays = winrt::get_activation_factory<JsonArray>();
            const IJsonValueStatics values = winrt::get_activation_factory<JsonValue, IJsonValueStatics>();
            const IJsonObjectStatics parser = winrt::get_activation_factory<JsonObject, IJsonObjectStatics>();

            JsonObject Object() const { return objects.ActivateInstance<JsonObject>(); }
            JsonArray Array() const { return arrays.ActivateInstance<JsonArray>(); }
        };

        bool IsDrivePath(std::wstring_view root)
        {
            return root.size() >= 3 && root.size() < 32'600 &&
                ((root[0] >= L'A' && root[0] <= L'Z') || (root[0] >= L'a' && root[0] <= L'z')) &&
                root[1] == L':' && (root[2] == L'\\' || root[2] == L'/') &&
                root.find_first_of(std::wstring_view(L"\"\0", 2)) == std::wstring_view::npos;
        }

        bool IsMutation(const BridgeRequest& request)
        {
            return std::holds_alternative<RefreshRequest>(request) ||
                std::holds_alternative<HibernateRequest>(request) ||
                std::holds_alternative<PreferencePatch>(request);
        }

        JsonObject Request(const JsonFactories& json, winrt::param::hstring operation)
        {
            auto result = json.Object();
            result.Insert(L"version", json.values.CreateNumberValue(1));
            result.Insert(L"operation", json.values.CreateStringValue(operation));
            return result;
        }

        JsonObject Encode(const JsonFactories& json, const SnapshotRequest& request)
        {
            auto body = Request(json, L"snapshot");
            body.Insert(L"includeResources", json.values.CreateBooleanValue(request.includeResources));
            return body;
        }

        JsonObject Encode(const JsonFactories& json, const RefreshRequest&) { return Request(json, L"refresh"); }
        JsonObject Encode(const JsonFactories& json, const PreviewHibernateRequest&) { return Request(json, L"previewHibernate"); }

        bool IsGuid(std::wstring_view value)
        {
            if (value.size() != 36 || value == L"00000000-0000-0000-0000-000000000000") return false;
            for (size_t index = 0; index < value.size(); ++index)
            {
                const auto character = value[index];
                const bool hex = (character >= L'0' && character <= L'9') ||
                    (character >= L'a' && character <= L'f') || (character >= L'A' && character <= L'F');
                if ((index == 8 || index == 13 || index == 18 || index == 23) ? character != L'-' : !hex)
                    return false;
            }
            return true;
        }

        JsonObject EncodeSession(const JsonFactories& json, const SessionKey& session)
        {
            if (!IsGuid(session.seatId) || !IsGuid(session.sessionId)) return nullptr;
            auto value = json.Object();
            value.Insert(L"seatId", json.values.CreateStringValue(session.seatId));
            value.Insert(L"sessionId", json.values.CreateStringValue(session.sessionId));
            return value;
        }

        JsonObject Encode(const JsonFactories& json, const ActivationTargetRequest& request)
        {
            const auto target = EncodeSession(json, request.target);
            if (!target) return nullptr;
            auto body = Request(json, L"activationTarget");
            body.Insert(L"target", target);
            return body;
        }

        JsonObject Encode(const JsonFactories& json, const HibernateRequest& request)
        {
            if (request.reviewed.empty() || request.reviewed.size() > 100) return nullptr;
            auto reviewed = json.Array();
            for (const auto& session : request.reviewed)
            {
                const auto encoded = EncodeSession(json, session);
                if (!encoded) return nullptr;
                reviewed.Append(encoded);
            }
            auto body = Request(json, L"hibernate");
            body.Insert(L"reviewed", reviewed);
            return body;
        }

        JsonObject Encode(const JsonFactories& json, const PreferencePatch& request)
        {
            auto values = json.Object();
            if (request.privacyMode) values.Insert(L"privacyMode", json.values.CreateBooleanValue(*request.privacyMode));
            if (request.startAtSignIn) values.Insert(L"startAtSignIn", json.values.CreateBooleanValue(*request.startAtSignIn));
            if (request.closeBehavior)
            {
                constexpr std::array choices{ L"close", L"tray", L"ask" };
                const auto index = static_cast<size_t>(*request.closeBehavior);
                if (index >= choices.size()) return nullptr;
                values.Insert(L"closeBehavior", json.values.CreateStringValue(choices[index]));
            }
            if (values.Size() == 0) return nullptr;
            auto body = Request(json, L"setPreferences");
            body.Insert(L"preferences", values);
            return body;
        }

        BridgeStatus ErrorStatus(std::wstring_view code)
        {
            constexpr std::pair<std::wstring_view, BridgeStatus> errors[] =
            {
                { L"bad-frame", BridgeStatus::BadFrame },
                { L"bad-request", BridgeStatus::BadRequest },
                { L"unsupported-version", BridgeStatus::UnsupportedVersion },
                { L"runtime-unavailable", BridgeStatus::RuntimeUnavailable },
                { L"operation-unavailable", BridgeStatus::OperationUnavailable },
                { L"operation-failed", BridgeStatus::OperationFailed },
                { L"operation-timeout", BridgeStatus::Timeout },
                { L"response-too-large", BridgeStatus::ResponseTooLarge }
            };
            for (const auto& [name, status] : errors)
                if (code == name) return status;
            return BridgeStatus::Unavailable;
        }

        bool NullableField(const JsonObject& object, const wchar_t* key, JsonValueType type)
        {
            const auto actual = object.GetNamedValue(key).ValueType();
            return actual == JsonValueType::Null || actual == type;
        }

        bool PreferencesValid(const JsonObject& object)
        {
            object.GetNamedBoolean(L"privacyMode");
            object.GetNamedBoolean(L"startAtSignIn");
            const auto close = object.GetNamedString(L"closeBehavior");
            return close == L"close" || close == L"tray" || close == L"ask";
        }

        double Count(const JsonObject& object, const wchar_t* key)
        {
            const double value = object.GetNamedNumber(key);
            if (!std::isfinite(value) || value < 0 || value != std::floor(value))
                throw winrt::hresult_invalid_argument();
            return value;
        }

        bool QuotaValid(const JsonObject& bucket)
        {
            if (bucket.GetNamedString(L"product").empty() || bucket.GetNamedString(L"window").empty() ||
                bucket.GetNamedString(L"observedAt").empty() || bucket.GetNamedString(L"source").empty() ||
                !NullableField(bucket, L"resetAt", JsonValueType::String))
                return false;
            bucket.GetNamedBoolean(L"stale");
            const auto remaining = bucket.GetNamedValue(L"remaining");
            if (remaining.ValueType() == JsonValueType::Null) return true;
            const auto percentage = remaining.GetNumber();
            return percentage >= 0 && percentage <= 100;
        }

        bool SeatValid(const JsonObject& seat)
        {
            if (!IsGuid(seat.GetNamedString(L"seatId")) || !NullableField(seat, L"subscription", JsonValueType::String))
                return false;
            for (const auto* key : { L"alias", L"badge", L"badgeColor", L"displayName", L"provider" })
                if (seat.GetNamedString(key).empty()) return false;

            const auto state = seat.GetNamedString(L"state");
            if (state != L"standby" && state != L"launching" && state != L"running" &&
                state != L"stopping" && state != L"unknown")
                return false;
            const auto session = seat.GetNamedValue(L"sessionId");
            if (session.ValueType() != JsonValueType::Null && !IsGuid(session.GetString())) return false;
            seat.GetNamedBoolean(L"refreshPending");
            seat.GetNamedBoolean(L"identityWarning");
            Count(seat, L"omittedQuotaBuckets");

            const auto quota = seat.GetNamedArray(L"quota");
            if (quota.Size() > 16) return false;
            for (const auto& row : quota)
                if (!QuotaValid(row.GetObject())) return false;
            return true;
        }

        bool ResourcesValid(const JsonObject& resources)
        {
            Count(resources, L"bridgeWorkingSetBytes");
            const auto active = Count(resources, L"activeJobs");
            const auto measured = Count(resources, L"measuredJobs");
            resources.GetNamedBoolean(L"complete");
            if (resources.GetNamedValue(L"managedWorkingSetBytes").ValueType() != JsonValueType::Null)
                Count(resources, L"managedWorkingSetBytes");
            return measured <= active;
        }

        bool SnapshotValid(const JsonObject& object)
        {
            if (object.GetNamedString(L"capturedAt").empty() || !PreferencesValid(object.GetNamedObject(L"preferences")))
                return false;
            const auto seats = object.GetNamedArray(L"seats");
            const auto registered = Count(object, L"registeredSeats");
            if (registered != seats.Size() || Count(object, L"runningSeats") + Count(object, L"standbySeats") > registered ||
                Count(object, L"knownQuotaSeats") > registered)
                return false;
            if (object.GetNamedValue(L"lowQuotaSeats").ValueType() != JsonValueType::Null &&
                Count(object, L"lowQuotaSeats") > registered)
                return false;
            for (const auto& row : seats)
                if (!SeatValid(row.GetObject())) return false;

            const auto resources = object.GetNamedValue(L"resources");
            return resources.ValueType() == JsonValueType::Null || ResourcesValid(resources.GetObject());
        }

        bool ResultValid(const JsonObject& result, const BridgeRequest& request)
        {
            if (std::holds_alternative<SnapshotRequest>(request)) return SnapshotValid(result);
            if (std::holds_alternative<PreferencePatch>(request)) return PreferencesValid(result);
            if (std::holds_alternative<ActivationTargetRequest>(request))
            {
                const auto status = result.GetNamedString(L"status");
                if (status != L"available") return !status.empty();
                return !result.GetNamedString(L"windowHandle").empty() &&
                    !result.GetNamedString(L"processStartFileTime").empty() && result.GetNamedNumber(L"processId") > 0;
            }
            const bool preview = std::holds_alternative<PreviewHibernateRequest>(request);
            for (const auto& value : result.GetNamedArray(preview ? L"sessions" : L"results"))
            {
                const auto row = value.GetObject();
                if (!IsGuid(row.GetNamedString(L"seatId"))) return false;
                if (preview)
                {
                    if (!IsGuid(row.GetNamedString(L"sessionId"))) return false;
                    row.GetNamedBoolean(L"supportsGracefulClose");
                }
                else if (row.GetNamedString(L"status").empty()) return false;
            }
            return true;
        }

        BridgeReply Decode(const JsonFactories& json, const std::string& payload, const BridgeRequest& request)
        {
            const auto bytes = static_cast<int>(payload.size());
            const auto count = MultiByteToWideChar(CP_UTF8, MB_ERR_INVALID_CHARS, payload.data(), bytes, nullptr, 0);
            if (count == 0) return { BridgeStatus::InvalidResponse, {} };
            std::wstring text(static_cast<size_t>(count), L'\0');
            if (MultiByteToWideChar(CP_UTF8, MB_ERR_INVALID_CHARS, payload.data(), bytes, text.data(), count) != count ||
                text.front() == L'\uFEFF')
                return { BridgeStatus::InvalidResponse, {} };

            try
            {
                JsonObject envelope{ nullptr };
                if (!json.parser.TryParse(text, envelope) || envelope.Size() != 3)
                    return { BridgeStatus::InvalidResponse, {} };
                if (envelope.GetNamedNumber(L"version") != 1) return { BridgeStatus::UnsupportedVersion, {} };
                if (!envelope.GetNamedBoolean(L"ok")) return { ErrorStatus(envelope.GetNamedString(L"error")), {} };
                const auto result = envelope.GetNamedObject(L"result");
                if (!ResultValid(result, request)) return { BridgeStatus::InvalidResponse, {} };
                return { BridgeStatus::Ok, std::make_shared<const std::string>(winrt::to_string(result.Stringify())) };
            }
            catch (const winrt::hresult_error&)
            {
                return { BridgeStatus::InvalidResponse, {} };
            }
        }

        BridgeReply RunRequest(const BridgeRequest& request, std::wstring_view root,
            std::chrono::milliseconds timeout, std::stop_token stop)
        {
            if (stop.stop_requested()) return { BridgeStatus::Cancelled, {} };
            if (!IsDrivePath(root)) return { BridgeStatus::InvalidRequest, {} };

            try
            {
                const JsonFactories json;
                const auto body = std::visit([&](const auto& value) { return Encode(json, value); }, request);
                if (!body) return { BridgeStatus::InvalidRequest, {} };
                const auto frame = detail::Exchange(root, winrt::to_string(body.Stringify()), timeout, stop);
                if (frame.status != BridgeStatus::Ok) return { frame.status, {} };
                return Decode(json, frame.payload, request);
            }
            catch (const winrt::hresult_error&)
            {
                return { BridgeStatus::Unavailable, {} };
            }
            catch (const std::exception&)
            {
                return { BridgeStatus::Unavailable, {} };
            }
        }
    }

    struct BridgeClient::State
    {
        struct Work
        {
            BridgeRequest request;
            Completion completion;
        };

        explicit State(std::wstring root, std::chrono::milliseconds deadline) :
            runtimeRoot(std::move(root)), timeout(std::clamp(deadline, std::chrono::milliseconds{ 1 },
                std::chrono::milliseconds{ 72'000 })), worker([this](std::stop_token stop) { Run(stop); }) {}

        void Run(std::stop_token stop)
        {
            std::optional<Apartment> apartment;
            for (;;)
            {
                std::unique_lock lock(mutex);
                if (!ready.wait(lock, stop, [this] { return pending.has_value(); })) return;
                auto work = std::move(*pending);
                pending.reset();
                const bool mutation = IsMutation(work.request);
                const bool blocked = mutation && snapshotRequired;
                lock.unlock();

                if (!apartment && !blocked && !stop.stop_requested()) apartment.emplace();
                BridgeReply reply{ BridgeStatus::Unavailable, {} };
                if (stop.stop_requested()) reply.status = BridgeStatus::Cancelled;
                else if (blocked) reply.status = BridgeStatus::SnapshotRequired;
                else if (SUCCEEDED(apartment->result)) reply = RunRequest(work.request, runtimeRoot, timeout, stop);

                lock.lock();
                if (std::holds_alternative<SnapshotRequest>(work.request))
                {
                    if (reply.status == BridgeStatus::Ok)
                    {
                        cache = { reply.result, false };
                        snapshotRequired = false;
                    }
                    else cache.stale = true;
                }
                if (mutation && (reply.status == BridgeStatus::Ok || reply.status == BridgeStatus::Timeout))
                {
                    cache.stale = true;
                    snapshotRequired = reply.status == BridgeStatus::Timeout;
                    const auto* preferences = std::get_if<PreferencePatch>(&work.request);
                    if (preferences && preferences->privacyMode == true) cache = {};
                }
                busy = false;
                lock.unlock();
                try { work.completion(std::move(reply)); }
                catch (...) { /* A callback must not stop transport processing. */ }
            }
        }

        std::wstring runtimeRoot;
        std::chrono::milliseconds timeout;
        mutable std::mutex mutex;
        std::condition_variable_any ready;
        std::optional<Work> pending;
        CachedSnapshot cache;
        bool snapshotRequired = false;
        bool busy = false;
        // Destroy the worker first so it cannot access state after that state's lifetime.
        std::jthread worker;
    };

    BridgeClient::BridgeClient(std::wstring runtimeRoot, std::chrono::milliseconds timeout) :
        state_(std::make_unique<State>(std::move(runtimeRoot), timeout)) {}
    BridgeClient::~BridgeClient() = default;

    bool BridgeClient::Submit(BridgeRequest request, Completion completion)
    {
        if (!completion) return false;
        {
            std::scoped_lock lock(state_->mutex);
            if (state_->busy) return false;
            state_->pending.emplace(State::Work{ std::move(request), std::move(completion) });
            state_->busy = true;
        }
        state_->ready.notify_one();
        return true;
    }

    CachedSnapshot BridgeClient::ReadCache() const
    {
        std::scoped_lock lock(state_->mutex);
        return state_->cache;
    }
}
