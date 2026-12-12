#pragma once

#include <chrono>
#include <functional>
#include <memory>
#include <optional>
#include <string>
#include <variant>
#include <vector>

namespace morphflex::tray
{
    struct SessionKey
    {
        std::wstring seatId;
        std::wstring sessionId;
    };

    enum class CloseBehavior { Close, Tray, Ask };

    struct SnapshotRequest { bool includeResources = false; };
    struct RefreshRequest {};
    struct PreviewHibernateRequest {};
    struct ActivationTargetRequest { SessionKey target; };
    struct HibernateRequest { std::vector<SessionKey> reviewed; };
    struct PreferencePatch
    {
        std::optional<bool> privacyMode;
        std::optional<CloseBehavior> closeBehavior;
        std::optional<bool> startAtSignIn;
    };

    using BridgeRequest = std::variant<SnapshotRequest, RefreshRequest, PreviewHibernateRequest,
        ActivationTargetRequest, HibernateRequest, PreferencePatch>;

    enum class BridgeStatus
    {
        Ok, Unavailable, InvalidRequest, InvalidResponse, UnsupportedVersion, Timeout, Cancelled, SnapshotRequired,
        BadFrame, BadRequest, RuntimeUnavailable, OperationUnavailable, OperationFailed, ResponseTooLarge
    };

    struct BridgeReply
    {
        BridgeStatus status;
        // Validated, UTF-8 JSON for the operation's result object.
        std::shared_ptr<const std::string> result;
    };

    struct CachedSnapshot
    {
        std::shared_ptr<const std::string> result;
        bool stale = true;
    };

    class BridgeClient
    {
    public:
        using Completion = std::function<void(BridgeReply)>;

        explicit BridgeClient(std::wstring runtimeRoot,
            std::chrono::milliseconds timeout = std::chrono::seconds{72});
        ~BridgeClient();

        // Returns false when busy or when no completion was supplied. The worker calls completion once
        // for accepted requests. Post back to the UI thread and keep the callback short.
        // After a mutation times out, a successful snapshot is required before another mutation.
        // Shutdown cancels outstanding I/O and joins the worker, so callbacks must not destroy the client.
        [[nodiscard]] bool Submit(BridgeRequest request, Completion completion);
        [[nodiscard]] CachedSnapshot ReadCache() const;

    private:
        struct State;
        std::unique_ptr<State> state_;
    };
}
