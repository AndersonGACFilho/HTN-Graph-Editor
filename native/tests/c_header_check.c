/* Compiles the public header as C to keep it valid C99. */
#include "htn/htn.h"

int32_t htn_c_header_abi_version(void);

int32_t htn_c_header_abi_version(void) {
    htn_value value;
    value.kind = HTN_KIND_INT;
    value.reserved = 0;
    value.u.i = HTN_ABI_VERSION;
    return (int32_t)value.u.i;
}
