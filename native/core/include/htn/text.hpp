// Text of numbers and ordinal ordering of UTF-8 text, both exactly as the C# core produces them,
// independent of the process locale.
#pragma once

#include <cstddef>
#include <cstdint>
#include <string>
#include <string_view>

#include "htn/api.hpp"

namespace htn {

/** Capacity of a buffer that holds any text format_float writes. */
inline constexpr std::size_t kFloatTextCapacity = 32;

/**
 * Writes the text of a Float as C# WorldValue.ToString does (rule 22) on Unity's runtime: the
 * "R" format of double.ToString with the invariant culture (15 significant digits when they
 * read back as the same double, otherwise 17, rounded half away from zero; exponent form
 * `1E+15` when the decimal point falls after the precision or before the fourth decimal place),
 * then ".0" when the text has no '.' or 'E'; `NaN`, `Infinity`, `-Infinity`; both zeros print
 * `0.0`. Returns the length; `buffer` holds kFloatTextCapacity bytes (no terminator written).
 */
HTN_CORE_API std::size_t format_float(double value, char* buffer);

/** Appends the text of a Float (format_float). */
HTN_CORE_API void append_float(std::string& out, double value);

/** Appends the decimal text of an Int. */
HTN_CORE_API void append_int(std::string& out, int64_t value);

/**
 * Ordinal order of C#'s string.CompareOrdinal (UTF-16 code units) on UTF-8 text: code point
 * order, except that characters above U+FFFF sort before U+E000..U+FFFF, as their surrogates do.
 * Invalid UTF-8 at the first difference falls back to byte order.
 */
HTN_CORE_API bool ordinal_less(std::string_view left, std::string_view right);

/**
 * `text` without leading and trailing white space, as C#'s string.Trim removes it (char.IsWhiteSpace:
 * U+0009 to U+000D, U+0020, U+0085, U+00A0, U+1680, U+2000 to U+200A, U+2028, U+2029, U+202F,
 * U+205F, U+3000). Invalid UTF-8 counts as text. Empty when `text` is blank.
 */
HTN_CORE_API std::string_view trim_whitespace(std::string_view text);

/** The file name of a path, as C#'s Path.GetFileName finds it on this platform ('/' and, on Windows, '\\' and ':'). */
HTN_CORE_API std::string_view file_name(std::string_view path);

}  // namespace htn
