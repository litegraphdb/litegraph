#!/usr/bin/env bash
# Pack and publish LiteGraph, LiteGraph.Sdk, and LiteGraphConsole to NuGet.  Mirrors publish-nuget.bat.
# Usage: ./publish-nuget.sh YOUR_NUGET_API_KEY   (or set NUGET_API_KEY and pass no argument)
set -euo pipefail

NUGET_API_KEY="${1:-${NUGET_API_KEY:-}}"
if [ -z "${NUGET_API_KEY}" ]; then
  echo
  echo "Provide a NuGet API key."
  echo "Example: ./publish-nuget.sh YOUR_NUGET_API_KEY"
  exit 1
fi

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
OUTPUT="${ROOT}/artifacts/nuget"
NUGET_SOURCE="https://api.nuget.org/v3/index.json"
PACKAGE_VERSION="10.3.2"
PACKAGES=(LiteGraph LiteGraph.Sdk LiteGraphConsole)

trap 'echo; echo "NuGet publish failed."' ERR

echo
echo "Packing LiteGraph ${PACKAGE_VERSION} packages..."

rm -rf "${OUTPUT}"
mkdir -p "${OUTPUT}"

for project in \
  "${ROOT}/src/LiteGraph/LiteGraph.csproj" \
  "${ROOT}/sdk/csharp/src/LiteGraph.Sdk/LiteGraph.Sdk.csproj" \
  "${ROOT}/src/LiteGraphConsole/LiteGraphConsole.csproj"; do
  dotnet pack "${project}" -c Release -o "${OUTPUT}" /p:PackageVersion="${PACKAGE_VERSION}" /p:GeneratePackageOnBuild=false
done

for package in "${PACKAGES[@]}"; do
  if [ ! -f "${OUTPUT}/${package}.${PACKAGE_VERSION}.nupkg" ]; then
    echo "Missing package: ${OUTPUT}/${package}.${PACKAGE_VERSION}.nupkg"
    false
  fi
done

echo
echo "Publishing packages to NuGet..."

# Pushing a .nupkg also pushes the .snupkg symbol package next to it.
for package in "${PACKAGES[@]}"; do
  dotnet nuget push "${OUTPUT}/${package}.${PACKAGE_VERSION}.nupkg" --api-key "${NUGET_API_KEY}" --source "${NUGET_SOURCE}" --skip-duplicate
done

trap - ERR
echo
echo "Published LiteGraph, LiteGraph.Sdk, and LiteGraphConsole ${PACKAGE_VERSION}."
