#pragma once

#include "BridgeClient.h"
#include <stop_token>
#include <string_view>

namespace morphflex::tray::detail
{
    inline constexpr size_t requestLimit = 16 * 1024;
    inline constexpr size_t responseLimit = 2 * 1024 * 1024;

    struct FrameReply
    {
        BridgeStatus status;
        std::string payload;
    };

    FrameReply Exchange(std::wstring_view runtimeRoot, std::string_view payload,
        std::chrono::milliseconds timeout, std::stop_token stop);
}
