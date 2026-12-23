#!/usr/bin/env bash
# Reports mutable static variables in HtnGraphNative (the synced native core), HtnGraphCore and HtnGraph
# (CONTRIBUTING.md, "Unreal", state rule).
# A line preceded by "// Engine registration: immutable after static initialization." is allowed.
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
pattern='^\s*static\s+(?!const\b|constexpr\b|inline\b|FORCEINLINE\b|void\b)[^(]*[=;]\s*$'
marker='// Engine registration: immutable after static initialization.'
status=0

for dir in "$root/Plugins/HtnGraph/Source/HtnGraphNative" "$root/Plugins/HtnGraph/Source/HtnGraphCore" \
	"$root/Plugins/HtnGraph/Source/HtnGraph"; do
	[ -d "$dir" ] || continue
	while IFS= read -r -d '' file; do
		while IFS=: read -r line _; do
			previous=""
			if [ "$line" -gt 1 ]; then
				previous="$(sed -n "$((line - 1))p" "$file" | sed 's/^[[:space:]]*//;s/[[:space:]]*$//')"
			fi
			if [ "$previous" != "$marker" ]; then
				echo "${file#"$root/"}:$line: mutable static"
				status=1
			fi
		done < <(grep -nP "$pattern" "$file" || true)
	done < <(find "$dir" -type f \( -name '*.h' -o -name '*.hpp' -o -name '*.cpp' -o -name '*.inl' -o -name '*.inc' \) -print0)
done

exit "$status"
