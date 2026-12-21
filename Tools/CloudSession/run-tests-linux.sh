#!/bin/sh
# Runs built test projects on Linux for cloud sessions (docs/agents.md, AG-00). Temporary scaffolding: remove with AG-00.
#
# The test projects target net10.0-windows and ask for the Microsoft.WindowsDesktop.App runtime, which Linux lacks.
# Tests that never touch WPF still run without it. For each named project this script drops that runtime from the
# built runtimeconfig.json, adds System.Drawing.Common 6.0 (Unix support on, needs libgdiplus) for code that loads
# bitmaps, and runs the tests. Tests that need WPF or Windows fail; Tools/CloudSession/linux-test-baseline.txt lists
# the ones that fail at the base commit, so only failures outside that list are new.
#
# Projects that target plain net10.0 (TombLib.Rendering.Graphics.Tests) run as they are. Their Vulkan tests need the
# software Vulkan driver (Lavapipe) and the validation layers, as in .github/workflows/renderer-tests.yml:
#   apt-get install -y mesa-vulkan-drivers vulkan-validationlayers
#   export TOMBEDITOR_VK_VALIDATION=1 VK_DRIVER_FILES=$(find /usr/share/vulkan/icd.d -name 'lvp_icd*.json' -print -quit)
#
# Usage, from the repository root after a Debug x64 build:
#   Tools/CloudSession/run-tests-linux.sh TombLib.Tests [TombEditor.Tests ...] [-- extra dotnet test arguments]
set -eu
projects=""
while [ $# -gt 0 ] && [ "$1" != "--" ]; do projects="$projects $1"; shift; done
[ "${1:-}" = "--" ] && shift
[ -n "$projects" ] || { echo "Name at least one test project, e.g. TombLib.Tests" >&2; exit 2; }
# The Unix build of the package; its lib folder holds a build that throws on every platform but Windows.
drawing="$HOME/.nuget/packages/system.drawing.common/6.0.0/runtimes/unix/lib/net6.0/System.Drawing.Common.dll"
[ -f "$drawing" ] || { echo "Missing $drawing: restore any project that references System.Drawing.Common 6.0.0" >&2; exit 2; }
status=0
for p in $projects; do
	dir="Tests/$p/bin/x64/Debug/net10.0-windows"
	[ -d "$dir" ] || dir="Tests/$p/bin/x64/Debug/net10.0"
	dll="$dir/$p.dll"
	[ -f "$dll" ] || { echo "Not built: $dll" >&2; status=1; continue; }
	cp "$drawing" "$dir/"
	python3 - "$dir/$p.runtimeconfig.json" <<'PY'
import json, sys
path = sys.argv[1]
data = json.load(open(path))
options = data["runtimeOptions"]
options["frameworks"] = [f for f in options.get("frameworks", []) if f["name"] != "Microsoft.WindowsDesktop.App"]
options.setdefault("configProperties", {})["System.Drawing.EnableUnixSupport"] = True
json.dump(data, open(path, "w"), indent=2)
PY
	dotnet test "$dll" "$@" || status=1
done
exit $status
