#!/usr/bin/env bash
# The optional webForCore.Compat package: tools/ci/compat-smoke/App, an application with a DLL compiled against .NET
# Framework 4.8 (compat-smoke/FrameworkLib) that calls AppDomain and AppDomainSetup members .NET removed, built from the
# packages in <package folder> and run under webforcore-host. With webForCore.Compat the DLL's calls work; without it
# (-p:UseCompat=false) they fail with MissingMethodException, as on .NET; Thread.GetDomain(), the package's known limit
# (docs/MIGRATING.md), fails with it. The DLL also has a control whose designer is System.Design's (Picker.cs): a page with
# it parses and runs with and without the package (#257).
# Usage: tools/ci/compat-smoke.sh <package folder> <version>
set -euo pipefail
packages=$(cd "$1" && { pwd -W 2>/dev/null || pwd; }); version=$2
here=$(cd "$(dirname "$0")" && pwd)
. "$here/smoke-lib.sh"
base=$(mktemp -d)
server=
cleanup() {
  [ -z "$server" ] || kill $server 2>/dev/null || true
  for i in $(seq 30); do rm -rf "$base" 2>/dev/null && return 0; sleep 1; done
  rm -rf "$base"
}
trap cleanup EXIT
cp -r "$here/compat-smoke/." "$base"
cat > "$base/nuget.config" <<CONFIG
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="webForCore" value="$packages" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
    <add key="drawingForCore" value="https://xforcore.github.io/drawingForCore/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="webForCore"><package pattern="webForCore" /><package pattern="webForCore.*" /></packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
    <packageSource key="drawingForCore"><package pattern="drawingForCore" /><package pattern="drawingForCore.*" /></packageSource>
  </packageSourceMapping>
</configuration>
CONFIG
echo '{"sdk":{"version":"10.0.100","rollForward":"latestFeature"}}' > "$base/global.json"
cd "$base"
dotnet build FrameworkLib/FrameworkLib.csproj -c Release -nodeReuse:false

# run <port> <build arguments...>: builds the app and serves Default.aspx's report into report.txt.
run() {
  local port=$1; shift
  rm -rf App/bin_dotnet App/obj
  dotnet build App/Compat.csproj -c Release -p:WebForCoreVersion="$version" -nodeReuse:false "$@"
  (cd App && exec dotnet bin_dotnet/webforcore-host/webforcore-host.dll --urls "http://127.0.0.1:$port" > ../server.log 2>&1) &
  server=$!
  wait_ready "http://127.0.0.1:$port/Default.aspx" $server server.log
  # Paths with / (Windows' \\), without a trailing one.
  http "http://127.0.0.1:$port/Default.aspx" | tr '\\' / | sed 's|/$||' > report.txt
  # The application's own code compiled at run time (#260).
  http "http://127.0.0.1:$port/Uses.aspx" > uses.txt
  # A prebuilt control whose design-time attributes name types .NET doesn't have (#257).
  http "http://127.0.0.1:$port/Designer.aspx" > designer.txt
  stop_server $server server.log; server=
  echo "--- Default.aspx ($*):"; cat report.txt
  echo "--- Uses.aspx ($*):"; cat uses.txt; echo
  echo "--- Designer.aspx ($*):"; head -c 2000 designer.txt; echo
}

fail=0
expect() { grep -q -x -F "$1" report.txt || { echo "expected: $1"; fail=1; }; }
# A path, by its end: on Windows the temporary folder can be a short (8.3) name in Git Bash and a long one in .NET.
expect_path() { grep -q -x -E "$1: .+/$2" report.txt || { echo "expected: $1: .../$2"; fail=1; }; }

run 5197
# The facade, not .NET's own mscorlib.dll, is in the output.
grep -q '"lib/net10.0/mscorlib.dll"' App/bin_dotnet/Compat.deps.json || { echo "deps.json: webForCore.Compat's mscorlib.dll isn't listed"; fail=1; }
expect "DefineDynamicAssembly: Compat.Dynamic"
expect "DefineDynamicAssembly RunAndSave: Compat.Saved"
expect_path ApplicationBase App
expect "PrivateBinPath: bin_dotnet"
expect "PrivateBinPathProbe: *"
expect_path ConfigurationFile App/web.config
expect_path appPath App
expect "GetAssemblies: yes"
expect "CreateDomain: PlatformNotSupportedException"
expect "Thread.GetDomain: MissingMethodException"
grep -q -x -F "compiled: True; System.Private.CoreLib" uses.txt || { echo "expected Uses.aspx: compiled: True; System.Private.CoreLib"; fail=1; }
grep -q -x -F "picker: 2026-12-05" designer.txt || { echo "expected Designer.aspx: picker: 2026-12-05"; fail=1; }

run 5196 -p:UseCompat=false
expect "DefineDynamicAssembly: MissingMethodException"
expect "PrivateBinPath: MissingMethodException"
expect "GetAssemblies: yes"
expect "Thread.GetDomain: Compat"
grep -q -x -F "compiled: True; System.Private.CoreLib" uses.txt || { echo "expected Uses.aspx: compiled: True; System.Private.CoreLib"; fail=1; }
grep -q -x -F "picker: 2026-12-05" designer.txt || { echo "expected Designer.aspx: picker: 2026-12-05"; fail=1; }
exit $fail
