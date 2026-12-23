#include "htn/free_logic.hpp"

#include "htn/text.hpp"

namespace htn {

Status FreeLogicOrigin::for_lambda(std::string_view source_file, int32_t source_line, FreeLogicOrigin& out,
                                   ErrorInfo& error) {
    if (source_line < 0) {
        error = ErrorInfo{};
        error.code = Status::Argument;
        error.argument = ArgumentKind::SourceLine;
        error.a = source_line;
        error.message.assign("Source line must not be negative");
        return Status::Argument;
    }
    out = FreeLogicOrigin{};
    out.source_file_.assign(source_file);
    out.source_line_ = source_line;
    return Status::Ok;
}

FreeLogicOrigin FreeLogicOrigin::for_class(std::string_view logic_type) {
    FreeLogicOrigin origin;
    origin.kind_ = FreeLogicKind::Class;
    origin.logic_type_.assign(logic_type);
    return origin;
}

bool FreeLogicOrigin::equals(const FreeLogicOrigin& other) const {
    return kind_ == other.kind_ && logic_type_ == other.logic_type_ && source_file_ == other.source_file_
           && source_line_ == other.source_line_;
}

void FreeLogicOrigin::append_text(std::string& out) const {
    if (kind_ == FreeLogicKind::Class) {
        out.append("class ").append(logic_type_);
        return;
    }
    if (!has_source_location()) {
        out.append("lambda (source unknown)");
        return;
    }
    out.append("lambda at ").append(file_name(source_file_)).append(":");
    append_int(out, source_line_);
}

}  // namespace htn
