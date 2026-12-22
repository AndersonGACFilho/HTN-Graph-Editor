// Replaces the global operator new and delete of the test binary with counting forwarders to
// malloc and free. The core is linked statically into the tests, so its allocations are counted.
#include "allocation_counter.hpp"

#include <cstddef>
#include <cstdlib>
#include <new>

namespace {

int64_t g_allocations = 0;

void* counted_allocate(std::size_t size) {
    ++g_allocations;
    return std::malloc(size == 0 ? 1 : size);
}

void* checked_allocate(std::size_t size) {
    void* memory = counted_allocate(size);
    if (memory == nullptr) {
#if defined(__cpp_exceptions)
        throw std::bad_alloc();
#else
        std::abort();
#endif
    }
    return memory;
}

}  // namespace

namespace htn_test {

int64_t allocation_count() { return g_allocations; }

}  // namespace htn_test

void* operator new(std::size_t size) { return checked_allocate(size); }
void* operator new[](std::size_t size) { return checked_allocate(size); }
void* operator new(std::size_t size, const std::nothrow_t&) noexcept { return counted_allocate(size); }
void* operator new[](std::size_t size, const std::nothrow_t&) noexcept { return counted_allocate(size); }
void operator delete(void* memory) noexcept { std::free(memory); }
void operator delete[](void* memory) noexcept { std::free(memory); }
void operator delete(void* memory, std::size_t) noexcept { std::free(memory); }
void operator delete[](void* memory, std::size_t) noexcept { std::free(memory); }
void operator delete(void* memory, const std::nothrow_t&) noexcept { std::free(memory); }
void operator delete[](void* memory, const std::nothrow_t&) noexcept { std::free(memory); }
