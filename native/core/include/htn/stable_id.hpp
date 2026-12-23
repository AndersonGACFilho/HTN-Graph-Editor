// Grammar and helpers for stable IDs (C# StableId, #11): segments `[a-z][a-z0-9_]*`, task IDs
// segment("/"segment)*, method IDs taskId "." segment, domain IDs one segment.
#pragma once

#include <string>
#include <string_view>

#include "htn/api.hpp"
#include "htn/status.hpp"

namespace htn {

/** Stable ID rules and helpers. Matching is ordinal ASCII; no state. */
struct HTN_CORE_API StableId {
    /** Whether `text` is one segment: [a-z][a-z0-9_]*. */
    static bool is_valid_segment(std::string_view text);

    /** Whether `text` is a task ID: segment("/"segment)*. */
    static bool is_valid_task_id(std::string_view text);

    /** Whether `text` is a method ID: taskId "." segment. */
    static bool is_valid_method_id(std::string_view text);

    /**
     * Derives a segment from a display name as the C# core does: canonical decomposition, non-spacing
     * marks of the BMP dropped, lowercase, each run of other characters one `_`, `_` trimmed at both
     * ends ("Já tem A e B" gives `ja_tem_a_e_b`). Argument (ArgumentKind::Name, `Cannot derive a stable
     * ID from the name '<name>'`) when the result is not a segment. Invalid UTF-8 reads as separators.
     */
    static Status from_name(std::string_view name, std::string& out, ErrorInfo& error);

    /**
     * Prefixes a task or method ID with a qualifier: qualify("combat", "attack.shoot") is
     * `combat/attack.shoot`. Argument (ArgumentKind::Prefix, `Invalid qualifier '<prefix>': expected a
     * task ID`) or (ArgumentKind::Id, `Invalid ID '<id>': expected a task ID or a method ID`).
     */
    static Status qualify(std::string_view prefix, std::string_view id, std::string& out, ErrorInfo& error);
};

}  // namespace htn
