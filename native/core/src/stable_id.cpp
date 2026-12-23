#include "htn/stable_id.hpp"

#include <algorithm>
#include <cstdint>
#include <iterator>

namespace htn {
namespace {

struct CodeRange {
    uint16_t first;
    uint16_t last;
};

struct Decomposition {
    uint16_t code;
    char letter;
};

#include "stable_id_tables.inc"

constexpr char32_t kReplacement = 0xFFFD;
constexpr char32_t kBmpEnd = 0x10000;
constexpr char32_t kMaxCodePoint = 0x10FFFF;
constexpr char32_t kSurrogateFirst = 0xD800;
constexpr char32_t kSurrogateLast = 0xDFFF;
constexpr unsigned char kContinuationMask = 0xC0;
constexpr unsigned char kContinuationTag = 0x80;
constexpr unsigned char kContinuationBits = 0x3F;
constexpr int kContinuationShift = 6;

bool is_segment_start(char c) { return c >= 'a' && c <= 'z'; }

bool is_segment_char(char c) { return is_segment_start(c) || (c >= '0' && c <= '9') || c == '_'; }

// Length of the task ID at the start of `text` (segments separated by '/'), or 0.
std::size_t task_id_length(std::string_view text) {
    std::size_t i = 0;
    while (true) {
        if (i >= text.size() || !is_segment_start(text[i])) {
            return 0;
        }
        ++i;
        while (i < text.size() && is_segment_char(text[i])) {
            ++i;
        }
        if (i < text.size() && text[i] == '/') {
            ++i;
            continue;
        }
        return i;
    }
}

// Decodes the code point at `text[i]` and advances `i`; a malformed sequence reads as U+FFFD, one byte.
char32_t decode(std::string_view text, std::size_t& i) {
    const auto lead = static_cast<unsigned char>(text[i]);
    int extra = 0;
    char32_t code = 0;
    char32_t minimum = 0;
    if (lead < 0x80) {
        ++i;
        return lead;
    }
    if ((lead & 0xE0) == 0xC0) {
        extra = 1;
        code = lead & 0x1Fu;
        minimum = 0x80;
    } else if ((lead & 0xF0) == 0xE0) {
        extra = 2;
        code = lead & 0x0Fu;
        minimum = 0x800;
    } else if ((lead & 0xF8) == 0xF0) {
        extra = 3;
        code = lead & 0x07u;
        minimum = kBmpEnd;
    } else {
        ++i;
        return kReplacement;
    }
    if (i + static_cast<std::size_t>(extra) >= text.size()) {
        ++i;
        return kReplacement;
    }
    for (int k = 1; k <= extra; ++k) {
        const auto next = static_cast<unsigned char>(text[i + static_cast<std::size_t>(k)]);
        if ((next & kContinuationMask) != kContinuationTag) {
            ++i;
            return kReplacement;
        }
        code = (code << kContinuationShift) | (next & kContinuationBits);
    }
    if (code < minimum || code > kMaxCodePoint || (code >= kSurrogateFirst && code <= kSurrogateLast)) {
        ++i;
        return kReplacement;
    }
    i += static_cast<std::size_t>(extra) + 1;
    return code;
}

bool is_non_spacing_mark(char32_t code) {
    const auto value = static_cast<uint32_t>(code);
    const auto found = std::upper_bound(std::begin(kNonSpacingMarks), std::end(kNonSpacingMarks), value,
                                        [](uint32_t v, const CodeRange& range) { return v < range.first; });
    return found != std::begin(kNonSpacingMarks) && value <= std::prev(found)->last;
}

// The ASCII letter or digit a decomposing BMP code point reads as, or 0.
char decomposed_letter(char32_t code) {
    const auto value = static_cast<uint32_t>(code);
    const auto found = std::lower_bound(std::begin(kDecompositions), std::end(kDecompositions), value,
                                        [](const Decomposition& entry, uint32_t v) { return entry.code < v; });
    return found != std::end(kDecompositions) && found->code == value ? found->letter : '\0';
}

enum class Reading { Dropped, Separator, Letter };

// How one code point reads after decomposition, mark removal and lowercasing (`letter` when Letter).
Reading read(char32_t code, char& letter) {
    if (code >= kBmpEnd) {
        // Two surrogate code units in C#: never a non-spacing mark, never a letter.
        return Reading::Separator;
    }
    if (code < 0x80) {
        const auto c = static_cast<char>(code);
        if (c >= 'A' && c <= 'Z') {
            letter = static_cast<char>(c - 'A' + 'a');
            return Reading::Letter;
        }
        if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')) {
            letter = c;
            return Reading::Letter;
        }
        return Reading::Separator;
    }
    letter = decomposed_letter(code);
    if (letter != '\0') {
        return Reading::Letter;
    }
    return is_non_spacing_mark(code) ? Reading::Dropped : Reading::Separator;
}

Status fail(ErrorInfo& error, ArgumentKind argument) {
    error = ErrorInfo{};
    error.code = Status::Argument;
    error.argument = argument;
    return Status::Argument;
}

}  // namespace

bool StableId::is_valid_segment(std::string_view text) {
    return !text.empty() && task_id_length(text) == text.size() && text.find('/') == std::string_view::npos;
}

bool StableId::is_valid_task_id(std::string_view text) { return !text.empty() && task_id_length(text) == text.size(); }

bool StableId::is_valid_method_id(std::string_view text) {
    const std::size_t dot = text.rfind('.');
    if (dot == std::string_view::npos) {
        return false;
    }
    return is_valid_task_id(text.substr(0, dot)) && is_valid_segment(text.substr(dot + 1));
}

Status StableId::from_name(std::string_view name, std::string& out, ErrorInfo& error) {
    std::string segment;
    bool pending_separator = false;
    std::size_t i = 0;
    while (i < name.size()) {
        char letter = '\0';
        const Reading reading = read(decode(name, i), letter);
        if (reading == Reading::Dropped) {
            continue;
        }
        if (reading == Reading::Separator) {
            pending_separator = true;
            continue;
        }
        if (pending_separator && !segment.empty()) {
            segment.push_back('_');
        }
        pending_separator = false;
        segment.push_back(letter);
    }
    if (!is_valid_segment(segment)) {
        fail(error, ArgumentKind::Name);
        error.message.append("Cannot derive a stable ID from the name '").append(name).append("'");
        return Status::Argument;
    }
    out = std::move(segment);
    return Status::Ok;
}

Status StableId::qualify(std::string_view prefix, std::string_view id, std::string& out, ErrorInfo& error) {
    if (!is_valid_task_id(prefix)) {
        fail(error, ArgumentKind::Prefix);
        error.message.append("Invalid qualifier '").append(prefix).append("': expected a task ID");
        return Status::Argument;
    }
    if (!is_valid_task_id(id) && !is_valid_method_id(id)) {
        fail(error, ArgumentKind::Id);
        error.message.append("Invalid ID '").append(id).append("': expected a task ID or a method ID");
        return Status::Argument;
    }
    out.assign(prefix).append("/").append(id);
    return Status::Ok;
}

}  // namespace htn
