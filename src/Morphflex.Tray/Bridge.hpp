#pragma once

#include <windows.h>
#include <stop_token>
#include <string>
#include <string_view>
#include "vendor/picojson.h"

namespace morphflex {
class Handle {
    HANDLE value_;
public:
    explicit Handle(HANDLE value = nullptr) : value_(value) {}
    ~Handle() { reset(); }
    Handle(const Handle&) = delete;
    Handle& operator=(const Handle&) = delete;
    HANDLE get() const { return value_; }
    explicit operator bool() const { return value_ && value_ != INVALID_HANDLE_VALUE; }
    void reset(HANDLE replacement = nullptr) {
        if (*this) CloseHandle(value_);
        value_ = replacement;
    }
};

using Json = picojson::value;
using Object = picojson::object;
using Array = picojson::array;

std::wstring Widen(std::string_view text);
std::string Narrow(std::wstring_view text);
std::wstring Quote(std::wstring_view text);
std::wstring RuntimeRoot(int argc, wchar_t** argv);
std::wstring Scope(std::wstring_view root);
std::wstring ModuleDirectory();
bool Spawn(const std::wstring& executable, const std::wstring& arguments);
Json Request(std::string operation, Object arguments = {});
Json Exchange(const std::wstring& directory, const std::wstring& root, const Json& request, std::stop_token stop);
bool ActivateTarget(const Json& target);
std::wstring ProcessImage(DWORD pid);
const Json& Field(const Json& document, std::string_view key);
std::string Text(const Json& document, std::string_view key);
bool Flag(const Json& document, std::string_view key);
int Number(const Json& document, std::string_view key);
const Array& Items(const Json& document, std::string_view key);
}
