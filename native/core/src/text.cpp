#include "htn/text.hpp"

#include <algorithm>
#include <charconv>
#include <cmath>
#include <cstring>
#include <system_error>

namespace htn {
namespace {

// Digits of the two "R" attempts: G15, then G17 when G15 does not read back as the same double.
constexpr int kShortPrecision = 15;
constexpr int kLongPrecision = 17;

// Mono's FormatRoundtrip tries G15 only inside +-1.79769313486231E+308.
constexpr double kMaxShortRoundtrip = 1.79769313486231E+308;

// Exponent form when the decimal point falls this many places or more before the first digit
// (1E-05, but 0.0001).
constexpr int kExponentPointPosition = -4;

// The exact decimal expansion of a double has at most 767 significant digits.
constexpr int kExactPrecision = 770;
constexpr std::size_t kExactCapacity = 800;
constexpr std::size_t kShortestCapacity = 40;
constexpr std::size_t kIntCapacity = 24;

// Code points above U+FFFF sort before U+E000..U+FFFF in UTF-16 order (their surrogates are lower).
constexpr char32_t kSurrogateStart = 0xD800;
constexpr char32_t kSupplementaryStart = 0x10000;
constexpr char32_t kHighBmpShift = 0x110000;

// Scientific text "d.ddde+XX" from std::to_chars: the significant digits and the exponent.
struct Scientific {
    char digits[kExactCapacity];
    int count = 0;
    int exponent = 0;
};

void split_scientific(const char* first, const char* last, Scientific& out) {
    out.count = 0;
    const char* p = first;
    for (; p < last && *p != 'e'; ++p) {
        if (*p != '.') {
            out.digits[out.count++] = *p;
        }
    }
    ++p;  // 'e'
    const bool negative = *p == '-';
    ++p;  // sign
    int exponent = 0;
    for (; p < last; ++p) {
        exponent = exponent * 10 + (*p - '0');
    }
    out.exponent = negative ? -exponent : exponent;
}

std::size_t put(char* buffer, std::size_t at, std::string_view text) {
    std::memcpy(buffer + at, text.data(), text.size());
    return at + text.size();
}

bool is_continuation(char c) { return (static_cast<unsigned char>(c) & 0xC0U) == 0x80U; }

// Decodes the code point starting at `at`; false on invalid UTF-8.
bool decode(std::string_view text, std::size_t at, char32_t& out) {
    const auto lead = static_cast<unsigned char>(text[at]);
    int length = 0;
    char32_t cp = 0;
    if (lead < 0x80U) {
        out = lead;
        return true;
    }
    if ((lead & 0xE0U) == 0xC0U) {
        length = 2;
        cp = lead & 0x1FU;
    } else if ((lead & 0xF0U) == 0xE0U) {
        length = 3;
        cp = lead & 0x0FU;
    } else if ((lead & 0xF8U) == 0xF0U) {
        length = 4;
        cp = lead & 0x07U;
    } else {
        return false;
    }
    if (at + static_cast<std::size_t>(length) > text.size()) {
        return false;
    }
    for (int k = 1; k < length; ++k) {
        const char c = text[at + static_cast<std::size_t>(k)];
        if (!is_continuation(c)) {
            return false;
        }
        cp = (cp << 6U) | (static_cast<unsigned char>(c) & 0x3FU);
    }
    out = cp;
    return true;
}

// Length of the UTF-8 sequence led by `lead`; 1 for a byte that cannot lead one.
std::size_t sequence_length(unsigned char lead) {
    if ((lead & 0xE0U) == 0xC0U) {
        return 2;
    }
    if ((lead & 0xF0U) == 0xE0U) {
        return 3;
    }
    if ((lead & 0xF8U) == 0xF0U) {
        return 4;
    }
    return 1;
}

// C#'s char.IsWhiteSpace.
bool is_white_space(char32_t cp) {
    return (cp >= 0x09 && cp <= 0x0D) || cp == 0x20 || cp == 0x85 || cp == 0xA0 || cp == 0x1680
           || (cp >= 0x2000 && cp <= 0x200A) || cp == 0x2028 || cp == 0x2029 || cp == 0x202F || cp == 0x205F
           || cp == 0x3000;
}

char32_t utf16_order_key(char32_t cp) {
    if (cp < kSurrogateStart || cp >= kSupplementaryStart) {
        return cp;
    }
    return cp + kHighBmpShift;
}

}  // namespace

std::size_t format_float(double value, char* buffer) {
    if (std::isnan(value)) {
        return put(buffer, 0, "NaN");
    }
    if (std::isinf(value)) {
        return put(buffer, 0, value > 0.0 ? "Infinity" : "-Infinity");
    }
    if (value == 0.0) {
        // Mono prints both zeros as "0"; rule 22 appends ".0".
        return put(buffer, 0, "0.0");
    }
    const double magnitude = std::fabs(value);

    // G15 reads back as the same double exactly when the shortest round-trip text has at most
    // 15 significant digits.
    char shortest_text[kShortestCapacity];
    const auto shortest =
        std::to_chars(shortest_text, shortest_text + kShortestCapacity, magnitude, std::chars_format::scientific);
    int shortest_digits = 0;
    for (const char* p = shortest_text; p < shortest.ptr && *p != 'e'; ++p) {
        shortest_digits += *p != '.' ? 1 : 0;
    }
    const int precision =
        magnitude <= kMaxShortRoundtrip && shortest_digits <= kShortPrecision ? kShortPrecision : kLongPrecision;

    // Round the exact expansion half away from zero to `precision` digits.
    char exact_text[kExactCapacity];
    const auto exact = std::to_chars(exact_text, exact_text + kExactCapacity, magnitude, std::chars_format::scientific,
                                     kExactPrecision);
    Scientific s;
    split_scientific(exact_text, exact.ptr, s);
    char digits[kLongPrecision + 1];
    std::memcpy(digits, s.digits, static_cast<std::size_t>(precision));
    int exponent = s.exponent;
    if (s.digits[precision] >= '5') {
        int k = precision - 1;
        while (k >= 0 && digits[k] == '9') {
            digits[k] = '0';
            --k;
        }
        if (k >= 0) {
            ++digits[k];
        } else {
            digits[0] = '1';
            ++exponent;
        }
    }
    int count = precision;
    while (count > 1 && digits[count - 1] == '0') {
        --count;
    }

    std::size_t n = 0;
    if (value < 0.0) {
        buffer[n++] = '-';
    }
    const int point = exponent + 1;  // digits before the decimal point
    if (point > precision || point <= kExponentPointPosition) {
        buffer[n++] = digits[0];
        if (count > 1) {
            buffer[n++] = '.';
            n = put(buffer, n, std::string_view(digits + 1, static_cast<std::size_t>(count - 1)));
        }
        buffer[n++] = 'E';
        buffer[n++] = exponent < 0 ? '-' : '+';
        const int magnitude_exponent = exponent < 0 ? -exponent : exponent;
        char exponent_text[kIntCapacity];
        const auto e = std::to_chars(exponent_text, exponent_text + kIntCapacity, magnitude_exponent);
        if (e.ptr - exponent_text < 2) {
            buffer[n++] = '0';
        }
        n = put(buffer, n, std::string_view(exponent_text, static_cast<std::size_t>(e.ptr - exponent_text)));
        return n;
    }
    if (point <= 0) {
        n = put(buffer, n, "0.");
        for (int k = 0; k < -point; ++k) {
            buffer[n++] = '0';
        }
        return put(buffer, n, std::string_view(digits, static_cast<std::size_t>(count)));
    }
    if (count <= point) {
        n = put(buffer, n, std::string_view(digits, static_cast<std::size_t>(count)));
        for (int k = count; k < point; ++k) {
            buffer[n++] = '0';
        }
        return put(buffer, n, ".0");
    }
    n = put(buffer, n, std::string_view(digits, static_cast<std::size_t>(point)));
    buffer[n++] = '.';
    return put(buffer, n, std::string_view(digits + point, static_cast<std::size_t>(count - point)));
}

void append_float(std::string& out, double value) {
    char buffer[kFloatTextCapacity];
    out.append(buffer, format_float(value, buffer));
}

void append_int(std::string& out, int64_t value) {
    char buffer[kIntCapacity];
    const auto result = std::to_chars(buffer, buffer + kIntCapacity, value);
    out.append(buffer, static_cast<std::size_t>(result.ptr - buffer));
}

bool ordinal_less(std::string_view left, std::string_view right) {
    const std::size_t shared = std::min(left.size(), right.size());
    std::size_t i = 0;
    while (i < shared && left[i] == right[i]) {
        ++i;
    }
    if (i == shared) {
        return left.size() < right.size();
    }
    std::size_t start = i;
    while (start > 0 && (is_continuation(left[start]) || is_continuation(right[start]))) {
        --start;
    }
    char32_t a = 0;
    char32_t b = 0;
    if (decode(left, start, a) && decode(right, start, b) && a != b) {
        return utf16_order_key(a) < utf16_order_key(b);
    }
    return static_cast<unsigned char>(left[i]) < static_cast<unsigned char>(right[i]);
}

std::string_view trim_whitespace(std::string_view text) {
    std::size_t first = text.size();
    std::size_t last = 0;
    std::size_t i = 0;
    while (i < text.size()) {
        std::size_t length = sequence_length(static_cast<unsigned char>(text[i]));
        char32_t cp = 0;
        const bool valid = decode(text, i, cp);
        if (!valid) {
            length = 1;
        }
        if (!valid || !is_white_space(cp)) {
            first = std::min(first, i);
            last = i + length;
        }
        i += length;
    }
    return first < last ? text.substr(first, last - first) : std::string_view();
}

std::string_view file_name(std::string_view path) {
#if defined(_WIN32)
    const std::size_t separator = path.find_last_of("/\\:");
#else
    const std::size_t separator = path.rfind('/');
#endif
    return separator == std::string_view::npos ? path : path.substr(separator + 1);
}

}  // namespace htn
