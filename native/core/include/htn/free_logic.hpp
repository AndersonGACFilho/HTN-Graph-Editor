// Origin of free logic: where the engine code of an opaque constraint or effect set lives
// (C# FreeLogicOrigin and FreeLogicKind, #59).
#pragma once

#include <cstdint>
#include <string>
#include <string_view>

#include "htn/api.hpp"
#include "htn/status.hpp"

namespace htn {

/** How free logic was written. Values equal the C ABI's HTN_LOGIC_* codes and C# FreeLogicKind. */
enum class FreeLogicKind : int32_t {
    /** A function passed directly (C# form 5, a lambda). */
    Lambda = 0,
    /** A class written for it (C# form 6, a ConstraintBase or EffectBase subclass). */
    Class = 1,
};

/** Immutable description of where the code of a free-logic element lives. */
class HTN_CORE_API FreeLogicOrigin {
public:
    /** A lambda of unknown source ("lambda (source unknown)"). */
    FreeLogicOrigin() = default;

    /**
     * Origin of a lambda with the file and line captured at its call site; the path is kept
     * verbatim. Argument (ArgumentKind::SourceLine, the line in ErrorInfo::a,
     * `Source line must not be negative`) for a negative line.
     */
    static Status for_lambda(std::string_view source_file, int32_t source_line, FreeLogicOrigin& out, ErrorInfo& error);

    /** Origin of a class, named by its full type name (`Game.Npc.LowHealth`). */
    static FreeLogicOrigin for_class(std::string_view logic_type);

    /** Lambda or class. */
    FreeLogicKind kind() const { return kind_; }

    /** Full type name for a class; empty for a lambda. */
    const std::string& logic_type() const { return logic_type_; }

    /** File captured for a lambda (empty when unknown); empty for a class. */
    const std::string& source_file() const { return source_file_; }

    /** Line captured for a lambda (0 when unknown); 0 for a class. */
    int32_t source_line() const { return source_line_; }

    /** True when a non-empty file and a positive line are known. */
    bool has_source_location() const { return !source_file_.empty() && source_line_ > 0; }

    /** Same kind, type, file (byte for byte) and line. */
    bool equals(const FreeLogicOrigin& other) const;

    /**
     * Appends `lambda at Domain.cs:42` (file name only, file_name()), `lambda (source unknown)` or
     * `class Game.Npc.LowHealth`.
     */
    void append_text(std::string& out) const;

private:
    FreeLogicKind kind_ = FreeLogicKind::Lambda;
    std::string logic_type_;
    std::string source_file_;
    int32_t source_line_ = 0;
};

}  // namespace htn
